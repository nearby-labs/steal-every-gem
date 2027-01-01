#nullable enable

using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace StealEveryGem.VFX
{
    /// <summary>Pooled procedural expanding rings used for excavation craters, layer waves, and hatch shockwaves.</summary>
    public sealed class ShockwaveRingVisualSystem : MonoBehaviour
    {
        private sealed class RingVisual
        {
            public GameObject GameObject = null!;
            public MeshRenderer Renderer = null!;
            public MaterialPropertyBlock PropertyBlock = null!;
            public bool Active;
            public double StartTime;
            public float Lifetime;
            public float FinalRadius;
            public float Alpha;
            public Color Color;
        }

        private VfxTuning _tuning = null!;
        private RingVisual[] _rings = Array.Empty<RingVisual>();
        private bool _initialized;
        private int _nextRing;

        public void Initialize(VfxTuning tuning)
        {
            if (_initialized)
            {
                return;
            }

            _tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
            Mesh ringMesh = ProceduralVfxAssets.CreateRingMesh();
            Material ringMaterial = ProceduralVfxAssets.CreateUnlitMaterial(new Color(1.0f, 1.0f, 1.0f, 0.5f), true, "VFX Shockwave Ring");
            int count = Math.Max(1, tuning.ShockwaveRingPoolSize);
            _rings = new RingVisual[count];
            for (int i = 0; i < count; i++)
            {
                var ringObject = new GameObject("Shockwave Ring " + i);
                ringObject.transform.SetParent(transform, false);
                var filter = ringObject.AddComponent<MeshFilter>();
                filter.sharedMesh = ringMesh;
                var renderer = ringObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = ringMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                ringObject.SetActive(false);
                _rings[i] = new RingVisual
                {
                    GameObject = ringObject,
                    Renderer = renderer,
                    PropertyBlock = new MaterialPropertyBlock()
                };
            }

            _initialized = true;
        }

        public void TriggerCrater(in VfxCommand command, double scaledTime)
        {
            Trigger(command, scaledTime, _tuning.CraterRingLifetime, 1.0f, 0.62f);
        }

        public void TriggerLayerSpectacle(in VfxCommand command, double scaledTime)
        {
            Trigger(command, scaledTime, _tuning.LayerRingLifetime, 1.0f, 0.78f);
            Trigger(command, scaledTime + 0.08, _tuning.LayerRingLifetime * 1.3f, 0.68f, 0.46f);
        }

        public void TriggerHatchShockwave(in VfxCommand command, double scaledTime)
        {
            Trigger(command, scaledTime, _tuning.HatchShaftLifetime * 0.65f, 1.0f, 0.88f);
            Trigger(command, scaledTime + 0.16, _tuning.HatchShaftLifetime * 0.9f, 1.35f, 0.45f);
        }

        public void UpdateVisuals(double scaledTime)
        {
            if (!_initialized)
            {
                return;
            }

            for (int i = 0; i < _rings.Length; i++)
            {
                RingVisual ring = _rings[i];
                if (!ring.Active)
                {
                    continue;
                }

                float t = (float)((scaledTime - ring.StartTime) / ring.Lifetime);
                if (t < 0.0f)
                {
                    continue;
                }

                if (t >= 1.0f)
                {
                    ring.Active = false;
                    ring.GameObject.SetActive(false);
                    continue;
                }

                float expansion = 1.0f - Mathf.Pow(1.0f - t, 3.0f);
                float radius = Mathf.Lerp(0.12f, ring.FinalRadius, expansion);
                ring.GameObject.transform.localScale = new Vector3(radius, 1.0f, radius);
                float alpha = ring.Alpha * Mathf.Pow(1.0f - t, 1.35f);
                Color color = ring.Color;
                color.a = alpha;
                ring.PropertyBlock.SetColor("_BaseColor", color);
                ring.PropertyBlock.SetColor("_Color", color);
                ring.PropertyBlock.SetColor("_TintColor", color);
                ring.Renderer.SetPropertyBlock(ring.PropertyBlock);
            }
        }

        private void Trigger(in VfxCommand command, double scaledTime, float lifetime, float radiusMultiplier, float alpha)
        {
            if (!_initialized || _rings.Length == 0)
            {
                return;
            }

            RingVisual? selected = null;
            for (int i = 0; i < _rings.Length; i++)
            {
                int index = (_nextRing + i) % _rings.Length;
                if (!_rings[index].Active)
                {
                    selected = _rings[index];
                    _nextRing = (index + 1) % _rings.Length;
                    break;
                }
            }

            if (selected == null)
            {
                selected = _rings[_nextRing];
                _nextRing = (_nextRing + 1) % _rings.Length;
            }

            Vector3 normal = VfxMath.SanitizeNormal(command.Normal);
            selected.Active = true;
            selected.StartTime = scaledTime;
            selected.Lifetime = Mathf.Max(0.05f, lifetime);
            selected.FinalRadius = Mathf.Max(0.2f, command.Scale * radiusMultiplier);
            selected.Alpha = _tuning.ReduceFlashing ? alpha * 0.45f : alpha;
            selected.Color = command.Tint.a == 0 ? new Color(0.7f, 0.9f, 1.0f, 1.0f) : (Color)command.Tint;
            selected.GameObject.transform.SetPositionAndRotation(command.Position + normal * 0.035f, Quaternion.FromToRotation(Vector3.up, normal));
            selected.GameObject.transform.localScale = Vector3.one * 0.12f;
            selected.GameObject.SetActive(true);
        }
    }
}
