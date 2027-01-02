#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Save;
using StealEveryGem.Core.Services;
using StealEveryGem.Core.Time;
using StealEveryGem.Data;
using StealEveryGem.Player.Input;
using StealEveryGem.Player.Integration;
using StealEveryGem.Player.Interaction;
using StealEveryGem.Player.Movement;
using StealEveryGem.Player.Tools;
using UnityEngine;

namespace StealEveryGem.Player
{
    /// <summary>
    /// Deterministic per-player fixed-step runtime. Scene rigs are replaceable adapters; this service owns motor state,
    /// buffered input consumption, interaction targeting, tool selection, and tool shell execution.
    /// </summary>
    public sealed class PlayerRuntimeService :
        IFixedTickableService,
        IShutdownService,
        IPlayerInteractionService,
        IPlayerToolbeltProvider,
        ISaveSectionSource
    {
        public const string SaveKey = "player.runtime";
        public const int CurrentSaveVersion = 1;

        private readonly IEventBus _events;
        private readonly PlayerMovementTuning _movementTuning;
        private readonly PlayerLookTuning _lookTuning;
        private readonly PlayerToolTuning _toolTuning;
        private readonly ToolCatalog _toolCatalog;
        private readonly IInteractionProbe _interactionProbe;
        private readonly IPlayerToolEnvironment _toolEnvironment;
        private readonly PlayerToolShellSet _toolShells;
        private readonly PlayerState[] _players = new PlayerState[GameplayConstraints.MaxPlayers];
        private readonly IPlayerRigAdapter?[] _rigs = new IPlayerRigAdapter[GameplayConstraints.MaxPlayers];
        private bool _shutdown;

        public PlayerRuntimeService(
            IEventBus events,
            PlayerMovementTuning movementTuning,
            PlayerLookTuning lookTuning,
            PlayerToolTuning toolTuning,
            ToolCatalog toolCatalog,
            IPlayerToolEnvironment toolEnvironment,
            IInteractionProbe? interactionProbe = null)
        {
            _events = events ?? throw new ArgumentNullException(nameof(events));
            _movementTuning = movementTuning ?? throw new ArgumentNullException(nameof(movementTuning));
            _lookTuning = lookTuning ?? throw new ArgumentNullException(nameof(lookTuning));
            _toolTuning = toolTuning ?? throw new ArgumentNullException(nameof(toolTuning));
            _toolCatalog = toolCatalog ?? throw new ArgumentNullException(nameof(toolCatalog));
            _toolEnvironment = toolEnvironment ?? throw new ArgumentNullException(nameof(toolEnvironment));
            if (!_movementTuning.Validate() || !_lookTuning.Validate() || !_toolTuning.Validate())
            {
                throw new InvalidOperationException("Player runtime tuning is invalid.");
            }

            _interactionProbe = interactionProbe ?? new PhysicsInteractionProbe(new LayerMask { value = -1 });
            _toolShells = new PlayerToolShellSet(toolTuning);
        }

        public string SaveSectionKey => SaveKey;

        public int SaveSectionVersion => CurrentSaveVersion;

        public PlayerToolTuning ToolTuning => _toolTuning;

        public void RegisterRig(IPlayerRigAdapter rig)
        {
            if (rig == null)
            {
                throw new ArgumentNullException(nameof(rig));
            }

            ValidatePlayerIndex(rig.PlayerIndex);
            if (_rigs[rig.PlayerIndex] != null && !ReferenceEquals(_rigs[rig.PlayerIndex], rig))
            {
                throw new InvalidOperationException("A different rig is already registered for player " + rig.PlayerIndex + ".");
            }

            PlayerState state = GetOrCreatePlayerState(rig.PlayerIndex);
            _rigs[rig.PlayerIndex] = rig;
            if (!state.HasAuthoritativePosition)
            {
                state.Motor.Position = rig.Body.Position;
                state.HasAuthoritativePosition = true;
            }
            else
            {
                rig.Body.Teleport(state.Motor.Position);
            }

            rig.ApplyLookAngles(state.Motor.YawDegrees, state.Motor.PitchDegrees);
            rig.SetCrouchAmount(state.Motor.CrouchAmount);
        }

        public void UnregisterRig(IPlayerRigAdapter rig)
        {
            if (rig == null)
            {
                return;
            }

            ValidatePlayerIndex(rig.PlayerIndex);
            if (ReferenceEquals(_rigs[rig.PlayerIndex], rig))
            {
                _rigs[rig.PlayerIndex] = null;
            }
        }

        public bool TryGetToolbelt(int playerIndex, out IPlayerToolbelt toolbelt)
        {
            ValidatePlayerIndex(playerIndex);
            PlayerState? state = _players[playerIndex];
            if (state == null)
            {
                toolbelt = null!;
                return false;
            }

            toolbelt = state.Toolbelt;
            return true;
        }

        public IPlayerToolbelt GetOrCreateToolbelt(int playerIndex)
        {
            return GetOrCreatePlayerState(playerIndex).Toolbelt;
        }

        public bool TryGetMotorSnapshot(int playerIndex, out PlayerMotorState snapshot)
        {
            ValidatePlayerIndex(playerIndex);
            PlayerState? state = _players[playerIndex];
            if (state == null)
            {
                snapshot = null!;
                return false;
            }

            snapshot = state.Motor.Clone();
            return true;
        }

        public bool TryGetToolStateSnapshot(int playerIndex, out PlayerToolState snapshot)
        {
            ValidatePlayerIndex(playerIndex);
            PlayerState? state = _players[playerIndex];
            if (state == null)
            {
                snapshot = null!;
                return false;
            }

            snapshot = state.ToolState.Clone();
            return true;
        }

        public bool TryGetCurrentTarget(int playerIndex, out IInteractionTarget? target)
        {
            ValidatePlayerIndex(playerIndex);
            PlayerState? state = _players[playerIndex];
            target = state?.Tracker.CurrentTarget;
            return target != null;
        }

        public InteractionResult TryInteract(int playerIndex)
        {
            ValidatePlayerIndex(playerIndex);
            PlayerState state = GetOrCreatePlayerState(playerIndex);
            return ExecuteInteraction(state);
        }

        public void FixedTick(FixedSimulationStep step)
        {
            if (_shutdown)
            {
                return;
            }

            for (int playerIndex = 0; playerIndex < _rigs.Length; playerIndex++)
            {
                IPlayerRigAdapter? rig = _rigs[playerIndex];
                if (rig == null)
                {
                    continue;
                }

                PlayerState state = GetOrCreatePlayerState(playerIndex);
                ProcessPlayerFixedStep(rig, state, step);
            }
        }

        public void Shutdown()
        {
            _shutdown = true;
            for (int i = 0; i < _rigs.Length; i++)
            {
                _rigs[i] = null;
            }
        }

        public string CaptureSaveSection(ISaveJsonSerializer serializer)
        {
            if (serializer == null)
            {
                throw new ArgumentNullException(nameof(serializer));
            }

            var players = new List<PlayerRuntimeSnapshot>(GameplayConstraints.MaxPlayers);
            for (int i = 0; i < _players.Length; i++)
            {
                PlayerState? state = _players[i];
                if (state == null)
                {
                    continue;
                }

                players.Add(new PlayerRuntimeSnapshot
                {
                    PlayerIndex = i,
                    HasState = state.HasAuthoritativePosition,
                    Motor = state.Motor.Clone(),
                    Toolbelt = state.Toolbelt.CaptureState(),
                    ToolState = state.ToolState.Clone()
                });
            }

            return serializer.Serialize(new PlayerRuntimeServiceSnapshot { Players = players.ToArray() });
        }

        public void RestoreSaveSection(string json, int version, ISaveJsonSerializer serializer)
        {
            if (serializer == null)
            {
                throw new ArgumentNullException(nameof(serializer));
            }

            if (version != CurrentSaveVersion)
            {
                throw new InvalidOperationException("Unsupported player.runtime save version " + version + ".");
            }

            PlayerRuntimeServiceSnapshot snapshot = serializer.Deserialize<PlayerRuntimeServiceSnapshot>(json);
            PlayerRuntimeSnapshot[] players = snapshot?.Players ?? Array.Empty<PlayerRuntimeSnapshot>();
            for (int i = 0; i < players.Length; i++)
            {
                PlayerRuntimeSnapshot playerSnapshot = players[i];
                if (playerSnapshot == null)
                {
                    continue;
                }

                ValidatePlayerIndex(playerSnapshot.PlayerIndex);
                PlayerState state = GetOrCreatePlayerState(playerSnapshot.PlayerIndex);
                state.HasAuthoritativePosition = playerSnapshot.HasState;
                state.Motor.CopyFrom(playerSnapshot.Motor ?? new PlayerMotorState());
                state.Toolbelt.RestoreState(playerSnapshot.Toolbelt ?? new PlayerToolbeltSnapshot
                {
                    PlayerIndex = playerSnapshot.PlayerIndex,
                    ActiveTool = ToolId.BareHands,
                    UnlockedTools = new[] { ToolId.BareHands }
                });
                state.ToolState.CopyFrom(playerSnapshot.ToolState ?? new PlayerToolState());
                state.ToolState.ContinuousEngaged = false;
                state.ToolState.PointerPreviewActive = false;
                state.InputBuffer.Reset();
                state.Tracker.Clear();

                IPlayerRigAdapter? rig = _rigs[playerSnapshot.PlayerIndex];
                if (rig != null)
                {
                    rig.Body.Teleport(state.Motor.Position);
                    rig.ApplyLookAngles(state.Motor.YawDegrees, state.Motor.PitchDegrees);
                    rig.SetCrouchAmount(state.Motor.CrouchAmount);
                }
            }
        }

        private void ProcessPlayerFixedStep(IPlayerRigAdapter rig, PlayerState state, FixedSimulationStep step)
        {
            PlayerInputFrame input = rig.InputEnabled
                ? rig.InputSource.ReadInput(step.StepIndex, step.SimulationTime)
                : PlayerInputFrame.Empty(step.StepIndex, step.SimulationTime);
            state.InputBuffer.Submit(input);

            Vector2 processedMove = PlayerLookProcessor.ProcessMove(input.Move, input.DeviceKind, _lookTuning);
            Vector2 lookDegrees = PlayerLookProcessor.ProcessLookDelta(input.Look, input.DeviceKind, step.DeltaTime, _lookTuning);
            bool jumpPressed = state.InputBuffer.ConsumePress(PlayerInputButtons.Jump, step.SimulationTime);
            var moveCommand = new PlayerMoveCommand(
                processedMove,
                lookDegrees,
                jumpPressed,
                state.InputBuffer.IsHeld(PlayerInputButtons.Jump),
                state.InputBuffer.IsHeld(PlayerInputButtons.Sprint),
                state.InputBuffer.IsHeld(PlayerInputButtons.Crouch),
                step.StepIndex,
                _lookTuning.PitchLimitDegrees);

            PlayerMotorStepResult motorResult = FirstPersonMotor.Step(state.Motor, moveCommand, _movementTuning, step.DeltaTime);
            PlayerCollisionFlags collisionFlags = rig.Body.Move(motorResult.Displacement);
            float landingImpact = FirstPersonMotor.CompleteStep(
                state.Motor,
                collisionFlags,
                rig.Body.IsGrounded,
                rig.Body.Position,
                _movementTuning,
                step.StepIndex);
            rig.ApplyLookAngles(state.Motor.YawDegrees, state.Motor.PitchDegrees);
            rig.SetCrouchAmount(state.Motor.CrouchAmount);
            Vector3 planarVelocity = state.Motor.Velocity;
            planarVelocity.y = 0.0f;
            rig.SetPresentationMotion(processedMove, lookDegrees, planarVelocity.magnitude, state.Motor.IsGrounded, state.Motor.CrouchAmount);
            PublishMovementFeedback(state, motorResult, landingImpact, step);

            ProcessToolSwitching(rig, state, step);
            UpdateInteractionTarget(rig, state, step);
            bool primaryConsumedByContext = ProcessContextInteraction(state, step);
            ProcessActiveTool(rig, state, step, primaryConsumedByContext);
        }

        private void ProcessToolSwitching(IPlayerRigAdapter rig, PlayerState state, FixedSimulationStep step)
        {
            int requestedSlot = -1;
            if (state.InputBuffer.TryConsumeAny(PlayerInputButtons.ToolSlotMask, step.SimulationTime, out PlayerInputButtons slotButton) &&
                PlayerInputButtonUtility.TryGetToolSlotIndex(slotButton, out int slotIndex))
            {
                requestedSlot = slotIndex;
            }

            bool next = state.InputBuffer.ConsumePress(PlayerInputButtons.NextTool, step.SimulationTime);
            bool previous = state.InputBuffer.ConsumePress(PlayerInputButtons.PreviousTool, step.SimulationTime);
            if (requestedSlot >= 0)
            {
                TrySelectCanonicalSlot(rig, state, step, requestedSlot);
            }
            else if (next && !previous)
            {
                TrySelectRelativeTool(rig, state, step, 1);
            }
            else if (previous && !next)
            {
                TrySelectRelativeTool(rig, state, step, -1);
            }
        }

        private bool TrySelectCanonicalSlot(IPlayerRigAdapter rig, PlayerState state, FixedSimulationStep step, int slot)
        {
            if (slot < 0 || slot >= ToolCatalog.CanonicalToolCount)
            {
                return false;
            }

            return TrySelectTool(rig, state, step, ToolCatalog.GetCanonicalToolId(slot));
        }

        private bool TrySelectRelativeTool(IPlayerRigAdapter rig, PlayerState state, FixedSimulationStep step, int direction)
        {
            if (!state.Toolbelt.TryGetCanonicalSlot(state.Toolbelt.ActiveTool, out int currentSlot))
            {
                currentSlot = 0;
            }

            for (int stepCount = 1; stepCount <= ToolCatalog.CanonicalToolCount; stepCount++)
            {
                int slot = (currentSlot + direction * stepCount) % ToolCatalog.CanonicalToolCount;
                if (slot < 0)
                {
                    slot += ToolCatalog.CanonicalToolCount;
                }

                ToolId candidate = ToolCatalog.GetCanonicalToolId(slot);
                if (state.Toolbelt.IsToolUnlocked(candidate))
                {
                    return TrySelectTool(rig, state, step, candidate);
                }
            }

            return false;
        }

        private bool TrySelectTool(IPlayerRigAdapter rig, PlayerState state, FixedSimulationStep step, ToolId candidate)
        {
            ToolId previous = state.Toolbelt.ActiveTool;
            if (candidate == previous || !state.Toolbelt.IsToolUnlocked(candidate))
            {
                return false;
            }

            if (!_toolCatalog.TryGet(previous, out ToolDefinition previousDefinition) || !_toolCatalog.TryGet(candidate, out ToolDefinition candidateDefinition))
            {
                return false;
            }

            PlayerToolFrame previousFrame = BuildToolFrame(rig, state, previousDefinition, step, false, false, false);
            _toolShells.Get(previous).OnDeselected(state.ToolState, previousFrame, _toolEnvironment);
            if (!state.Toolbelt.TrySelectTool(candidate))
            {
                return false;
            }

            PlayerToolFrame selectedFrame = BuildToolFrame(rig, state, candidateDefinition, step, false, false, false);
            _toolShells.Get(candidate).OnSelected(state.ToolState, selectedFrame, _toolEnvironment);
            return true;
        }

        private void UpdateInteractionTarget(IPlayerRigAdapter rig, PlayerState state, FixedSimulationStep step)
        {
            ToolDefinition? definition = GetActiveToolDefinition(state);
            float toolRange = definition != null
                ? PlayerToolShellUtility.GetRange(definition, _toolEnvironment, state.PlayerIndex)
                : _toolTuning.BaseInteractionDistance;
            float scanDistance = Mathf.Max(_toolTuning.BaseInteractionDistance, toolRange);
            var scanRequest = new InteractionScanRequest(
                state.PlayerIndex,
                rig.EyePosition,
                rig.EyeForward,
                scanDistance,
                state.Toolbelt.ActiveTool,
                step.StepIndex);
            InteractionScanResult scan = _interactionProbe.Scan(scanRequest);
            state.LastScan = scan;
            bool changed = state.Tracker.Update(
                scan,
                state.Toolbelt.ActiveTool,
                step.SimulationTime,
                _toolTuning.TargetGraceSeconds,
                out string previousTargetId);
            if (changed)
            {
                _events.Publish(new InteractionTargetChangedEvent(
                    state.PlayerIndex,
                    previousTargetId,
                    state.Tracker.CurrentTargetId));
            }
        }

        private bool ProcessContextInteraction(PlayerState state, FixedSimulationStep step)
        {
            bool interactPressed = state.InputBuffer.ConsumePress(PlayerInputButtons.Interact, step.SimulationTime);
            IInteractionTarget? target = state.Tracker.CurrentTarget;
            bool contextualTarget = target != null && target.Kind != InteractionKind.GemExcavation;
            if (!contextualTarget)
            {
                return false;
            }

            bool primaryPressed = state.InputBuffer.ConsumePress(PlayerInputButtons.Primary, step.SimulationTime);
            if (!interactPressed && !primaryPressed)
            {
                return false;
            }

            ExecuteInteraction(state);
            return true;
        }

        private InteractionResult ExecuteInteraction(PlayerState state)
        {
            InteractionResult result = state.Tracker.Interact();
            if (!result.Performed && !result.ConsumedInput)
            {
                return result;
            }

            string targetId = state.Tracker.CurrentTargetId;
            _events.Publish(new InteractionPerformedEvent(state.PlayerIndex, targetId, result));
            if (!string.IsNullOrEmpty(result.FeedbackText) && state.Tracker.HasContext)
            {
                PlayerInteractionContext context = state.Tracker.CurrentContext;
                _events.Publish(new FloatingTextRequestedEvent(
                    result.FeedbackText,
                    context.HitPoint,
                    result.Performed ? new Color32(210, 255, 185, 255) : new Color32(255, 122, 100, 255),
                    0.8f));
            }

            _events.Publish(AudioCueRequestedEvent.NonSpatial(
                result.Performed ? PlayerPresentationIds.GrabAudio : PlayerPresentationIds.DeniedAudio,
                AudioCueBus.Ui,
                result.Performed ? 0.45f : 0.65f,
                1.0f));
            return result;
        }

        private void ProcessActiveTool(IPlayerRigAdapter rig, PlayerState state, FixedSimulationStep step, bool primaryConsumedByContext)
        {
            ToolDefinition? definition = GetActiveToolDefinition(state);
            if (definition == null)
            {
                return;
            }

            bool primaryPressed = false;
            if (!primaryConsumedByContext)
            {
                primaryPressed = state.InputBuffer.ConsumePress(PlayerInputButtons.Primary, step.SimulationTime);
            }

            bool secondaryPressed = state.InputBuffer.ConsumePress(PlayerInputButtons.Secondary, step.SimulationTime);
            PlayerToolFrame frame = BuildToolFrame(
                rig,
                state,
                definition,
                step,
                state.InputBuffer.IsHeld(PlayerInputButtons.Primary),
                primaryPressed,
                secondaryPressed);
            _toolShells.Get(definition.Id).FixedTick(state.ToolState, frame, _toolEnvironment);
        }

        private PlayerToolFrame BuildToolFrame(
            IPlayerRigAdapter rig,
            PlayerState state,
            ToolDefinition definition,
            FixedSimulationStep step,
            bool primaryHeld,
            bool primaryPressed,
            bool secondaryPressed)
        {
            return new PlayerToolFrame(
                state.PlayerIndex,
                definition,
                primaryHeld,
                primaryPressed,
                secondaryPressed,
                state.LastScan,
                rig.EyePosition,
                rig.ToolOutputPosition,
                step.DeltaTime,
                step.SimulationTime,
                step.StepIndex);
        }

        private ToolDefinition? GetActiveToolDefinition(PlayerState state)
        {
            return _toolCatalog.TryGet(state.Toolbelt.ActiveTool, out ToolDefinition definition) ? definition : null;
        }

        private void PublishMovementFeedback(PlayerState state, PlayerMotorStepResult motorResult, float landingImpact, FixedSimulationStep step)
        {
            if (motorResult.JumpStarted)
            {
                _events.Publish(AudioCueRequestedEvent.NonSpatial(PlayerPresentationIds.JumpAudio, AudioCueBus.Effects, 0.32f, 1.0f));
                _events.Publish(new CameraImpulseRequestedEvent(PlayerPresentationIds.JumpImpulse, 0.08f, 0.12f));
            }

            if (landingImpact < _movementTuning.LandingFeedbackMinSpeed)
            {
                return;
            }

            float strength = Mathf.Min(
                _movementTuning.LandingMaxImpulse,
                (landingImpact - _movementTuning.LandingFeedbackMinSpeed) * _movementTuning.LandingImpulseScale);
            Vector3 position = state.Motor.Position;
            _events.Publish(new CameraImpulseRequestedEvent(PlayerPresentationIds.LandingImpulse, strength, 0.22f));
            _events.Publish(new AudioCueRequestedEvent(PlayerPresentationIds.LandAudio, AudioCueBus.Effects, position, true, 0.55f, 0.92f, 8));
            _events.Publish(new VisualEffectRequestedEvent(
                PlayerPresentationIds.LandVfx,
                position,
                Vector3.up,
                0.7f,
                Mathf.Clamp01(strength),
                new Color32(185, 176, 152, 255),
                unchecked((int)(step.StepIndex * 7919L + state.PlayerIndex))));
        }

        private PlayerState GetOrCreatePlayerState(int playerIndex)
        {
            ValidatePlayerIndex(playerIndex);
            PlayerState? state = _players[playerIndex];
            if (state != null)
            {
                return state;
            }

            state = new PlayerState(playerIndex, _events, _toolTuning.InputBufferSeconds);
            _players[playerIndex] = state;
            return state;
        }

        private static void ValidatePlayerIndex(int playerIndex)
        {
            if (playerIndex < 0 || playerIndex >= GameplayConstraints.MaxPlayers)
            {
                throw new ArgumentOutOfRangeException(nameof(playerIndex), "Player index must be within the four-player co-op bound.");
            }
        }

        private sealed class PlayerState
        {
            public PlayerState(int playerIndex, IEventBus events, double inputBufferSeconds)
            {
                PlayerIndex = playerIndex;
                InputBuffer = new PlayerInputBuffer(inputBufferSeconds);
                Toolbelt = new PlayerToolbelt(playerIndex, events);
                Tracker = new PlayerInteractionTracker(playerIndex);
            }

            public int PlayerIndex { get; }

            public PlayerMotorState Motor { get; } = new PlayerMotorState();

            public PlayerInputBuffer InputBuffer { get; }

            public PlayerToolbelt Toolbelt { get; }

            public PlayerInteractionTracker Tracker { get; }

            public PlayerToolState ToolState { get; } = new PlayerToolState();

            public InteractionScanResult LastScan { get; set; }

            public bool HasAuthoritativePosition { get; set; }
        }
    }
}
