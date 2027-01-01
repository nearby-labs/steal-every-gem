#nullable enable

using System;
using StealEveryGem.Core.Random;

namespace StealEveryGem.Audio
{
    /// <summary>
    /// Original deterministic procedural audio renderer. It uses no sampled or copyrighted source material.
    /// </summary>
    public static partial class ProceduralSoundRenderer
    {
        public const int DefaultSampleRate = 48000;
        private const float TwoPi = (float)(Math.PI * 2.0);
        private static readonly float[] ModalRatios = { 1.0f, 2.73f, 5.08f, 7.91f, 11.37f };

        public static PcmBuffer Render(ProceduralSoundRecipe recipe)
        {
            int frames = Math.Max(1, (int)Math.Round(recipe.DurationSeconds * recipe.SampleRate));
            var buffer = new PcmBuffer(frames, recipe.Channels, recipe.SampleRate);
            ulong seed = DeterministicRandomUtility.DeriveSeed(unchecked((ulong)(uint)recipe.Seed) + 0xA0761D6478BD642FUL, recipe.CacheKey);
            var random = new XorShift64Random(seed);

            switch (recipe.Kind)
            {
                case ProceduralSoundKind.GemClink:
                    RenderGemClink(buffer, recipe, random);
                    break;
                case ProceduralSoundKind.GemCascade:
                    RenderGemCascade(buffer, recipe, random);
                    break;
                case ProceduralSoundKind.GemStreamLoop:
                    RenderGemStreamLoop(buffer, recipe, random);
                    break;
                case ProceduralSoundKind.ToolOneShot:
                    RenderToolOneShot(buffer, recipe, random);
                    break;
                case ProceduralSoundKind.ToolLoop:
                    RenderToolLoop(buffer, recipe, random);
                    break;
                case ProceduralSoundKind.MachineOneShot:
                    RenderMachineOneShot(buffer, recipe, random);
                    break;
                case ProceduralSoundKind.MachineLoop:
                    RenderMachineLoop(buffer, recipe, random);
                    break;
                case ProceduralSoundKind.UiCue:
                    RenderUiCue(buffer, recipe, random);
                    break;
                case ProceduralSoundKind.Stinger:
                    RenderStinger(buffer, recipe, random);
                    break;
                case ProceduralSoundKind.AmbienceLoop:
                    RenderAmbienceLoop(buffer, recipe, random);
                    break;
                case ProceduralSoundKind.MusicStem:
                    RenderMusicStem(buffer, recipe, random);
                    break;
                case ProceduralSoundKind.RareGem:
                    RenderRareGem(buffer, recipe, random);
                    break;
                case ProceduralSoundKind.GeodeCrack:
                    RenderGeodeCrack(buffer, recipe, random);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(recipe.Kind), recipe.Kind, "Unsupported procedural sound kind.");
            }

            buffer.RemoveDcOffset();
            if (!recipe.SeamlessLoop)
            {
                ApplyEdgeFades(buffer, Math.Min(0.006f, recipe.DurationSeconds * 0.1f));
            }

            float targetPeak = recipe.SeamlessLoop ? 0.72f : 0.82f;
            NormalizePeak(buffer, targetPeak);
            return buffer;
        }

        internal static void NormalizePeak(PcmBuffer buffer, float targetPeak)
        {
            float peak = buffer.MeasurePeak();
            if (peak <= 0.000001f || peak <= targetPeak)
            {
                return;
            }

            float scale = targetPeak / peak;
            for (int i = 0; i < buffer.Samples.Length; i++)
            {
                buffer.Samples[i] *= scale;
            }
        }

        internal static void ApplyEdgeFades(PcmBuffer buffer, float fadeSeconds)
        {
            int fadeFrames = Math.Min(buffer.Frames / 2, Math.Max(1, (int)(fadeSeconds * buffer.SampleRate)));
            for (int frame = 0; frame < fadeFrames; frame++)
            {
                float t = frame / (float)fadeFrames;
                float shaped = t * t * (3.0f - 2.0f * t);
                for (int channel = 0; channel < buffer.Channels; channel++)
                {
                    buffer.Set(frame, channel, buffer.Get(frame, channel) * shaped);
                    int endFrame = buffer.Frames - 1 - frame;
                    buffer.Set(endFrame, channel, buffer.Get(endFrame, channel) * shaped);
                }
            }
        }

        internal static void AddPannedSample(PcmBuffer buffer, long frame, float sample, float pan)
        {
            if (buffer.Channels == 1)
            {
                buffer.AddWrapped(frame, 0, sample);
                return;
            }

            buffer.AddWrapped(frame, 0, sample * AudioMath.EqualPowerLeft(pan));
            buffer.AddWrapped(frame, 1, sample * AudioMath.EqualPowerRight(pan));
        }

