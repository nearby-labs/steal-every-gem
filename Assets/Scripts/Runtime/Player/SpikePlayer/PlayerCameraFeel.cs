using UnityEngine;

namespace StealEveryGem.Player.Spike
{
    public struct CameraFeelSample
    {
        public Vector3 PositionOffset;
        public Quaternion RotationOffset;
        public float FieldOfView;
        public float BobWeight;
        public float BobPhaseRadians;
    }

    /// <summary>
    /// Deterministic head-bob, sprint FOV, impact, and impulse-kick calculator.
    /// It has no Input System or MonoBehaviour dependency and is directly unit-testable.
    /// </summary>
    public sealed class PlayerCameraFeel
    {
        private float _bobPhase;
        private float _bobWeight;
        private float _smoothedBaseFov;
        private bool _hasSmoothedFov;
        private SpringVector3 _positionKick;
        private SpringVector3 _rotationKick;
        private SpringFloat _fovKick;

        public float BobWeight => _bobWeight;
        public float BobPhaseRadians => _bobPhase;
        public Vector3 PositionKick => _positionKick.Value;
        public Vector3 RotationKickDegrees => _rotationKick.Value;
        public float FieldOfViewKick => _fovKick.Value;

        public void Reset(float baseFieldOfView)
        {
            _bobPhase = 0f;
            _bobWeight = 0f;
            _smoothedBaseFov = baseFieldOfView;
            _hasSmoothedFov = true;
            _positionKick.Reset();
            _rotationKick.Reset();
            _fovKick.Reset();
        }

        public CameraFeelSample Update(
            float planarSpeed,
            bool sprinting,
            bool grounded,
            PlayerCameraFeelTuning tuning,
            float deltaTime)
        {
            if (tuning == null)
            {
                throw new System.ArgumentNullException(nameof(tuning));
            }

            tuning.Sanitize();
            if (!float.IsFinite(planarSpeed))
            {
                planarSpeed = 0f;
            }

            if (!float.IsFinite(deltaTime) || deltaTime < 0f)
            {
                deltaTime = 0f;
            }

            if (deltaTime <= 0f)
            {
                if (!_hasSmoothedFov)
                {
                    _smoothedBaseFov = tuning.BaseFieldOfView + (sprinting ? tuning.SprintFieldOfViewIncrease : 0f);
                    _hasSmoothedFov = true;
                }

                return CurrentSample(tuning, planarSpeed);
            }

            float targetBobWeight = grounded && planarSpeed >= tuning.MinimumBobSpeed ? 1f : 0f;
            float bobBlend = ExponentialBlend(tuning.BobBlendSpeed, deltaTime);
            _bobWeight = Mathf.Lerp(_bobWeight, targetBobWeight, bobBlend);

            if (grounded && planarSpeed >= tuning.MinimumBobSpeed)
            {
                float stridesPerSecond = planarSpeed / tuning.StrideLength;
                _bobPhase = Mathf.Repeat(_bobPhase + stridesPerSecond * Mathf.PI * 2f * deltaTime, Mathf.PI * 2f);
            }

            _positionKick.Update(tuning.KickSpringFrequency, tuning.KickSpringDamping, deltaTime);
            _rotationKick.Update(tuning.KickSpringFrequency, tuning.KickSpringDamping, deltaTime);
            _fovKick.Update(tuning.FovKickFrequency, tuning.FovKickDamping, deltaTime);

            float targetBaseFov = tuning.BaseFieldOfView + (sprinting ? tuning.SprintFieldOfViewIncrease : 0f);
            if (!_hasSmoothedFov)
            {
                _smoothedBaseFov = targetBaseFov;
                _hasSmoothedFov = true;
            }
            else
            {
                _smoothedBaseFov = Mathf.Lerp(
                    _smoothedBaseFov,
                    targetBaseFov,
                    ExponentialBlend(tuning.FieldOfViewResponseSpeed, deltaTime));
            }

            return CurrentSample(tuning, planarSpeed);
        }

        public void AddKick(Vector3 positionImpulse, Vector3 rotationImpulseDegreesPerSecond, float fovImpulseDegreesPerSecond)
        {
            _positionKick.AddImpulse(positionImpulse);
            _rotationKick.AddImpulse(rotationImpulseDegreesPerSecond);
            _fovKick.AddImpulse(fovImpulseDegreesPerSecond);
        }

        public void AddLandImpact(float impactSpeed, PlayerCameraFeelTuning tuning)
        {
            if (tuning == null || impactSpeed <= 0f)
            {
                return;
            }

            tuning.Sanitize();
            float strength = Mathf.Min(impactSpeed * tuning.LandingKickVelocityScale, tuning.MaximumLandingKickVelocity);
            if (strength <= 0f)
            {
                return;
            }

            AddKick(
                new Vector3(0f, -strength, 0f),
                new Vector3(strength * tuning.LandingRotationDegrees, 0f, 0f),
                -strength * 5f);
        }

        private CameraFeelSample CurrentSample(PlayerCameraFeelTuning tuning, float planarSpeed)
        {
            float speedScale = Mathf.Clamp01(planarSpeed / tuning.BobReferenceSpeed);
            float amplitudeScale = Mathf.Lerp(0.35f, 1f, speedScale) * _bobWeight;
            float lateral = Mathf.Cos(_bobPhase) * tuning.BobLateralAmplitude * amplitudeScale;
            float vertical = -Mathf.Abs(Mathf.Sin(_bobPhase)) * tuning.BobPositionAmplitude * amplitudeScale;
            Vector3 bobPosition = new Vector3(lateral, vertical, 0f);

            float roll = Mathf.Sin(_bobPhase) * tuning.BobRotationDegrees * amplitudeScale;
            float pitch = Mathf.Sin(_bobPhase * 2f) * tuning.BobRotationDegrees * 0.35f * amplitudeScale;
            Quaternion bobRotation = SpikeQuaternionMath.EulerDegrees(pitch, 0f, roll);

            CameraFeelSample sample = new CameraFeelSample();
            sample.PositionOffset = bobPosition + _positionKick.Value;
            sample.RotationOffset = bobRotation * SpikeQuaternionMath.EulerDegrees(_rotationKick.Value);
            sample.FieldOfView = _smoothedBaseFov + _fovKick.Value;
            sample.BobWeight = _bobWeight;
            sample.BobPhaseRadians = _bobPhase;
            return sample;
        }

        private static float ExponentialBlend(float responseSpeed, float deltaTime)
        {
            return 1f - Mathf.Exp(-Mathf.Max(0f, responseSpeed) * deltaTime);
        }
    }
}
