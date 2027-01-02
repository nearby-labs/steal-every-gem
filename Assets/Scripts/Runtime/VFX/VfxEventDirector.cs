#nullable enable

using System;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Services;
using StealEveryGem.Core.Time;
using StealEveryGem.Data;
using UnityEngine;

namespace StealEveryGem.VFX
{
    /// <summary>
    /// Presentation-only simulation event translator. It owns no gameplay rules: authoritative events are converted
    /// into bounded visual commands, deterministic stream lifetimes, and additive camera impulses.
    /// </summary>
    public sealed class VfxEventDirector : IInitializableService, ITickableService, IShutdownService, IVfxCommandSource
    {
        private struct ActiveStream
        {
            public bool Active;
            public int Id;
            public double EndTime;
            public Vector3 Destination;
            public Color32 Tint;
            public long GemCount;
            public int Seed;
        }

        private readonly VfxTuning _tuning;
        private readonly IVfxSpatialBinding _spatialBinding;
        private readonly GemCatalog? _gemCatalog;
        private readonly ToolCatalog? _toolCatalog;
        private readonly ActiveStream[] _streams;
        private EventSubscription[] _subscriptions = Array.Empty<EventSubscription>();
        private IGameClock? _clock;
        private double _scaledTime;
        private double _unscaledTime;
        private int _nextStreamId = 1;

        public VfxEventDirector(VfxTuning tuning, IVfxSpatialBinding spatialBinding, GemCatalog? gemCatalog = null, ToolCatalog? toolCatalog = null)
        {
            _tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
            _spatialBinding = spatialBinding ?? throw new ArgumentNullException(nameof(spatialBinding));
            _gemCatalog = gemCatalog;
            _toolCatalog = toolCatalog;
            Commands = new VfxCommandBuffer(Math.Max(1, tuning.CommandBufferCapacity));
            CameraImpulses = new CameraImpulseController(tuning);
            _streams = new ActiveStream[Math.Max(1, tuning.MaxConcurrentStreams)];
        }

        public VfxCommandBuffer Commands { get; }

        public CameraImpulseController CameraImpulses { get; }

        public int PendingCommandCount => Commands.Count;

        public int ActiveStreamCount { get; private set; }

        public long TranslatedEventCount { get; private set; }

        public long DroppedStreamCount { get; private set; }

        public long TranslationErrorCount { get; private set; }

        public string LastTranslationError { get; private set; } = string.Empty;

        public double CurrentScaledTime => _clock != null ? _clock.ScaledTime : _scaledTime;

        public double CurrentUnscaledTime => _clock != null ? _clock.UnscaledTime : _unscaledTime;

        public void Initialize(GameRuntimeContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            ShutdownSubscriptions();
            _clock = context.Clock;
            _scaledTime = context.Clock.ScaledTime;
            _unscaledTime = context.Clock.UnscaledTime;
            _subscriptions = new[]
            {
                context.Events.Subscribe<VisualEffectRequestedEvent>(HandleVisualEffectRequested),
                context.Events.Subscribe<GemCollectionStreamRequestedEvent>(HandleCollectionStreamRequested),
                context.Events.Subscribe<CameraImpulseRequestedEvent>(HandleCameraImpulseRequested),
                context.Events.Subscribe<GemsExcavatedEvent>(HandleGemsExcavated),
                context.Events.Subscribe<GemLayerExposedEvent>(HandleGemLayerExposed),
                context.Events.Subscribe<ChamberEmptiedEvent>(HandleChamberEmptied),
                context.Events.Subscribe<HatchOpenedEvent>(HandleHatchOpened),
                context.Events.Subscribe<MachineStateChangedEvent>(HandleMachineStateChanged),
                context.Events.Subscribe<MachineProcessedGemsEvent>(HandleMachineProcessedGems),
                context.Events.Subscribe<BagFilledEvent>(HandleBagFilled),
                context.Events.Subscribe<BagEmptiedEvent>(HandleBagEmptied),
                context.Events.Subscribe<GemsFencedEvent>(HandleGemsFenced),
                context.Events.Subscribe<PurchaseCompletedEvent>(HandlePurchaseCompleted),
                context.Events.Subscribe<RareGemCollectedEvent>(HandleRareGemCollected),
                context.Events.Subscribe<GeodeCrackedEvent>(HandleGeodeCracked),
                context.Events.Subscribe<FacetCutCompletedEvent>(HandleFacetCutCompleted),
                context.Events.Subscribe<AchievementUnlockedEvent>(HandleAchievementUnlocked),
                context.Events.Subscribe<ActiveToolChangedEvent>(HandleActiveToolChanged)
            };
        }

        public void Tick(GameTick tick)
        {
            _scaledTime = tick.ScaledTime;
            _unscaledTime = tick.UnscaledTime;
            CompleteDueStreams(tick.ScaledTime);
        }

        public void Shutdown()
        {
            ShutdownSubscriptions();
            Commands.Clear();
            CameraImpulses.Clear();
            Array.Clear(_streams, 0, _streams.Length);
            ActiveStreamCount = 0;
            _clock = null;
        }

        public bool TryDequeueCommand(out VfxCommand command)
        {
            return Commands.TryDequeue(out command);
        }

        private void HandleVisualEffectRequested(VisualEffectRequestedEvent eventData)
        {
            try
            {
                TranslateVisualEffect(eventData);
            }
            catch (Exception ex)
            {
                RecordTranslationError(ex);
            }
        }

