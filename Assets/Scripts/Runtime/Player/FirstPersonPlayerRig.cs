#nullable enable

using System;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Player.CameraFeel;
using StealEveryGem.Player.Input;
using StealEveryGem.Player.Movement;
using StealEveryGem.Player.Viewmodels;
using UnityEngine;

namespace StealEveryGem.Player
{
    /// <summary>
    /// Scene adapter for one first-person player. It can be dropped on an empty object and will construct a minimal
    /// functional camera/tool hierarchy, while scene authors can still assign a custom eye/camera/tool root.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    public sealed class FirstPersonPlayerRig : MonoBehaviour, IPlayerRigAdapter
    {
        [SerializeField, Min(0)] private int playerIndex;
        [SerializeField] private bool inputEnabled = true;
        [SerializeField] private Transform? eyeTransform;
        [SerializeField] private Transform? toolOutputOverride;
        [SerializeField] private float standingHeight = 1.8f;
        [SerializeField] private float crouchedHeight = 1.15f;
        [SerializeField] private float standingEyeY = 1.62f;
        [SerializeField] private float crouchedEyeY = 1.05f;
        [SerializeField] private bool configureControllerDimensions = true;
        [SerializeField] private bool lockCursorWhenInputEnabled = true;

        private CharacterController? _characterController;
        private CharacterControllerBodyAdapter? _bodyAdapter;
        private IPlayerInputSource? _inputSource;
        private bool _ownsInputSource;
        private PlayerRuntimeService? _runtimeService;
        private bool _registered;
        private PlayerToolViewmodelRig? _viewmodelRig;
        private FirstPersonCameraController? _cameraController;
        private bool _cursorLockedByRig;

        public int PlayerIndex => playerIndex;

        public bool InputEnabled => inputEnabled && isActiveAndEnabled;

        public IPlayerInputSource InputSource
        {
            get
            {
                if (_inputSource == null)
                {
                    _inputSource = new UnityPlayerInputSource();
                    _ownsInputSource = true;
                }

                return _inputSource;
            }
        }

        public IPlayerBodyAdapter Body
        {
            get
            {
                EnsureConfigured();
                return _bodyAdapter!;
            }
        }

        public Vector3 EyePosition => eyeTransform != null ? eyeTransform.position : transform.position + Vector3.up * standingEyeY;

        public Vector3 EyeForward => eyeTransform != null ? eyeTransform.forward : transform.forward;

        public Vector3 ToolOutputPosition
        {
            get
            {
                if (toolOutputOverride != null)
                {
                    return toolOutputOverride.position;
                }

                if (_viewmodelRig != null && _viewmodelRig.TryGetToolOutputPosition(out Vector3 position))
                {
                    return position;
                }

                return EyePosition + EyeForward * 0.55f;
            }
        }

        private void Awake()
        {
            EnsureConfigured();
        }

        private void OnEnable()
        {
            TryRegisterRuntimeService();
            ApplyCursorLock();
        }

        private void OnDisable()
        {
            if (_registered && _runtimeService != null)
            {
                _runtimeService.UnregisterRig(this);
            }

            _registered = false;
            ReleaseCursorLock();
        }

        private void Update()
        {
            if (!_registered)
            {
                TryRegisterRuntimeService();
            }
        }

        private void OnDestroy()
        {
            if (_ownsInputSource && _inputSource is IDisposable disposable)
            {
                disposable.Dispose();
            }

            _inputSource = null;
        }

        public void SetInputSourceForTesting(IPlayerInputSource inputSource, bool disposeOwnedSource = true)
        {
            if (inputSource == null)
            {
                throw new ArgumentNullException(nameof(inputSource));
            }

            if (disposeOwnedSource && _ownsInputSource && _inputSource is IDisposable disposable)
            {
                disposable.Dispose();
            }

            _inputSource = inputSource;
            _ownsInputSource = false;
        }

        public void ApplyLookAngles(float yawDegrees, float pitchDegrees)
        {
            Vector3 yawEuler = transform.localEulerAngles;
            yawEuler.x = 0.0f;
            yawEuler.y = yawDegrees;
            yawEuler.z = 0.0f;
            transform.localEulerAngles = yawEuler;
            if (eyeTransform != null)
            {
                eyeTransform.localRotation = Quaternion.Euler(pitchDegrees, 0.0f, 0.0f);
            }
        }

        public void SetCrouchAmount(float crouchAmount)
        {
            Body.SetCrouchAmount(crouchAmount);
        }

        public void SetPresentationMotion(Vector2 moveInput, Vector2 lookDegrees, float planarSpeed, bool grounded, float crouchAmount)
        {
            if (_cameraController != null)
            {
                _cameraController.SetLocomotionState(planarSpeed, grounded, crouchAmount);
            }

            if (_viewmodelRig != null)
            {
                _viewmodelRig.SetPresentationMotion(moveInput, lookDegrees, grounded, crouchAmount);
            }
        }


        private void ApplyCursorLock()
        {
            if (!lockCursorWhenInputEnabled || !InputEnabled || _cursorLockedByRig)
            {
                return;
            }

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            _cursorLockedByRig = true;
        }

        private void ReleaseCursorLock()
        {
            if (!_cursorLockedByRig)
            {
                return;
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            _cursorLockedByRig = false;
        }

        private void TryRegisterRuntimeService()
        {
            if (_registered)
            {
                return;
            }

            GameRuntime? runtime = GameBootstrapper.Current;
            if (runtime == null || !runtime.Services.TryResolve(out PlayerRuntimeService service))
            {
                return;
            }

            service.RegisterRig(this);
            _runtimeService = service;
            _registered = true;
        }

        private void EnsureConfigured()
        {
            if (_characterController == null)
            {
                _characterController = GetComponent<CharacterController>();
            }

            if (_characterController == null)
            {
                throw new InvalidOperationException("FirstPersonPlayerRig requires a CharacterController.");
            }

            if (configureControllerDimensions)
            {
                _characterController.height = standingHeight;
                _characterController.center = new Vector3(0.0f, standingHeight * 0.5f, 0.0f);
                if (_characterController.radius > crouchedHeight * 0.45f)
                {
                    _characterController.radius = Mathf.Min(_characterController.radius, crouchedHeight * 0.45f);
                }
            }

            EnsureEyeCameraAndPresentation();
            if (_bodyAdapter == null && eyeTransform != null)
            {
                _bodyAdapter = new CharacterControllerBodyAdapter(
                    _characterController,
                    eyeTransform,
                    standingHeight,
                    crouchedHeight,
                    standingEyeY,
                    crouchedEyeY);
            }
        }

        private void EnsureEyeCameraAndPresentation()
        {
            Camera? cameraInChildren = GetComponentInChildren<Camera>(true);
            if (cameraInChildren == null)
            {
                if (eyeTransform == null)
                {
                    var eye = new GameObject("PlayerEye");
                    eyeTransform = eye.transform;
                    eyeTransform.SetParent(transform, false);
                    eyeTransform.localPosition = new Vector3(0.0f, standingEyeY, 0.0f);
                    eyeTransform.localRotation = Quaternion.identity;
                }

                var cameraObject = new GameObject("FirstPersonCamera");
                cameraObject.transform.SetParent(eyeTransform, false);
                cameraObject.transform.localPosition = Vector3.zero;
                cameraObject.transform.localRotation = Quaternion.identity;
                cameraInChildren = cameraObject.AddComponent<Camera>();
                cameraInChildren.fieldOfView = 80.0f;
                cameraInChildren.nearClipPlane = 0.05f;
            }

            if (eyeTransform == null)
            {
                eyeTransform = CreateOrFindEyeParent(cameraInChildren.transform);
            }
            else if (eyeTransform == cameraInChildren.transform)
            {
                eyeTransform = CreateOrFindEyeParent(cameraInChildren.transform);
            }

            _cameraController = cameraInChildren.GetComponent<FirstPersonCameraController>();
            if (_cameraController == null)
            {
                _cameraController = cameraInChildren.gameObject.AddComponent<FirstPersonCameraController>();
            }

            _viewmodelRig = eyeTransform.GetComponent<PlayerToolViewmodelRig>();
            if (_viewmodelRig == null)
            {
                _viewmodelRig = eyeTransform.gameObject.AddComponent<PlayerToolViewmodelRig>();
            }

            _viewmodelRig.PlayerIndex = playerIndex;
        }

        private Transform CreateOrFindEyeParent(Transform cameraTransform)
        {
            Transform? parent = cameraTransform.parent;
            if (parent != null && parent != transform)
            {
                return parent;
            }

            var eye = new GameObject("PlayerEye");
            Transform eyeTransformCreated = eye.transform;
            eyeTransformCreated.SetParent(transform, false);
            Vector3 cameraLocalPosition = cameraTransform.localPosition;
            Quaternion cameraLocalRotation = cameraTransform.localRotation;
            eyeTransformCreated.localPosition = cameraLocalPosition == Vector3.zero
                ? new Vector3(0.0f, standingEyeY, 0.0f)
                : cameraLocalPosition;
            eyeTransformCreated.localRotation = Quaternion.identity;
            cameraTransform.SetParent(eyeTransformCreated, false);
            cameraTransform.localPosition = Vector3.zero;
            cameraTransform.localRotation = cameraLocalRotation;
            return eyeTransformCreated;
        }
    }
}
