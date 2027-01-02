using UnityEngine;

namespace StealEveryGem.Player.Spike
{
    /// <summary>
    /// Applies the input-independent <see cref="PlayerCameraFeel"/> sample to a first-person camera.
    /// The owning controller supplies look pitch, locomotion state, and delta time.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class FirstPersonCameraFeel : MonoBehaviour
    {
        [SerializeField] private Camera targetCamera;
        [SerializeField] private PlayerCameraFeelTuning tuning = new PlayerCameraFeelTuning();

        private Vector3 _restLocalPosition;
        private Quaternion _restLocalRotation;
        private bool _restPoseCaptured;

        public PlayerCameraFeel Feel { get; } = new PlayerCameraFeel();
        public Camera TargetCamera => targetCamera;
        public PlayerCameraFeelTuning Tuning => tuning;
        public CameraFeelSample LastSample { get; private set; }

        private void Awake()
        {
            EnsureConfigured();
        }

        public void Configure(Camera camera)
        {
            targetCamera = camera;
            EnsureConfigured();
        }

        public void CaptureRestPose()
        {
            _restLocalPosition = transform.localPosition;
            _restLocalRotation = transform.localRotation;
            _restPoseCaptured = true;
        }

        public CameraFeelSample Tick(
            Quaternion lookLocalRotation,
            float planarSpeed,
            bool sprinting,
            bool grounded,
            float deltaTime)
        {
            EnsureConfigured();
            LastSample = Feel.Update(planarSpeed, sprinting, grounded, tuning, deltaTime);
            if (!IsFinite(LastSample.PositionOffset) || !IsFinite(LastSample.RotationOffset) || !float.IsFinite(LastSample.FieldOfView))
            {
                Feel.Reset(tuning.BaseFieldOfView);
                LastSample = new CameraFeelSample
                {
                    PositionOffset = Vector3.zero,
                    RotationOffset = Quaternion.identity,
                    FieldOfView = tuning.BaseFieldOfView
                };
            }

            if (!IsFinite(lookLocalRotation))
            {
                lookLocalRotation = Quaternion.identity;
            }

            transform.localPosition = _restLocalPosition + LastSample.PositionOffset;
            transform.localRotation = lookLocalRotation * _restLocalRotation * LastSample.RotationOffset;
            targetCamera.fieldOfView = Mathf.Clamp(LastSample.FieldOfView, 1f, 179f);
            return LastSample;
        }

        public void AddKick(Vector3 positionImpulse, Vector3 rotationImpulseDegreesPerSecond, float fovImpulseDegreesPerSecond)
        {
            Feel.AddKick(positionImpulse, rotationImpulseDegreesPerSecond, fovImpulseDegreesPerSecond);
        }

        public void AddLandImpact(float impactSpeed)
        {
            Feel.AddLandImpact(impactSpeed, tuning);
        }


        private static bool IsFinite(Vector3 value)
        {
            return float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z);
        }

        private static bool IsFinite(Quaternion value)
        {
            return float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z) && float.IsFinite(value.w);
        }

        private void EnsureConfigured()
        {
            if (targetCamera == null)
            {
                targetCamera = GetComponent<Camera>();
            }

            if (!_restPoseCaptured)
            {
                CaptureRestPose();
            }
        }
    }
}
