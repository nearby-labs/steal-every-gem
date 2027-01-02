#nullable enable

using System;
using System.Collections.Generic;

namespace StealEveryGem.PlayableCore
{
    public enum FacetBoardId
    {
        Vault = 0,
        Strongroom = 1,
        Hoard = 2,
    }

    public enum FacetEffectKind
    {
        /// <summary>Locked data for a system that is not in the playable slice yet.</summary>
        Reserved = 0,
        ToolOutput = 1,
        AllToolOutput = 2,
        ToolRecharge = 3,
        BagCapacity = 4,
        GemValue = 5,
        AllGemValue = 6,
        CaratCadence = 7,
    }

    /// <summary>One additive effect, in basis points. Target is a ToolId or GemTypeId where the kind needs one.</summary>
    public readonly struct FacetEffect
    {
        public FacetEffect(FacetEffectKind kind, int basisPoints, int target = 0)
        {
            Kind = kind;
            BasisPoints = basisPoints;
            Target = target;
        }

        public FacetEffectKind Kind { get; }
        public int BasisPoints { get; }
        public int Target { get; }
        public ToolId Tool => (ToolId)Target;
        public GemTypeId Gem => (GemTypeId)Target;
    }

    public sealed class FacetDefinition
    {
        internal FacetDefinition(string id, string displayName, int index, int indexInStone, ulong costCarats, FacetEffect effect, FacetStoneDefinition stone)
        {
            Id = id;
            DisplayName = displayName;
            Index = index;
            IndexInStone = indexInStone;
            CostCarats = costCarats;
            Effect = effect;
            Stone = stone;
        }

        public string Id { get; }
        public string DisplayName { get; }
        public int Index { get; }
        public int IndexInStone { get; }
        public ulong CostCarats { get; }
        public FacetEffect Effect { get; }
        public FacetStoneDefinition Stone { get; }

        /// <summary>Rings open in order: every facet of the previous ring must be cut first.</summary>
        public int Ring => IndexInStone / FacetCatalog.FacetsPerRing;
        public int RequiredStoneCuts => Ring * FacetCatalog.FacetsPerRing;
    }

    public sealed class FacetStoneDefinition
    {
        internal FacetStoneDefinition(string id, string displayName, int index, FacetBoardId board, ToolId? requiredTool, FacetDefinition[] facets)
        {
            Id = id;
            DisplayName = displayName;
            Index = index;
            Board = board;
            RequiredTool = requiredTool;
            Facets = Array.AsReadOnly(facets);
        }

        public string Id { get; }
        public string DisplayName { get; }
        public int Index { get; }
        public FacetBoardId Board { get; }
        public ToolId? RequiredTool { get; }
        public IReadOnlyList<FacetDefinition> Facets { get; }
    }

    public sealed class FacetBoardDefinition
    {
        internal FacetBoardDefinition(FacetBoardId id, string displayName, bool isPlayable, FacetStoneDefinition[] stones)
        {
            Id = id;
            DisplayName = displayName;
            IsPlayable = isPlayable;
            Stones = Array.AsReadOnly(stones);
            foreach (FacetStoneDefinition stone in stones)
            {
                FacetCount += stone.Facets.Count;
            }
        }

        public FacetBoardId Id { get; }
        public string DisplayName { get; }
        public bool IsPlayable { get; }
        public int FacetCount { get; }
        public IReadOnlyList<FacetStoneDefinition> Stones { get; }
    }

    /// <summary>
    /// The 416-facet, 800-carat progression graph from docs/research/ECONOMY_PROGRESSION.md.
    /// Facet ids are save data: never rename or reuse one.
    /// </summary>
    public static class FacetCatalog
    {
        public const int FacetsPerRing = 6;
        public const int TotalFacetCount = 416;
        public const int VaultStoneFacetCount = 24;

