#nullable enable

using UnityEngine;

namespace StealEveryGem.Audio
{
    /// <summary>
    /// Lightweight selective raycast occlusion for important looping emitters. Ticked by AudioLoopController;
    /// performs at most one raycast per emitter every 0.16 seconds.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class AudioOcclusionController : MonoBehaviour
    {
        private AudioSource? _source;
        private AudioLowPassFilter? _lowPass;
        private Transform? _listener;
        private readonly RaycastHit[] _hits = new RaycastHit[8];
        private float _timeUntilProbe;
        private bool _enabledForSpatial;
        private bool _searchedForListener;

        public float OcclusionGain { get; private set; } = 1.0f;

        public float CurrentCutoff { get; private set; } = 22000.0f;

        public bool IsOccluded { get; private set; }

        public void Configure(AudioSource source, AudioLowPassFilter lowPass)
        {
            _source = source;
            _lowPass = lowPass;
        }

        public void SetListener(Transform listener)
        {
            _listener = listener;
            _searchedForListener = listener != null;
        }

        public void SetEnabled(bool enabledForSpatial)
        {
            _enabledForSpatial = enabledForSpatial;
            if (!enabledForSpatial)
            {
                IsOccluded = false;
                OcclusionGain = 1.0f;
                CurrentCutoff = 22000.0f;
            }
        }

        public void TickOcclusion(float deltaSeconds)
        {
            if (!_enabledForSpatial || _source == null)
            {
                return;
            }

            EnsureListener();
            if (_listener == null)
            {
                return;
            }

            _timeUntilProbe -= Mathf.Max(0.0f, deltaSeconds);
            if (_timeUntilProbe <= 0.0f)
            {
                _timeUntilProbe = 0.16f;
                Vector3 from = _listener.position;
                Vector3 to = _source.transform.position;
                Vector3 delta = to - from;
                float distance = delta.magnitude;
                bool occluded = false;
                if (distance > 0.25f)
                {
                    Vector3 direction = delta / distance;
                    int hitCount = Physics.RaycastNonAlloc(new Ray(from, direction), _hits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    for (int hitIndex = 0; hitIndex < hitCount; hitIndex++)
                    {
                        RaycastHit hit = _hits[hitIndex];
                        bool emitterHousing = hit.distance >= distance - 0.35f;
                        bool listenerHousing = hit.distance <= 0.25f;
                        bool ownTransform = hit.transform == _source.transform || hit.transform.IsChildOf(_source.transform);
                        if (!emitterHousing && !listenerHousing && !ownTransform)
                        {
                            occluded = true;
                            break;
                        }
                    }
                }

                IsOccluded = occluded;
            }

            float targetGain = IsOccluded ? 0.55f : 1.0f;
            float targetCutoff = IsOccluded ? 1450.0f : 22000.0f;
            float rate = Mathf.Max(0.001f, deltaSeconds) * 7.0f;
            OcclusionGain = Mathf.MoveTowards(OcclusionGain, targetGain, rate);
            CurrentCutoff = Mathf.MoveTowards(CurrentCutoff, targetCutoff, rate * 9000.0f);
        }

        private void EnsureListener()
        {
            if (_listener != null || _searchedForListener)
            {
                return;
            }

            _searchedForListener = true;
            AudioListener listener = Object.FindAnyObjectByType<AudioListener>();
            if (listener != null)
            {
                _listener = listener.transform;
            }
        }
    }
}
