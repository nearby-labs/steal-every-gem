#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Random;
using StealEveryGem.Core.Save;
using StealEveryGem.Core.Services;
using StealEveryGem.Core.Time;

namespace StealEveryGem.Testing.Snapshots
{
    [Serializable]
    public sealed class CanonicalPlayerToolbeltState
    {
        public PlayerToolbeltSnapshot[] Toolbelts = Array.Empty<PlayerToolbeltSnapshot>();
    }

    /// <summary>
    /// Captures authoritative state through foundation contracts and optional QA contributors. The result is sorted
    /// by stable section key, making digest equality independent of service registration ordering.
    /// </summary>
    public sealed class SimulationStateSnapshotter
    {
        private readonly ISaveJsonSerializer _serializer;

        public SimulationStateSnapshotter(ISaveJsonSerializer serializer)
        {
            _serializer = serializer ?? throw new ArgumentNullException(nameof(serializer));
        }

        public CanonicalSimulationSnapshot Capture(IServiceResolver services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            var sections = new List<CanonicalStateSection>(32);
            var keys = new HashSet<string>(StringComparer.Ordinal);

            CaptureClockAndRandom(services, sections, keys);
            CaptureKnownSimulationContracts(services, sections, keys);
            CaptureSaveSectionSources(services, sections, keys);
            CaptureContributors(services, sections, keys);

            sections.Sort(CompareSections);
            CanonicalStateSection[] sectionArray = sections.ToArray();
            return new CanonicalSimulationSnapshot
            {
                SchemaVersion = CanonicalSimulationSnapshot.CurrentSchemaVersion,
                Sections = sectionArray,
                Digest = DeterministicDigest.ComputeSectionedHex(sectionArray)
            };
        }

        public string CaptureDigest(IServiceResolver services)
        {
            return Capture(services).Digest;
        }

        private void CaptureClockAndRandom(IServiceResolver services, List<CanonicalStateSection> sections, HashSet<string> keys)
        {
            IReadOnlyList<IGameClock> clocks = services.ResolveAll<IGameClock>();
            for (int i = 0; i < clocks.Count; i++)
            {
                AddSection(sections, keys, IndexedKey("core.clock", i, clocks.Count), _serializer.Serialize(clocks[i].CaptureState()));
            }

            IReadOnlyList<IRandomSource> randoms = services.ResolveAll<IRandomSource>();
            for (int i = 0; i < randoms.Count; i++)
            {
                AddSection(sections, keys, IndexedKey("core.random", i, randoms.Count), _serializer.Serialize(randoms[i].CaptureState()));
            }
        }

        private void CaptureKnownSimulationContracts(IServiceResolver services, List<CanonicalStateSection> sections, HashSet<string> keys)
        {
            CaptureStateful<IGemLedger, GemLedgerSnapshot>(services, sections, keys, "world.ledger");
            CaptureStateful<IInventoryService, InventoryServiceSnapshot>(services, sections, keys, "inventory.bags");
            CaptureStateful<IEconomyService, EconomySnapshot>(services, sections, keys, "economy.economy");
            CaptureStateful<IWallet, WalletSnapshot>(services, sections, keys, "economy.wallet");
            CaptureStateful<IProgressionService, ProgressionSnapshot>(services, sections, keys, "progression.progression");
            CaptureStateful<IAchievementService, AchievementBookSnapshot>(services, sections, keys, "progression.achievements");
            CaptureStateful<IMachineAutomationService, MachineAutomationSnapshot>(services, sections, keys, "machines.automation");

            IReadOnlyList<IPlayerToolbelt> toolbelts = services.ResolveAll<IPlayerToolbelt>();
            if (toolbelts.Count > 0)
            {
                var snapshots = new List<PlayerToolbeltSnapshot>(toolbelts.Count);
                for (int i = 0; i < toolbelts.Count; i++)
                {
                    snapshots.Add(toolbelts[i].CaptureState());
                }

                snapshots.Sort((left, right) => left.PlayerIndex.CompareTo(right.PlayerIndex));
                AddSection(
                    sections,
                    keys,
                    "player.toolbelts",
                    _serializer.Serialize(new CanonicalPlayerToolbeltState { Toolbelts = snapshots.ToArray() }));
            }
        }

        private void CaptureStateful<TService, TSnapshot>(
            IServiceResolver services,
            List<CanonicalStateSection> sections,
            HashSet<string> keys,
            string key)
            where TService : class, IStatefulSimulation<TSnapshot>
        {
            IReadOnlyList<TService> instances = services.ResolveAll<TService>();
            for (int i = 0; i < instances.Count; i++)
            {
                AddSection(sections, keys, IndexedKey(key, i, instances.Count), _serializer.Serialize(instances[i].CaptureState()));
            }
        }

        private void CaptureSaveSectionSources(IServiceResolver services, List<CanonicalStateSection> sections, HashSet<string> keys)
        {
            IReadOnlyList<ISaveSectionSource> sources = services.ResolveAll<ISaveSectionSource>();
            for (int i = 0; i < sources.Count; i++)
            {
                ISaveSectionSource source = sources[i];
                string payload = source.CaptureSaveSection(_serializer) ?? string.Empty;
                AddSection(sections, keys, "save." + source.SaveSectionKey, payload);
            }
        }

        private void CaptureContributors(IServiceResolver services, List<CanonicalStateSection> sections, HashSet<string> keys)
        {
            IReadOnlyList<ICanonicalStateContributor> contributors = services.ResolveAll<ICanonicalStateContributor>();
            for (int i = 0; i < contributors.Count; i++)
            {
                ICanonicalStateContributor contributor = contributors[i];
                if (string.IsNullOrWhiteSpace(contributor.CanonicalStateKey))
                {
                    throw new InvalidOperationException("A canonical state contributor returned an empty state key.");
                }

                string payload = contributor.CaptureCanonicalStateJson(_serializer) ?? string.Empty;
                AddSection(sections, keys, contributor.CanonicalStateKey, payload);
            }
        }

        private static void AddSection(List<CanonicalStateSection> sections, HashSet<string> keys, string key, string json)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new InvalidOperationException("Canonical state section keys must not be empty.");
            }

            if (!keys.Add(key))
            {
                throw new InvalidOperationException("Duplicate canonical state section key '" + key + "'.");
            }

            sections.Add(new CanonicalStateSection(key, json));
        }

        private static string IndexedKey(string key, int index, int count)
        {
            return count <= 1 ? key : key + "." + (index + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        private static int CompareSections(CanonicalStateSection left, CanonicalStateSection right)
        {
            return string.CompareOrdinal(left.Key, right.Key);
        }
    }
}