        private void HandleCollectionStreamRequested(GemCollectionStreamRequestedEvent eventData)
        {
            try
            {
                TranslateCollectionStream(eventData);
            }
            catch (Exception ex)
            {
                RecordTranslationError(ex);
            }
        }

        private void HandleCameraImpulseRequested(CameraImpulseRequestedEvent eventData)
        {
            try
            {
                TranslateCameraImpulse(eventData);
            }
            catch (Exception ex)
            {
                RecordTranslationError(ex);
            }
        }

        private void HandleGemsExcavated(GemsExcavatedEvent eventData)
        {
            try
            {
                TranslateGemsExcavated(eventData);
            }
            catch (Exception ex)
            {
                RecordTranslationError(ex);
            }
        }

        private void HandleGemLayerExposed(GemLayerExposedEvent eventData)
        {
            try
            {
                TranslateGemLayerExposed(eventData);
            }
            catch (Exception ex)
            {
                RecordTranslationError(ex);
            }
        }

        private void HandleChamberEmptied(ChamberEmptiedEvent eventData)
        {
            try
            {
                TranslateChamberEmptied(eventData);
            }
            catch (Exception ex)
            {
                RecordTranslationError(ex);
            }
        }

        private void HandleHatchOpened(HatchOpenedEvent eventData)
        {
            try
            {
                TranslateHatchOpened(eventData);
            }
            catch (Exception ex)
            {
                RecordTranslationError(ex);
            }
        }

        private void HandleMachineStateChanged(MachineStateChangedEvent eventData)
        {
            try
            {
                TranslateMachineStateChanged(eventData);
            }
            catch (Exception ex)
            {
                RecordTranslationError(ex);
            }
        }

        private void HandleMachineProcessedGems(MachineProcessedGemsEvent eventData)
        {
            try
            {
                TranslateMachineProcessedGems(eventData);
            }
            catch (Exception ex)
            {
                RecordTranslationError(ex);
            }
        }

        private void HandleBagFilled(BagFilledEvent eventData)
        {
            try
            {
                TranslateBagFilled(eventData);
            }
            catch (Exception ex)
            {
                RecordTranslationError(ex);
            }
        }

        private void HandleBagEmptied(BagEmptiedEvent eventData)
        {
            try
            {
                TranslateBagEmptied(eventData);
            }
            catch (Exception ex)
            {
                RecordTranslationError(ex);
            }
        }

        private void HandleGemsFenced(GemsFencedEvent eventData)
        {
            try
            {
                TranslateGemsFenced(eventData);
            }
            catch (Exception ex)
            {
                RecordTranslationError(ex);
            }
        }

        private void HandlePurchaseCompleted(PurchaseCompletedEvent eventData)
        {
            try
            {
                TranslatePurchaseCompleted(eventData);
            }
            catch (Exception ex)
            {
                RecordTranslationError(ex);
            }
        }

        private void HandleRareGemCollected(RareGemCollectedEvent eventData)
        {
            try
            {
                TranslateRareGemCollected(eventData);
            }
            catch (Exception ex)
            {
                RecordTranslationError(ex);
            }
        }

        private void HandleGeodeCracked(GeodeCrackedEvent eventData)
        {
            try
            {
                TranslateGeodeCracked(eventData);
            }
            catch (Exception ex)
            {
                RecordTranslationError(ex);
            }
        }

        private void HandleFacetCutCompleted(FacetCutCompletedEvent eventData)
        {
            try
            {
                TranslateFacetCutCompleted(eventData);
            }
            catch (Exception ex)
            {
                RecordTranslationError(ex);
            }
        }

        private void HandleAchievementUnlocked(AchievementUnlockedEvent eventData)
        {
            try
            {
                TranslateAchievementUnlocked(eventData);
            }
            catch (Exception ex)
            {
                RecordTranslationError(ex);
            }
        }

        private void HandleActiveToolChanged(ActiveToolChangedEvent eventData)
        {
            try
            {
                TranslateActiveToolChanged(eventData);
            }
            catch (Exception ex)
            {
                RecordTranslationError(ex);
            }
        }

        private void TranslateVisualEffect(VisualEffectRequestedEvent eventData)
        {
            TranslatedEventCount++;
            string effectId = eventData.EffectId ?? string.Empty;
            int effectKey = VfxEffectIds.StableTextHash32(effectId);
            int seed = VfxMath.NonZeroSeed(eventData.DeterministicSeed == 0 ? effectKey : eventData.DeterministicSeed);
            Vector3 position = VfxMath.Sanitize(eventData.Position, Vector3.zero);
            Vector3 normal = VfxMath.SanitizeNormal(eventData.Normal);
            float scale = _tuning.ClampScale(eventData.Scale);
            float intensity = _tuning.ClampIntensity(eventData.Intensity);

            if (string.Equals(effectId, VfxEffectIds.ExcavationCrater, StringComparison.Ordinal))
            {
                VfxCommand crater = VfxCommand.CraterPulse(position, normal, scale, intensity, eventData.Tint, seed);
                crater.EffectKey = effectKey;
                Commands.TryEnqueue(crater);
                return;
            }

            if (string.Equals(effectId, VfxEffectIds.LayerTransition, StringComparison.Ordinal))
            {
                VfxCommand layer = VfxCommand.LayerSpectacle(ChamberId.None, GemId.None, position, scale, eventData.Tint, seed, TickIndex);
                layer.EffectKey = effectKey;
                Commands.TryEnqueue(layer);
                return;
            }

            if (string.Equals(effectId, VfxEffectIds.HatchReveal, StringComparison.Ordinal))
            {
                VfxCommand hatch = VfxCommand.HatchReveal(ChamberId.None, ChamberId.None, position, scale, seed, TickIndex);
                hatch.EffectKey = effectKey;
                Commands.TryEnqueue(hatch);
                return;
            }

            VfxBurstKind burstKind = BurstKindForEffectId(effectId);
            VfxCommand command = VfxCommand.SpawnBurst(burstKind, position, normal, scale, intensity, eventData.Tint, 0L, seed);
            command.EffectKey = effectKey;
            Commands.TryEnqueue(command);
        }

