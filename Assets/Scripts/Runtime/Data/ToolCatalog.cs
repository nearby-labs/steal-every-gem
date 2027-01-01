#nullable enable

using System;
using System.Collections.Generic;
using UnityEngine;

namespace StealEveryGem.Data
{
    /// <summary>
    /// Catalog asset shape for the nine carried tools. Verified economy anchors are used where available;
    /// remaining values are first-pass tuning owned by data, not hard-coded in systems.
    /// </summary>
    public sealed class ToolCatalog : ScriptableObject
    {
        private static readonly ToolId[] CanonicalOrder =
        {
            ToolId.BareHands,
            ToolId.Bucket,
            ToolId.Suitcase,
            ToolId.GemVac,
            ToolId.BackpackVac,
            ToolId.CargoNet,
            ToolId.NetLauncher,
            ToolId.TubeLance,
            ToolId.LaserPointer
        };

        [SerializeField] private List<ToolDefinition> tools = new List<ToolDefinition>();

        public IReadOnlyList<ToolDefinition> Tools => tools;

        public static int CanonicalToolCount => CanonicalOrder.Length;

        public static ToolId GetCanonicalToolId(int index)
        {
            return CanonicalOrder[index];
        }

        public static ToolCatalog CreateDefault()
        {
            ToolCatalog catalog = CreateInstance<ToolCatalog>();
            catalog.tools = new List<ToolDefinition>
            {
                Tool(ToolId.BareHands, "Bare Hands", 0, 0L, 1, ToolInteractionVerb.ClickGrab, ToolCollectionModel.ManualGrab,
                    3.0f, 0.0f, 2L, 0.65f, 0.35f, 2.0f),
                Tool(ToolId.Bucket, "Bucket", 1, 420000L, 2, ToolInteractionVerb.ClickScoop, ToolCollectionModel.ScoopContainer,
                    15.0f, 23.0f, 12L, 0.80f, 0.70f, 2.5f),
                Tool(ToolId.Suitcase, "Suitcase", 2, 1900000L, 3, ToolInteractionVerb.ClickScoop, ToolCollectionModel.ScoopContainer,
                    42.0f, 0.0f, 38L, 0.90f, 0.90f, 2.5f),
                Tool(ToolId.GemVac, "Gem Vac", 3, 19000000L, 4, ToolInteractionVerb.HoldSuck, ToolCollectionModel.VacuumStream,
                    105.0f, 0.0f, 0L, 0.0f, 1.20f, 6.0f),
                Tool(ToolId.BackpackVac, "Backpack Vac", 4, 100000000L, 5, ToolInteractionVerb.HoldSuck, ToolCollectionModel.VacuumStream,
                    230.0f, 0.0f, 0L, 0.0f, 1.80f, 8.0f),
                Tool(ToolId.CargoNet, "Cargo Net", 5, 700000000L, 6, ToolInteractionVerb.ClickThrow, ToolCollectionModel.ThrownNet,
                    430.0f, 598.0f, 2150L, 5.0f, 3.50f, 12.0f),
                Tool(ToolId.NetLauncher, "Net Launcher", 6, 16000000000L, 7, ToolInteractionVerb.ClickFire, ToolCollectionModel.LaunchedNet,
                    1450.0f, 1811.0f, 0L, 1.0f, 4.0f, 35.0f),
                Tool(ToolId.TubeLance, "Tube Lance", 7, 68000000000L, 8, ToolInteractionVerb.HoldSuck, ToolCollectionModel.IndustrialLance,
                    750.0f, 3900.0f, 0L, 0.0f, 3.0f, 42.0f),
                Tool(ToolId.LaserPointer, "Laser Pointer", 8, 190000000000L, 10, ToolInteractionVerb.HoldPoint, ToolCollectionModel.DroneDesignation,
                    9800.0f, 11200.0f, 0L, 0.0f, 6.0f, 60.0f)
            };
            return catalog;
        }

        public bool TryGet(ToolId id, out ToolDefinition definition)
        {
            for (int i = 0; i < tools.Count; i++)
            {
                if (tools[i] != null && tools[i].Id == id)
                {
                    definition = tools[i];
                    return true;
                }
            }

            definition = null!;
            return false;
        }

