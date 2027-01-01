#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Data;

namespace StealEveryGem.Core.Contracts
{
    public enum ExcavationSourceKind
    {
        PlayerTool = 0,
        Phantom = 1,
        Machine = 2,
        Drone = 3,
        SimulationCommand = 4
    }

    public enum ExcavationMode
    {
        Surface = 0,
        Volume = 1,
        SpecificGem = 2,
        Bulk = 3
    }

    public sealed class GemExcavationRequest
    {
        public GemExcavationRequest(
            GemChunkCoordinate center,
            float radius,
            long maxCount,
            ExcavationMode mode,
            ExcavationSourceKind sourceKind,
            int playerIndex,
            ToolId tool,
            GemId preferredGem = GemId.None)
        {
            if (!IsFinite(radius) || radius < 0.0f)
            {
                throw new ArgumentOutOfRangeException(nameof(radius), "Radius must be finite and non-negative.");
            }

            if (maxCount <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxCount), "Excavation must request at least one gem.");
            }

            Center = center;
            Radius = radius;
            MaxCount = maxCount;
            Mode = mode;
            SourceKind = sourceKind;
            PlayerIndex = playerIndex;
            Tool = tool;
            PreferredGem = preferredGem;
        }

        public GemChunkCoordinate Center { get; }

        public float Radius { get; }

        public long MaxCount { get; }

        public ExcavationMode Mode { get; }

        public ExcavationSourceKind SourceKind { get; }

        public int PlayerIndex { get; }

        public ToolId Tool { get; }

        public GemId PreferredGem { get; }

        public bool HasPreferredGem => PreferredGem != GemId.None;

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }

    public sealed class GemExcavationResult
    {
        private readonly GemStack[] _extracted;

        public GemExcavationResult(
            GemExcavationRequest request,
            GemStack[] extracted,
            long chamberRemaining,
            bool chamberEmpty,
            bool layerDepleted,
            int exposedLayerIndex)
        {
            Request = request ?? throw new ArgumentNullException(nameof(request));
            _extracted = extracted != null ? (GemStack[])extracted.Clone() : Array.Empty<GemStack>();
            ExtractedTotal = GemStackUtility.SumCounts(_extracted);
            ChamberRemaining = chamberRemaining;
            ChamberEmpty = chamberEmpty;
            LayerDepleted = layerDepleted;
            ExposedLayerIndex = exposedLayerIndex;
        }

        public GemExcavationRequest Request { get; }

        public IReadOnlyList<GemStack> Extracted => _extracted;

        public long ExtractedTotal { get; }

        public long ChamberRemaining { get; }

        public bool ChamberEmpty { get; }

        public bool LayerDepleted { get; }

        /// <summary>Index of the newly exposed layer, or -1 when no layer transition occurred.</summary>
        public int ExposedLayerIndex { get; }

        public bool FullySatisfied => ExtractedTotal == Request.MaxCount;
    }

    [Serializable]
    public sealed class GemChunkLedgerState
    {
        public GemChunkCoordinate Coordinate;
        public long OriginalCount;
        public long RemainingCount;
        public GemStack[] RemainingByGem = Array.Empty<GemStack>();
    }

    [Serializable]
    public sealed class ChamberLedgerSnapshot
    {
        public ChamberId Chamber;
        public long OriginalCount;
        public long RemainingCount;
        public GemStack[] RemainingByGem = Array.Empty<GemStack>();
        public GemChunkLedgerState[] Chunks = Array.Empty<GemChunkLedgerState>();
    }

    [Serializable]
    public sealed class GemLedgerSnapshot
    {
        public ChamberLedgerSnapshot[] Chambers = Array.Empty<ChamberLedgerSnapshot>();
    }

    /// <summary>
    /// Authoritative exact gem ledger. Implementations must preserve exact totals even when rendering displays only a
    /// bounded representative subset.
    /// </summary>
    public interface IGemLedger : IStatefulSimulation<GemLedgerSnapshot>
    {
        long GetOriginalCount(ChamberId chamber);

        long GetRemainingCount(ChamberId chamber);

        long GetRemainingCount(ChamberId chamber, GemId gem);

        IReadOnlyList<GemStack> GetRemainingByGem(ChamberId chamber);

        bool IsChamberEmpty(ChamberId chamber);

        GemExcavationResult Excavate(GemExcavationRequest request);
    }

    public readonly struct GemsExcavatedEvent
    {
        public GemsExcavatedEvent(GemExcavationRequest request, GemExcavationResult result)
        {
            Request = request;
            Result = result;
        }

        public GemExcavationRequest Request { get; }

        public GemExcavationResult Result { get; }
    }

    public readonly struct ChamberEmptiedEvent
    {
        public ChamberEmptiedEvent(ChamberId chamber, long tickIndex)
        {
            Chamber = chamber;
            TickIndex = tickIndex;
        }

        public ChamberId Chamber { get; }

        public long TickIndex { get; }
    }

    public readonly struct GemLayerExposedEvent
    {
        public GemLayerExposedEvent(ChamberId chamber, int layerIndex, GemId gem, long tickIndex)
        {
            Chamber = chamber;
            LayerIndex = layerIndex;
            Gem = gem;
            TickIndex = tickIndex;
        }

        public ChamberId Chamber { get; }

        public int LayerIndex { get; }

        public GemId Gem { get; }

        public long TickIndex { get; }
    }
}