        private void TranslateCollectionStream(GemCollectionStreamRequestedEvent eventData)
        {
            TranslatedEventCount++;
            if (eventData.GemCount <= 0L)
            {
                return;
            }

            float duration = eventData.DurationSeconds;
            if (!VfxMath.IsFinite(duration) || duration <= 0.0f)
            {
                duration = EstimateStreamDuration(eventData.GemCount);
            }

            int seed = VfxMath.NonZeroSeed(eventData.DeterministicSeed == 0
                ? SeedFromPositions(eventData.SourcePosition, eventData.DestinationPosition, eventData.GemCount)
                : eventData.DeterministicSeed);
            Color32 tint = ChamberTint(eventData.Chamber);
            float intensity = _tuning.ClampIntensity(VfxMath.CountToIntensity(eventData.GemCount, _tuning.CountIntensityReference));
            TryStartStream(
                StreamStyleForTool(eventData.Tool),
                eventData.Chamber,
                eventData.Tool,
                VfxMath.Sanitize(eventData.SourcePosition, Vector3.zero),
                VfxMath.Sanitize(eventData.DestinationPosition, Vector3.zero),
                eventData.GemCount,
                duration,
                intensity,
                tint,
                seed);
        }

        private void TranslateCameraImpulse(CameraImpulseRequestedEvent eventData)
        {
            TranslatedEventCount++;
            VfxCameraImpulseKind kind = CameraImpulseKindForId(eventData.ImpulseId ?? string.Empty);
            int seed = VfxEffectIds.StableTextHash32(eventData.ImpulseId ?? string.Empty) ^ (int)(TickIndex & 0x7FFFFFFFL);
            CameraImpulses.Enqueue(kind, eventData.Strength, eventData.DurationSeconds, seed, CurrentUnscaledTime);
        }

        private void TranslateGemsExcavated(GemsExcavatedEvent eventData)
        {
            TranslatedEventCount++;
            if (!_tuning.EmitExcavationBursts)
            {
                return;
            }

            GemExcavationRequest request = eventData.Request;
            GemExcavationResult result = eventData.Result;
            if (request == null || result == null)
            {
                return;
            }

            Vector3 normal;
            Vector3 position = ResolveChunk(request.Center, out normal);
            long count = Math.Max(0L, result.ExtractedTotal);
            GemId tintGem = FirstExtractedGem(result, request.PreferredGem);
            Color32 tint = GemTint(tintGem, request.Center.Chamber);
            float intensity = _tuning.ClampIntensity(VfxMath.CountToIntensity(Math.Max(1L, count), _tuning.CountIntensityReference));
            float radius = _tuning.ClampScale(Math.Max(0.2f, request.Radius));
            int seed = SeedForChunk(request.Center, count, (int)request.Tool);

            Commands.TryEnqueue(VfxCommand.CraterPulse(position, normal, radius, intensity, tint, seed));
            VfxBurstKind burstKind = BurstKindForTool(request.Tool);
            Commands.TryEnqueue(VfxCommand.SpawnBurst(burstKind, position, normal, radius, intensity, tint, count, seed));
        }

        private void TranslateGemLayerExposed(GemLayerExposedEvent eventData)
        {
            TranslatedEventCount++;
            Vector3 normal;
            Vector3 position = ResolveLayerCenter(eventData.Chamber, eventData.LayerIndex, out normal);
            Color32 tint = GemTint(eventData.Gem, eventData.Chamber);
            int seed = Combine((int)eventData.Chamber * 131 + eventData.LayerIndex * 17, eventData.TickIndex);
            float scale = _tuning.LayerSpectacleScale + eventData.LayerIndex * 0.8f;
            Commands.TryEnqueue(VfxCommand.LayerSpectacle(eventData.Chamber, eventData.Gem, position, scale, tint, seed, eventData.TickIndex));
            CameraImpulses.Enqueue(VfxCameraImpulseKind.LayerThump, 0.62f + eventData.LayerIndex * 0.05f, 0.72f, seed, CurrentUnscaledTime);
            CameraImpulses.Enqueue(VfxCameraImpulseKind.FovSurge, 0.32f, 1.1f, seed + 1, CurrentUnscaledTime);
        }

        private void TranslateChamberEmptied(ChamberEmptiedEvent eventData)
        {
            TranslatedEventCount++;
            Vector3 normal;
            Vector3 position = ResolveChamberLandmark(eventData.Chamber, VfxChamberLandmark.Center, out normal);
            int seed = Combine((int)eventData.Chamber * 733, eventData.TickIndex);
            Color32 tint = ChamberTint(eventData.Chamber);
            Commands.TryEnqueue(VfxCommand.SpawnBurst(
                VfxBurstKind.Sparkle,
                position,
                normal,
                _tuning.LayerSpectacleScale * 0.55f,
                1.0f,
                tint,
                0L,
                seed,
                VfxCommandPriority.High));
            CameraImpulses.Enqueue(VfxCameraImpulseKind.HitStop, 0.32f, 0.24f, seed, CurrentUnscaledTime);
            CameraImpulses.Enqueue(VfxCameraImpulseKind.FovPunch, 0.28f, 0.8f, seed + 1, CurrentUnscaledTime);
        }

