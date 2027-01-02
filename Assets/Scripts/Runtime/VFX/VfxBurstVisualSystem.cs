#nullable enable

using System;
using UnityEngine;

namespace StealEveryGem.VFX
{
    /// <summary>
    /// Fixed-size particle-system pools for short feedback bursts. Pools are created once; triggering only reuses an
    /// existing ParticleSystem, reseeds it deterministically, and emits a bounded representative particle count.
    /// </summary>
    public sealed class VfxBurstVisualSystem : MonoBehaviour
    {
        private struct BurstProfile
        {
            public int Emission;
            public int MaxParticles;
            public float Lifetime;
            public float Speed;
            public float Size;
            public float Gravity;
            public float ShapeRadius;
            public float ShapeAngle;
            public ParticleSystemShapeType ShapeType;
            public bool Additive;
        }

        private struct PoolEntry
        {
            public ParticleSystem System;
        }

        private struct Pool
        {
            public VfxBurstKind Kind;
            public PoolEntry[] Entries;
            public int Next;
        }

        private static readonly VfxBurstKind[] PooledKinds =
        {
            VfxBurstKind.Generic,
            VfxBurstKind.Scoop,
            VfxBurstKind.Vacuum,
            VfxBurstKind.Sparkle,
            VfxBurstKind.GemClatter,
            VfxBurstKind.ExcavationDust,
            VfxBurstKind.SalePour,
            VfxBurstKind.MachineSparks,
            VfxBurstKind.MachineSteam,
            VfxBurstKind.LayerSpectacle,
            VfxBurstKind.HatchDust,
            VfxBurstKind.RareGemReveal,
            VfxBurstKind.GeodeCrack,
            VfxBurstKind.FacetGlint,
            VfxBurstKind.PurchaseFlash,
            VfxBurstKind.ToolSwitchFlash
        };

        private VfxTuning _tuning = null!;
        private Pool[] _pools = Array.Empty<Pool>();
        private Material _additiveMaterial = null!;
        private Material _alphaMaterial = null!;
        private bool _initialized;
        private float _visualSimulationSpeed = 1.0f;

        public int TotalPooledSystems { get; private set; }

        public void Initialize(VfxTuning tuning)
        {
            if (_initialized)
            {
                return;
            }

            _tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
            Texture2D softCircle = ProceduralVfxAssets.CreateSoftCircleTexture();
            _additiveMaterial = ProceduralVfxAssets.CreateParticleMaterial(softCircle, true);
            _alphaMaterial = ProceduralVfxAssets.CreateParticleMaterial(softCircle, false);
            _pools = new Pool[PooledKinds.Length];
            TotalPooledSystems = 0;
            for (int i = 0; i < PooledKinds.Length; i++)
            {
                VfxBurstKind kind = PooledKinds[i];
                int size = PoolSizeFor(kind, tuning);
                var entries = new PoolEntry[size];
                for (int entryIndex = 0; entryIndex < size; entryIndex++)
                {
                    entries[entryIndex] = new PoolEntry
                    {
                        System = CreateParticleSystem(kind, entryIndex)
                    };
                }

                _pools[i] = new Pool
                {
                    Kind = kind,
                    Entries = entries,
                    Next = 0
                };
                TotalPooledSystems += size;
            }

            _initialized = true;
        }

