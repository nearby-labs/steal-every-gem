#nullable enable

using System;
using UnityEngine;

namespace StealEveryGem.Data
{
    public enum ToolInteractionVerb
    {
        ClickGrab = 0,
        ClickScoop = 1,
        ClickThrow = 2,
        ClickFire = 3,
        HoldSuck = 4,
        HoldPoint = 5
    }

    public enum ToolCollectionModel
    {
        ManualGrab = 0,
        ScoopContainer = 1,
        VacuumStream = 2,
        ThrownNet = 3,
        LaunchedNet = 4,
        IndustrialLance = 5,
        DroneDesignation = 6
    }

    /// <summary>
    /// Serializable tuning for one carried tool. Rates are simulation tuning targets; player/world lanes decide the
    /// exact physical extraction pattern that achieves them.
    /// </summary>
    [Serializable]
    public sealed class ToolDefinition
    {
        [SerializeField] private ToolId id;
        [SerializeField] private string displayName = string.Empty;
        [SerializeField] private int tier;
        [SerializeField] private long unlockCostCents;
        [SerializeField] private int toolPower = 1;
        [SerializeField] private ToolInteractionVerb interactionVerb;
        [SerializeField] private ToolCollectionModel collectionModel;
        [SerializeField] private float baseGemsPerSecond;
        [SerializeField] private float upgradedGemsPerSecond;
        [SerializeField] private long burstGemCount;
        [SerializeField] private float interactionSeconds;
        [SerializeField] private float effectiveRadius;
        [SerializeField] private float maxRange;
        [SerializeField] private bool supportsHandTricks = true;

        public ToolDefinition()
        {
        }

        public ToolDefinition(
            ToolId id,
            string displayName,
            int tier,
            long unlockCostCents,
            int toolPower,
            ToolInteractionVerb interactionVerb,
            ToolCollectionModel collectionModel,
            float baseGemsPerSecond,
            float upgradedGemsPerSecond,
            long burstGemCount,
            float interactionSeconds,
            float effectiveRadius,
            float maxRange,
            bool supportsHandTricks)
        {
            this.id = id;
            this.displayName = displayName;
            this.tier = tier;
            this.unlockCostCents = unlockCostCents;
            this.toolPower = toolPower;
            this.interactionVerb = interactionVerb;
            this.collectionModel = collectionModel;
            this.baseGemsPerSecond = baseGemsPerSecond;
            this.upgradedGemsPerSecond = upgradedGemsPerSecond;
            this.burstGemCount = burstGemCount;
            this.interactionSeconds = interactionSeconds;
            this.effectiveRadius = effectiveRadius;
            this.maxRange = maxRange;
            this.supportsHandTricks = supportsHandTricks;
        }

        public ToolId Id => id;

        public string DisplayName => displayName;

        /// <summary>Zero-based escalation order. Display order is Tier + 1.</summary>
        public int Tier => tier;

        public long UnlockCostCents => unlockCostCents;

        /// <summary>Relative excavation power compared with gem hardness tiers.</summary>
        public int ToolPower => toolPower;

        public ToolInteractionVerb InteractionVerb => interactionVerb;

        public ToolCollectionModel CollectionModel => collectionModel;

        public float BaseGemsPerSecond => baseGemsPerSecond;

        /// <summary>Best-case context-sensitive rate. Zero means no separate peak is defined yet.</summary>
        public float UpgradedGemsPerSecond => upgradedGemsPerSecond;

        public long BurstGemCount => burstGemCount;

        public float InteractionSeconds => interactionSeconds;

        public float EffectiveRadius => effectiveRadius;

        public float MaxRange => maxRange;

        public bool SupportsHandTricks => supportsHandTricks;

        public float NominalBaseGemsPerSecond
        {
            get
            {
                if (baseGemsPerSecond > 0.0f)
                {
                    return baseGemsPerSecond;
                }

                if (burstGemCount > 0 && interactionSeconds > 0.0f)
                {
                    return burstGemCount / interactionSeconds;
                }

                return 0.0f;
            }
        }
    }
}