        private void TranslateHatchOpened(HatchOpenedEvent eventData)
        {
            TranslatedEventCount++;
            Vector3 normal;
            Vector3 position = ResolveChamberLandmark(eventData.Chamber, VfxChamberLandmark.Hatch, out normal);
            int seed = Combine((int)eventData.Chamber * 991 + (int)eventData.DestinationChamber * 37, eventData.TickIndex);
            Commands.TryEnqueue(VfxCommand.HatchReveal(
                eventData.Chamber,
                eventData.DestinationChamber,
                position,
                _tuning.HatchRevealScale,
                seed,
                eventData.TickIndex));
            CameraImpulses.Enqueue(VfxCameraImpulseKind.HatchSlam, 1.0f, 0.78f, seed, CurrentUnscaledTime);
            CameraImpulses.Enqueue(VfxCameraImpulseKind.HitStop, 0.52f, 0.28f, seed + 1, CurrentUnscaledTime);
            CameraImpulses.Enqueue(VfxCameraImpulseKind.FovSurge, 0.68f, 1.55f, seed + 2, CurrentUnscaledTime);
        }

        private void TranslateMachineStateChanged(MachineStateChangedEvent eventData)
        {
            TranslatedEventCount++;
            MachineStateSnapshot? after = eventData.After;
            if (after == null)
            {
                return;
            }

            Vector3 normal;
            Vector3 position = ResolveMachine(after.Id, out normal);
            float intensity = after.OperationalState == MachineOperationalState.Active ? 0.85f : 0.48f;
            int seed = Combine((int)after.Id.Kind * 389 + after.Id.Index * 31 + (int)after.Id.Chamber, after.QueuedGemCount);
            Commands.TryEnqueue(VfxCommand.MachineStateChanged(after.Id, after.OperationalState, position, normal, intensity, seed, TickIndex));
        }

        private void TranslateMachineProcessedGems(MachineProcessedGemsEvent eventData)
        {
            TranslatedEventCount++;
            long count = SumPositive(eventData.Processed);
            if (count <= 0L)
            {
                return;
            }

            Vector3 normal;
            Vector3 position = ResolveMachine(eventData.Machine, out normal);
            GemId firstGem = eventData.Processed != null && eventData.Processed.Length > 0 ? eventData.Processed[0].Gem : GemId.None;
            Color32 tint = GemTint(firstGem, eventData.Machine.Chamber);
            float intensity = _tuning.ClampIntensity(VfxMath.CountToIntensity(count, _tuning.CountIntensityReference));
            int seed = Combine((int)eventData.Machine.Kind * 419 + eventData.Machine.Index * 37, eventData.TickIndex);
            Commands.TryEnqueue(VfxCommand.MachineProcessed(eventData.Machine, position, normal, count, intensity, tint, seed, eventData.TickIndex));

            if (!_tuning.EmitMachineTransferStreams || !ShouldEmitTransferStream(eventData.Machine.Kind))
            {
                return;
            }

            Vector3 fenceNormal;
            Vector3 destination = ResolveChamberLandmark(eventData.Machine.Chamber, VfxChamberLandmark.Fence, out fenceNormal);
            VfxStreamStyle style = eventData.Machine.Kind == MachineKind.TransportDrone ? VfxStreamStyle.DroneSwarm : VfxStreamStyle.MachinePneumatic;
            TryStartStream(style, eventData.Machine.Chamber, ToolId.None, position, destination, count, EstimateStreamDuration(count), intensity, tint, seed + 11);
        }

        private void TranslateBagFilled(BagFilledEvent eventData)
        {
            TranslatedEventCount++;
            Vector3 forward;
            Vector3 position = ResolvePlayerAnchor(eventData.PlayerIndex, VfxPlayerAnchorKind.Bag, out forward);
            int seed = Combine(eventData.PlayerIndex * 17, eventData.Capacity);
            Commands.TryEnqueue(VfxCommand.SpawnBurst(VfxBurstKind.Sparkle, position, -forward, 0.55f, 0.35f, new Color32(255, 226, 120, 255), eventData.Capacity, seed));
            CameraImpulses.Enqueue(VfxCameraImpulseKind.BagFullNudge, 0.22f, 0.32f, seed, CurrentUnscaledTime);
        }

        private void TranslateBagEmptied(BagEmptiedEvent eventData)
        {
            TranslatedEventCount++;
            if (eventData.Reason == BagChangeReason.FenceWithdrawal)
            {
                return;
            }

            long count = SumPositive(eventData.RemovedContents);
            if (count <= 0L)
            {
                return;
            }

            GemId firstGem = eventData.RemovedContents != null && eventData.RemovedContents.Length > 0 ? eventData.RemovedContents[0].Gem : GemId.None;
            Vector3 forward;
            Vector3 position = ResolvePlayerAnchor(eventData.PlayerIndex, VfxPlayerAnchorKind.Bag, out forward);
            int seed = Combine(eventData.PlayerIndex * 29 + (int)eventData.Reason, count);
            float intensity = _tuning.ClampIntensity(VfxMath.CountToIntensity(count, _tuning.CountIntensityReference));
            Commands.TryEnqueue(VfxCommand.SpawnBurst(VfxBurstKind.GemClatter, position, -forward, 0.65f, intensity, GemTint(firstGem, ChamberId.Vault), count, seed));
        }

