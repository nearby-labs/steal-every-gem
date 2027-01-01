#nullable enable

using System;
using StealEveryGem.Data;
using UnityEngine;
using UnityEngine.Rendering;

namespace StealEveryGem.VFX
{
    /// <summary>
    /// Signature chamber-completion reveal: a bounded pooled light shaft and point-light bloom. It complements, but
    /// does not own, the hatch geometry/animation that belongs to world/art lanes.
    /// </summary>
    public sealed class HatchRevealVisualSystem : MonoBehaviour
    {
        private sealed class ShaftVisual
        {
            public GameObject GameObject = null!;
            public MeshRenderer Renderer = null!;
            public Light Light = null!;
            public MaterialPropertyBlock PropertyBlock = null!;
            public bool Active;
            public double StartTime;
            public float Lifetime;
            public float Radius;
            public Color Color;
        }

        private VfxTuning _tuning = null!;
        private ShaftVisual[] _shafts = Array.Empty<ShaftVisual>();
        private bool _initialized;

        public void Initialize(VfxTuning tuning)
        {
            if (_initialized)
            {
                return;
            }

            _tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
            Mesh shaftMesh = ProceduralVfxAssets.CreateLightShaftMesh();
            Material shaftMaterial = ProceduralVfxAssets.CreateUnlitMaterial(new Color(0.65f, 0.85f, 1.0f, 0.28f), true, "VFX Hatch Light Shaft");
            int count = Math.Max(1, tuning.HatchShaftPoolSize);
            _shafts = new ShaftVisual[count];
            for (int i = 0; i < count; i++)
            {
                var shaftObject = new GameObject("Hatch Reveal Shaft " + i);
                shaftObject.transform.SetParent(transform, false);
                var filter = shaftObject.AddComponent<MeshFilter>();
                filter.sharedMesh = shaftMesh;
                var renderer = shaftObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = shaftMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                var light = shaftObject.AddComponent<Light>();
                light.type = LightType.Point;
                light.shadows = LightShadows.None;
                light.range = 9.0f;
                light.intensity = 0.0f;
                shaftObject.SetActive(false);
                _shafts[i] = new ShaftVisual
                {
                    GameObject = shaftObject,
                    Renderer = renderer,
                    Light = light,
                    PropertyBlock = new MaterialPropertyBlock()
                };
            }

            _initialized = true;
        }

        public void Trigger(in VfxCommand command, double scaledTime)
        {
            if (!_initialized || _shafts.Length == 0)
            {
                return;
            }

            ShaftVisual selected = _shafts[0];
            for (int i = 0; i < _shafts.Length; i++)
            {
                if (!_shafts[i].Active)
                {
                    selected = _shafts[i];
                    break;
                }
            }

            Color color = TintFor(command.SecondaryChamber == ChamberId.None ? command.Chamber : command.SecondaryChamber);
            selected.Active = true;
            selected.StartTime = scaledTime;
            selected.Lifetime = Mathf.Max(0.2f, _tuning.HatchShaftLifetime);
            selected.Radius = Mathf.Max(1.0f, command.Scale * 0.24f);
            selected.Color = color;
            Vector3 normal = VfxMath.SanitizeNormal(command.Normal);
            selected.GameObject.transform.SetPositionAndRotation(command.Position + normal * 0.08f, Quaternion.FromToRotation(Vector3.up, normal));
            selected.GameObject.transform.localScale = new Vector3(selected.Radius, 1.0f, selected.Radius);
            selected.Light.color = color;
            selected.Light.range = Mathf.Max(5.0f, command.Scale * 1.35f);
            selected.GameObject.SetActive(true);
        }

        public void UpdateVisuals(double scaledTime)
        {
            if (!_initialized)
            {
                return;
            }

            for (int i = 0; i < _shafts.Length; i++)
            {
                ShaftVisual shaft = _shafts[i];
                if (!shaft.Active)
                {
                    continue;
                }

                float t = (float)((scaledTime - shaft.StartTime) / shaft.Lifetime);
                if (t < 0.0f)
                {
                    continue;
                }

                if (t >= 1.0f)
                {
                    shaft.Active = false;
                    shaft.GameObject.SetActive(false);
                    shaft.Light.intensity = 0.0f;
                    continue;
                }

                float fadeIn = Mathf.Clamp01(t / 0.12f);
                float fadeOut = Mathf.Clamp01((1.0f - t) / 0.42f);
                float envelope = Mathf.Min(fadeIn, fadeOut);
                envelope = envelope * envelope * (3.0f - 2.0f * envelope);
                float pulse = 1.0f + Mathf.Sin((float)(scaledTime * 5.0)) * 0.035f;
                float radius = shaft.Radius * Mathf.Lerp(0.72f, 1.08f, envelope) * pulse;
                shaft.GameObject.transform.localScale = new Vector3(radius, Mathf.Lerp(0.65f, 1.05f, envelope), radius);
                Color color = shaft.Color;
                color.a = (_tuning.ReduceFlashing ? 0.11f : 0.24f) * envelope;
                shaft.PropertyBlock.SetColor("_BaseColor", color);
                shaft.PropertyBlock.SetColor("_Color", color);
                shaft.PropertyBlock.SetColor("_TintColor", color);
                shaft.Renderer.SetPropertyBlock(shaft.PropertyBlock);
                shaft.Light.intensity = (_tuning.ReduceFlashing ? 1.2f : 2.6f) * envelope;
            }
        }

        private static Color TintFor(ChamberId chamber)
        {
            switch (chamber)
            {
                case ChamberId.Strongroom:
                    return new Color(1.0f, 0.64f, 0.24f, 1.0f);
                case ChamberId.Hoard:
                    return new Color(1.0f, 0.28f, 0.22f, 1.0f);
                case ChamberId.Vault:
                default:
                    return new Color(0.48f, 0.78f, 1.0f, 1.0f);
            }
        }
    }
}
