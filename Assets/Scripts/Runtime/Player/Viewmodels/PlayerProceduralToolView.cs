#nullable enable

using StealEveryGem.Data;
using UnityEngine;

namespace StealEveryGem.Player.Viewmodels
{
    /// <summary>
    /// Presentation-only first-person tool visual. All meshes/material arrangements are generated locally by this lane;
    /// no reference-game art or assets are used.
    /// </summary>
    public sealed class PlayerProceduralToolView : MonoBehaviour
    {
        [SerializeField] private ToolId toolId;
        [SerializeField] private Transform? outputAnchor;
        [SerializeField] private Transform? recoilPart;
        [SerializeField] private Transform? rotatingPart;
        [SerializeField] private Transform? continuousPart;
        [SerializeField] private float actionPulse;
        [SerializeField] private float continuousBlend;
        [SerializeField] private bool continuousActive;
        [SerializeField] private float spinVelocity;
        [SerializeField] private Vector3 recoilLocalOffset = new Vector3(0.0f, 0.0f, -0.035f);
        [SerializeField] private Vector3 recoilLocalEuler = new Vector3(2.2f, 0.0f, 0.0f);

        private Vector3 _recoilBasePosition;
        private Quaternion _recoilBaseRotation = Quaternion.identity;
        private Vector3 _continuousBaseScale = Vector3.one;
        private bool _basesCaptured;

        public ToolId ToolId => toolId;

        public Transform OutputAnchor => outputAnchor != null ? outputAnchor : transform;

        public bool IsVisible => gameObject.activeSelf;

        public void Configure(
            ToolId id,
            Transform output,
            Transform? recoil,
            Transform? rotating,
            Transform? continuous)
        {
            toolId = id;
            outputAnchor = output;
            recoilPart = recoil;
            rotatingPart = rotating;
            continuousPart = continuous;
            CaptureBases();
        }

        public void SetVisible(bool visible)
        {
            if (gameObject.activeSelf != visible)
            {
                gameObject.SetActive(visible);
            }
        }

        public void TriggerAction(float strength)
        {
            actionPulse = Mathf.Min(1.5f, actionPulse + Mathf.Clamp01(strength));
        }

        public void SetContinuousActive(bool active)
        {
            continuousActive = active;
        }

        private void Awake()
        {
            CaptureBases();
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0.0f)
            {
                return;
            }

            actionPulse = Mathf.Max(0.0f, actionPulse - dt * 5.5f);
            continuousBlend = Mathf.MoveTowards(continuousBlend, continuousActive ? 1.0f : 0.0f, dt * 7.0f);
            float pulseCurve = actionPulse * actionPulse;

            if (recoilPart != null)
            {
                recoilPart.localPosition = _recoilBasePosition + recoilLocalOffset * pulseCurve;
                recoilPart.localRotation = _recoilBaseRotation * Quaternion.Euler(recoilLocalEuler * pulseCurve);
            }

            if (rotatingPart != null)
            {
                spinVelocity = Mathf.Lerp(spinVelocity, continuousActive ? 1080.0f : 0.0f, dt * 5.0f);
                if (spinVelocity > 0.01f)
                {
                    rotatingPart.Rotate(0.0f, spinVelocity * dt, 0.0f, Space.Self);
                }
            }

            if (continuousPart != null)
            {
                float scalePulse = 1.0f + continuousBlend * (0.025f + 0.012f * Mathf.Sin(Time.time * 19.0f));
                continuousPart.localScale = new Vector3(
                    _continuousBaseScale.x * scalePulse,
                    _continuousBaseScale.y * scalePulse,
                    _continuousBaseScale.z * scalePulse);
            }
        }

        private void CaptureBases()
        {
            if (_basesCaptured)
            {
                return;
            }

            if (recoilPart != null)
            {
                _recoilBasePosition = recoilPart.localPosition;
                _recoilBaseRotation = recoilPart.localRotation;
            }

            if (continuousPart != null)
            {
                _continuousBaseScale = continuousPart.localScale;
            }

            _basesCaptured = true;
        }
    }
}
