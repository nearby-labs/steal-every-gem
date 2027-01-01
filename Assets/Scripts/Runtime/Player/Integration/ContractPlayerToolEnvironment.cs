#nullable enable

using System;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Random;
using StealEveryGem.Core.Time;
using StealEveryGem.Data;
using StealEveryGem.Player.Tools;
using UnityEngine;

namespace StealEveryGem.Player.Integration
{
    /// <summary>
    /// Foundation-contract implementation of the player tool environment. It performs exact ledger excavation and bag
    /// deposit glue only; sale pricing, progression mutation, machine behavior, and world spatial storage remain owned by
    /// their respective lanes.
    /// </summary>
    public sealed class ContractPlayerToolEnvironment : IPlayerToolEnvironment
    {
        private readonly IEventBus _events;
        private readonly IGameClock _clock;
        private readonly IGemLedger? _gemLedger;
        private readonly IInventoryService? _inventoryService;
        private readonly IPlayerGemWorldTargeting? _worldTargeting;
        private readonly IPlayerToolModifierProvider _modifiers;
        private readonly ITubeLanceConnectionProvider? _tubeConnections;
        private readonly IDroneSwarmDesignationSink? _droneSwarmSink;
        private readonly IAutomatedExtractionSink? _automatedExtractionSink;
        private readonly VaultComplexDefinition? _vaultComplex;
        private readonly PlayerToolTuning _tuning;
        private readonly long[] _lastFloatingTextStep = new long[GameplayConstraints.MaxPlayers];
        private readonly long[] _lastBagFullStep = new long[GameplayConstraints.MaxPlayers];

        public ContractPlayerToolEnvironment(
            IEventBus events,
            IGameClock clock,
            PlayerToolTuning tuning,
            IGemLedger? gemLedger = null,
            IInventoryService? inventoryService = null,
            IPlayerGemWorldTargeting? worldTargeting = null,
            IPlayerToolModifierProvider? modifiers = null,
            ITubeLanceConnectionProvider? tubeConnections = null,
            IDroneSwarmDesignationSink? droneSwarmSink = null,
            IAutomatedExtractionSink? automatedExtractionSink = null,
            VaultComplexDefinition? vaultComplex = null)
        {
            _events = events ?? throw new ArgumentNullException(nameof(events));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
            if (!_tuning.Validate())
            {
                throw new InvalidOperationException("Player tool tuning is invalid.");
            }

            _gemLedger = gemLedger;
            _inventoryService = inventoryService;
            _worldTargeting = worldTargeting;
            _modifiers = modifiers ?? NullPlayerToolModifierProvider.Instance;
            _tubeConnections = tubeConnections;
            _droneSwarmSink = droneSwarmSink;
            _automatedExtractionSink = automatedExtractionSink;
            _vaultComplex = vaultComplex;
            for (int i = 0; i < GameplayConstraints.MaxPlayers; i++)
            {
                _lastFloatingTextStep[i] = long.MinValue;
                _lastBagFullStep[i] = long.MinValue;
            }
        }

        public bool TryGetChunk(Vector3 worldPosition, out GemChunkCoordinate coordinate)
        {
            if (_worldTargeting == null)
            {
                coordinate = default;
                return false;
            }

            return _worldTargeting.TryGetChunkAt(worldPosition, out coordinate);
        }

        public long GetFreeBagCapacity(int playerIndex)
        {
            if (_inventoryService == null)
            {
                return long.MaxValue;
            }

            IInventoryBag bag = GetBag(playerIndex);
            return bag.FreeCapacity;
        }

        public PlayerToolExtractionResult ExcavateToBag(
            int playerIndex,
            ToolDefinition definition,
            GemChunkCoordinate center,
            ExcavationMode mode,
            float radius,
            long maxCount,
            Vector3 hitPoint,
            Vector3 hitNormal,
            long fixedStepIndex)
        {
            if (maxCount <= 0L)
            {
                return PlayerToolExtractionResult.None(PlayerExtractionStatus.Rejected, maxCount);
            }

            if (_gemLedger == null || _inventoryService == null || _worldTargeting == null)
            {
                return PlayerToolExtractionResult.None(PlayerExtractionStatus.IntegrationUnavailable, maxCount);
            }

            IInventoryBag bag = GetBag(playerIndex);
            long capacity = Math.Min(maxCount, bag.FreeCapacity);
            if (capacity <= 0L)
            {
                return PlayerToolExtractionResult.None(PlayerExtractionStatus.BagFull, maxCount);
            }

            var request = new GemExcavationRequest(
                center,
                radius,
                capacity,
                mode,
                ExcavationSourceKind.PlayerTool,
                playerIndex,
                definition.Id);
            GemExcavationResult excavation = _gemLedger.Excavate(request);
            long extracted = excavation.ExtractedTotal;
            if (extracted <= 0L)
            {
                return new PlayerToolExtractionResult(
                    PlayerExtractionStatus.Rejected,
                    capacity,
                    0L,
                    0L,
                    center.Chamber,
                    excavation.ChamberEmpty,
                    excavation.ExposedLayerIndex);
            }

            long deposited = 0L;
            bool transferRejected = false;
            for (int i = 0; i < excavation.Extracted.Count; i++)
            {
                GemTransferResult transfer = bag.Add(excavation.Extracted[i], BagChangeReason.ExcavationDeposit);
                deposited = checked(deposited + transfer.Transferred);
                transferRejected |= !transfer.FullyTransferred;
            }

            PlayerExtractionStatus status = transferRejected || deposited != extracted
                ? PlayerExtractionStatus.Rejected
                : PlayerExtractionStatus.Extracted;
            return new PlayerToolExtractionResult(
                status,
                capacity,
                extracted,
                deposited,
                center.Chamber,
                excavation.ChamberEmpty,
                excavation.ExposedLayerIndex);
        }

