#nullable enable

using System;
using StealEveryGem.Data;
using UnityEngine;

namespace StealEveryGem.UI
{
    public readonly struct BagCompositionSlice
    {
        public BagCompositionSlice(GemId gem, long count, float share01, Color32 primaryColor, Color32 secondaryColor, string displayName, char shapeTag)
        {
            Gem = gem;
            Count = count;
            Share01 = Mathf.Clamp01(share01);
            PrimaryColor = primaryColor;
            SecondaryColor = secondaryColor;
            DisplayName = displayName ?? string.Empty;
            ShapeTag = shapeTag;
        }

        public GemId Gem { get; }

        public long Count { get; }

        public float Share01 { get; }

        public Color32 PrimaryColor { get; }

        public Color32 SecondaryColor { get; }

        public string DisplayName { get; }

        public char ShapeTag { get; }
    }

    public readonly struct HudStateSnapshot
    {
        public HudStateSnapshot(
            long dollarCents,
            long caratMilliUnits,
            long bagUsed,
            long bagCapacity,
            bool bagFull,
            long estimatedSaleCents,
            string automationStatus,
            float automationGemsPerSecond,
            ChamberId currentChamber,
            long chamberRemaining,
            long chamberOriginal,
            long tickerGemCount,
            double tickerVisibleUntilUnscaledTime,
            BagCompositionSlice[] composition,
            int stateVersion)
        {
            DollarCents = dollarCents;
            CaratMilliUnits = caratMilliUnits;
            BagUsed = bagUsed;
            BagCapacity = bagCapacity;
            BagFull = bagFull;
            EstimatedSaleCents = estimatedSaleCents;
            AutomationStatus = automationStatus ?? string.Empty;
            AutomationGemsPerSecond = automationGemsPerSecond;
            CurrentChamber = currentChamber;
            ChamberRemaining = chamberRemaining;
            ChamberOriginal = chamberOriginal;
            TickerGemCount = tickerGemCount;
            TickerVisibleUntilUnscaledTime = tickerVisibleUntilUnscaledTime;
            Composition = composition ?? Array.Empty<BagCompositionSlice>();
            StateVersion = stateVersion;
        }

        public long DollarCents { get; }

        public long CaratMilliUnits { get; }

        public long BagUsed { get; }

        public long BagCapacity { get; }

        public bool BagFull { get; }

        public long EstimatedSaleCents { get; }

        public string AutomationStatus { get; }

        public float AutomationGemsPerSecond { get; }

        public ChamberId CurrentChamber { get; }

        public long ChamberRemaining { get; }

        public long ChamberOriginal { get; }

        public float ChamberCompletion01 => ChamberOriginal <= 0L ? 0.0f : Mathf.Clamp01(1.0f - (float)ChamberRemaining / ChamberOriginal);

        public long TickerGemCount { get; }

        public double TickerVisibleUntilUnscaledTime { get; }

        public BagCompositionSlice[] Composition { get; }

        public int StateVersion { get; }

        public static HudStateSnapshot Empty => new HudStateSnapshot(
            0L,
            0L,
            0L,
            0L,
            false,
            0L,
            string.Empty,
            0.0f,
            ChamberId.Vault,
            0L,
            0L,
            0L,
            0.0,
            Array.Empty<BagCompositionSlice>(),
            0);
    }
}