        public void Emit(in VfxCommand command)
        {
            if (!_initialized)
            {
                return;
            }

            int poolIndex = FindPoolIndex(command.BurstKind);
            if (poolIndex < 0 || _pools[poolIndex].Entries.Length == 0)
            {
                return;
            }

            Pool pool = _pools[poolIndex];
            int entryIndex = pool.Next;
            pool.Next = (pool.Next + 1) % pool.Entries.Length;
            _pools[poolIndex].Next = pool.Next;
            ParticleSystem particles = pool.Entries[entryIndex].System;
            if (particles == null)
            {
                return;
            }

            BurstProfile profile = ProfileFor(command.BurstKind);
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            particles.transform.SetPositionAndRotation(command.Position, Quaternion.LookRotation(VfxMath.SanitizeNormal(command.Normal)));
            particles.randomSeed = unchecked((uint)VfxMath.NonZeroSeed(command.Seed));

            float intensity = _tuning.ClampIntensity(command.Intensity);
            float scale = Mathf.Clamp(command.Scale, 0.15f, 8.0f);
            Color color = command.Tint.a == 0 ? DefaultColorFor(command.BurstKind) : (Color)command.Tint;
            color.a = _tuning.ReduceFlashing ? 0.48f : 0.78f;
            ParticleSystem.MainModule main = particles.main;
            main.startColor = new ParticleSystem.MinMaxGradient(color);
            main.startSize = profile.Size * Mathf.Lerp(0.75f, 1.45f, Mathf.Clamp01(scale * 0.28f));
            main.startSpeed = profile.Speed * Mathf.Lerp(0.65f, 1.45f, intensity);
            main.startLifetime = profile.Lifetime * Mathf.Lerp(0.75f, 1.35f, intensity);
            main.simulationSpeed = _visualSimulationSpeed;

            ParticleSystem.ShapeModule shape = particles.shape;
            shape.radius = Mathf.Max(0.04f, profile.ShapeRadius * scale);
            shape.angle = profile.ShapeAngle;

            int emission = Mathf.CeilToInt(profile.Emission * Mathf.Lerp(0.55f, 1.85f, intensity));
            if (_tuning.ReduceFlashing)
            {
                emission = Mathf.Max(2, emission * 2 / 3);
            }

            emission = Mathf.Clamp(emission, 1, profile.MaxParticles);
            particles.Play(false);
            particles.Emit(emission);
        }

        public void SetVisualSimulationSpeed(float speed)
        {
            speed = Mathf.Clamp(speed, 0.0f, 2.0f);
            if (!_initialized || Mathf.Abs(speed - _visualSimulationSpeed) < 0.01f)
            {
                return;
            }

            _visualSimulationSpeed = speed;
            for (int poolIndex = 0; poolIndex < _pools.Length; poolIndex++)
            {
                PoolEntry[] entries = _pools[poolIndex].Entries;
                for (int i = 0; i < entries.Length; i++)
                {
                    if (entries[i].System != null)
                    {
                        ParticleSystem.MainModule main = entries[i].System.main;
                        main.simulationSpeed = speed;
                    }
                }
            }
        }

        private ParticleSystem CreateParticleSystem(VfxBurstKind kind, int index)
        {
            BurstProfile profile = ProfileFor(kind);
            var child = new GameObject(kind + " Burst " + index);
            child.transform.SetParent(transform, false);
            ParticleSystem particles = child.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            particles.useAutoRandomSeed = false;

            ParticleSystem.MainModule main = particles.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = profile.Lifetime + 0.25f;
            main.startLifetime = profile.Lifetime;
            main.startSpeed = profile.Speed;
            main.startSize = profile.Size;
            main.gravityModifier = profile.Gravity;
            main.maxParticles = profile.MaxParticles;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.ringBufferMode = ParticleSystemRingBufferMode.PauseUntilReplaced;

            ParticleSystem.EmissionModule emission = particles.emission;
            emission.enabled = false;

            ParticleSystem.ShapeModule shape = particles.shape;
            shape.enabled = true;
            shape.shapeType = profile.ShapeType;
            shape.radius = profile.ShapeRadius;
            shape.angle = profile.ShapeAngle;

            ParticleSystemRenderer renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = profile.Additive ? _additiveMaterial : _alphaMaterial;
            renderer.sortMode = ParticleSystemSortMode.YoungestInFront;
            renderer.minParticleSize = 0.0f;
            renderer.maxParticleSize = 1.0f;
            return particles;
        }

