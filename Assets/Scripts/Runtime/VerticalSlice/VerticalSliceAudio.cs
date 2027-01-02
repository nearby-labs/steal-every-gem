#nullable enable

using UnityEngine;

namespace StealEveryGem.VerticalSlice
{
    /// <summary>
    /// Original procedural presentation audio for the playable slice. All beds, gem grains,
    /// machine gestures, and interface cues are synthesized at runtime; no copied audio assets are used.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class VerticalSliceAudio : MonoBehaviour, IVerticalSliceAudioSink
    {
        private const int SampleRate = 44100;

        private AudioSource[] _voices = null!;
        private AudioSource _atmosphereSource = null!;
        private AudioClip[] _digClips = null!;
        private AudioClip[] _fenceClips = null!;
        private AudioClip _purchaseClip = null!;
        private AudioClip _deniedClip = null!;
        private AudioClip _bagFullClip = null!;
        private AudioClip _descendClip = null!;
        private int _voiceIndex;
        private int _digClipIndex;

        private void Awake()
        {
            CreateVoices();
            _digClips = new[]
            {
                CreateGemClusterClip("GemCluster_CloseA", 0x1711u, 1.00f),
                CreateGemClusterClip("GemCluster_CloseB", 0x9281u, 1.08f),
                CreateGemClusterClip("GemCluster_CloseC", 0x44a7u, 0.94f),
                CreateGemClusterClip("GemCluster_CloseD", 0xbeefu, 1.14f),
            };
            _fenceClips = new[]
            {
                CreateFenceCascadeClip("FencePour_Small", 1.15f, 34, 0x3811u),
                CreateFenceCascadeClip("FencePour_Medium", 1.65f, 72, 0x7341u),
                CreateFenceCascadeClip("FencePour_Large", 2.25f, 126, 0xa911u),
            };
            _purchaseClip = CreatePurchaseClip();
            _deniedClip = CreateToneClip("DeniedThunk", 0.19f, 155f, 92f, 0.34f);
            _bagFullClip = CreateBagFullClip();
            _descendClip = CreateDescendClip();
            CreateAtmosphere();
        }

        public void PlayDig(float pitch)
        {
            AudioClip clip = _digClips[_digClipIndex];
            _digClipIndex = (_digClipIndex + 1) % _digClips.Length;
            Play(clip, Mathf.Clamp(pitch, 0.75f, 1.5f), 0.34f);
        }

        public void PlayFence()
        {
            PlayFence(0UL);
        }

        public void PlayFence(ulong gemCount)
        {
            int clipIndex = gemCount >= 500UL ? 2 : gemCount >= 80UL ? 1 : 0;
            Play(_fenceClips[clipIndex], 1f, 0.74f);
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

        public void PlayDescend()
        {
            Play(_descendClip, 1f, 0.66f);
        }

        private void CreateVoices()
        {
            _voices = new AudioSource[6];
            _voices[0] = GetComponent<AudioSource>();
            for (int i = 1; i < _voices.Length; i++)
            {
                var voiceObject = new GameObject("VerticalSliceAudioVoice" + i);
                voiceObject.transform.SetParent(transform, false);
                _voices[i] = voiceObject.AddComponent<AudioSource>();
            }

            for (int i = 0; i < _voices.Length; i++)
            {
                _voices[i].playOnAwake = false;
                _voices[i].spatialBlend = 0f;
                _voices[i].volume = 1f;
            }
        }

        private void CreateAtmosphere()
        {
            var atmosphereObject = new GameObject("VaultAtmosphereSource");
            atmosphereObject.transform.SetParent(transform, false);
            _atmosphereSource = atmosphereObject.AddComponent<AudioSource>();
            _atmosphereSource.playOnAwake = false;
            _atmosphereSource.spatialBlend = 0f;
            _atmosphereSource.loop = true;
            _atmosphereSource.volume = 0.46f;
            _atmosphereSource.clip = CreateVaultAtmosphereClip();
            _atmosphereSource.Play();
        }

        private void Play(AudioClip clip, float pitch, float volume)
        {
            if (_voices == null || _voices.Length == 0 || clip == null)
            {
                return;
            }

            AudioSource voice = _voices[_voiceIndex];
            _voiceIndex = (_voiceIndex + 1) % _voices.Length;
            voice.pitch = pitch;
            voice.PlayOneShot(clip, volume);
        }

        private static AudioClip CreateGemClusterClip(string name, uint seed, float tierPitch)
        {
            const float durationSeconds = 0.21f;
            int sampleCount = Mathf.CeilToInt(durationSeconds * SampleRate);
            var samples = new float[sampleCount];
            uint state = seed;
            int grainCount = 3 + (int)(Next01(ref state) * 3f);
            for (int grain = 0; grain < grainCount; grain++)
            {
                float startSeconds = Next01(ref state) * 0.055f + grain * 0.012f;
                float duration = 0.028f + Next01(ref state) * 0.042f;
                float bodyHz = (430f + Next01(ref state) * 180f) * tierPitch;
                float crystalHz = (1560f + Next01(ref state) * 520f) * tierPitch;
                float amplitude = 0.24f + Next01(ref state) * 0.18f;
                AddGemGrain(samples, startSeconds, duration, bodyHz, crystalHz, amplitude, ref state);
            }

            Normalize(samples, 0.76f);
            return CreateClip(name, samples);
        }

        private static AudioClip CreateFenceCascadeClip(string name, float durationSeconds, int grainCount, uint seed)
        {
            int sampleCount = Mathf.CeilToInt(durationSeconds * SampleRate);
            var samples = new float[sampleCount];
            uint state = seed;

            for (int i = 0; i < sampleCount; i++)
            {
                float time = i / (float)SampleRate;
                float pourEnvelope = Mathf.Clamp01(time / 0.08f) * Mathf.Clamp01((durationSeconds * 0.72f - time) / 0.22f);
                float funnel = Mathf.Sin(Mathf.PI * 2f * 320f * time) * 0.018f
                    + Mathf.Sin(Mathf.PI * 2f * 520f * time + 0.8f) * 0.012f
                    + Mathf.Sin(Mathf.PI * 2f * 790f * time + 1.7f) * 0.007f;
                float mechanical = Mathf.Sin(Mathf.PI * 2f * 112f * time) * 0.016f;
                samples[i] += (funnel + mechanical) * pourEnvelope;
            }

            for (int grain = 0; grain < grainCount; grain++)
            {
                float progress = Next01(ref state);
                progress *= progress;
                float startSeconds = 0.04f + progress * durationSeconds * 0.62f;
                float duration = 0.018f + Next01(ref state) * 0.038f;
                float bodyHz = 460f + Next01(ref state) * 260f;
                float crystalHz = 1500f + Next01(ref state) * 780f;
                float amplitude = 0.12f + Next01(ref state) * 0.20f;
                AddGemGrain(samples, startSeconds, duration, bodyHz, crystalHz, amplitude, ref state);
            }

            float ratchetStart = durationSeconds * 0.55f;
            float ratchetEnd = durationSeconds * 0.78f;
            for (float clickTime = ratchetStart; clickTime < ratchetEnd; clickTime += 0.052f + Next01(ref state) * 0.018f)
            {
                AddNoiseTransient(samples, clickTime, 0.008f, 2100f + Next01(ref state) * 500f, 0.16f, ref state);
            }

            AddBell(samples, durationSeconds * 0.78f, 740f, 0.46f, 0.42f);
            AddBell(samples, durationSeconds * 0.78f + 0.025f, 1485f, 0.34f, 0.20f);
            Normalize(samples, 0.78f);
            return CreateClip(name, samples);
        }

        private static AudioClip CreatePurchaseClip()
        {
            const float durationSeconds = 0.48f;
            int sampleCount = Mathf.CeilToInt(durationSeconds * SampleRate);
            var samples = new float[sampleCount];
            uint state = 0x511edu;
            for (float clickTime = 0.025f; clickTime < 0.22f; clickTime += 0.046f)
            {
                AddNoiseTransient(samples, clickTime, 0.009f, 1500f, 0.16f, ref state);
            }

            AddBell(samples, 0.16f, 520f, 0.24f, 0.32f);
            AddBell(samples, 0.2f, 1040f, 0.22f, 0.28f);
            Normalize(samples, 0.72f);
            return CreateClip("PurchaseRegister", samples);
        }

        private static AudioClip CreateBagFullClip()
        {
            const float durationSeconds = 0.42f;
            int sampleCount = Mathf.CeilToInt(durationSeconds * SampleRate);
            var samples = new float[sampleCount];
            AddBell(samples, 0.02f, 220f, 0.22f, 0.34f);
            AddBell(samples, 0.18f, 164f, 0.22f, 0.32f);
            Normalize(samples, 0.70f);
            return CreateClip("BagFullPressure", samples);
        }

        private static AudioClip CreateDescendClip()
        {
            const float durationSeconds = 1.35f;
            int sampleCount = Mathf.CeilToInt(durationSeconds * SampleRate);
            var samples = new float[sampleCount];
            uint state = 0xd35eedu;
            for (int i = 0; i < sampleCount; i++)
            {
                float time = i / (float)SampleRate;
                float progress = time / durationSeconds;
                float sweepHz = Mathf.Lerp(180f, 52f, progress);
                float envelope = Mathf.Clamp01(time / 0.05f) * Mathf.Clamp01((durationSeconds - time) / 0.42f);
                samples[i] += Mathf.Sin(Mathf.PI * 2f * sweepHz * time) * 0.18f * envelope;
                samples[i] += Mathf.Sin(Mathf.PI * 2f * sweepHz * 0.5f * time + 0.4f) * 0.11f * envelope;
            }

            for (float impact = 0.12f; impact < 0.78f; impact += 0.18f)
            {
                AddNoiseTransient(samples, impact, 0.026f, 260f + Next01(ref state) * 90f, 0.22f, ref state);
            }

            AddBell(samples, 0.86f, 392f, 0.36f, 0.32f);
            AddBell(samples, 0.91f, 784f, 0.30f, 0.18f);
            Normalize(samples, 0.72f);
            return CreateClip("HatchDescend", samples);
        }

        private static AudioClip CreateVaultAtmosphereClip()
        {
            const float durationSeconds = 16f;
            int sampleCount = Mathf.CeilToInt(durationSeconds * SampleRate);
            var samples = new float[sampleCount];
            for (int i = 0; i < sampleCount; i++)
            {
                float time = i / (float)SampleRate;
                float slowBreath = 0.78f + 0.22f * Mathf.Sin(Mathf.PI * 2f * 0.0625f * time);
                float harmonicBreath = 0.84f + 0.16f * Mathf.Sin(Mathf.PI * 2f * 0.125f * time + 1.2f);
                samples[i] =
                    Mathf.Sin(Mathf.PI * 2f * 55f * time) * 0.055f * slowBreath
                    + Mathf.Sin(Mathf.PI * 2f * 82.5f * time + 0.7f) * 0.025f * harmonicBreath
                    + Mathf.Sin(Mathf.PI * 2f * 110f * time + 1.8f) * 0.012f;
            }

            float[] melody =
            {
                587.33f, 880.00f, 698.46f, 1046.50f,
                880.00f, 783.99f, 698.46f, 587.33f,
                659.25f, 880.00f, 1046.50f, 1318.51f,
                1174.66f, 880.00f,
            };
            for (int note = 0; note < melody.Length; note++)
            {
                float start = 0.55f + note * 0.92f;
                float emphasis = note % 4 == 0 ? 0.23f : 0.16f;
                AddMusicBoxNote(samples, start, melody[note], 1.15f, emphasis);
            }

            Normalize(samples, 0.42f);
            return CreateClip("VaultAtmosphere_MusicBoxDrone", samples);
        }

        private static void AddGemGrain(float[] samples, float startSeconds, float durationSeconds, float bodyHz, float crystalHz, float amplitude, ref uint state)
        {
            int start = Mathf.Clamp(Mathf.RoundToInt(startSeconds * SampleRate), 0, samples.Length - 1);
            int length = Mathf.Min(Mathf.CeilToInt(durationSeconds * SampleRate), samples.Length - start);
            float phaseA = Next01(ref state) * Mathf.PI * 2f;
            float phaseB = Next01(ref state) * Mathf.PI * 2f;
            float phaseC = Next01(ref state) * Mathf.PI * 2f;
            for (int i = 0; i < length; i++)
            {
                float time = i / (float)SampleRate;
                float progress = i / (float)length;
                float envelope = Mathf.Pow(Mathf.Sin(Mathf.PI * progress), 1.45f);
                float bodyDecay = Mathf.Exp(-time / 0.095f);
                float crystalDecay = Mathf.Exp(-time / 0.038f);
                float body = Mathf.Sin(Mathf.PI * 2f * bodyHz * time + phaseA) * bodyDecay * 0.42f;
                float crystal =
                    Mathf.Sin(Mathf.PI * 2f * crystalHz * time + phaseB) * crystalDecay * 0.52f
                    + Mathf.Sin(Mathf.PI * 2f * crystalHz * 2.19f * time + phaseC) * crystalDecay * 0.18f;
                float transient = time < 0.0035f ? (Next01(ref state) * 2f - 1f) * (1f - time / 0.0035f) * 0.28f : 0f;
                samples[start + i] += (body + crystal + transient) * envelope * amplitude;
            }
        }

        private static void AddNoiseTransient(float[] samples, float startSeconds, float durationSeconds, float centerHz, float amplitude, ref uint state)
        {
            int start = Mathf.Clamp(Mathf.RoundToInt(startSeconds * SampleRate), 0, samples.Length - 1);
            int length = Mathf.Min(Mathf.CeilToInt(durationSeconds * SampleRate), samples.Length - start);
            float phase = Next01(ref state) * Mathf.PI * 2f;
            for (int i = 0; i < length; i++)
            {
                float time = i / (float)SampleRate;
                float progress = i / (float)length;
                float envelope = Mathf.Sin(Mathf.PI * progress);
                float noise = Next01(ref state) * 2f - 1f;
                float ring = Mathf.Sin(Mathf.PI * 2f * centerHz * time + phase);
                samples[start + i] += (noise * 0.35f + ring * 0.65f) * envelope * amplitude;
            }
        }

        private static void AddBell(float[] samples, float startSeconds, float frequency, float durationSeconds, float amplitude)
        {
            int start = Mathf.Clamp(Mathf.RoundToInt(startSeconds * SampleRate), 0, samples.Length - 1);
            int length = Mathf.Min(Mathf.CeilToInt(durationSeconds * SampleRate), samples.Length - start);
            for (int i = 0; i < length; i++)
            {
                float time = i / (float)SampleRate;
                float decay = Mathf.Exp(-time / (durationSeconds * 0.32f));
                float attack = Mathf.Clamp01(time / 0.006f);
                float signal = Mathf.Sin(Mathf.PI * 2f * frequency * time)
                    + Mathf.Sin(Mathf.PI * 2f * frequency * 2.01f * time) * 0.24f
                    + Mathf.Sin(Mathf.PI * 2f * frequency * 0.5f * time) * 0.16f;
                samples[start + i] += signal * decay * attack * amplitude;
            }
        }

        private static void AddMusicBoxNote(float[] samples, float startSeconds, float frequency, float durationSeconds, float amplitude)
        {
            int start = Mathf.Clamp(Mathf.RoundToInt(startSeconds * SampleRate), 0, samples.Length - 1);
            int length = Mathf.Min(Mathf.CeilToInt(durationSeconds * SampleRate), samples.Length - start);
            for (int i = 0; i < length; i++)
            {
                float time = i / (float)SampleRate;
                float attack = Mathf.Clamp01(time / 0.004f);
                float decay = Mathf.Exp(-time / 0.31f);
                float signal = Mathf.Sin(Mathf.PI * 2f * frequency * time)
                    + Mathf.Sin(Mathf.PI * 2f * frequency * 2.76f * time) * 0.22f
                    + Mathf.Sin(Mathf.PI * 2f * frequency * 5.4f * time) * 0.055f;
                samples[start + i] += signal * attack * decay * amplitude;
            }
        }

        private static AudioClip CreateToneClip(string name, float durationSeconds, float startFrequency, float endFrequency, float volume)
        {
            int sampleCount = Mathf.CeilToInt(durationSeconds * SampleRate);
            var samples = new float[sampleCount];
            float phase = 0f;
            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)sampleCount;
                float frequency = Mathf.Lerp(startFrequency, endFrequency, Mathf.SmoothStep(0f, 1f, t));
                phase += frequency * Mathf.PI * 2f / SampleRate;
                float envelope = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t));
                float harmonic = Mathf.Sin(phase) + Mathf.Sin(phase * 2.01f) * 0.28f;
                samples[i] = harmonic * envelope * volume * 0.72f;
            }

            return CreateClip(name, samples);
        }

        private static void Normalize(float[] samples, float peak)
        {
            float maximum = 0.0001f;
            for (int i = 0; i < samples.Length; i++)
            {
                maximum = Mathf.Max(maximum, Mathf.Abs(samples[i]));
            }

            float scale = peak / maximum;
            for (int i = 0; i < samples.Length; i++)
            {
                samples[i] *= scale;
            }
        }

        private static AudioClip CreateClip(string name, float[] samples)
        {
            var clip = AudioClip.Create(name, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static float Next01(ref uint state)
        {
            state = state * 1664525u + 1013904223u;
            return ((state >> 8) & 0xFFFFFF) / 16777216f;
        }
    }
}