        public PlayerToolExtractionResult ExtractAutomated(
            int playerIndex,
            ToolDefinition definition,
            GemChunkCoordinate center,
            float radius,
            long maxCount,
            Vector3 hitPoint,
            long fixedStepIndex)
        {
            if (_automatedExtractionSink == null)
            {
                return PlayerToolExtractionResult.None(PlayerExtractionStatus.IntegrationUnavailable, maxCount);
            }

            var request = new AutomatedExtractionRequest(playerIndex, definition.Id, center, radius, maxCount, hitPoint, fixedStepIndex);
            return _automatedExtractionSink.Extract(request);
        }

        public bool TryGetTubeConnection(int playerIndex, Vector3 playerPosition, Vector3 targetPoint, out TubeLanceConnection connection)
        {
            if (_tubeConnections == null)
            {
                connection = default;
                return false;
            }

            return _tubeConnections.TryGetConnection(playerIndex, playerPosition, targetPoint, out connection);
        }

        public DroneSwarmDesignationResult SubmitDroneDesignation(in DroneSwarmDesignationCommand command)
        {
            if (_droneSwarmSink == null)
            {
                return new DroneSwarmDesignationResult(false, "Drone swarm integration unavailable.");
            }

            return _droneSwarmSink.Submit(command);
        }

        public float GetRateMultiplier(int playerIndex, ToolId tool) => _modifiers.GetRateMultiplier(playerIndex, tool);

        public float GetBurstMultiplier(int playerIndex, ToolId tool) => _modifiers.GetBurstMultiplier(playerIndex, tool);

        public float GetRadiusMultiplier(int playerIndex, ToolId tool) => _modifiers.GetRadiusMultiplier(playerIndex, tool);

        public float GetRangeMultiplier(int playerIndex, ToolId tool) => _modifiers.GetRangeMultiplier(playerIndex, tool);

        public float GetMomentumBonusCap(int playerIndex, ToolId tool) => _modifiers.GetMomentumBonusCap(playerIndex, tool);

        public void PublishToolAction(in PlayerToolActionEvent actionEvent)
        {
            _events.Publish(actionEvent);
        }

        public void PublishCollectionPresentation(
            int playerIndex,
            ToolDefinition definition,
            in PlayerToolExtractionResult result,
            Vector3 sourcePosition,
            Vector3 destinationPosition,
            Vector3 normal,
            long fixedStepIndex)
        {
            if (!result.HasExtraction)
            {
                return;
            }

            int seed = MakePresentationSeed(playerIndex, definition.Id, fixedStepIndex, result.ExtractedCount);
            float pitch = 0.96f + ((seed >> 8) & 0xFF) * (0.08f / 255.0f);
            string cueId = GetAudioCue(definition);
            _events.Publish(new AudioCueRequestedEvent(cueId, AudioCueBus.Effects, sourcePosition, true, 0.72f, pitch, 16));
            _events.Publish(new VisualEffectRequestedEvent(
                GetVisualEffect(definition),
                sourcePosition,
                normal,
                Mathf.Clamp(definition.EffectiveRadius, 0.35f, 3.5f),
                0.85f,
                new Color32(235, 244, 255, 255),
                seed));

            float nominalRate = Mathf.Max(1.0f, definition.NominalBaseGemsPerSecond);
            float duration = Mathf.Clamp(result.ExtractedCount / nominalRate, _tuning.CollectionStreamMinSeconds, _tuning.CollectionStreamMaxSeconds);
            _events.Publish(new GemCollectionStreamRequestedEvent(
                result.Chamber,
                definition.Id,
                sourcePosition,
                destinationPosition,
                result.ExtractedCount,
                duration,
                seed));

            bool burstLike = definition.BurstGemCount > 0L || definition.CollectionModel == ToolCollectionModel.ThrownNet || definition.CollectionModel == ToolCollectionModel.LaunchedNet;
            bool shouldFloat = burstLike || result.ExtractedCount >= _tuning.ContinuousFloatingTextMinimumCount;
            if (shouldFloat && HasThrottledStepElapsed(_lastFloatingTextStep, playerIndex, fixedStepIndex, _tuning.FloatingTextMinSeconds))
            {
                _events.Publish(new FloatingTextRequestedEvent(
                    "+" + result.ExtractedCount.ToString() + " GEMS",
                    sourcePosition + normal * 0.25f,
                    new Color32(255, 226, 116, 255),
                    _tuning.FloatingTextScale));
            }

            float impulseStrength = burstLike ? _tuning.BurstImpulseStrength : _tuning.ContinuousImpulseStrength;
            if (impulseStrength > 0.0f)
            {
                _events.Publish(new CameraImpulseRequestedEvent(
                    burstLike ? PlayerPresentationIds.BurstImpulse : PlayerPresentationIds.ContinuousImpulse,
                    impulseStrength,
                    burstLike ? 0.16f : 0.10f));
            }
        }

