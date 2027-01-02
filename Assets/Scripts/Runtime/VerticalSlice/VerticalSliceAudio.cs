#nullable enable

using UnityEngine;

namespace StealEveryGem.VerticalSlice
{
    /// <summary>
    /// Procedural presentation audio for the first playable slice. Clips are generated at runtime,
    /// so the project has no copied or externally sourced audio assets.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class VerticalSliceAudio : MonoBehaviour
    {
        private AudioSource _source = null!;
        private AudioClip _digClip = null!;
        private AudioClip _fenceClip = null!;
        private AudioClip _purchaseClip = null!;
        private AudioClip _deniedClip = null!;
        private AudioClip _bagFullClip = null!;

        private void Awake()
        {
            _source = GetComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
            _source.volume = 0.72f;
            _digClip = CreateNoiseClip("DigCrunch", 0.115f, 0.32f, 0.22f);
            _fenceClip = CreateToneClip("FenceChime", 0.42f, 880f, 1318f, 0.36f);
            _purchaseClip = CreateToneClip("PurchaseBlip", 0.24f, 520f, 1040f, 0.30f);
            _deniedClip = CreateToneClip("DeniedThunk", 0.19f, 155f, 92f, 0.34f);
            _bagFullClip = CreateToneClip("BagFull", 0.28f, 220f, 164f, 0.32f);
        }

        public void PlayDig(float pitch)
        {
            Play(_digClip, Mathf.Clamp(pitch, 0.75f, 1.5f), 0.30f);
        }

        public void PlayFence()
        {
            Play(_fenceClip, 1f, 0.72f);
        }

        public void PlayPurchase()
        {
            Play(_purchaseClip, 1f, 0.58f);
        }

        public void PlayDenied()
        {
            Play(_deniedClip, 1f, 0.52f);
        }

        public void PlayBagFull()
        {
            Play(_bagFullClip, 1f, 0.62f);
        }

        private void Play(AudioClip clip, float pitch, float volume)
        {
            if (_source == null || clip == null)
            {
                return;
            }

            _source.pitch = pitch;
            _source.PlayOneShot(clip, volume);
        }

        private static AudioClip CreateNoiseClip(string name, float durationSeconds, float brightness, float volume)
        {
            const int sampleRate = 44100;
            int sampleCount = Mathf.CeilToInt(durationSeconds * sampleRate);
            var samples = new float[sampleCount];
            uint state = 0x8f3a29c1u;
            float lowpass = 0f;
            for (int i = 0; i < sampleCount; i++)
            {
                state = state * 1664525u + 1013904223u;
                float white = ((state >> 9) & 0xFFFF) / 32767.5f - 1f;
                lowpass = Mathf.Lerp(lowpass, white, brightness);
                float envelope = 1f - i / (float)sampleCount;
                envelope *= envelope;
                samples[i] = lowpass * envelope * volume;
            }

            var clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip CreateToneClip(string name, float durationSeconds, float startFrequency, float endFrequency, float volume)
        {
            const int sampleRate = 44100;
            int sampleCount = Mathf.CeilToInt(durationSeconds * sampleRate);
            var samples = new float[sampleCount];
            float phase = 0f;
            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)sampleCount;
                float frequency = Mathf.Lerp(startFrequency, endFrequency, Mathf.SmoothStep(0f, 1f, t));
                phase += frequency * Mathf.PI * 2f / sampleRate;
                float envelope = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t));
                float harmonic = Mathf.Sin(phase) + Mathf.Sin(phase * 2.01f) * 0.28f;
                samples[i] = harmonic * envelope * volume * 0.72f;
            }

            var clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