        public bool Validate(List<string> errors)
        {
            if (errors == null)
            {
                throw new ArgumentNullException(nameof(errors));
            }

            if (tools == null)
            {
                errors.Add("Tool catalog list is null.");
                return false;
            }

            if (tools.Count != CanonicalOrder.Length)
            {
                errors.Add($"Tool catalog must contain exactly {CanonicalOrder.Length} tools; found {tools.Count}.");
            }

            float previousRate = 0.0f;
            long previousCost = 0L;
            var seen = new HashSet<ToolId>();
            for (int i = 0; i < tools.Count && i < CanonicalOrder.Length; i++)
            {
                ToolDefinition tool = tools[i];
                if (tool == null)
                {
                    errors.Add($"Tool entry {i} is null.");
                    continue;
                }

                if (tool.Id != CanonicalOrder[i])
                {
                    errors.Add($"Tool slot {i} must be {CanonicalOrder[i]} but is {tool.Id}.");
                }

                if (!Enum.IsDefined(typeof(ToolId), tool.Id))
                {
                    errors.Add($"Tool id {tool.Id} is not a defined tool id.");
                }

                if (tool.Id == ToolId.None || !seen.Add(tool.Id))
                {
                    errors.Add($"Tool id {tool.Id} is missing or duplicated.");
                }

                if (tool.Tier != i)
                {
                    errors.Add($"Tool {tool.Id} tier must be {i}; found {tool.Tier}.");
                }

                if (tool.UnlockCostCents < 0)
                {
                    errors.Add($"Tool {tool.Id} unlock cost cannot be negative.");
                }

                if (tool.ToolPower <= 0)
                {
                    errors.Add($"Tool {tool.Id} tool power must be positive.");
                }

                float nominalRate = tool.NominalBaseGemsPerSecond;
                if (!IsFinite(nominalRate) || nominalRate <= 0.0f)
                {
                    errors.Add($"Tool {tool.Id} must define a positive burst or sustained collection rate.");
                }

                float progressionRate = tool.UpgradedGemsPerSecond > nominalRate ? tool.UpgradedGemsPerSecond : nominalRate;
                if (i > 0 && progressionRate < previousRate)
                {
                    errors.Add($"Tool {tool.Id} progression rate {progressionRate} is lower than the previous tier rate {previousRate}.");
                }

                if (i > 0 && tool.UnlockCostCents < previousCost)
                {
                    errors.Add($"Tool {tool.Id} unlock cost is lower than the previous tier cost.");
                }

                if (!IsFinite(tool.UpgradedGemsPerSecond) || tool.UpgradedGemsPerSecond < 0.0f)
                {
                    errors.Add($"Tool {tool.Id} peak rate cannot be negative or non-finite.");
                }

                if (!IsFinite(tool.EffectiveRadius) || tool.EffectiveRadius <= 0.0f)
                {
                    errors.Add($"Tool {tool.Id} effective radius must be positive and finite.");
                }

                if (!IsFinite(tool.MaxRange) || tool.MaxRange <= 0.0f)
                {
                    errors.Add($"Tool {tool.Id} max range must be positive and finite.");
                }

                if (tool.BurstGemCount < 0 || !IsFinite(tool.InteractionSeconds) || tool.InteractionSeconds < 0.0f)
                {
                    errors.Add($"Tool {tool.Id} burst count and interaction duration must be non-negative.");
                }

                previousRate = progressionRate;
                previousCost = tool.UnlockCostCents;
            }

            return errors.Count == 0;
        }

        private static ToolDefinition Tool(
            ToolId id,
            string name,
            int tier,
            long costCents,
            int toolPower,
            ToolInteractionVerb verb,
            ToolCollectionModel model,
            float rate,
            float peakRate,
            long burstCount,
            float interactionSeconds,
            float radius,
            float range)
        {
            return new ToolDefinition(id, name, tier, costCents, toolPower, verb, model, rate, peakRate, burstCount, interactionSeconds, radius, range, true);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