        public void PublishBagFull(int playerIndex, Vector3 position)
        {
            long step = _clock.FixedStepIndex;
            if (!HasThrottledStepElapsed(_lastBagFullStep, playerIndex, step, 0.5f))
            {
                return;
            }

            _events.Publish(AudioCueRequestedEvent.NonSpatial(PlayerPresentationIds.BagFullAudio, AudioCueBus.Effects, 0.8f, 0.92f));
            _events.Publish(new FloatingTextRequestedEvent(
                "BAG FULL",
                position,
                new Color32(255, 92, 74, 255),
                _tuning.FloatingTextScale));
        }

        private bool HasThrottledStepElapsed(long[] steps, int playerIndex, long fixedStepIndex, float minimumSeconds)
        {
            if (playerIndex < 0 || playerIndex >= steps.Length)
            {
                return false;
            }

            long minimumSteps = Math.Max(1L, (long)Math.Ceiling(minimumSeconds / Math.Max(0.0001, _clock.FixedDeltaTime)));
            if (fixedStepIndex - steps[playerIndex] < minimumSteps)
            {
                return false;
            }

            steps[playerIndex] = fixedStepIndex;
            return true;
        }

        private IInventoryBag GetBag(int playerIndex)
        {
            if (_inventoryService == null)
            {
                throw new InvalidOperationException("Inventory integration is unavailable.");
            }

            long initialCapacity = _vaultComplex != null ? _vaultComplex.StartingBagCapacity : 30L;
            return _inventoryService.GetOrCreateBag(playerIndex, initialCapacity);
        }

        private static int MakePresentationSeed(int playerIndex, ToolId tool, long fixedStepIndex, long count)
        {
            ulong value = (ulong)(fixedStepIndex + 1L) * 0x9E3779B97F4A7C15UL;
            value ^= (ulong)(playerIndex + 1) << 48;
            value ^= (ulong)(int)tool << 24;
            value ^= (ulong)count;
            ulong mixed = DeterministicRandomUtility.Mix64(value);
            return (int)(mixed & 0x7FFFFFFFUL);
        }

        private static string GetAudioCue(ToolDefinition definition)
        {
            switch (definition.Id)
            {
                case ToolId.BareHands:
                    return PlayerPresentationIds.GrabAudio;
                case ToolId.Bucket:
                case ToolId.Suitcase:
                    return PlayerPresentationIds.ScoopAudio;
                case ToolId.CargoNet:
                case ToolId.NetLauncher:
                    return PlayerPresentationIds.NetFillAudio;
                case ToolId.TubeLance:
                    return PlayerPresentationIds.LanceAudio;
                case ToolId.LaserPointer:
                    return PlayerPresentationIds.PointerAudio;
                default:
                    return PlayerPresentationIds.VacuumAudio;
            }
        }

        private static string GetVisualEffect(ToolDefinition definition)
        {
            switch (definition.CollectionModel)
            {
                case ToolCollectionModel.ThrownNet:
                case ToolCollectionModel.LaunchedNet:
                    return PlayerPresentationIds.NetVfx;
                case ToolCollectionModel.DroneDesignation:
                    return PlayerPresentationIds.PointerVfx;
                case ToolCollectionModel.ManualGrab:
                    return PlayerPresentationIds.ImpactVfx;
                default:
                    return PlayerPresentationIds.ScoopVfx;
            }
        }
    }
}
