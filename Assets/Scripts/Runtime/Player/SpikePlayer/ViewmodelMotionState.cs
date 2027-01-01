using UnityEngine;

namespace StealEveryGem.Player.Spike
{
    public struct ViewmodelMotionSample
    {
        public Vector3 PositionOffset;
        public Quaternion RotationOffset;
        public float EquipNormalizedTime;
    }

    /// <summary>
    /// Input-independent first-person viewmodel sway, equip raise, and use-kick state.
    /// </summary>
    public sealed class ViewmodelMotionState
    {
        private Vector2 _lookSwayDegrees;
        private Vector3 _swayPosition;
        private Vector3 _swayRotationDegrees;
        private SpringVector3 _usePosition;
        private SpringVector3 _useRotation;
        private float _equipElapsed;

        public float EquipNormalizedTime { get; private set; }
        public Vector3 UsePositionOffset => _usePosition.Value;
        public Vector3 UseRotationOffsetDegrees => _useRotation.Value;

        public void BeginEquip()
        {
            _equipElapsed = 0f;
            EquipNormalizedTime = 0f;
            _usePosition.Reset();
            _useRotation.Reset();
        }

        public void AddLookInput(Vector2 appliedLookDegrees)
        {
            _lookSwayDegrees += appliedLookDegrees;
        }

        public void AddUseKick(ViewmodelMotionTuning tuning, float strength = 1f)
        {
            if (tuning == null)
            {
                throw new System.ArgumentNullException(nameof(tuning));
            }

            tuning.Sanitize();
            _usePosition.AddImpulse(tuning.UsePositionImpulse * strength);
            _useRotation.AddImpulse(tuning.UseRotationImpulseDegreesPerSecond * strength);
        }

        public ViewmodelMotionSample Update(ViewmodelMotionTuning tuning, float deltaTime)
        {
            if (tuning == null)
            {
                throw new System.ArgumentNullException(nameof(tuning));
            }

            tuning.Sanitize();
            if (deltaTime <= 0f)
            {
                return CurrentSample(tuning);
            }

            float maximumSway = tuning.MaximumLookSwayDegrees;
            _lookSwayDegrees.x = Mathf.Clamp(_lookSwayDegrees.x, -maximumSway, maximumSway);
            _lookSwayDegrees.y = Mathf.Clamp(_lookSwayDegrees.y, -maximumSway, maximumSway);

            float returnBlend = ExponentialBlend(tuning.LookSwayReturnSpeed, deltaTime);
            _lookSwayDegrees = Vector2.Lerp(_lookSwayDegrees, Vector2.zero, returnBlend);

            Vector3 targetSwayPosition = new Vector3(
                -_lookSwayDegrees.x * tuning.PositionSwayPerLookDegree,
                _lookSwayDegrees.y * tuning.PositionSwayPerLookDegree,
                0f);
            Vector3 targetSwayRotation = new Vector3(
                _lookSwayDegrees.y * tuning.RotationSwayPerLookDegree,
                -_lookSwayDegrees.x * tuning.RotationSwayPerLookDegree,
                _lookSwayDegrees.x * tuning.RotationSwayPerLookDegree * 0.2f);

            float followBlend = ExponentialBlend(tuning.SwayFollowSpeed, deltaTime);
            _swayPosition = Vector3.Lerp(_swayPosition, targetSwayPosition, followBlend);
            _swayRotationDegrees = Vector3.Lerp(_swayRotationDegrees, targetSwayRotation, followBlend);

            _usePosition.Update(tuning.UseSpringFrequency, tuning.UseSpringDamping, deltaTime);
            _useRotation.Update(tuning.UseSpringFrequency, tuning.UseSpringDamping, deltaTime);

            _equipElapsed += deltaTime;
            EquipNormalizedTime = Mathf.Clamp01(_equipElapsed / tuning.EquipDuration);
            return CurrentSample(tuning);
        }

        private ViewmodelMotionSample CurrentSample(ViewmodelMotionTuning tuning)
        {
            float equipT = EquipNormalizedTime;
            float easeOut = 1f - Mathf.Pow(1f - equipT, 3f);
            float equipDrop = (1f - easeOut) * tuning.EquipDropDistance;

            ViewmodelMotionSample sample = new ViewmodelMotionSample();
            sample.PositionOffset = _swayPosition + _usePosition.Value + Vector3.down * equipDrop;
            sample.RotationOffset = SpikeQuaternionMath.EulerDegrees(_swayRotationDegrees + _useRotation.Value);
            sample.EquipNormalizedTime = equipT;
            return sample;
        }

        private static float ExponentialBlend(float responseSpeed, float deltaTime)
        {
            return 1f - Mathf.Exp(-Mathf.Max(0f, responseSpeed) * deltaTime);
        }
    }
}