        private int FindPoolIndex(VfxBurstKind kind)
        {
            for (int i = 0; i < _pools.Length; i++)
            {
                if (_pools[i].Kind == kind)
                {
                    return i;
                }
            }

            return -1;
        }

        private static int PoolSizeFor(VfxBurstKind kind, VfxTuning tuning)
        {
            switch (kind)
            {
                case VfxBurstKind.Scoop:
                    return tuning.ScoopBurstPoolSize;
                case VfxBurstKind.Vacuum:
                    return tuning.VacuumBurstPoolSize;
                case VfxBurstKind.Sparkle:
                case VfxBurstKind.RareGemReveal:
                case VfxBurstKind.FacetGlint:
                case VfxBurstKind.PurchaseFlash:
                case VfxBurstKind.ToolSwitchFlash:
                    return tuning.SparkleBurstPoolSize;
                case VfxBurstKind.GemClatter:
                    return tuning.ClatterBurstPoolSize;
                case VfxBurstKind.ExcavationDust:
                    return tuning.ExcavationDustPoolSize;
                case VfxBurstKind.SalePour:
                    return tuning.SalePourPoolSize;
                case VfxBurstKind.MachineSparks:
                case VfxBurstKind.MachineSteam:
                    return tuning.MachineBurstPoolSize;
                case VfxBurstKind.LayerSpectacle:
                case VfxBurstKind.HatchDust:
                case VfxBurstKind.GeodeCrack:
                    return tuning.SpectacleBurstPoolSize;
                case VfxBurstKind.Generic:
                default:
                    return tuning.GenericBurstPoolSize;
            }
        }

        private static Color DefaultColorFor(VfxBurstKind kind)
        {
            switch (kind)
            {
                case VfxBurstKind.Scoop:
                    return new Color(1.0f, 0.72f, 0.32f, 1.0f);
                case VfxBurstKind.Vacuum:
                    return new Color(0.48f, 0.86f, 1.0f, 1.0f);
                case VfxBurstKind.Sparkle:
                case VfxBurstKind.ToolSwitchFlash:
                    return new Color(0.78f, 0.92f, 1.0f, 1.0f);
                case VfxBurstKind.GemClatter:
                case VfxBurstKind.SalePour:
                    return new Color(1.0f, 0.82f, 0.38f, 1.0f);
                case VfxBurstKind.ExcavationDust:
                    return new Color(0.62f, 0.48f, 0.34f, 1.0f);
                case VfxBurstKind.MachineSparks:
                    return new Color(1.0f, 0.66f, 0.22f, 1.0f);
                case VfxBurstKind.MachineSteam:
                    return new Color(0.72f, 0.78f, 0.82f, 1.0f);
                case VfxBurstKind.LayerSpectacle:
                    return new Color(0.56f, 0.78f, 1.0f, 1.0f);
                case VfxBurstKind.HatchDust:
                    return new Color(0.94f, 0.72f, 0.42f, 1.0f);
                case VfxBurstKind.RareGemReveal:
                    return new Color(1.0f, 0.94f, 0.58f, 1.0f);
                case VfxBurstKind.GeodeCrack:
                    return new Color(0.36f, 0.91f, 0.86f, 1.0f);
                case VfxBurstKind.FacetGlint:
                    return new Color(0.70f, 0.96f, 1.0f, 1.0f);
                case VfxBurstKind.PurchaseFlash:
                    return new Color(1.0f, 0.82f, 0.35f, 1.0f);
                case VfxBurstKind.Generic:
                default:
                    return new Color(0.72f, 0.86f, 1.0f, 1.0f);
            }
        }

