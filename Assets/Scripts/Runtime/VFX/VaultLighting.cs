#nullable enable

using System;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Services;
using StealEveryGem.Core.Time;
using StealEveryGem.Data;
using UnityEngine;

namespace StealEveryGem.VFX
{
    public readonly struct VaultLightingPalette
    {
        public VaultLightingPalette(Color skylight, Color accent, Color fillWash, Color ambient, float skylightIntensity, float accentIntensity)
        {
            Skylight = skylight;
            Accent = accent;
            FillWash = fillWash;
            Ambient = ambient;
            SkylightIntensity = skylightIntensity;
            AccentIntensity = accentIntensity;
        }

        public Color Skylight { get; }
        public Color Accent { get; }
        public Color FillWash { get; }
        public Color Ambient { get; }
        public float SkylightIntensity { get; }
        public float AccentIntensity { get; }
    }

    /// <summary>Deterministic original chamber color script shared by procedural lighting and validation tests.</summary>
    public static class VaultLightingColorScript
    {
        public static VaultLightingPalette GetPalette(ChamberId chamber, uint seed)
        {
            float variation = GemVisualHash.Unit(GemVisualHash.Hash(seed, (int)chamber, 501));
            float warmth = Mathf.Lerp(-0.025f, 0.025f, variation);
            return chamber switch
            {
                ChamberId.Vault => new VaultLightingPalette(
                    new Color(0.32f, 0.58f, 0.82f),
                    new Color(1.0f, 0.45f + warmth, 0.15f),
                    new Color(0.10f, 0.27f, 0.72f),
                    new Color(0.018f, 0.045f, 0.070f),
                    2.6f,
                    1.45f),
                ChamberId.Strongroom => new VaultLightingPalette(
                    new Color(0.24f, 0.68f, 0.72f),
                    new Color(1.0f, 0.56f + warmth, 0.17f),
                    new Color(0.02f, 0.48f, 0.52f),
                    new Color(0.012f, 0.052f, 0.052f),
                    2.35f,
                    1.6f),
                ChamberId.Hoard => new VaultLightingPalette(
                    new Color(0.52f, 0.30f, 0.76f),
                    new Color(1.0f, 0.24f + warmth, 0.18f),
                    new Color(0.36f, 0.08f, 0.18f),
                    new Color(0.040f, 0.015f, 0.038f),
                    2.15f,
                    1.75f),
                _ => new VaultLightingPalette(Color.white, Color.white, Color.gray, Color.black, 1.0f, 1.0f)
            };
        }

        public static Color BlendGemFocus(Color chamberWash, Color32 gemPrimary, Color32 gemSecondary, float focusAmount)
        {
            Color gemColor = Color.Lerp(gemPrimary, gemSecondary, 0.36f);
            return Color.Lerp(chamberWash, gemColor, Mathf.Clamp01(focusAmount));
        }

        public static float PulsedIntensity(float baseIntensity, double scaledTime, int lightIndex)
        {
            double phase = scaledTime * (0.42 + lightIndex * 0.017) + lightIndex * 0.731;
            return baseIntensity * (0.94f + 0.06f * (float)Math.Sin(phase));
        }
    }

    public interface IVaultLightingPresentation
    {
        void ConfigureChamber(VaultArchitectureSpec spec);

        void SetGemFocus(GemId gem, float focusAmount = 0.72f);

        void SetEmptyChamberMood();
    }

    /// <summary>
    /// Bounded practical-light rig: one skylight, one central wash, eight ring accents, and three fill lights.
    /// It consumes layer events only for presentation color; simulation state remains authoritative elsewhere.
    /// </summary>
    public sealed class VaultLightingRig : IVaultLightingPresentation, IInitializableService, ITickableService, IShutdownService, IDisposable
    {
        private const int AccentLightCount = 8;
        private const int FillLightCount = 3;

        private readonly GemCatalog _gemCatalog;
        private readonly Light[] _accentLights = new Light[AccentLightCount];
        private readonly Light[] _fillLights = new Light[FillLightCount];
        private readonly float[] _accentBaseIntensity = new float[AccentLightCount];
        private GameObject? _root;
        private Light? _skylight;
        private Light? _centerWash;
        private VaultLightingPalette _palette;
        private Color _targetFillColor;
        private Color _currentFillColor;
        private float _focusAmount;
        private IDisposable? _layerSubscription;
        private IDisposable? _emptySubscription;
        private bool _configured;
        private bool _disposed;

        public VaultLightingRig(GemCatalog gemCatalog)
        {
            _gemCatalog = gemCatalog ?? throw new ArgumentNullException(nameof(gemCatalog));
            _palette = VaultLightingColorScript.GetPalette(ChamberId.Vault, 0xA17C11u);
            _targetFillColor = _palette.FillWash;
            _currentFillColor = _targetFillColor;
        }

        public void Initialize(GameRuntimeContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            // Lights are created by ConfigureChamber; unconfigured ones would sit at the origin and light any active scene.
            _layerSubscription = context.Events.Subscribe<GemLayerExposedEvent>(OnLayerExposed);
            _emptySubscription = context.Events.Subscribe<ChamberEmptiedEvent>(OnChamberEmptied);
        }