        private static readonly string[] RankNames = { "I", "II", "III", "IV" };
        private static readonly List<FacetDefinition> FacetList = new List<FacetDefinition>(TotalFacetCount);
        private static readonly List<FacetStoneDefinition> StoneList = new List<FacetStoneDefinition>();
        private static readonly Dictionary<string, FacetDefinition> FacetsById = new Dictionary<string, FacetDefinition>(StringComparer.Ordinal);
        private static readonly FacetBoardDefinition[] BoardDefinitions = BuildBoards();

        public static IReadOnlyList<FacetBoardDefinition> Boards { get; } = Array.AsReadOnly(BoardDefinitions);
        public static IReadOnlyList<FacetStoneDefinition> Stones { get; } = StoneList.AsReadOnly();
        public static IReadOnlyList<FacetDefinition> Facets { get; } = FacetList.AsReadOnly();

        public static FacetBoardDefinition GetBoard(FacetBoardId board)
        {
            return BoardDefinitions[(int)board];
        }

        public static bool TryGetFacet(string id, out FacetDefinition facet)
        {
            return FacetsById.TryGetValue(id, out facet!);
        }

        private static FacetBoardDefinition[] BuildBoards()
        {
            return new[]
            {
                new FacetBoardDefinition(FacetBoardId.Vault, "THE VAULT", true, new[]
                {
                    VaultStone("hands", "HANDS", 30, null,
                        Output("firm-grip", "Firm Grip", ToolId.BareHands, 500),
                        Recharge("quick-wrists", "Quick Wrists", ToolId.BareHands, 500),
                        Bag("deep-cuffs", "Deep Cuffs"),
                        AllOutput("steady-work", "Steady Work", 150),
                        Carats("keen-eye", "Keen Eye"),
                        Output("double-palm", "Double Palm", ToolId.BareHands, 800)),
                    VaultStone("bucket", "BUCKET", 32, ToolId.Bucket,
                        Output("wide-rim", "Wide Rim", ToolId.Bucket, 500),
                        Recharge("easy-swing", "Easy Swing", ToolId.Bucket, 500),
                        Value("blue-sieve", "Blue Sieve", GemTypeId.Sapphire),
                        Value("green-sieve", "Green Sieve", GemTypeId.Emerald),
                        Carats("sediment-check", "Sediment Check"),
                        Output("heavy-base", "Heavy Base", ToolId.Bucket, 800)),
                    VaultStone("suitcase", "SUITCASE", 34, ToolId.Suitcase,
                        Output("extra-hinge", "Extra Hinge", ToolId.Suitcase, 500),
                        Recharge("snap-latch", "Snap Latch", ToolId.Suitcase, 500),
                        Value("violet-lining", "Violet Lining", GemTypeId.Amethyst),
                        Value("scarlet-lining", "Scarlet Lining", GemTypeId.Ruby),
                        Carats("sorted-trays", "Sorted Trays"),
                        Output("deep-shell", "Deep Shell", ToolId.Suitcase, 800)),
                    VaultStone("gem-vac", "GEM VAC", 34, ToolId.GemVac,
                        Output("tuned-motor", "Tuned Motor", ToolId.GemVac, 500),
                        Output("flared-nozzle", "Flared Nozzle", ToolId.GemVac, 500),
                        Value("violet-filter", "Violet Filter", GemTypeId.Amethyst),
                        Value("scarlet-filter", "Scarlet Filter", GemTypeId.Ruby),
                        Carats("fine-mesh", "Fine Mesh"),
                        Output("second-turbine", "Second Turbine", ToolId.GemVac, 800)),
                    VaultStone("backpack-vac", "BACKPACK VAC", 36, ToolId.BackpackVac,
                        Output("balanced-straps", "Balanced Straps", ToolId.BackpackVac, 500),
                        Output("long-hose", "Long Hose", ToolId.BackpackVac, 500),
                        AllOutput("shared-battery", "Shared Battery", 150),
                        Value("clear-canister", "Clear Canister", GemTypeId.Diamond),
                        Carats("dust-trap", "Dust Trap"),
                        Output("overdrive", "Overdrive", ToolId.BackpackVac, 800)),
                    VaultStone("cargo-net", "CARGO NET", 38, ToolId.CargoNet,
                        Output("tight-weave", "Tight Weave", ToolId.CargoNet, 500),
                        Recharge("fast-winch", "Fast Winch", ToolId.CargoNet, 500),
                        Value("soft-knots", "Soft Knots", GemTypeId.Diamond),
                        AllValue("padded-haul", "Padded Haul", 100),
                        Carats("catch-all", "Catch-All"),
                        Output("wide-throw", "Wide Throw", ToolId.CargoNet, 800)),
                    VaultStone("phantoms", "PHANTOMS", 34, null,
                        AllOutput("first-echo", "First Echo", 200),
                        AllOutput("second-echo", "Second Echo", 200),
                        AllOutput("third-echo", "Third Echo", 200),
                        AllValue("whispered-price", "Whispered Price", 100),
                        Carats("sixth-sense", "Sixth Sense"),
                        AllOutput("full-chorus", "Full Chorus", 200)),
                    VaultStone("bag", "BAG", 36, null,
                        Bag("hidden-pocket", "Hidden Pocket"),
                        Bag("stretch-seams", "Stretch Seams"),
                        Bag("stiff-frame", "Stiff Frame"),
                        AllValue("velvet-lining", "Velvet Lining", 100),
                        Carats("sifting-pouch", "Sifting Pouch"),
                        Bag("false-bottom", "False Bottom")),
                    VaultStone("fence", "FENCE", 56, null,
                        Value("sapphire-buyer", "Sapphire Buyer", GemTypeId.Sapphire),
                        Value("emerald-buyer", "Emerald Buyer", GemTypeId.Emerald),
                        Value("amethyst-buyer", "Amethyst Buyer", GemTypeId.Amethyst),
                        Value("ruby-buyer", "Ruby Buyer", GemTypeId.Ruby),
                        Value("diamond-buyer", "Diamond Buyer", GemTypeId.Diamond),
                        AllValue("better-terms", "Better Terms", 200)),
                    VaultStone("drones", "DRONES", 30, null,
                        Bag("side-crates", "Side Crates"),
                        AllValue("gentle-landing", "Gentle Landing", 100),
                        Carats("spotter-lens", "Spotter Lens"),
                        AllOutput("load-balancing", "Load Balancing", 150),
                        Carats("survey-sweep", "Survey Sweep"),
                        AllValue("direct-route", "Direct Route", 100)),
                }),
                new FacetBoardDefinition(FacetBoardId.Strongroom, "THE STRONGROOM", false, new[]
                {
                    ReservedStone(FacetBoardId.Strongroom, "launcher", "LAUNCHER", 18, 38),
                    ReservedStone(FacetBoardId.Strongroom, "lance", "LANCE", 20, 44),
                    ReservedStone(FacetBoardId.Strongroom, "intakes", "INTAKES", 16, 28),
                    ReservedStone(FacetBoardId.Strongroom, "squad", "SQUAD", 16, 26),
                    ReservedStone(FacetBoardId.Strongroom, "geodes", "GEODES", 18, 42),
                    ReservedStone(FacetBoardId.Strongroom, "strongroom", "STRONGROOM", 24, 62),
                }),
                new FacetBoardDefinition(FacetBoardId.Hoard, "THE HOARD", false, new[]
                {
                    ReservedStone(FacetBoardId.Hoard, "pointer", "POINTER", 16, 42),
                    ReservedStone(FacetBoardId.Hoard, "swarm", "SWARM", 16, 48),
                    ReservedStone(FacetBoardId.Hoard, "chutes", "CHUTES", 16, 46),
                    ReservedStone(FacetBoardId.Hoard, "counting-house", "COUNTING HOUSE", 16, 64, 38),
                }),
            };
        }

