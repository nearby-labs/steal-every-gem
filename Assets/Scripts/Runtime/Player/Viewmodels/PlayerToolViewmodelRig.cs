#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using StealEveryGem.Data;
using StealEveryGem.Player.Tools;
using UnityEngine;

namespace StealEveryGem.Player.Viewmodels
{
    /// <summary>
    /// Presentation adapter that lazily instantiates original procedural tool viewmodels, applies input sway/bob,
    /// and reacts to exact tool action events. It never mutates simulation state.
    /// </summary>
    public sealed class PlayerToolViewmodelRig : MonoBehaviour
    {
        [SerializeField, Min(0)] private int playerIndex;
        [SerializeField] private Transform? viewRoot;
        [SerializeField] private bool createProceduralModels = true;
        [SerializeField] private Vector3 baseLocalPosition = new Vector3(0.0f, 0.0f, 0.0f);
        [SerializeField] private float lookSwayPosition = 0.0045f;
        [SerializeField] private float lookSwayRotation = 0.11f;
        [SerializeField] private float moveBobPosition = 0.018f;
        [SerializeField] private float moveRollDegrees = 1.7f;
        [SerializeField] private float bobFrequency = 8.3f;
        [SerializeField] private float swayResponse = 13.0f;

        private readonly Dictionary<ToolId, PlayerProceduralToolView> _views = new Dictionary<ToolId, PlayerProceduralToolView>(ToolCatalog.CanonicalToolCount);
        private IDisposable? _toolActionSubscription;
        private IDisposable? _toolChangeSubscription;
        private IEventBus? _events;
        private ToolId _activeTool = ToolId.BareHands;
        private Vector2 _smoothedMove;
        private Vector2 _smoothedLook;
        private Vector2 _motionMove;
        private Vector2 _motionLookDegrees;
        private bool _motionGrounded;
        private float _crouchAmount;
        private float _bobPhase;
        private bool _subscribed;

        public int PlayerIndex
        {
            get => playerIndex;
            set => playerIndex = Mathf.Max(0, value);
        }

        public Transform? ToolOutputAnchor
        {
            get
            {
                PlayerProceduralToolView view = EnsureView(_activeTool);
                return view != null ? view.OutputAnchor : null;
            }
        }

        private void Awake()
        {
            if (viewRoot == null)
            {
                var root = new GameObject("ToolViewmodels");
                viewRoot = root.transform;
                viewRoot.SetParent(transform, false);
                viewRoot.localPosition = baseLocalPosition;
                viewRoot.localRotation = Quaternion.identity;
            }
        }

        private void OnEnable()
        {
            TrySubscribe();
            ActivateTool(_activeTool);
        }

        private void OnDisable()
        {
            _toolActionSubscription?.Dispose();
            _toolChangeSubscription?.Dispose();
            _toolActionSubscription = null;
            _toolChangeSubscription = null;
            _subscribed = false;
        }

        private void Update()
        {
            if (!_subscribed)
            {
                TrySubscribe();
            }
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0.0f || viewRoot == null)
            {
                return;
            }

            float response = 1.0f - Mathf.Exp(-swayResponse * dt);
            _smoothedMove = Vector2.Lerp(_smoothedMove, _motionMove, response);
            _smoothedLook = Vector2.Lerp(_smoothedLook, _motionLookDegrees, response);

            float planarSpeed = Mathf.Clamp01(_smoothedMove.magnitude);
            if (_motionGrounded)
            {
                _bobPhase += dt * bobFrequency * Mathf.Lerp(0.65f, 1.0f, planarSpeed);
            }

            float crouchScale = Mathf.Lerp(1.0f, 0.55f, _crouchAmount);
            float bobX = Mathf.Sin(_bobPhase) * moveBobPosition * planarSpeed * crouchScale;
            float bobY = Mathf.Abs(Mathf.Cos(_bobPhase)) * moveBobPosition * 0.65f * planarSpeed * crouchScale;
            Vector3 swayPosition = new Vector3(
                -_smoothedLook.x * lookSwayPosition,
                _smoothedLook.y * lookSwayPosition,
                0.0f);
            Vector3 targetPosition = baseLocalPosition + swayPosition + new Vector3(bobX, bobY, 0.0f);
            Quaternion targetRotation = Quaternion.Euler(
                -_smoothedLook.y * lookSwayRotation,
                -_smoothedLook.x * lookSwayRotation,
                -_smoothedMove.x * moveRollDegrees * planarSpeed);
            viewRoot.localPosition = targetPosition;
            viewRoot.localRotation = targetRotation;
        }