        internal static void AddModalTick(
            PcmBuffer buffer,
            XorShift64Random random,
            double startSeconds,
            float baseFrequency,
            float durationSeconds,
            float amplitude,
            float brightness,
            float pan,
            bool wrap)
        {
            int startFrame = (int)Math.Round(startSeconds * buffer.SampleRate);
            int frames = Math.Max(8, (int)(durationSeconds * buffer.SampleRate));
            float jitter = 1.0f + ((float)random.NextDouble() - 0.5f) * 0.035f;
            float exciterSeconds = 0.0035f;
            int exciterFrames = Math.Max(1, (int)(exciterSeconds * buffer.SampleRate));
            float resonatorCount = 3.0f + brightness * 2.0f;
            var frequencies = new float[ModalRatios.Length];
            var decays = new float[ModalRatios.Length];
            var amplitudes = new float[ModalRatios.Length];
            for (int mode = 0; mode < ModalRatios.Length; mode++)
            {
                float modeJitter = 1.0f + ((float)random.NextDouble() - 0.5f) * 0.012f;
                frequencies[mode] = baseFrequency * jitter * ModalRatios[mode] * modeJitter;
                decays[mode] = 7.0f + mode * 4.0f + (1.0f - brightness) * 5.0f;
                amplitudes[mode] = amplitude / (1.0f + mode * (1.25f - brightness * 0.55f));
            }

            for (int frame = 0; frame < frames; frame++)
            {
                double t = frame / (double)buffer.SampleRate;
                float sample = 0.0f;
                if (frame < exciterFrames)
                {
                    float exciterEnvelope = 1.0f - frame / (float)exciterFrames;
                    sample += ((float)random.NextDouble() * 2.0f - 1.0f) * exciterEnvelope * 0.18f;
                }

                for (int mode = 0; mode < ModalRatios.Length; mode++)
                {
                    if (mode >= resonatorCount)
                    {
                        break;
                    }

                    float envelope = (float)Math.Exp(-t * decays[mode]);
                    sample += (float)Math.Sin(TwoPi * frequencies[mode] * t) * envelope * amplitudes[mode];
                }

                float globalEnvelope = (float)Math.Exp(-t * (2.0f + (1.0f - brightness) * 2.5f));
                WriteFrame(buffer, startFrame + frame, sample * globalEnvelope, pan, wrap);
            }
        }

        internal static void AddNoiseBurst(
            PcmBuffer buffer,
            XorShift64Random random,
            double startSeconds,
            float durationSeconds,
            float amplitude,
            float brightness,
            float pan,
            bool wrap,
            float lowpassBias = 0.5f)
        {
            int startFrame = (int)Math.Round(startSeconds * buffer.SampleRate);
            int frames = Math.Max(1, (int)(durationSeconds * buffer.SampleRate));
            float alpha = AudioMath.Clamp(0.04f + brightness * 0.72f + lowpassBias * 0.18f, 0.02f, 0.95f);
            float state = 0.0f;
            for (int frame = 0; frame < frames; frame++)
            {
                float t = frame / (float)frames;
                float attack = AudioMath.Clamp01(frame / Math.Max(1.0f, frames * 0.08f));
                float decay = (float)Math.Exp(-t * (2.2f + (1.0f - brightness) * 4.0f));
                float white = (float)random.NextDouble() * 2.0f - 1.0f;
                state += alpha * (white - state);
                float highPassed = white - state * (1.0f - brightness * 0.55f);
                WriteFrame(buffer, startFrame + frame, highPassed * amplitude * attack * decay, pan, wrap);
            }
        }

        internal static void AddSineTone(
            PcmBuffer buffer,
            double startSeconds,
            float frequency,
            float durationSeconds,
            float amplitude,
            float attackSeconds,
            float releaseSeconds,
            float pan,
            bool wrap,
            float detuneCents = 0.0f)
        {
            int startFrame = (int)Math.Round(startSeconds * buffer.SampleRate);
            int frames = Math.Max(1, (int)(durationSeconds * buffer.SampleRate));
            frequency *= AudioMath.CentsToPitch(detuneCents);
            double phase = 0.0;
            for (int frame = 0; frame < frames; frame++)
            {
                double t = frame / (double)buffer.SampleRate;
                float envelope = 1.0f;
                if (attackSeconds > 0.0001f)
                {
                    envelope *= AudioMath.Clamp01((float)(t / attackSeconds));
                }

                if (releaseSeconds > 0.0001f)
                {
                    envelope *= AudioMath.Clamp01((float)((durationSeconds - t) / releaseSeconds));
                }

                phase += TwoPi * frequency / buffer.SampleRate;
                float sample = (float)Math.Sin(phase) * amplitude * envelope;
                WriteFrame(buffer, startFrame + frame, sample, pan, wrap);
            }
        }