        private readonly struct Track
        {
            public Track(string slug, string name, FacetEffect effect)
            {
                Slug = slug;
                Name = name;
                Effect = effect;
            }

            public string Slug { get; }
            public string Name { get; }
            public FacetEffect Effect { get; }
        }

        private static Track Output(string slug, string name, ToolId tool, int basisPoints) =>
            new Track(slug, name, new FacetEffect(FacetEffectKind.ToolOutput, basisPoints, (int)tool));

        private static Track Recharge(string slug, string name, ToolId tool, int basisPoints) =>
            new Track(slug, name, new FacetEffect(FacetEffectKind.ToolRecharge, basisPoints, (int)tool));

        private static Track AllOutput(string slug, string name, int basisPoints) =>
            new Track(slug, name, new FacetEffect(FacetEffectKind.AllToolOutput, basisPoints));

        // 4% is the smallest step that always adds a whole slot to the 30-gem starting bag.
        private static Track Bag(string slug, string name) =>
            new Track(slug, name, new FacetEffect(FacetEffectKind.BagCapacity, 400));

        private static Track Value(string slug, string name, GemTypeId gem) =>
            new Track(slug, name, new FacetEffect(FacetEffectKind.GemValue, 200, (int)gem));

        private static Track AllValue(string slug, string name, int basisPoints) =>
            new Track(slug, name, new FacetEffect(FacetEffectKind.AllGemValue, basisPoints));