        private static BurstProfile ProfileFor(VfxBurstKind kind)
        {
            switch (kind)
            {
                case VfxBurstKind.Scoop:
                    return Profile(26, 64, 0.55f, 3.8f, 0.12f, 1.2f, 0.45f, 32.0f, ParticleSystemShapeType.Hemisphere, false);
                case VfxBurstKind.Vacuum:
                    return Profile(24, 64, 0.48f, 3.0f, 0.10f, 0.0f, 0.38f, 24.0f, ParticleSystemShapeType.Cone, true);
                case VfxBurstKind.Sparkle:
                    return Profile(20, 48, 0.82f, 0.9f, 0.075f, 0.0f, 0.55f, 20.0f, ParticleSystemShapeType.Sphere, true);
                case VfxBurstKind.GemClatter:
                    return Profile(34, 80, 0.78f, 4.0f, 0.10f, 2.4f, 0.35f, 36.0f, ParticleSystemShapeType.Cone, false);
                case VfxBurstKind.ExcavationDust:
                    return Profile(30, 80, 1.10f, 1.9f, 0.24f, 0.35f, 0.75f, 55.0f, ParticleSystemShapeType.Hemisphere, false);
                case VfxBurstKind.SalePour:
                    return Profile(46, 128, 1.20f, 5.0f, 0.11f, 2.7f, 0.42f, 18.0f, ParticleSystemShapeType.Cone, false);
                case VfxBurstKind.MachineSparks:
                    return Profile(24, 64, 0.62f, 5.0f, 0.06f, 1.2f, 0.42f, 28.0f, ParticleSystemShapeType.Sphere, true);
                case VfxBurstKind.MachineSteam:
                    return Profile(18, 64, 1.40f, 1.45f, 0.25f, 0.0f, 0.30f, 20.0f, ParticleSystemShapeType.Cone, false);
                case VfxBurstKind.LayerSpectacle:
                    return Profile(80, 160, 1.60f, 4.5f, 0.11f, 0.0f, 1.0f, 40.0f, ParticleSystemShapeType.Sphere, true);
                case VfxBurstKind.HatchDust:
                    return Profile(60, 128, 1.80f, 3.0f, 0.25f, 0.3f, 1.0f, 65.0f, ParticleSystemShapeType.Hemisphere, false);
                case VfxBurstKind.RareGemReveal:
                    return Profile(50, 128, 1.40f, 3.0f, 0.10f, 0.0f, 0.65f, 32.0f, ParticleSystemShapeType.Sphere, true);
                case VfxBurstKind.GeodeCrack:
                    return Profile(38, 96, 0.92f, 4.0f, 0.12f, 1.8f, 0.50f, 42.0f, ParticleSystemShapeType.Sphere, false);
                case VfxBurstKind.FacetGlint:
                    return Profile(24, 64, 0.92f, 1.2f, 0.08f, 0.0f, 0.35f, 28.0f, ParticleSystemShapeType.Sphere, true);
                case VfxBurstKind.PurchaseFlash:
                    return Profile(22, 64, 0.70f, 1.5f, 0.10f, 0.0f, 0.35f, 30.0f, ParticleSystemShapeType.Sphere, true);
                case VfxBurstKind.ToolSwitchFlash:
                    return Profile(14, 48, 0.45f, 1.0f, 0.08f, 0.0f, 0.25f, 28.0f, ParticleSystemShapeType.Sphere, true);
                case VfxBurstKind.Generic:
                default:
                    return Profile(18, 48, 0.65f, 2.2f, 0.11f, 0.0f, 0.40f, 30.0f, ParticleSystemShapeType.Sphere, true);
            }
        }

        private static BurstProfile Profile(
            int emission,
            int maxParticles,
            float lifetime,
            float speed,
            float size,
            float gravity,
            float shapeRadius,
            float shapeAngle,
            ParticleSystemShapeType shapeType,
            bool additive)
        {
            return new BurstProfile
            {
                Emission = emission,
                MaxParticles = maxParticles,
                Lifetime = lifetime,
                Speed = speed,
                Size = size,
                Gravity = gravity,
                ShapeRadius = shapeRadius,
                ShapeAngle = shapeAngle,
                ShapeType = shapeType,
                Additive = additive
            };
        }
    }
}
