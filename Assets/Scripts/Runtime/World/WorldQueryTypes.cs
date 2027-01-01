#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;

namespace StealEveryGem.World
{
    public readonly struct GemColumnSummary
    {
        public GemColumnSummary(
            ChamberId chamber,
            int x,
            int z,
            long originalTotal,
            long remainingTotal,
            int exposedLayerIndex,
            float surfaceDepth01,
            float volumeRemaining01)
        {
            Chamber = chamber;
            X = x;
            Z = z;
            OriginalTotal = originalTotal;
            RemainingTotal = remainingTotal;
            ExposedLayerIndex = exposedLayerIndex;
            SurfaceDepth01 = surfaceDepth01;
            VolumeRemaining01 = volumeRemaining01;
        }

        public ChamberId Chamber { get; }

        public int X { get; }

        public int Z { get; }

        public long OriginalTotal { get; }

        public long RemainingTotal { get; }

        /// <summary>Topmost layer with remaining material in this column, or -1 when the column is empty.</summary>
        public int ExposedLayerIndex { get; }

        /// <summary>Normalized depth below the chamber rim. 0 is the original full surface; 1 is the floor.</summary>
        public float SurfaceDepth01 { get; }

        /// <summary>Remaining count divided by original count in this column. Presentation density may clamp/fade this value.</summary>
        public float VolumeRemaining01 { get; }

        public bool IsEmpty => RemainingTotal == 0L;
    }

    public readonly struct GemLayerState
    {
        public GemLayerState(
            ChamberId chamber,
            int layerIndex,
            GemId gem,
            long originalCount,
            long remainingCount,
            bool discovered,
            int exposedColumnCount,
            int totalColumnCount)
        {
            Chamber = chamber;
            LayerIndex = layerIndex;
            Gem = gem;
            OriginalCount = originalCount;
            RemainingCount = remainingCount;
            Discovered = discovered;
            ExposedColumnCount = exposedColumnCount;
            TotalColumnCount = totalColumnCount;
        }

        public ChamberId Chamber { get; }

        public int LayerIndex { get; }

        public GemId Gem { get; }

        public long OriginalCount { get; }

        public long RemainingCount { get; }

        public bool Discovered { get; }

        public int ExposedColumnCount { get; }

        public int TotalColumnCount { get; }

        public bool IsDepleted => RemainingCount == 0L;

        public bool IsExposed => ExposedColumnCount > 0;

        public float ExcavatedFraction => OriginalCount <= 0L ? 1.0f : 1.0f - RemainingCount / (float)OriginalCount;
    }

    /// <summary>Non-mutating extraction projection used by tools, automation, and fast-forward validation.</summary>
    public sealed class GemExcavationPlan
    {
        private readonly GemStack[] _projectedExtracted;

        internal GemExcavationPlan(
            GemExcavationRequest request,
            GemStack[] projectedExtracted,
            long availableCount,
            int affectedColumnCount)
        {
            Request = request ?? throw new ArgumentNullException(nameof(request));
            _projectedExtracted = projectedExtracted != null ? (GemStack[])projectedExtracted.Clone() : Array.Empty<GemStack>();
            ProjectedTotal = GemStackUtility.SumCounts(_projectedExtracted);
            AvailableCount = availableCount;
            AffectedColumnCount = affectedColumnCount;
        }

        public GemExcavationRequest Request { get; }

        public IReadOnlyList<GemStack> ProjectedExtracted => _projectedExtracted;

        public long ProjectedTotal { get; }

        public long AvailableCount { get; }

        public int AffectedColumnCount { get; }

        public bool FullySatisfied => ProjectedTotal == Request.MaxCount;
    }

    public sealed class WorldLedgerValidationReport
    {
        private readonly string[] _errors;

        internal WorldLedgerValidationReport(IEnumerable<string> errors, long originalTotal, long remainingTotal, string deterministicDigest)
        {
            _errors = errors != null ? new List<string>(errors).ToArray() : Array.Empty<string>();
            OriginalTotal = originalTotal;
            RemainingTotal = remainingTotal;
            DeterministicDigest = deterministicDigest ?? string.Empty;
        }

        public IReadOnlyList<string> Errors => _errors;

        public bool IsValid => _errors.Length == 0;

        public long OriginalTotal { get; }

        public long RemainingTotal { get; }

        public string DeterministicDigest { get; }
    }

    /// <summary>Emitted when machine/fast-forward logic removes an exact gem variety outside the spatial excavation contract.</summary>
    public readonly struct ExactGemsRemovedEvent
    {
        public ExactGemsRemovedEvent(
            ChamberId chamber,
            GemId gem,
            long requestedCount,
            long removedCount,
            long chamberRemaining,
            ExcavationSourceKind sourceKind,
            long tickIndex)
        {
            Chamber = chamber;
            Gem = gem;
            RequestedCount = requestedCount;
            RemovedCount = removedCount;
            ChamberRemaining = chamberRemaining;
            SourceKind = sourceKind;
            TickIndex = tickIndex;
        }

        public ChamberId Chamber { get; }

        public GemId Gem { get; }

        public long RequestedCount { get; }

        public long RemovedCount { get; }

        public long ChamberRemaining { get; }

        public ExcavationSourceKind SourceKind { get; }

        public long TickIndex { get; }
    }
}
