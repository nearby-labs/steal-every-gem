#nullable enable

using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Events;
using UnityEngine;

namespace StealEveryGem.Player.CameraFeel
{
    /// <summary>
    /// Presentation adapter for procedural first-person camera feel. It only consumes events/locomotion state and never
    /// mutates simulation state.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FirstPersonCameraController : MonoBehaviour
    {
        [SerializeField] private Camera? targetCamera;
        [SerializeField] private PlayerCameraTuning tuning = PlayerCameraTuning.CreateDefault();

        private PlayerCameraFeel? _feel;
        private EventSubscription _impulseSubscription;
        private Vector3 _baseLocalPosition;
        private Vector3 _baseLocalEulerAngles;
        private float _planarSpeed;
        private bool _grounded = true;
        private float _crouchAmount;

        public PlayerCameraFeel Feel => _feel ??= new PlayerCameraFeel(tuning);

        public Camera? TargetCamera => targetCamera;

        private void Awake()
        {
            if (targetCamera == null)
            {
                targetCamera = GetComponent<Camera>();
            }

            _baseLocalPosition = transform.localPosition;
            _baseLocalEulerAngles = transform.localEulerAngles;
        }

        private void OnEnable()
        {
            TrySubscribeImpulses();
        }

        private void OnDisable()
        {
            if (_impulseSubscription.IsValid)
            {
                _impulseSubscription.Dispose();
                _impulseSubscription = default;
            }
        }

        public void SetLocomotionState(float planarSpeed, bool grounded, float crouchAmount)
        {
            _planarSpeed = planarSpeed;
            _grounded = grounded;
            _crouchAmount = Mathf.Clamp01(crouchAmount);
        }

        public void AddImpulse(string impulseId, float strength, float durationSeconds)
        {
            Feel.AddImpulse(impulseId, strength, durationSeconds);
        }

        private void LateUpdate()
        {
            TrySubscribeImpulses();
            if (targetCamera == null)
            {
                return;
            }

            PlayerCameraFrame frame = Feel.Evaluate(Time.deltaTime, _planarSpeed, _grounded, _crouchAmount);
            transform.localPosition = _baseLocalPosition + frame.LocalPositionOffset;
            transform.localRotation = Quaternion.Euler(_baseLocalEulerAngles + frame.LocalEulerOffset);
            targetCamera.fieldOfView = tuning.BaseFov + frame.FovOffset;
        }

        private void TrySubscribeImpulses()
        {
            if (_impulseSubscription.IsValid)
            {
                return;
            }

            GameRuntime? runtime = GameBootstrapper.Current;
            if (runtime == null)
            {
                return;
            }

            _impulseSubscription = runtime.EventBus.Subscribe<CameraImpulseRequestedEvent>(OnCameraImpulseRequested);
        }

        private void OnCameraImpulseRequested(CameraImpulseRequestedEvent impulse)
        {
            AddImpulse(impulse.ImpulseId, impulse.Strength, impulse.DurationSeconds);
        }
    }
}
