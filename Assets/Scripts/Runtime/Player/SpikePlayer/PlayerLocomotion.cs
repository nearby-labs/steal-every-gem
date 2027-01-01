using UnityEngine;

namespace StealEveryGem.Player.Spike
{
    public struct PlayerLocomotionStep
    {
        public Vector3 Displacement;
        public Vector3 Velocity;
        public bool JumpStarted;
        public bool Sprinting;
        public float VerticalVelocityBeforeCollision;
    }

    /// <summary>
    /// Character-controller-independent planar locomotion, gravity, jump buffering,
    /// and coyote-time simulation. Collision results are supplied back through
    /// <see cref="NotifyCollision"/> by the motor adapter.
    /// </summary>
    public sealed class PlayerLocomotion
    {
        private Vector3 _planarVelocity;
        private float _verticalVelocity;
        private float _coyoteTimer;
        private float _jumpBufferTimer;
        private float _jumpGroundingIgnoreTimer;
        private bool _grounded;

        public Vector3 PlanarVelocity => _planarVelocity;
        public float VerticalVelocity => _verticalVelocity;
        public Vector3 Velocity => _planarVelocity + Vector3.up * _verticalVelocity;
        public bool IsGrounded => _grounded;
        public float CoyoteTimeRemaining => _coyoteTimer;
        public float JumpBufferTimeRemaining => _jumpBufferTimer;

        public void ResetVelocity()
        {
            _planarVelocity = Vector3.zero;
            _verticalVelocity = 0f;
            _coyoteTimer = 0f;
            _jumpBufferTimer = 0f;
            _jumpGroundingIgnoreTimer = 0f;
        }

        public PlayerLocomotionStep Step(
            in PlayerInputFrame input,
            PlayerLocomotionTuning tuning,
            Quaternion bodyRotation,
            bool grounded,
            float deltaTime)
        {
            if (tuning == null)
            {
                throw new System.ArgumentNullException(nameof(tuning));
            }

            tuning.Sanitize();
            PlayerLocomotionStep result = new PlayerLocomotionStep();
            if (deltaTime <= 0f)
            {
                result.Velocity = Velocity;
                result.VerticalVelocityBeforeCollision = _verticalVelocity;
                return result;
            }

            Vector2 moveInput = input.Move;
            if (moveInput.sqrMagnitude > 1f)
            {
                moveInput.Normalize();
            }

            Vector3 forward = bodyRotation * Vector3.forward;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
            Vector3 right = bodyRotation * Vector3.right;
            right.y = 0f;
            right = right.sqrMagnitude > 0.0001f ? right.normalized : Vector3.right;

            Vector3 desiredDirection = forward * moveInput.y + right * moveInput.x;
            if (desiredDirection.sqrMagnitude > 1f)
            {
                desiredDirection.Normalize();
            }

            bool sprinting = input.SprintHeld && moveInput.y > 0.05f;
            float targetSpeed = sprinting ? tuning.SprintSpeed : tuning.WalkSpeed;
            Vector3 desiredVelocity = desiredDirection * targetSpeed;
            bool hasMoveInput = desiredVelocity.sqrMagnitude > 0.0001f;
            float acceleration = grounded
                ? (hasMoveInput ? tuning.GroundAcceleration : tuning.GroundDeceleration)
                : tuning.AirAcceleration;

            _planarVelocity = Vector3.MoveTowards(_planarVelocity, desiredVelocity, acceleration * deltaTime);

            if (input.JumpPressed)
            {
                _jumpBufferTimer = tuning.JumpBufferTime;
            }
            else
            {
                _jumpBufferTimer = Mathf.Max(0f, _jumpBufferTimer - deltaTime);
            }

            _jumpGroundingIgnoreTimer = Mathf.Max(0f, _jumpGroundingIgnoreTimer - deltaTime);
            bool effectivelyGrounded = grounded && _jumpGroundingIgnoreTimer <= 0f;
            if (effectivelyGrounded)
            {
                _coyoteTimer = tuning.CoyoteTime;
            }
            else
            {
                _coyoteTimer = Mathf.Max(0f, _coyoteTimer - deltaTime);
            }

            bool jumpStarted = _jumpBufferTimer > 0f && _coyoteTimer > 0f;
            if (jumpStarted)
            {
                _verticalVelocity = tuning.JumpVelocity;
                _jumpBufferTimer = 0f;
                _coyoteTimer = 0f;
                _jumpGroundingIgnoreTimer = tuning.JumpGroundingIgnoreTime;
            }
            else if (effectivelyGrounded && _verticalVelocity <= 0f)
            {
                _verticalVelocity = -tuning.GroundSnapVelocity;
            }
            else
            {
                _verticalVelocity -= tuning.Gravity * deltaTime;
            }

            result.Displacement = Velocity * deltaTime;
            result.Velocity = Velocity;
            result.JumpStarted = jumpStarted;
            result.Sprinting = sprinting;
            result.VerticalVelocityBeforeCollision = _verticalVelocity;
            return result;
        }

        public void NotifyCollision(bool grounded, bool hitCeiling)
        {
            if (hitCeiling && _verticalVelocity > 0f)
            {
                _verticalVelocity = 0f;
            }

            if (grounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = 0f;
            }

            _grounded = grounded;
        }
    }
}