        internal static void AddFmPluck(
            PcmBuffer buffer,
            double startSeconds,
            float frequency,
            float durationSeconds,
            float amplitude,
            float brightness,
            float pan,
            bool wrap)
        {
            int startFrame = (int)Math.Round(startSeconds * buffer.SampleRate);
            int frames = Math.Max(1, (int)(durationSeconds * buffer.SampleRate));
            float modulatorRatio = brightness > 0.55f ? 3.011f : 2.013f;
            double carrierPhase = 0.0;
            double modulatorPhase = 0.0;
            for (int frame = 0; frame < frames; frame++)
            {
                double t = frame / (double)buffer.SampleRate;
                carrierPhase += TwoPi * frequency / buffer.SampleRate;
                modulatorPhase += TwoPi * frequency * modulatorRatio / buffer.SampleRate;
                double modulationIndex = (1.2 + brightness * 3.2) * Math.Exp(-t * (4.5f + brightness * 3.0f));
                double modulator = Math.Sin(modulatorPhase) * modulationIndex;
                float attack = AudioMath.Clamp01((float)(t / 0.004));
                float envelope = (float)Math.Exp(-t * (3.0f + (1.0f - brightness) * 2.4f)) * attack;
                float sample = (float)Math.Sin(carrierPhase + modulator) * amplitude * envelope;
                sample += (float)Math.Sin(carrierPhase * 0.5) * amplitude * 0.14f * envelope;
                WriteFrame(buffer, startFrame + frame, sample, pan, wrap);
            }
        }

        internal static void AddKick(PcmBuffer buffer, double startSeconds, float amplitude, float pan, bool wrap, float brightness = 0.35f)
        {
            float duration = 0.22f;
            int startFrame = (int)Math.Round(startSeconds * buffer.SampleRate);
            int frames = (int)(duration * buffer.SampleRate);
            double phase = 0.0;
            for (int frame = 0; frame < frames; frame++)
            {
                double t = frame / (double)buffer.SampleRate;
                float frequency = 48.0f + 95.0f * (float)Math.Exp(-t * 18.0f) + brightness * 35.0f;
                phase += TwoPi * frequency / buffer.SampleRate;
                float envelope = (float)Math.Exp(-t * 13.5f) * AudioMath.Clamp01((float)(t / 0.002));
                WriteFrame(buffer, startFrame + frame, (float)Math.Sin(phase) * amplitude * envelope, pan, wrap);
            }
        }

        internal static void AddMetallicHit(
            PcmBuffer buffer,
            XorShift64Random random,
            double startSeconds,
            float baseFrequency,
            float amplitude,
            float brightness,
            float pan,
            bool wrap)
        {
            AddModalTick(buffer, random, startSeconds, baseFrequency, 0.16f + brightness * 0.15f, amplitude, brightness, pan, wrap);
            AddNoiseBurst(buffer, random, startSeconds, 0.025f, amplitude * 0.25f, brightness, pan, wrap);
        }

        internal static void AddCircularNoise(
            PcmBuffer buffer,
            XorShift64Random random,
            float amplitude,
            float cutoff01,
            float brightness,
            float pan)
        {
            int frames = buffer.Frames;
            var noise = new float[frames];
            for (int i = 0; i < frames; i++)
            {
                noise[i] = (float)random.NextDouble() * 2.0f - 1.0f;
            }

            float alpha = AudioMath.Clamp(0.015f + cutoff01 * 0.35f, 0.01f, 0.8f);
            var filtered = new float[frames];
            float state = noise[0];
            for (int pass = 0; pass < 3; pass++)
            {
                for (int i = 0; i < frames; i++)
                {
                    state += alpha * (noise[i] - state);
                    if (pass == 2)
                    {
                        filtered[i] = state;
                    }
                }
            }

            float width = AudioMath.Clamp01(brightness * 0.55f);
            for (int i = 0; i < frames; i++)
            {
                float centered = filtered[i] * amplitude;
                if (buffer.Channels == 1)
                {
                    buffer.AddWrapped(i, 0, centered);
                }
                else
                {
                    float independent = noise[(i + frames / 3) % frames] * amplitude * width * 0.28f;
                    AddPannedSample(buffer, i, centered + independent, pan);
                }
            }
        }

        internal static float GetLoopEndpointError(PcmBuffer buffer)
        {
            float error = 0.0f;
            for (int channel = 0; channel < buffer.Channels; channel++)
            {
                error = Math.Max(error, Math.Abs(buffer.Get(0, channel) - buffer.Get(buffer.Frames - 1, channel)));
            }

            return error;
        }

        private static void WriteFrame(PcmBuffer buffer, long frame, float sample, float pan, bool wrap)
        {
            if (wrap)
            {
                AddPannedSample(buffer, frame, sample, pan);
                return;
            }

            if (frame < 0 || frame >= buffer.Frames)
            {
                return;
            }

            if (buffer.Channels == 1)
            {
                buffer.Add((int)frame, 0, sample);
            }
            else
            {
                buffer.Add((int)frame, 0, sample * AudioMath.EqualPowerLeft(pan));
                buffer.Add((int)frame, 1, sample * AudioMath.EqualPowerRight(pan));
            }
        }
    }
}
