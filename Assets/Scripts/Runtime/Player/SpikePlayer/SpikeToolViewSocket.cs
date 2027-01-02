using UnityEngine;

namespace StealEveryGem.Player.Spike
{
    /// <summary>
    /// A named first-person mount point with its own rest pose and additive motion pose.
    /// </summary>
    public sealed class SpikeToolViewSocket : MonoBehaviour
    {
        [SerializeField] private SpikeToolSocketRole role = SpikeToolSocketRole.RightHand;
        [SerializeField] private Transform mountPoint;

        private Vector3 _restLocalPosition;
        private Quaternion _restLocalRotation;
        private bool _restCaptured;

        public SpikeToolSocketRole Role => role;
        public Transform MountPoint => mountPoint != null ? mountPoint : transform;

        private void Awake()
        {
            CaptureRestPose();
        }

        public void Configure(SpikeToolSocketRole socketRole, Transform mount = null)
        {
            role = socketRole;
            mountPoint = mount;
            CaptureRestPose();
        }

        public void CaptureRestPose()
        {
            _restLocalPosition = transform.localPosition;
            _restLocalRotation = transform.localRotation;
            _restCaptured = true;
        }

        public void Attach(GameObject viewModel)
        {
            if (viewModel == null)
            {
                return;
            }

            Transform viewTransform = viewModel.transform;
            viewTransform.SetParent(MountPoint, false);
            viewTransform.localPosition = Vector3.zero;
            viewTransform.localRotation = Quaternion.identity;
            viewTransform.localScale = Vector3.one;
        }

        public void ApplyMotion(in ViewmodelMotionSample sample)
        {
            if (!_restCaptured)
            {
                CaptureRestPose();
            }

            transform.localPosition = _restLocalPosition + sample.PositionOffset;
            transform.localRotation = _restLocalRotation * sample.RotationOffset;
        }

        public void ResetPose()
        {
            if (!_restCaptured)
            {
                return;
            }

            transform.localPosition = _restLocalPosition;
            transform.localRotation = _restLocalRotation;
        }
    }
}
