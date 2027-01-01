#nullable enable

using System;
using System.Collections.Generic;
using UnityEngine;

namespace StealEveryGem.Data
{
    /// <summary>
    /// Structural definition of the three-chamber vault complex and automation scale.
    /// Counts are exact target mechanics: 1M / 10M / 100M gems, 111M total.
    /// </summary>
    public sealed class VaultComplexDefinition : ScriptableObject
    {
        public const long ExpectedTotalGemCount = 111000000L;

        [SerializeField] private List<ChamberDefinition> chambers = new List<ChamberDefinition>();
        [SerializeField] private int maxPlayers = 4;
        [SerializeField] private int lootBagUpgradeCount = 44;
        [SerializeField] private int rareGemCount = 9;
        [SerializeField] private int facetBoardCount = 3;
        [SerializeField] private int facetStonesPerBoard = 10;
        [SerializeField] private int[] facetStonesByBoard = { 10, 6, 4 };
        [SerializeField] private int facetCutTargetCount = 416;
        [SerializeField] private int achievementTargetCount = 38;
        [SerializeField] private int intakeBellCount = 16;
        [SerializeField] private int floorChuteCount = 64;
        [SerializeField] private int transportDroneCount = 6;
        [SerializeField] private int phantomCount = 6;
        [SerializeField] private int floorFenceCount = 4;
        [SerializeField] private int vaultSpeedrunTargetSeconds = 75 * 60;
        [SerializeField] private long startingBagCapacity = 30;

        public IReadOnlyList<ChamberDefinition> Chambers => chambers;

        public int MaxPlayers => maxPlayers;

        public int LootBagUpgradeCount => lootBagUpgradeCount;

        public int RareGemCount => rareGemCount;

        public int FacetBoardCount => facetBoardCount;

        public int FacetStonesPerBoard => facetStonesPerBoard;

        public IReadOnlyList<int> FacetStonesByBoard => facetStonesByBoard;

        public int TotalFacetStoneCount
        {
            get
            {
                if (facetStonesByBoard == null)
                {
                    return 0;
                }

                int total = 0;
                for (int i = 0; i < facetStonesByBoard.Length; i++)
                {
                    total += facetStonesByBoard[i];
                }

                return total;
            }
        }

        public int FacetCutTargetCount => facetCutTargetCount;

        public int AchievementTargetCount => achievementTargetCount;

        public int IntakeBellCount => intakeBellCount;

        public int FloorChuteCount => floorChuteCount;

        public int TransportDroneCount => transportDroneCount;

        public int PhantomCount => phantomCount;

        public int FloorFenceCount => floorFenceCount;

        public int VaultSpeedrunTargetSeconds => vaultSpeedrunTargetSeconds;

        public long StartingBagCapacity => startingBagCapacity;

        public static VaultComplexDefinition CreateDefault()
        {
            VaultComplexDefinition definition = CreateInstance<VaultComplexDefinition>();
            definition.chambers = new List<ChamberDefinition>
            {
                Chamber(ChamberId.Vault, "The Vault", 1000000L, GemId.Sapphire),
                Chamber(ChamberId.Strongroom, "The Strongroom", 10000000L, GemId.Topaz),
                Chamber(ChamberId.Hoard, "The Hoard", 100000000L, GemId.Peridot)
            };
            return definition;
        }

        public bool TryGetChamber(ChamberId id, out ChamberDefinition chamber)
        {
            for (int i = 0; i < chambers.Count; i++)
            {
                if (chambers[i] != null && chambers[i].Id == id)
                {
                    chamber = chambers[i];
                    return true;
                }
            }

            chamber = null!;
            return false;
        }