        private void TranslateGemsFenced(GemsFencedEvent eventData)
        {
            TranslatedEventCount++;
            SaleResult? result = eventData.Result;
            if (result == null || !result.Completed || result.Quote == null || result.Quote.TotalGemCount <= 0L)
            {
                return;
            }

            GemId firstGem = GemId.None;
            if (result.Quote.Lines.Count > 0)
            {
                firstGem = result.Quote.Lines[0].Gems.Gem;
            }

            ChamberId chamber = ChamberForGem(firstGem);
            Vector3 normal;
            Vector3 position = ResolveChamberLandmark(chamber, VfxChamberLandmark.Fence, out normal);
            long count = result.Quote.TotalGemCount;
            float intensity = _tuning.ClampIntensity(VfxMath.CountToIntensity(count, _tuning.CountIntensityReference));
            int seed = Combine(result.PlayerIndex * 97, count);
            Color32 tint = GemTint(firstGem, chamber);
            Commands.TryEnqueue(VfxCommand.SpawnBurst(VfxBurstKind.SalePour, position, normal, 1.4f, intensity, tint, count, seed, VfxCommandPriority.High));
            CameraImpulses.Enqueue(VfxCameraImpulseKind.SaleKick, _tuning.SalePourCameraStrength + intensity * 0.18f, 0.45f, seed, CurrentUnscaledTime);
        }

        private void TranslatePurchaseCompleted(PurchaseCompletedEvent eventData)
        {
            TranslatedEventCount++;
            PurchaseResult? result = eventData.Result;
            if (result == null || !result.Completed)
            {
                return;
            }

            Vector3 normal;
            Vector3 position = ResolveChamberLandmark(ChamberId.Vault, VfxChamberLandmark.BlackMarket, out normal);
            int seed = VfxEffectIds.StableTextHash32(result.OfferId) + eventData.PlayerIndex * 37;
            Commands.TryEnqueue(VfxCommand.SpawnBurst(VfxBurstKind.PurchaseFlash, position, normal, 0.9f, 0.55f, new Color32(255, 208, 88, 255), 0L, seed));
            CameraImpulses.Enqueue(VfxCameraImpulseKind.FovPunch, 0.12f, 0.35f, seed, CurrentUnscaledTime);
        }

        private void TranslateRareGemCollected(RareGemCollectedEvent eventData)
        {
            TranslatedEventCount++;
            Vector3 normal;
            Vector3 position = ResolveChunk(eventData.SourceCoordinate, out normal);
            int seed = VfxEffectIds.StableTextHash32(eventData.RareGemId) + eventData.PlayerIndex * 41;
            Commands.TryEnqueue(VfxCommand.SpawnBurst(
                VfxBurstKind.RareGemReveal,
                position,
                normal,
                1.2f,
                1.0f,
                new Color32(255, 246, 184, 255),
                1L,
                seed,
                VfxCommandPriority.High));
            CameraImpulses.Enqueue(VfxCameraImpulseKind.HitStop, 0.34f, 0.22f, seed, CurrentUnscaledTime);
            CameraImpulses.Enqueue(VfxCameraImpulseKind.FovPunch, 0.22f, 0.5f, seed + 1, CurrentUnscaledTime);
        }

        private void TranslateGeodeCracked(GeodeCrackedEvent eventData)
        {
            TranslatedEventCount++;
            Vector3 normal;
            Vector3 position = ResolveChunk(eventData.SourceCoordinate, out normal);
            int seed = Combine(eventData.PlayerIndex * 73, eventData.TotalGeodesCracked);
            float intensity = _tuning.ClampIntensity(0.35f + eventData.CaratMilliUnitsAwarded / 4000.0f);
            Commands.TryEnqueue(VfxCommand.SpawnBurst(VfxBurstKind.GeodeCrack, position, normal, 0.9f, intensity, new Color32(91, 232, 220, 255), 1L, seed, VfxCommandPriority.High));
            CameraImpulses.Enqueue(VfxCameraImpulseKind.ShakeSmall, 0.18f, 0.28f, seed, CurrentUnscaledTime);
        }

        private void TranslateFacetCutCompleted(FacetCutCompletedEvent eventData)
        {
            TranslatedEventCount++;
            Vector3 normal;
            Vector3 position = ResolveChamberLandmark(ChamberId.Vault, VfxChamberLandmark.FacetsBoard, out normal);
            int seed = VfxEffectIds.StableTextHash32(eventData.StoneId) + eventData.CompletedCuts * 19;
            float intensity = eventData.StoneComplete ? 0.95f : 0.42f;
            Commands.TryEnqueue(VfxCommand.SpawnBurst(VfxBurstKind.FacetGlint, position, normal, eventData.StoneComplete ? 1.5f : 0.8f, intensity, new Color32(178, 244, 255, 255), 0L, seed));
        }

        private void TranslateAchievementUnlocked(AchievementUnlockedEvent eventData)
        {
            TranslatedEventCount++;
            if (!eventData.Snapshot.IsUnlocked)
            {
                return;
            }

            Vector3 forward;
            Vector3 position = ResolvePlayerAnchor(0, VfxPlayerAnchorKind.Camera, out forward) + forward * 1.4f;
            int seed = VfxEffectIds.StableTextHash32(eventData.Snapshot.AchievementId);
            Commands.TryEnqueue(VfxCommand.SpawnBurst(VfxBurstKind.Sparkle, position, -forward, 0.45f, 0.24f, new Color32(255, 238, 166, 255), 0L, seed, VfxCommandPriority.Low));
        }

