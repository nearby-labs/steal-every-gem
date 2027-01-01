#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Data;

namespace StealEveryGem.World
{
    /// <summary>
    /// Immutable deterministic generation settings. Dimensions are intentionally modest: the exact ledger carries
    /// 111M logical gems while rendering consumes only these bounded column/layer cells.
    /// </summary>
    public sealed class WorldGenerationSettings
    {
        private readonly ChamberSpatialProfile[] _profiles;

        public WorldGenerationSettings(ulong seed, IEnumerable<ChamberSpatialProfile> profiles)
        {
            if (seed == 0UL)
            {
                throw new ArgumentOutOfRangeException(nameof(seed), "World generation seed must be non-zero.");
            }

            if (profiles == null)
            {
                throw new ArgumentNullException(nameof(profiles));
            }

            var copy = new List<ChamberSpatialProfile>(profiles);
            if (copy.Count == 0)
            {
                throw new ArgumentException("At least one chamber spatial profile is required.", nameof(profiles));
            }

            for (int i = 0; i < copy.Count; i++)
            {
                if (copy[i] == null)
                {
                    throw new ArgumentException("Chamber spatial profiles cannot contain null entries.", nameof(profiles));
                }

                for (int j = i + 1; j < copy.Count; j++)
                {
                    if (copy[i].Chamber == copy[j].Chamber)
                    {
                        throw new ArgumentException($"Duplicate spatial profile for {copy[i].Chamber}.", nameof(profiles));
                    }
                }
            }

            Seed = seed;
            _profiles = copy.ToArray();
        }

        public ulong Seed { get; }

        public IReadOnlyList<ChamberSpatialProfile> Profiles => _profiles;

        public bool TryGetProfile(ChamberId chamber, out ChamberSpatialProfile profile)
        {
            for (int i = 0; i < _profiles.Length; i++)
            {
                if (_profiles[i].Chamber == chamber)
                {
                    profile = _profiles[i];
                    return true;
                }
            }

            profile = null!;
            return false;
        }

        public WorldGenerationSettings CreateWithSeed(ulong seed)
        {
            return new WorldGenerationSettings(seed, _profiles);
        }

        public static WorldGenerationSettings CreateDefault(ulong seed)
        {
            // Original recreation layout: each lower chamber is wider and deeper, while column counts stay bounded.
            // Radii/depth are presentation metres; generation itself uses only integer lattice positions.
            return new WorldGenerationSettings(
                seed,
                new[]
                {
                    new ChamberSpatialProfile(ChamberId.Vault, 32, 28, 19.0f, 16.0f, 20.0f, 5),
                    new ChamberSpatialProfile(ChamberId.Strongroom, 40, 34, 27.0f, 22.0f, 28.0f, 7),
                    new ChamberSpatialProfile(ChamberId.Hoard, 48, 40, 38.0f, 30.0f, 36.0f, 9)
                });
        }
    }
}
