#nullable enable

using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace StealEveryGem.VFX
{
    /// <summary>
    /// Bounded instanced renderer for collection streams. Exact gem counts are compressed into a small deterministic
    /// visual quantum count; no GameObjects are spawned per gem and stream slots/matrices are preallocated.
    /// </summary>
    public sealed class GemStreamVisualSystem : MonoBehaviour
    {
        private const float StreamTailLength = 0.38f;

        private sealed class StreamSlot
        {
            public StreamSlot(int maxInstances, int linePointCount, Transform parent, Material lineMaterial, int index)
            {
                Matrices = new Matrix4x4[maxInstances];
                LinePositions = new Vector3[linePointCount];
                PropertyBlock = new MaterialPropertyBlock();
                var lineObject = new GameObject("Gem Stream Ribbon " + index);
                lineObject.transform.SetParent(parent, false);
                Line = lineObject.AddComponent<LineRenderer>();
                Line.useWorldSpace = true;
                Line.positionCount = linePointCount;
                Line.sharedMaterial = lineMaterial;
                Line.shadowCastingMode = ShadowCastingMode.Off;
                Line.receiveShadows = false;
                Line.numCapVertices = 2;
                Line.numCornerVertices = 2;
                Line.enabled = false;
            }

            public bool Active;
            public int StreamId;
            public VfxStreamStyle Style;
            public Vector3 Source;
            public Vector3 Destination;
            public Vector3 Control;
            public double StartTime;
            public float Duration;
            public long GemCount;
            public int VisibleInstanceCount;
            public float Intensity;
            public int Seed;
            public float BaseScale;
            public Matrix4x4[] Matrices;
            public Vector3[] LinePositions;
            public LineRenderer Line;
            public MaterialPropertyBlock PropertyBlock;
        }

        private VfxTuning _tuning = null!;
        private StreamSlot[] _slots = Array.Empty<StreamSlot>();
        private Mesh _gemMesh = null!;
        private Material _gemMaterial = null!;
        private Material _lineMaterial = null!;
        private bool _initialized;

        public int ActiveVisualCount { get; private set; }

        public int TotalSlotCount => _slots.Length;

        public void Initialize(VfxTuning tuning)
        {
            if (_initialized)
            {
                return;
            }

            _tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
            _gemMesh = ProceduralVfxAssets.CreateGemShardMesh();
            _gemMaterial = ProceduralVfxAssets.CreateUnlitMaterial(Color.white, false, "VFX Instanced Gem Stream");
            _lineMaterial = ProceduralVfxAssets.CreateUnlitMaterial(new Color(0.65f, 0.85f, 1.0f, 0.42f), true, "VFX Gem Stream Ribbon");
            int slotCount = Math.Max(1, tuning.MaxConcurrentStreams);
            int pointCount = Math.Max(4, tuning.StreamArcSegments) + 1;
            _slots = new StreamSlot[slotCount];
            for (int i = 0; i < slotCount; i++)
            {
                _slots[i] = new StreamSlot(Math.Max(1, tuning.MaxStreamGemInstances), pointCount, transform, _lineMaterial, i);
            }

            _initialized = true;
        }

        public bool Begin(in VfxCommand command, double scaledTime)
        {
            if (!_initialized)
            {
                return false;
            }

            StreamSlot? slot = null;
            for (int i = 0; i < _slots.Length; i++)
            {
                if (!_slots[i].Active)
                {
                    slot = _slots[i];
                    break;
                }
            }

            if (slot == null)
            {
                return false;
            }

            float intensity = _tuning.ClampIntensity(command.Intensity);
            int seed = VfxMath.NonZeroSeed(command.Seed);
            Vector3 source = command.Position;
            Vector3 destination = command.SecondaryPosition;
            float distance = Vector3.Distance(source, destination);
            float lateral = VfxMath.SignedHash01(seed, 11) * Mathf.Min(2.2f, distance * 0.12f);
            Vector3 lateralDirection = Vector3.Cross(Vector3.up, (destination - source).normalized);
            if (lateralDirection.sqrMagnitude < 0.001f)
            {
                lateralDirection = Vector3.right;
            }

            float arcScale = ArcHeightScale(command.StreamStyle);
            Vector3 control = (source + destination) * 0.5f
                              + Vector3.up * (_tuning.StreamArcHeight * arcScale * (0.72f + VfxMath.Hash01(seed, 12) * 0.55f))
                              + lateralDirection.normalized * lateral;

            slot.Active = true;
            slot.StreamId = command.StreamId;
            slot.Style = command.StreamStyle;
            slot.Source = source;
            slot.Destination = destination;
            slot.Control = control;
            slot.StartTime = scaledTime;
            slot.Duration = Mathf.Max(0.05f, command.Duration);
            slot.GemCount = command.GemCount;
            slot.Intensity = intensity;
            slot.Seed = seed;
            slot.VisibleInstanceCount = VfxMath.EstimateStreamInstanceCount(command.GemCount, intensity, _tuning.MaxStreamGemInstances);
            slot.BaseScale = _tuning.StreamGemBaseScale * ScaleFor(command.StreamStyle);
            Color color = command.Tint;
            slot.PropertyBlock.SetColor("_BaseColor", color);
            slot.PropertyBlock.SetColor("_Color", color);
            Color lineColor = color;
            lineColor.a = _tuning.ReduceFlashing ? 0.14f : 0.32f;
            slot.Line.startColor = lineColor;
            lineColor.a *= 0.35f;
            slot.Line.endColor = lineColor;
            slot.Line.widthMultiplier = RibbonWidth(command.StreamStyle) * Mathf.Lerp(0.75f, 1.4f, intensity);
            slot.Line.enabled = true;
            ActiveVisualCount++;
            return true;
        }

        public void End(int streamId)
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                StreamSlot slot = _slots[i];
                if (!slot.Active || slot.StreamId != streamId)
                {
                    continue;
                }

                slot.Active = false;
                slot.Line.enabled = false;
                ActiveVisualCount--;
                return;
            }
        }

        public void UpdateVisuals(double scaledTime)
        {
            if (!_initialized)
            {
                return;
            }

            for (int slotIndex = 0; slotIndex < _slots.Length; slotIndex++)
            {
                StreamSlot slot = _slots[slotIndex];
                if (!slot.Active)
                {
                    continue;
                }

                float progress = Mathf.Clamp01((float)((scaledTime - slot.StartTime) / slot.Duration));
                UpdateRibbon(slot, progress);
                int matrixCount = WriteGemMatrices(slot, progress, scaledTime);
                if (matrixCount > 0)
                {
                    Graphics.DrawMeshInstanced(
                        _gemMesh,
                        0,
                        _gemMaterial,
                        slot.Matrices,
                        matrixCount,
                        slot.PropertyBlock,
                        ShadowCastingMode.Off,
                        false,
                        gameObject.layer);
                }
            }
        }

        public void ClearVisuals()
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                _slots[i].Active = false;
                if (_slots[i].Line != null)
                {
                    _slots[i].Line.enabled = false;
                }
            }

            ActiveVisualCount = 0;
        }

        private void UpdateRibbon(StreamSlot slot, float progress)
        {
            int count = slot.LinePositions.Length;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)(count - 1);
                Vector3 position = VfxMath.QuadraticBezier(slot.Source, slot.Control, slot.Destination, t);
                float pulse = Mathf.Sin((t - progress) * Mathf.PI * 2.0f) * 0.035f * slot.Intensity;
                slot.LinePositions[i] = position + Vector3.up * pulse;
            }

            slot.Line.SetPositions(slot.LinePositions);
        }

        private int WriteGemMatrices(StreamSlot slot, float progress, double scaledTime)
        {
            int write = 0;
            int count = Mathf.Min(slot.VisibleInstanceCount, slot.Matrices.Length);
            float travelWindow = 1.0f + StreamTailLength;
            for (int i = 0; i < count; i++)
            {
                int hashIndex = i * 7;
                float phase = VfxMath.Hash01(slot.Seed, hashIndex);
                float travel = progress * travelWindow - phase * StreamTailLength;
                if (travel <= 0.0f || travel >= 1.0f)
                {
                    continue;
                }

                Vector3 position = VfxMath.QuadraticBezier(slot.Source, slot.Control, slot.Destination, travel);
                float swirl = VfxMath.SignedHash01(slot.Seed, hashIndex + 1) * SwirlAmount(slot.Style);
                Vector3 side = Vector3.Cross(Vector3.up, slot.Destination - slot.Source);
                if (side.sqrMagnitude > 0.0001f)
                {
                    position += side.normalized * (swirl * Mathf.Sin(travel * Mathf.PI));
                }

                float sizeNoise = 0.72f + VfxMath.Hash01(slot.Seed, hashIndex + 2) * 0.72f;
                float envelope = Mathf.Sin(travel * Mathf.PI);
                float scale = slot.BaseScale * sizeNoise * Mathf.Lerp(0.45f, 1.0f, envelope);
                float spinTime = (float)(scaledTime * (1.4f + VfxMath.Hash01(slot.Seed, hashIndex + 3) * 3.8f));
                Quaternion rotation = Quaternion.Euler(
                    spinTime * 97.0f + phase * 360.0f,
                    spinTime * 131.0f + phase * 180.0f,
                    spinTime * 83.0f);
                slot.Matrices[write] = Matrix4x4.TRS(position, rotation, new Vector3(scale, scale, scale));
                write++;
            }

            return write;
        }

        private static float ArcHeightScale(VfxStreamStyle style)
        {
            switch (style)
            {
                case VfxStreamStyle.ManualGrab:
                    return 0.65f;
                case VfxStreamStyle.VacuumRibbon:
                    return 0.38f;
                case VfxStreamStyle.NetArc:
                    return 1.25f;
                case VfxStreamStyle.IndustrialColumn:
                    return 0.24f;
                case VfxStreamStyle.DroneSwarm:
                    return 0.85f;
                case VfxStreamStyle.MachinePneumatic:
                    return 0.55f;
                case VfxStreamStyle.MachineAvalanche:
                    return 0.30f;
                case VfxStreamStyle.ScoopArc:
                default:
                    return 1.0f;
            }
        }

        private static float RibbonWidth(VfxStreamStyle style)
        {
            switch (style)
            {
                case VfxStreamStyle.VacuumRibbon:
                    return 0.12f;
                case VfxStreamStyle.IndustrialColumn:
                    return 0.22f;
                case VfxStreamStyle.DroneSwarm:
                    return 0.09f;
                case VfxStreamStyle.MachinePneumatic:
                    return 0.16f;
                case VfxStreamStyle.MachineAvalanche:
                    return 0.26f;
                default:
                    return 0.08f;
            }
        }

        private static float ScaleFor(VfxStreamStyle style)
        {
            switch (style)
            {
                case VfxStreamStyle.ManualGrab:
                    return 1.25f;
                case VfxStreamStyle.IndustrialColumn:
                    return 0.82f;
                case VfxStreamStyle.DroneSwarm:
                    return 0.68f;
                case VfxStreamStyle.MachineAvalanche:
                    return 0.76f;
                default:
                    return 1.0f;
            }
        }

        private static float SwirlAmount(VfxStreamStyle style)
        {
            switch (style)
            {
                case VfxStreamStyle.VacuumRibbon:
                    return 0.28f;
                case VfxStreamStyle.IndustrialColumn:
                    return 0.16f;
                case VfxStreamStyle.DroneSwarm:
                    return 0.42f;
                default:
                    return 0.18f;
            }
        }
    }
}
