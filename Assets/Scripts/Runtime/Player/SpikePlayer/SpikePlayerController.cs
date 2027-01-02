using UnityEngine;

namespace StealEveryGem.Player.Spike
{
    /// <summary>
    /// Coordinates input, look, locomotion, camera feel, interaction priority, and tool use.
    /// <see cref="Tick"/> is deliberately input-independent so tests, bots, replay, or future
    /// netcode can drive the exact same control path without the Input System.
    /// </summary>
    [RequireComponent(typeof(FirstPersonCharacterMotor))]
    [RequireComponent(typeof(SpikePlayerInputSource))]
    [RequireComponent(typeof(SpikePlayerInteraction))]
    [RequireComponent(typeof(SpikeToolHotbarController))]
    public sealed class SpikePlayerController : MonoBehaviour
    {
        [SerializeField] private PlayerLookTuning lookTuning = new PlayerLookTuning();
        [SerializeField] private bool pollInputInUpdate = true;
        [SerializeField] private bool inputEnabled = true;

        private FirstPersonCharacterMotor _motor;
        private SpikePlayerInputSource _inputSource;
        private FirstPersonCameraFeel _cameraFeel;
        private SpikePlayerInteraction _interaction;
        private SpikeToolHotbarController _toolHotbar;
        private bool _dependencyErrorLogged;

        public PlayerLookState LookState { get; } = new PlayerLookState();
        public PlayerLookTuning LookTuning => lookTuning;
        public FirstPersonCharacterMotor Motor => _motor;
        public FirstPersonCameraFeel CameraFeel => _cameraFeel;
        public SpikePlayerInteraction Interaction => _interaction;
        public SpikeToolHotbarController ToolHotbar => _toolHotbar;
        public PlayerMotorTickResult LastMotorResult { get; private set; }
        public CameraFeelSample LastCameraSample { get; private set; }

        public bool InputEnabled
        {
            get => inputEnabled;
            set => inputEnabled = value;
        }

        public bool PollInputInUpdate
        {
            get => pollInputInUpdate;
            set => pollInputInUpdate = value;
        }

        public ISpikeInteractable FocusedInteractable => _interaction != null ? _interaction.FocusedTarget : null;
        public string FocusedInteractionVerb => _interaction != null ? _interaction.FocusedVerb : string.Empty;
        public SpikeToolDefinition ActiveTool => _toolHotbar != null ? _toolHotbar.ActiveDefinition : null;

        private void Awake()
        {
            RefreshDependencies();
        }

        private void Update()
        {
            if (!pollInputInUpdate)
            {
                return;
            }

            PlayerInputFrame frame = inputEnabled && _inputSource != null ? _inputSource.ReadFrame() : PlayerInputFrame.Empty;
            Tick(frame, Time.deltaTime);
        }

        public void RefreshDependencies()
        {
            _motor = GetComponent<FirstPersonCharacterMotor>();
            _inputSource = GetComponent<SpikePlayerInputSource>();
            _interaction = GetComponent<SpikePlayerInteraction>();
            _toolHotbar = GetComponent<SpikeToolHotbarController>();
            _cameraFeel = GetComponentInChildren<FirstPersonCameraFeel>(true);
        }

        /// <summary>
        /// Advances all player-control systems using a caller-supplied input sample.
        /// Interaction targets consume use input before the hotbar receives it.
        /// </summary>
        public void Tick(in PlayerInputFrame input, float deltaTime)
        {
            if (!HasRequiredDependencies())
            {
                return;
            }

            PlayerInputFrame sanitizedInput = input;
            sanitizedInput.Move = Sanitize(input.Move);
            sanitizedInput.MouseLookDelta = Sanitize(input.MouseLookDelta);
            sanitizedInput.StickLook = Sanitize(input.StickLook);
            if (!float.IsFinite(deltaTime) || deltaTime < 0f)
            {
                deltaTime = 0f;
            }

            LookState.Apply(sanitizedInput, lookTuning, deltaTime);
            transform.rotation = LookState.BodyRotation;

            LastMotorResult = _motor.Tick(sanitizedInput, LookState.BodyRotation, deltaTime);
            LastCameraSample = _cameraFeel.Tick(
                LookState.CameraLocalRotation,
                LastMotorResult.PlanarSpeed,
                LastMotorResult.Sprinting,
                LastMotorResult.Grounded,
                deltaTime);

            if (LastMotorResult.Landed)
            {
                _cameraFeel.AddLandImpact(LastMotorResult.LandingImpactSpeed);
            }

            bool interactionOccupiesUseInput = _interaction.Tick(this, sanitizedInput);
            _toolHotbar.Tick(sanitizedInput, LookState.LastAppliedDeltaDegrees, deltaTime, !interactionOccupiesUseInput);
        }


        private static Vector2 Sanitize(Vector2 value)
        {
            return float.IsFinite(value.x) && float.IsFinite(value.y) ? value : Vector2.zero;
        }

        public void SetLook(float yawDegrees, float pitchDegrees)
        {
            LookState.ResetLook(yawDegrees, pitchDegrees);
            transform.rotation = LookState.BodyRotation;
        }

        public void Teleport(Vector3 position, Quaternion rotation, bool resetVelocity = true)
        {
            if (_motor == null)
            {
                RefreshDependencies();
            }

            if (_motor != null)
            {
                _motor.Teleport(position, rotation, resetVelocity);
                SetLook(rotation.eulerAngles.y, 0f);
            }
        }

        private bool HasRequiredDependencies()
        {
            RefreshDependencies();
            bool valid = _motor != null
                && _inputSource != null
                && _interaction != null
                && _toolHotbar != null
                && _cameraFeel != null;

            if (!valid && !_dependencyErrorLogged)
            {
                _dependencyErrorLogged = true;
                Debug.LogError(
                    "SpikePlayerController requires FirstPersonCharacterMotor, SpikePlayerInputSource, " +
                    "SpikePlayerInteraction, SpikeToolHotbarController, and a child FirstPersonCameraFeel. " +
                    "Use SpikePlayerRigFactory.CreateRig for a complete lane-owned rig.",
                    this);
            }

            return valid;
        }
    }
}
