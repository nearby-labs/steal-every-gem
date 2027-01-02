#nullable enable

using System;
using UnityEngine;

namespace StealEveryGem.Player.Movement
{
    /// <summary>Unity CharacterController implementation of the collision/body adapter.</summary>
    public sealed class CharacterControllerBodyAdapter : IPlayerBodyAdapter
    {
        private readonly CharacterController _controller;
        private readonly Transform _eyeTransform;
        private readonly float _standingHeight;
        private readonly float _crouchedHeight;
        private readonly float _standingEyeY;
        private readonly float _crouchedEyeY;
        private readonly Vector3 _standingCenter;
        private float _lastCrouchAmount = -1.0f;

        public CharacterControllerBodyAdapter(
            CharacterController controller,
            Transform eyeTransform,
            float standingHeight,
            float crouchedHeight,
            float standingEyeY,
            float crouchedEyeY)
        {
            _controller = controller ?? throw new ArgumentNullException(nameof(controller));
            _eyeTransform = eyeTransform ?? throw new ArgumentNullException(nameof(eyeTransform));
            if (standingHeight <= 0.1f || crouchedHeight <= 0.1f || crouchedHeight > standingHeight)
            {
                throw new ArgumentOutOfRangeException(nameof(standingHeight), "Body heights must be positive and crouched height cannot exceed standing height.");
            }

            _standingHeight = standingHeight;
            _crouchedHeight = crouchedHeight;
            _standingEyeY = standingEyeY;
            _crouchedEyeY = crouchedEyeY;
            _standingCenter = controller.center;
        }

        public Vector3 Position => _controller.transform.position;

        public bool IsGrounded => _controller.isGrounded;

        public PlayerCollisionFlags Move(Vector3 displacement)
        {
            CollisionFlags flags = _controller.Move(displacement);
            PlayerCollisionFlags result = PlayerCollisionFlags.None;
            if ((flags & CollisionFlags.Sides) != 0)
            {
                result |= PlayerCollisionFlags.Sides;
            }

            if ((flags & CollisionFlags.Above) != 0)
            {
                result |= PlayerCollisionFlags.Above;
            }

            if ((flags & CollisionFlags.Below) != 0)
            {
                result |= PlayerCollisionFlags.Below;
            }

            return result;
        }

        public void Teleport(Vector3 position)
        {
            bool wasEnabled = _controller.enabled;
            _controller.enabled = false;
            _controller.transform.position = position;
            _controller.enabled = wasEnabled;
        }

        public void SetCrouchAmount(float crouchAmount)
        {
            crouchAmount = Mathf.Clamp01(crouchAmount);
            if (Mathf.Abs(crouchAmount - _lastCrouchAmount) < 0.0005f)
            {
                return;
            }

            _lastCrouchAmount = crouchAmount;
            float height = Mathf.Lerp(_standingHeight, _crouchedHeight, crouchAmount);
            float eyeY = Mathf.Lerp(_standingEyeY, _crouchedEyeY, crouchAmount);
            float heightDelta = height - _standingHeight;
            _controller.height = height;
            _controller.center = _standingCenter + new Vector3(0.0f, heightDelta * 0.5f, 0.0f);
            Vector3 eyeLocal = _eyeTransform.localPosition;
            eyeLocal.y = eyeY;
            _eyeTransform.localPosition = eyeLocal;
        }
    }
}
