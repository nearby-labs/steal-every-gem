using UnityEngine;

namespace StealEveryGem.Player.Spike
{
    public struct PlayerMotorTickResult
    {
        public Vector3 Displacement;
        public Vector3 Velocity;
        public float PlanarSpeed;
        public bool Grounded;
        public bool JumpStarted;
        public bool Landed;
        public bool HitCeiling;
        public bool Sprinting;
        public float LandingImpactSpeed;
        public CollisionFlags CollisionFlags;
    }

    /// <summary>
    /// Thin Unity CharacterController adapter around <see cref="PlayerLocomotion"/>.
    /// The gameplay stepping rules remain in the input-independent locomotion object.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class FirstPersonCharacterMotor : MonoBehaviour
    {
        [SerializeField] private PlayerLocomotionTuning tuning = new PlayerLocomotionTuning();

        private CharacterController _characterController;

        public PlayerLocomotion Locomotion { get; } = new PlayerLocomotion();
        public PlayerLocomotionTuning Tuning => tuning;
        public CharacterController CharacterController => _characterController != null ? _characterController : GetComponent<CharacterController>();
        public bool IsGrounded { get; private set; }
        public Vector3 Velocity => Locomotion.Velocity;
        public float PlanarSpeed => Locomotion.PlanarVelocity.magnitude;

        private void Awake()
        {
            EnsureController();
        }

        public PlayerMotorTickResult Tick(in PlayerInputFrame input, Quaternion bodyRotation, float deltaTime)
        {
            EnsureController();
            bool wasGrounded = IsGrounded;
            PlayerLocomotionStep step = Locomotion.Step(input, tuning, bodyRotation, IsGrounded, deltaTime);
            CollisionFlags collisionFlags = _characterController.Move(step.Displacement);
            bool groundedNow = _characterController.isGrounded;
            bool hitCeiling = (collisionFlags & CollisionFlags.Above) != 0;
            Locomotion.NotifyCollision(groundedNow, hitCeiling);
            IsGrounded = groundedNow;

            bool landed = !wasGrounded && groundedNow;
            float landingImpactSpeed = landed ? Mathf.Max(0f, -step.VerticalVelocityBeforeCollision) : 0f;

            PlayerMotorTickResult result = new PlayerMotorTickResult();
            result.Displacement = step.Displacement;
            result.Velocity = step.Velocity;
            result.PlanarSpeed = PlanarSpeed;
            result.Grounded = groundedNow;
            result.JumpStarted = step.JumpStarted;
            result.Landed = landed;
            result.HitCeiling = hitCeiling;
            result.Sprinting = step.Sprinting;
            result.LandingImpactSpeed = landingImpactSpeed;
            result.CollisionFlags = collisionFlags;
            return result;
        }

        public void Teleport(Vector3 position, Quaternion rotation, bool resetVelocity = true)
        {
            EnsureController();
            bool wasEnabled = _characterController.enabled;
            _characterController.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            _characterController.enabled = wasEnabled;
            if (resetVelocity)
            {
                Locomotion.ResetVelocity();
            }

            IsGrounded = false;
        }

        private void EnsureController()
        {
            if (_characterController == null)
            {
                _characterController = GetComponent<CharacterController>();
            }
        }
    }
}