        private void TranslateActiveToolChanged(ActiveToolChangedEvent eventData)
        {
            TranslatedEventCount++;
            if (eventData.ActiveTool == ToolId.None || eventData.ActiveTool == eventData.PreviousTool)
            {
                return;
            }

            Vector3 forward;
            Vector3 position = ResolvePlayerAnchor(eventData.PlayerIndex, VfxPlayerAnchorKind.ToolTip, out forward);
            int seed = Combine(eventData.PlayerIndex * 13, (int)eventData.ActiveTool);
            Commands.TryEnqueue(VfxCommand.SpawnBurst(VfxBurstKind.ToolSwitchFlash, position, forward, 0.45f, 0.28f, new Color32(196, 226, 255, 255), 0L, seed, VfxCommandPriority.Low));
        }

        private void CompleteDueStreams(double now)
        {
            for (int i = 0; i < _streams.Length; i++)
            {
                if (!_streams[i].Active || now < _streams[i].EndTime)
                {
                    continue;
                }

                ActiveStream stream = _streams[i];
                Commands.TryEnqueue(VfxCommand.EndGemStream(stream.Id, stream.Destination, stream.Tint, stream.GemCount, stream.Seed));
                float intensity = _tuning.ClampIntensity(VfxMath.CountToIntensity(stream.GemCount, _tuning.CountIntensityReference));
                Commands.TryEnqueue(VfxCommand.SpawnBurst(VfxBurstKind.GemClatter, stream.Destination, Vector3.up, 0.7f, intensity, stream.Tint, stream.GemCount, stream.Seed + 101));
                _streams[i] = default;
                ActiveStreamCount--;
            }
        }

        private int TryStartStream(
            VfxStreamStyle style,
            ChamberId chamber,
            ToolId tool,
            Vector3 source,
            Vector3 destination,
            long gemCount,
            float duration,
            float intensity,
            Color32 tint,
            int seed)
        {
            if (gemCount <= 0L)
            {
                return 0;
            }

            int slotIndex = -1;
            for (int i = 0; i < _streams.Length; i++)
            {
                if (!_streams[i].Active)
                {
                    slotIndex = i;
                    break;
                }
            }

            if (slotIndex < 0)
            {
                DroppedStreamCount++;
                return 0;
            }

            int streamId = _nextStreamId++;
            if (_nextStreamId == int.MaxValue)
            {
                _nextStreamId = 1;
            }

            float clampedDuration = Mathf.Clamp(duration, _tuning.StreamMinimumDuration, _tuning.StreamMaximumDuration);
            double endTime = CurrentScaledTime + clampedDuration;
            _streams[slotIndex] = new ActiveStream
            {
                Active = true,
                Id = streamId,
                EndTime = endTime,
                Destination = destination,
                Tint = tint,
                GemCount = gemCount,
                Seed = seed
            };
            ActiveStreamCount++;
            Commands.TryEnqueue(VfxCommand.BeginGemStream(streamId, style, chamber, tool, source, destination, gemCount, clampedDuration, intensity, tint, seed));
            return streamId;
        }

        private float EstimateStreamDuration(long gemCount)
        {
            float intensity = VfxMath.CountToIntensity(gemCount, _tuning.CountIntensityReference, 0.0f, 1.0f);
            return Mathf.Clamp(0.35f + intensity * 1.45f, _tuning.StreamMinimumDuration, _tuning.StreamMaximumDuration);
        }

        private VfxStreamStyle StreamStyleForTool(ToolId tool)
        {
            if (_toolCatalog != null && _toolCatalog.TryGet(tool, out ToolDefinition definition))
            {
                switch (definition.CollectionModel)
                {
                    case ToolCollectionModel.ManualGrab:
                        return VfxStreamStyle.ManualGrab;
                    case ToolCollectionModel.ScoopContainer:
                        return VfxStreamStyle.ScoopArc;
                    case ToolCollectionModel.VacuumStream:
                        return VfxStreamStyle.VacuumRibbon;
                    case ToolCollectionModel.ThrownNet:
                    case ToolCollectionModel.LaunchedNet:
                        return VfxStreamStyle.NetArc;
                    case ToolCollectionModel.IndustrialLance:
                        return VfxStreamStyle.IndustrialColumn;
                    case ToolCollectionModel.DroneDesignation:
                        return VfxStreamStyle.DroneSwarm;
                }
            }

            switch (tool)
            {
                case ToolId.BareHands:
                    return VfxStreamStyle.ManualGrab;
                case ToolId.Bucket:
                case ToolId.Suitcase:
                    return VfxStreamStyle.ScoopArc;
                case ToolId.GemVac:
                case ToolId.BackpackVac:
                    return VfxStreamStyle.VacuumRibbon;
                case ToolId.CargoNet:
                case ToolId.NetLauncher:
                    return VfxStreamStyle.NetArc;
                case ToolId.TubeLance:
                    return VfxStreamStyle.IndustrialColumn;
                case ToolId.LaserPointer:
                    return VfxStreamStyle.DroneSwarm;
                default:
                    return VfxStreamStyle.MachinePneumatic;
            }
        }