        private static Track Carats(string slug, string name) =>
            new Track(slug, name, new FacetEffect(FacetEffectKind.CaratCadence, 100));

        private static FacetStoneDefinition VaultStone(string slug, string name, int budget, ToolId? requiredTool, params Track[] tracks)
        {
            return BuildStone(FacetBoardId.Vault, slug, name, VaultStoneFacetCount, budget, 0, requiredTool, tracks);
        }

        private static FacetStoneDefinition ReservedStone(FacetBoardId board, string slug, string name, int count, int budget, int capstoneCost = 0)
        {
            return BuildStone(board, slug, name, count, budget, capstoneCost, null, null);
        }

        private static FacetStoneDefinition BuildStone(
            FacetBoardId board,
            string slug,
            string name,
            int count,
            int budget,
            int capstoneCost,
            ToolId? requiredTool,
            Track[]? tracks)
        {
            string stoneId = board.ToString().ToLowerInvariant() + "." + slug;
            int[] costs = SplitBudget(count, budget, capstoneCost);
            var facets = new FacetDefinition[count];
            var stone = new FacetStoneDefinition(stoneId, name, StoneList.Count, board, requiredTool, facets);
            for (int i = 0; i < count; i++)
            {
                string id;
                string displayName;
                FacetEffect effect;
                if (tracks != null)
                {
                    Track track = tracks[i % FacetsPerRing];
                    int rank = i / FacetsPerRing;
                    id = $"{stoneId}.{track.Slug}.{rank + 1}";
                    displayName = $"{track.Name} {RankNames[rank]}";
                    effect = track.Effect;
                }
                else
                {
                    id = $"{stoneId}.cut.{i + 1}";
                    displayName = $"{name} {i + 1}";
                    effect = default;
                }

                var facet = new FacetDefinition(id, displayName, FacetList.Count, i, (ulong)costs[i], effect, stone);
                facets[i] = facet;
                FacetList.Add(facet);
                FacetsById.Add(id, facet);
            }

            StoneList.Add(stone);
            return stone;
        }

        /// <summary>
        /// Every facet costs at least 1 ct. The rest of the stone's budget goes to the later half,
        /// last facet first, so early cuts stay cheap and the sum is exact.
        /// </summary>
        private static int[] SplitBudget(int count, int budget, int capstoneCost)
        {
            var costs = new int[count];
            int spread = count;
            if (capstoneCost > 0)
            {
                spread--;
                costs[spread] = capstoneCost;
                budget -= capstoneCost;
            }

            for (int i = 0; i < spread; i++)
            {
                costs[i] = 1;
            }

            int premium = spread / 2;
            for (int extra = 0; extra < budget - spread; extra++)
            {
                costs[spread - 1 - extra % premium]++;
            }

            return costs;
        }
    }
}