        public void ConfigureChamber(VaultArchitectureSpec spec)
        {
            if (!spec.Validate())
            {
                throw new ArgumentException("Vault architecture specification is invalid.", nameof(spec));
            }

            EnsureCreated();
            _palette = VaultLightingColorScript.GetPalette(spec.Chamber, spec.Seed);
            _targetFillColor = _palette.FillWash;
            _currentFillColor = _targetFillColor;
            _focusAmount = 0.0f;

            if (_root != null)
            {
                _root.transform.position = spec.Center;
            }

            if (_skylight != null)
            {
                _skylight.transform.localPosition = new Vector3(0.0f, spec.WallHeight * 0.92f, 0.0f);
                _skylight.color = _palette.Skylight;
                _skylight.intensity = _palette.SkylightIntensity;
                _skylight.range = spec.LobbyOuterRadius * 2.15f;
                _skylight.spotAngle = Mathf.Clamp(110.0f + spec.PitRadius, 105.0f, 150.0f);
            }

            if (_centerWash != null)
            {
                _centerWash.transform.localPosition = new Vector3(0.0f, spec.WallHeight * 0.48f, 0.0f);
                _centerWash.color = _palette.FillWash;
                _centerWash.intensity = 0.85f;
                _centerWash.range = spec.PitRadius * 1.7f;
            }

            float accentRadius = Mathf.Lerp(spec.PitRadius, spec.LobbyOuterRadius, 0.72f);
            for (int i = 0; i < AccentLightCount; i++)
            {
                float angle = i * Mathf.PI * 2.0f / AccentLightCount + Mathf.PI / AccentLightCount;
                Vector3 position = new Vector3(Mathf.Cos(angle) * accentRadius, spec.WallHeight * 0.55f, Mathf.Sin(angle) * accentRadius);
                Light light = _accentLights[i];
                light.transform.localPosition = position;
                light.color = _palette.Accent;
                light.intensity = _palette.AccentIntensity;
                light.range = spec.LobbyOuterRadius * 0.42f;
                _accentBaseIntensity[i] = light.intensity;
            }

            for (int i = 0; i < FillLightCount; i++)
            {
                float angle = i * Mathf.PI * 2.0f / FillLightCount + 0.37f;
                float radius = spec.PitRadius * 0.42f;
                Light light = _fillLights[i];
                light.transform.localPosition = new Vector3(Mathf.Cos(angle) * radius, spec.WallHeight * 0.22f, Mathf.Sin(angle) * radius);
                light.color = _currentFillColor;
                light.intensity = 0.72f;
                light.range = spec.PitRadius * 0.82f;
            }

            RenderSettings.ambientLight = _palette.Ambient;
            _configured = true;
        }

        public void SetGemFocus(GemId gem, float focusAmount = 0.72f)
        {
            if (!_gemCatalog.TryGet(gem, out GemDefinition definition))
            {
                return;
            }

            _targetFillColor = VaultLightingColorScript.BlendGemFocus(_palette.FillWash, definition.PrimaryColor, definition.SecondaryColor, focusAmount);
            _focusAmount = Mathf.Clamp01(focusAmount);
        }

        public void SetEmptyChamberMood()
        {
            _targetFillColor = Color.Lerp(_palette.FillWash, new Color(0.025f, 0.028f, 0.032f), 0.82f);
            _focusAmount = 0.0f;
        }

        public void Tick(GameTick tick)
        {
            if (!_configured)
            {
                return;
            }

            float blend = 1.0f - Mathf.Exp(-3.2f * (float)tick.DeltaTime);
            _currentFillColor = Color.Lerp(_currentFillColor, _targetFillColor, blend);
            for (int i = 0; i < FillLightCount; i++)
            {
                _fillLights[i].color = _currentFillColor;
            }

            if (_centerWash != null)
            {
                _centerWash.color = _currentFillColor;
            }

            for (int i = 0; i < AccentLightCount; i++)
            {
                _accentLights[i].intensity = VaultLightingColorScript.PulsedIntensity(_accentBaseIntensity[i], tick.ScaledTime, i);
            }
        }

        public void Shutdown()
        {
            Dispose();
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _layerSubscription?.Dispose();
            _emptySubscription?.Dispose();
            if (_root != null)
            {
                VaultArchitectureInstance.DestroyObject(_root);
                _root = null;
            }

            _disposed = true;
        }

        private void EnsureCreated()
        {
            if (_root != null)
            {
                return;
            }

            _root = new GameObject("VaultLightingRig");
            _skylight = CreateLight("Skylight", LightType.Spot);
            _skylight.transform.localRotation = GemVisualMath.EulerZxy(90.0f, 0.0f, 0.0f);
            _skylight.shadows = LightShadows.Soft;
            _skylight.shadowStrength = 0.55f;

            _centerWash = CreateLight("CenterFillWash", LightType.Point);
            _centerWash.shadows = LightShadows.None;
            for (int i = 0; i < AccentLightCount; i++)
            {
                _accentLights[i] = CreateLight($"Accent_{i:00}", LightType.Point);
                _accentLights[i].shadows = LightShadows.None;
            }

            for (int i = 0; i < FillLightCount; i++)
            {
                _fillLights[i] = CreateLight($"GemFillWash_{i:00}", LightType.Point);
                _fillLights[i].shadows = LightShadows.None;
            }
        }

        private Light CreateLight(string name, LightType type)
        {
            var child = new GameObject(name);
            child.transform.SetParent(_root!.transform, false);
            Light light = child.AddComponent<Light>();
            light.type = type;
            return light;
        }

        private void OnLayerExposed(GemLayerExposedEvent layerEvent)
        {
            SetGemFocus(layerEvent.Gem);
        }

        private void OnChamberEmptied(ChamberEmptiedEvent emptiedEvent)
        {
            SetEmptyChamberMood();
        }
    }
}