        private VfxBurstKind BurstKindForTool(ToolId tool)
        {
            if (_toolCatalog != null && _toolCatalog.TryGet(tool, out ToolDefinition definition))
            {
                switch (definition.CollectionModel)
                {
                    case ToolCollectionModel.VacuumStream:
                    case ToolCollectionModel.IndustrialLance:
                        return VfxBurstKind.Vacuum;
                    case ToolCollectionModel.DroneDesignation:
                        return VfxBurstKind.Sparkle;
                    case ToolCollectionModel.ManualGrab:
                    case ToolCollectionModel.ScoopContainer:
                    case ToolCollectionModel.ThrownNet:
                    case ToolCollectionModel.LaunchedNet:
                    default:
                        return VfxBurstKind.Scoop;
                }
            }

            return tool == ToolId.GemVac || tool == ToolId.BackpackVac || tool == ToolId.TubeLance ? VfxBurstKind.Vacuum : VfxBurstKind.Scoop;
        }

        private static VfxBurstKind BurstKindForEffectId(string effectId)
        {
            if (string.Equals(effectId, VfxEffectIds.ScoopBurst, StringComparison.Ordinal)) return VfxBurstKind.Scoop;
            if (string.Equals(effectId, VfxEffectIds.VacuumBurst, StringComparison.Ordinal)) return VfxBurstKind.Vacuum;
            if (string.Equals(effectId, VfxEffectIds.Sparkle, StringComparison.Ordinal)) return VfxBurstKind.Sparkle;
            if (string.Equals(effectId, VfxEffectIds.GemClatter, StringComparison.Ordinal)) return VfxBurstKind.GemClatter;
            if (string.Equals(effectId, VfxEffectIds.ExcavationDust, StringComparison.Ordinal)) return VfxBurstKind.ExcavationDust;
            if (string.Equals(effectId, VfxEffectIds.SalePour, StringComparison.Ordinal)) return VfxBurstKind.SalePour;
            if (string.Equals(effectId, VfxEffectIds.MachineSparks, StringComparison.Ordinal)) return VfxBurstKind.MachineSparks;
            if (string.Equals(effectId, VfxEffectIds.MachineSteam, StringComparison.Ordinal)) return VfxBurstKind.MachineSteam;
            if (string.Equals(effectId, VfxEffectIds.RareGemReveal, StringComparison.Ordinal)) return VfxBurstKind.RareGemReveal;
            if (string.Equals(effectId, VfxEffectIds.GeodeCrack, StringComparison.Ordinal)) return VfxBurstKind.GeodeCrack;
            if (string.Equals(effectId, VfxEffectIds.FacetGlint, StringComparison.Ordinal)) return VfxBurstKind.FacetGlint;
            if (string.Equals(effectId, VfxEffectIds.PurchaseFlash, StringComparison.Ordinal)) return VfxBurstKind.PurchaseFlash;
            if (string.Equals(effectId, VfxEffectIds.ToolSwitchFlash, StringComparison.Ordinal)) return VfxBurstKind.ToolSwitchFlash;
            return VfxBurstKind.Generic;
        }

        private static VfxCameraImpulseKind CameraImpulseKindForId(string impulseId)
        {
            if (string.Equals(impulseId, VfxEffectIds.CameraShakeSmall, StringComparison.Ordinal)) return VfxCameraImpulseKind.ShakeSmall;
            if (string.Equals(impulseId, VfxEffectIds.CameraShakeLarge, StringComparison.Ordinal)) return VfxCameraImpulseKind.ShakeLarge;
            if (string.Equals(impulseId, VfxEffectIds.CameraHitStop, StringComparison.Ordinal)) return VfxCameraImpulseKind.HitStop;
            if (string.Equals(impulseId, VfxEffectIds.CameraFovPunch, StringComparison.Ordinal)) return VfxCameraImpulseKind.FovPunch;
            if (string.Equals(impulseId, VfxEffectIds.CameraFovSurge, StringComparison.Ordinal)) return VfxCameraImpulseKind.FovSurge;
            if (string.Equals(impulseId, VfxEffectIds.CameraLayerThump, StringComparison.Ordinal)) return VfxCameraImpulseKind.LayerThump;
            if (string.Equals(impulseId, VfxEffectIds.CameraHatchSlam, StringComparison.Ordinal)) return VfxCameraImpulseKind.HatchSlam;
            if (string.Equals(impulseId, VfxEffectIds.CameraBagFull, StringComparison.Ordinal)) return VfxCameraImpulseKind.BagFullNudge;
            if (string.Equals(impulseId, VfxEffectIds.CameraSaleKick, StringComparison.Ordinal)) return VfxCameraImpulseKind.SaleKick;
            return VfxCameraImpulseKind.ShakeMedium;
        }

        private Vector3 ResolveChunk(GemChunkCoordinate coordinate, out Vector3 normal)
        {
            try
            {
                if (_spatialBinding.TryResolveChunk(coordinate, out Vector3 position, out normal))
                {
                    return VfxMath.Sanitize(position, Vector3.zero);
                }
            }
            catch (Exception ex)
            {
                RecordTranslationError(ex);
            }

            FallbackVfxSpatialBinding.ResolveChunkFallback(coordinate, out Vector3 fallbackPosition, out normal);
            return fallbackPosition;
        }

        private Vector3 ResolveMachine(MachineInstanceId machine, out Vector3 normal)
        {
            try
            {
                if (_spatialBinding.TryResolveMachine(machine, out Vector3 position, out normal))
                {
                    return VfxMath.Sanitize(position, Vector3.zero);
                }
            }
            catch (Exception ex)
            {
                RecordTranslationError(ex);
            }

            FallbackVfxSpatialBinding.ResolveMachineFallback(machine, out Vector3 fallbackPosition, out normal);
            return fallbackPosition;
        }

