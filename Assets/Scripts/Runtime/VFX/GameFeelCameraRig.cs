#nullable enable

using System;
using UnityEngine;

namespace StealEveryGem.VFX
{
    /// <summary>
    /// Additive camera adapter for shake, presentation-local hit-stop, and dynamic FOV impulses. It restores its own
    /// prior offsets before applying new ones, so locomotion/camera controllers retain ownership of base camera motion.
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public sealed class GameFeelCameraRig : MonoBehaviour
    {
        private const float TransformRestoreEpsilon = 0.00001f;
        private const float RotationRestoreEpsilonDegrees = 0.01f;
        private const float FovRestoreEpsilon = 0.001f;

        [SerializeField] private Camera? targetCamera;
        [SerializeField, Range(0.0f, 2.0f)] private float intensityScale = 1.0f;
        [SerializeField] private bool reduceScreenEffects;

        private CameraImpulseController? _controller;
        private VfxEventDirector? _director;
        private Vector3 _lastPositionOffset;
        private Quaternion _lastRotationOffset = Quaternion.identity;
        private Vector3 _lastAppliedPosition;
        private Quaternion _lastAppliedRotation = Quaternion.identity;
        private float _lastFovDelta;
        private float _lastAppliedFov;
        private bool _hasAppliedTransform;
        private bool _hasAppliedFov;

        public CameraImpulseSample LastSample { get; private set; } = CameraImpulseSample.Zero;

        public Camera? TargetCamera => targetCamera;

        public float IntensityScale
        {
            get => intensityScale;
            set => intensityScale = Mathf.Clamp(value, 0.0f, 2.0f);
        }

        public bool ReduceScreenEffects
        {
            get => reduceScreenEffects;
            set => reduceScreenEffects = value;
        }

        public void Initialize(CameraImpulseController controller, VfxEventDirector? director = null)
        {
            _controller = controller ?? throw new ArgumentNullException(nameof(controller));
            _director = director;
        }

        public void Bind(Camera camera)
        {
            if (camera == null)
            {
                throw new ArgumentNullException(nameof(camera));
            }

            if (!ReferenceEquals(targetCamera, camera))
            {
                RestorePriorOffsets();
                targetCamera = camera;
                _hasAppliedTransform = false;
                _hasAppliedFov = false;
            }
        }

        public void ClearTarget()
        {
            RestorePriorOffsets();
            targetCamera = null;
        }

        public bool TryAutoBind()
        {
            if (targetCamera != null)
            {
                return true;
            }

            Camera? candidate = Camera.main;
            if (candidate == null)
            {
                candidate = UnityEngine.Object.FindAnyObjectByType<Camera>(FindObjectsInactive.Exclude);
            }

            if (candidate == null || HasConflictingPlayerCameraAdapter(candidate))
            {
                return false;
            }

            Bind(candidate);
            return true;
        }

        private void LateUpdate()
        {
            if (targetCamera == null || _controller == null)
            {
                return;
            }

            RestorePriorOffsets();
            double now = _director != null ? _director.CurrentUnscaledTime : Time.unscaledTime;
            CameraImpulseSample sample = _controller.Evaluate(now);
            LastSample = sample;
            float scale = intensityScale * (reduceScreenEffects ? 0.45f : 1.0f);
            Transform targetTransform = targetCamera.transform;
            Vector3 positionOffset = sample.PositionalOffset * scale;
            Quaternion rotationOffset = Quaternion.Euler(sample.RotationEulerDegrees * scale);
            targetTransform.localPosition += positionOffset;
            targetTransform.localRotation = targetTransform.localRotation * rotationOffset;
            _lastPositionOffset = positionOffset;
            _lastRotationOffset = rotationOffset;
            _lastAppliedPosition = targetTransform.localPosition;
            _lastAppliedRotation = targetTransform.localRotation;
            _hasAppliedTransform = true;

            float fovDelta = sample.FovDeltaDegrees * scale;
            targetCamera.fieldOfView += fovDelta;
            _lastFovDelta = fovDelta;
            _lastAppliedFov = targetCamera.fieldOfView;
            _hasAppliedFov = true;
        }

        private void OnDisable()
        {
            RestorePriorOffsets();
        }

        private void RestorePriorOffsets()
        {
            if (targetCamera == null)
            {
                return;
            }

            Transform targetTransform = targetCamera.transform;
            if (_hasAppliedTransform)
            {
                if ((targetTransform.localPosition - _lastAppliedPosition).sqrMagnitude <= TransformRestoreEpsilon)
                {
                    targetTransform.localPosition -= _lastPositionOffset;
                }

                if (Quaternion.Angle(targetTransform.localRotation, _lastAppliedRotation) <= RotationRestoreEpsilonDegrees)
                {
                    targetTransform.localRotation = targetTransform.localRotation * Quaternion.Inverse(_lastRotationOffset);
                }

                _hasAppliedTransform = false;
            }

            if (_hasAppliedFov)
            {
                if (Mathf.Abs(targetCamera.fieldOfView - _lastAppliedFov) <= FovRestoreEpsilon)
                {
                    targetCamera.fieldOfView -= _lastFovDelta;
                }

                _hasAppliedFov = false;
            }
        }

        private static bool HasConflictingPlayerCameraAdapter(Camera camera)
        {
            MonoBehaviour[] behaviours = camera.GetComponentsInParent<MonoBehaviour>(true);
            for (int i = 0; i < behaviours.Length; i++)
            {
                if (behaviours[i] == null)
                {
                    continue;
                }

                Type type = behaviours[i].GetType();
                if (type.FullName != null && type.FullName.StartsWith("StealEveryGem.Player.CameraFeel", StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