        public void SetPresentationMotion(Vector2 moveInput, Vector2 lookDegrees, bool grounded, float crouchAmount)
        {
            _motionMove = moveInput;
            _motionLookDegrees = lookDegrees;
            _motionGrounded = grounded;
            _crouchAmount = Mathf.Clamp01(crouchAmount);
        }

        public bool TryGetToolOutputPosition(out Vector3 position)
        {
            Transform? output = ToolOutputAnchor;
            if (output == null)
            {
                position = Vector3.zero;
                return false;
            }

            position = output.position;
            return true;
        }

        private void TrySubscribe()
        {
            if (_subscribed)
            {
                return;
            }

            GameRuntime? runtime = GameBootstrapper.Current;
            if (runtime == null)
            {
                return;
            }

            _events = runtime.EventBus;
            _toolActionSubscription = _events.Subscribe<PlayerToolActionEvent>(HandleToolAction);
            _toolChangeSubscription = _events.Subscribe<ActiveToolChangedEvent>(HandleToolChanged);
            if (runtime.Services.TryResolve(out IPlayerToolbeltProvider toolbeltProvider) &&
                toolbeltProvider.TryGetToolbelt(playerIndex, out IPlayerToolbelt toolbelt))
            {
                _activeTool = toolbelt.ActiveTool;
            }

            _subscribed = true;
        }

        private void HandleToolChanged(ActiveToolChangedEvent evt)
        {
            if (evt.PlayerIndex != playerIndex)
            {
                return;
            }

            ActivateTool(evt.ActiveTool);
        }

        private void HandleToolAction(PlayerToolActionEvent evt)
        {
            if (evt.PlayerIndex != playerIndex)
            {
                return;
            }

            PlayerProceduralToolView? view = EnsureView(evt.Tool);
            if (view == null)
            {
                return;
            }

            switch (evt.Kind)
            {
                case PlayerToolActionKind.BurstStarted:
                case PlayerToolActionKind.BurstCompleted:
                case PlayerToolActionKind.NetStarted:
                case PlayerToolActionKind.NetCompleted:
                    view.TriggerAction(0.9f);
                    break;
                case PlayerToolActionKind.Whiff:
                case PlayerToolActionKind.Blocked:
                case PlayerToolActionKind.BagFull:
                    view.TriggerAction(0.32f);
                    break;
                case PlayerToolActionKind.ContinuousStarted:
                    view.SetContinuousActive(true);
                    view.TriggerAction(0.45f);
                    break;
                case PlayerToolActionKind.ContinuousBatch:
                    view.SetContinuousActive(true);
                    view.TriggerAction(0.10f);
                    break;
                case PlayerToolActionKind.ContinuousStopped:
                    view.SetContinuousActive(false);
                    break;
                case PlayerToolActionKind.PointerPreview:
                    view.SetContinuousActive(true);
                    break;
                case PlayerToolActionKind.PointerBeaconCommitted:
                    view.TriggerAction(0.7f);
                    break;
                case PlayerToolActionKind.PointerCleared:
                    view.SetContinuousActive(false);
                    break;
            }
        }

        private void ActivateTool(ToolId tool)
        {
            _activeTool = tool;
            foreach (KeyValuePair<ToolId, PlayerProceduralToolView> pair in _views)
            {
                pair.Value.SetVisible(false);
            }

            PlayerProceduralToolView? active = EnsureView(tool);
            if (active != null)
            {
                active.SetVisible(true);
            }
        }

        private PlayerProceduralToolView? EnsureView(ToolId tool)
        {
            if (!createProceduralModels || viewRoot == null)
            {
                return null;
            }

            if (_views.TryGetValue(tool, out PlayerProceduralToolView? existing) && existing != null)
            {
                return existing;
            }

            PlayerProceduralToolView created = ProceduralToolViewFactory.Create(tool, viewRoot);
            _views[tool] = created;
            return created;
        }
    }
}