        private Vector3 ResolvePlayerAnchor(int playerIndex, VfxPlayerAnchorKind anchor, out Vector3 forward)
        {
            try
            {
                if (_spatialBinding.TryResolvePlayerAnchor(playerIndex, anchor, out Vector3 position, out forward))
                {
                    return VfxMath.Sanitize(position, Vector3.zero);
                }
            }
            catch (Exception ex)
            {
                RecordTranslationError(ex);
            }

            FallbackVfxSpatialBinding.ResolvePlayerAnchorFallback(playerIndex, anchor, out Vector3 fallbackPosition, out forward);
            return fallbackPosition;
        }

        private Vector3 ResolveLayerCenter(ChamberId chamber, int layerIndex, out Vector3 normal)
        {
            try
            {
                if (_spatialBinding.TryResolveLayerCenter(chamber, layerIndex, out Vector3 position, out normal))
                {
                    return VfxMath.Sanitize(position, Vector3.zero);
                }
            }
            catch (Exception ex)
            {
                RecordTranslationError(ex);
            }

            FallbackVfxSpatialBinding.ResolveLayerCenterFallback(chamber, layerIndex, out Vector3 fallbackPosition, out normal);
            return fallbackPosition;
        }

        private Vector3 ResolveChamberLandmark(ChamberId chamber, VfxChamberLandmark landmark, out Vector3 normal)
        {
            try
            {
                if (_spatialBinding.TryResolveChamberLandmark(chamber, landmark, out Vector3 position, out normal))
                {
                    return VfxMath.Sanitize(position, Vector3.zero);
                }
            }
            catch (Exception ex)
            {
                RecordTranslationError(ex);
            }

            FallbackVfxSpatialBinding.ResolveChamberLandmarkFallback(chamber, landmark, out Vector3 fallbackPosition, out normal);
            return fallbackPosition;
        }

        private GemId FirstExtractedGem(GemExcavationResult result, GemId preferred)
        {
            if (preferred != GemId.None)
            {
                return preferred;
            }

            for (int i = 0; i < result.Extracted.Count; i++)
            {
                if (result.Extracted[i].Count > 0L)
                {
                    return result.Extracted[i].Gem;
                }
            }

            return GemId.None;
        }

        private ChamberId ChamberForGem(GemId gem)
        {
            if (gem != GemId.None && _gemCatalog != null && _gemCatalog.TryGet(gem, out GemDefinition definition))
            {
                return definition.Chamber;
            }

            if ((int)gem >= (int)GemId.Peridot)
            {
                return ChamberId.Hoard;
            }

            if ((int)gem >= (int)GemId.Topaz)
            {
                return ChamberId.Strongroom;
            }

            return ChamberId.Vault;
        }

        private Color32 GemTint(GemId gem, ChamberId fallbackChamber)
        {
            if (gem != GemId.None && _gemCatalog != null && _gemCatalog.TryGet(gem, out GemDefinition definition))
            {
                return definition.PrimaryColor;
            }

            return ChamberTint(fallbackChamber);
        }

        private static Color32 ChamberTint(ChamberId chamber)
        {
            switch (chamber)
            {
                case ChamberId.Strongroom:
                    return new Color32(255, 166, 54, 255);
                case ChamberId.Hoard:
                    return new Color32(255, 82, 74, 255);
                case ChamberId.Vault:
                default:
                    return new Color32(67, 149, 255, 255);
            }
        }

        private static bool ShouldEmitTransferStream(MachineKind kind)
        {
            return kind == MachineKind.TubePort || kind == MachineKind.TransportDrone || kind == MachineKind.FloorFence;
        }

        private static long SumPositive(GemStack[]? stacks)
        {
            if (stacks == null)
            {
                return 0L;
            }

            long total = 0L;
            for (int i = 0; i < stacks.Length; i++)
            {
                long count = stacks[i].Count;
                if (count <= 0L)
                {
                    continue;
                }

                total = long.MaxValue - total < count ? long.MaxValue : total + count;
            }

            return total;
        }

        private int SeedForChunk(GemChunkCoordinate coordinate, long count, int tool)
        {
            int seed = coordinate.X * 73856093 ^ coordinate.Y * 19349663 ^ coordinate.Z * 83492791 ^ (int)coordinate.Chamber * 297121507;
            seed = VfxMath.CombineSeed(seed, count);
            seed = VfxMath.CombineSeed(seed, tool);
            return VfxMath.CombineSeed(seed, TickIndex);
        }

        private static int SeedFromPositions(Vector3 source, Vector3 destination, long count)
        {
            int seed = Mathf.RoundToInt(source.x * 31.0f) ^ Mathf.RoundToInt(source.y * 57.0f) ^ Mathf.RoundToInt(source.z * 83.0f);
            seed ^= Mathf.RoundToInt(destination.x * 17.0f) ^ Mathf.RoundToInt(destination.y * 29.0f) ^ Mathf.RoundToInt(destination.z * 43.0f);
            return VfxMath.CombineSeed(seed, count);
        }

        private static int Combine(int seed, long value)
        {
            return VfxMath.CombineSeed(VfxMath.NonZeroSeed(seed), value);
        }

        private long TickIndex => _clock != null ? _clock.TickIndex : 0L;

        private void RecordTranslationError(Exception ex)
        {
            TranslationErrorCount++;
            LastTranslationError = ex.GetType().Name + ": " + ex.Message;
        }

        private void ShutdownSubscriptions()
        {
            for (int i = 0; i < _subscriptions.Length; i++)
            {
                _subscriptions[i].Dispose();
            }

            _subscriptions = Array.Empty<EventSubscription>();
        }
    }
}