        public bool Validate(List<string> errors)
        {
            if (errors == null)
            {
                throw new ArgumentNullException(nameof(errors));
            }

            if (chambers == null || chambers.Count != 3)
            {
                errors.Add($"Vault complex must contain exactly three chambers; found {(chambers == null ? 0 : chambers.Count)}.");
                return false;
            }

            long total = 0L;
            ValidateChamber(errors, chambers[0], ChamberId.Vault, 1000000L, GemId.Sapphire, GemId.Diamond);
            ValidateChamber(errors, chambers[1], ChamberId.Strongroom, 10000000L, GemId.Topaz, GemId.Alexandrite);
            ValidateChamber(errors, chambers[2], ChamberId.Hoard, 100000000L, GemId.Peridot, GemId.RedDiamond);
            for (int i = 0; i < chambers.Count; i++)
            {
                if (chambers[i] != null)
                {
                    total += chambers[i].TotalGemCount;
                }
            }

            if (total != ExpectedTotalGemCount)
            {
                errors.Add($"Vault complex total must be {ExpectedTotalGemCount}; found {total}.");
            }

            ValidatePositive(errors, maxPlayers, nameof(maxPlayers));
            ValidatePositive(errors, lootBagUpgradeCount, nameof(lootBagUpgradeCount));
            ValidatePositive(errors, rareGemCount, nameof(rareGemCount));
            ValidatePositive(errors, facetBoardCount, nameof(facetBoardCount));
            ValidatePositive(errors, facetStonesPerBoard, nameof(facetStonesPerBoard));
            ValidatePositive(errors, facetCutTargetCount, nameof(facetCutTargetCount));
            ValidatePositive(errors, achievementTargetCount, nameof(achievementTargetCount));
            ValidatePositive(errors, intakeBellCount, nameof(intakeBellCount));
            ValidatePositive(errors, floorChuteCount, nameof(floorChuteCount));
            ValidatePositive(errors, transportDroneCount, nameof(transportDroneCount));
            ValidatePositive(errors, phantomCount, nameof(phantomCount));
            ValidatePositive(errors, floorFenceCount, nameof(floorFenceCount));
            ValidatePositive(errors, vaultSpeedrunTargetSeconds, nameof(vaultSpeedrunTargetSeconds));
            ValidatePositive(errors, startingBagCapacity, nameof(startingBagCapacity));

            if (maxPlayers != 4)
            {
                errors.Add("Target structure supports exactly four co-op thieves.");
            }

            if (intakeBellCount != 16 || floorChuteCount != 64 || transportDroneCount != 6 || phantomCount != 6 || floorFenceCount != 4)
            {
                errors.Add("Automation counts must be 16 intake bells, 64 chutes, 6 drones, 6 phantoms, and 4 floor fences.");
            }

            if (facetBoardCount != 3 || facetStonesByBoard == null || facetStonesByBoard.Length != 3 ||
                facetStonesByBoard[0] != 10 || facetStonesByBoard[1] != 6 || facetStonesByBoard[2] != 4)
            {
                errors.Add("FACETS boards must be three boards with exactly 10/6/4 stones.");
            }

            if (facetCutTargetCount != 416)
            {
                errors.Add("FACETS completion target must be 416 cuts.");
            }

            return errors.Count == 0;
        }

        private static void ValidateChamber(
            List<string> errors,
            ChamberDefinition chamber,
            ChamberId expectedId,
            long expectedCount,
            GemId firstGem,
            GemId lastGem)
        {
            if (chamber == null)
            {
                errors.Add($"Chamber {expectedId} is missing.");
                return;
            }

            if (chamber.Id != expectedId)
            {
                errors.Add($"Expected chamber {expectedId} but found {chamber.Id}.");
            }

            if (chamber.TotalGemCount != expectedCount)
            {
                errors.Add($"Chamber {expectedId} must contain {expectedCount} gems; found {chamber.TotalGemCount}.");
            }

            chamber.Validate(errors);
            if (chamber.Layers.Count == 5)
            {
                if (chamber.Layers[0].Gem != firstGem)
                {
                    errors.Add($"Chamber {expectedId} first layer must be {firstGem}; found {chamber.Layers[0].Gem}.");
                }

                if (chamber.Layers[4].Gem != lastGem)
                {
                    errors.Add($"Chamber {expectedId} final layer must be {lastGem}; found {chamber.Layers[4].Gem}.");
                }
            }
        }

        private static void ValidatePositive(List<string> errors, long value, string name)
        {
            if (value <= 0)
            {
                errors.Add($"Vault complex field {name} must be positive.");
            }
        }

        private static ChamberDefinition Chamber(ChamberId id, string displayName, long totalGems, GemId firstGem)
        {
            long[] shares = { 30L, 25L, 20L, 15L, 10L };
            var layers = new List<ChamberLayerDefinition>(5);
            int firstIndex = (int)firstGem - 1;
            long cumulativeShare = 0L;
            for (int i = 0; i < 5; i++)
            {
                long count = totalGems * shares[i] / 100L;
                float start = cumulativeShare / 100.0f;
                cumulativeShare += shares[i];
                float end = cumulativeShare / 100.0f;
                layers.Add(new ChamberLayerDefinition((GemId)(firstIndex + i + 1), count, start, end));
            }

            return new ChamberDefinition(id, displayName, totalGems, layers);
        }
    }
}
