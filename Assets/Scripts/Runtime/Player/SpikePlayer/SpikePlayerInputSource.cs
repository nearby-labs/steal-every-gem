using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace StealEveryGem.Player.Spike
{
    /// <summary>
    /// Input System adapter that converts keyboard/mouse/gamepad actions into the
    /// input-independent <see cref="PlayerInputFrame"/>. It creates a lane-owned asset
    /// in code unless an integration asset with the same action names is supplied.
    /// </summary>
    public sealed class SpikePlayerInputSource : MonoBehaviour
    {
        [SerializeField] private InputActionAsset overrideActions;
        [SerializeField] private bool scrollUpCyclesBackward = true;

        private InputActionAsset _ownedActions;
        private InputActionAsset _activeActions;
        private InputAction _move;
        private InputAction _mouseLook;
        private InputAction _stickLook;
        private InputAction _jump;
        private InputAction _sprint;
        private InputAction _interact;
        private InputAction _hotbarScroll;
        private InputAction _hotbarNext;
        private InputAction _hotbarPrevious;
        private readonly InputAction[] _hotbarSlots = new InputAction[9];
        private bool _cacheValid;

        public InputActionAsset Actions => _activeActions;

        private void Awake()
        {
            EnsureActions();
        }

        private void OnEnable()
        {
            EnsureActions();
            if (_activeActions != null)
            {
                _activeActions.Enable();
            }
        }

        private void OnDisable()
        {
            if (_activeActions != null)
            {
                _activeActions.Disable();
            }
        }

        private void OnDestroy()
        {
            if (_ownedActions != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(_ownedActions);
                }
                else
                {
                    DestroyImmediate(_ownedActions);
                }

                _ownedActions = null;
            }
        }

        public void SetOverrideActions(InputActionAsset actions)
        {
            if (_activeActions != null)
            {
                _activeActions.Disable();
            }

            overrideActions = actions;
            _cacheValid = false;
            EnsureActions();
            if (isActiveAndEnabled && _activeActions != null)
            {
                _activeActions.Enable();
            }
        }

        public PlayerInputFrame ReadFrame()
        {
            EnsureActions();
            PlayerInputFrame frame = new PlayerInputFrame();
            if (!_cacheValid)
            {
                return frame;
            }

            frame.Move = _move.ReadValue<Vector2>();
            frame.MouseLookDelta = _mouseLook.ReadValue<Vector2>();
            frame.StickLook = _stickLook.ReadValue<Vector2>();
            frame.JumpPressed = _jump.WasPressedThisFrame();
            frame.JumpHeld = _jump.IsPressed();
            frame.SprintHeld = _sprint.IsPressed();
            frame.InteractPressed = _interact.WasPressedThisFrame();
            frame.InteractHeld = _interact.IsPressed();
            frame.InteractReleased = _interact.WasReleasedThisFrame();

            for (int i = 0; i < _hotbarSlots.Length; i++)
            {
                if (_hotbarSlots[i] != null && _hotbarSlots[i].WasPressedThisFrame())
                {
                    frame.HotbarSelect = i + 1;
                    break;
                }
            }

            int delta = 0;
            if (_hotbarNext.WasPressedThisFrame())
            {
                delta++;
            }

            if (_hotbarPrevious.WasPressedThisFrame())
            {
                delta--;
            }

            float scrollY = _hotbarScroll.ReadValue<Vector2>().y;
            if (Mathf.Abs(scrollY) > 0.01f)
            {
                int scrollDirection = scrollY > 0f ? -1 : 1;
                if (!scrollUpCyclesBackward)
                {
                    scrollDirection = -scrollDirection;
                }

                delta += scrollDirection;
            }

            frame.HotbarDelta = delta;
            return frame;
        }

        private void EnsureActions()
        {
            if (_cacheValid)
            {
                return;
            }

            if (overrideActions == null && _ownedActions == null)
            {
                _ownedActions = SpikePlayerInputActionFactory.CreateAsset();
                _ownedActions.hideFlags = HideFlags.HideAndDontSave;
            }

            _activeActions = overrideActions != null ? overrideActions : _ownedActions;
            InputActionMap map = _activeActions != null ? _activeActions.FindActionMap(SpikePlayerInputActionFactory.MapName) : null;
            if (map == null)
            {
                throw new InvalidOperationException($"Spike player input asset does not contain action map '{SpikePlayerInputActionFactory.MapName}'.");
            }

            _move = RequireAction(map, SpikePlayerInputActionFactory.MoveActionName);
            _mouseLook = RequireAction(map, SpikePlayerInputActionFactory.MouseLookActionName);
            _stickLook = RequireAction(map, SpikePlayerInputActionFactory.StickLookActionName);
            _jump = RequireAction(map, SpikePlayerInputActionFactory.JumpActionName);
            _sprint = RequireAction(map, SpikePlayerInputActionFactory.SprintActionName);
            _interact = RequireAction(map, SpikePlayerInputActionFactory.InteractActionName);
            _hotbarScroll = RequireAction(map, SpikePlayerInputActionFactory.HotbarScrollActionName);
            _hotbarNext = RequireAction(map, SpikePlayerInputActionFactory.HotbarNextActionName);
            _hotbarPrevious = RequireAction(map, SpikePlayerInputActionFactory.HotbarPreviousActionName);
            for (int slot = 1; slot <= 9; slot++)
            {
                _hotbarSlots[slot - 1] = RequireAction(map, SpikePlayerInputActionFactory.HotbarSlotActionPrefix + slot);
            }

            _cacheValid = true;
        }

        private static InputAction RequireAction(InputActionMap map, string actionName)
        {
            InputAction action = map.FindAction(actionName);
            if (action == null)
            {
                throw new InvalidOperationException($"Spike player input map '{map.name}' is missing action '{actionName}'.");
            }

            return action;
        }
    }
}
