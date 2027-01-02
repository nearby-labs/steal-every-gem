#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;

namespace StealEveryGem.Economy
{
    /// <summary>Static validation helpers used by edit-mode tests, QA harnesses, and future editor validation.</summary>
    public static class EconomyValidationUtility
    {
        public static bool ValidateEconomyCatalog(EconomyCatalog economyCatalog, GameCatalogSet gameCatalogs, List<string> errors)
        {
            if (economyCatalog == null)
            {
                throw new ArgumentNullException(nameof(economyCatalog));
            }

            if (gameCatalogs == null)
            {
                throw new ArgumentNullException(nameof(gameCatalogs));
            }

            if (errors == null)
            {
                throw new ArgumentNullException(nameof(errors));
            }

            economyCatalog.Validate(errors);
            ValidateToolPriceConsistency(economyCatalog, gameCatalogs.Tools, errors);
            ValidateBagCountAgainstVault(economyCatalog, gameCatalogs.VaultComplex, errors);
            ValidateOfferOrdering(economyCatalog, errors);
            ValidateNoPrerequisiteCycles(economyCatalog, errors);
            return errors.Count == 0;
        }

        public static int GetSwarmDroneCountForUpgradeLevel(int upgradeLevel)
        {
            if (upgradeLevel < 0 || upgradeLevel > 3)
            {
                throw new ArgumentOutOfRangeException(nameof(upgradeLevel), "Swarm upgrade level must be within 0..3.");
            }

            return 32 << upgradeLevel;
        }

        public static long CalculateGrossSaleValueCents(GemCatalog gemCatalog, VaultComplexDefinition vaultComplex)
        {
            if (gemCatalog == null)
            {
                throw new ArgumentNullException(nameof(gemCatalog));
            }

            if (vaultComplex == null)
            {
                throw new ArgumentNullException(nameof(vaultComplex));
            }

            long total = 0L;
            for (int chamberIndex = 0; chamberIndex < vaultComplex.Chambers.Count; chamberIndex++)
            {
                ChamberDefinition chamber = vaultComplex.Chambers[chamberIndex];
                for (int layerIndex = 0; layerIndex < chamber.Layers.Count; layerIndex++)
                {
                    ChamberLayerDefinition layer = chamber.Layers[layerIndex];
                    GemDefinition gem;
                    if (!gemCatalog.TryGet(layer.Gem, out gem))
                    {
                        throw new InvalidOperationException($"Gem {layer.Gem} is missing from the catalog.");
                    }

                    total = checked(total + gem.BaseFenceValueCents * layer.GemCount);
                }
            }

            return total;
        }

        private static void ValidateToolPriceConsistency(EconomyCatalog economyCatalog, ToolCatalog toolCatalog, List<string> errors)
        {
            for (int i = 0; i < economyCatalog.Offers.Count; i++)
            {
                EconomyOfferDefinition offer = economyCatalog.Offers[i];
                if (offer == null || offer.Kind != ShopOfferKind.Tool)
                {
                    continue;
                }

                ToolDefinition tool;
                if (!toolCatalog.TryGet(offer.Tool, out tool))
                {
                    errors.Add($"Tool offer '{offer.OfferId}' references missing tool {offer.Tool}.");
                }
                else if (tool.UnlockCostCents != offer.CostCents)
                {
                    errors.Add($"Tool offer '{offer.OfferId}' cost {offer.CostCents} does not match tool catalog cost {tool.UnlockCostCents}.");
                }
            }
        }

        private static void ValidateBagCountAgainstVault(EconomyCatalog economyCatalog, VaultComplexDefinition vaultComplex, List<string> errors)
        {
            if (economyCatalog.BagUpgrades.Count != vaultComplex.LootBagUpgradeCount)
            {
                errors.Add($"Economy bag upgrade count {economyCatalog.BagUpgrades.Count} does not match vault contract count {vaultComplex.LootBagUpgradeCount}.");
            }
        }

        private static void ValidateOfferOrdering(EconomyCatalog economyCatalog, List<string> errors)
        {
            var sortOrders = new HashSet<int>();
            for (int i = 0; i < economyCatalog.Offers.Count; i++)
            {
                EconomyOfferDefinition offer = economyCatalog.Offers[i];
                if (offer == null)
                {
                    continue;
                }

                if (!sortOrders.Add(offer.SortOrder))
                {
                    errors.Add($"Economy offer '{offer.OfferId}' duplicates sort order {offer.SortOrder}.");
                }
            }
        }

        private static void ValidateNoPrerequisiteCycles(EconomyCatalog economyCatalog, List<string> errors)
        {
            var byId = new Dictionary<string, EconomyOfferDefinition>(StringComparer.Ordinal);
            for (int i = 0; i < economyCatalog.Offers.Count; i++)
            {
                EconomyOfferDefinition offer = economyCatalog.Offers[i];
                if (offer != null && !byId.ContainsKey(offer.OfferId))
                {
                    byId.Add(offer.OfferId, offer);
                }
            }

            foreach (KeyValuePair<string, EconomyOfferDefinition> pair in byId)
            {
                var seen = new HashSet<string>(StringComparer.Ordinal);
                EconomyOfferDefinition current = pair.Value;
                while (current.HasPrerequisite)
                {
                    if (!seen.Add(current.OfferId))
                    {
                        errors.Add($"Economy prerequisite chain starting at '{pair.Key}' contains a cycle through '{current.OfferId}'.");
                        break;
                    }

                    EconomyOfferDefinition? next;
                    if (!byId.TryGetValue(current.PrerequisiteOfferId, out next))
                    {
                        break;
                    }

                    current = next;
                }
            }
        }
    }
}
