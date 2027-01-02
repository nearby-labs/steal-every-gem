#nullable enable

using System;

namespace StealEveryGem.Audio
{
    /// <summary>
    /// Interleaved floating-point PCM used by the deterministic procedural renderer before Unity clip creation.
    /// </summary>
    public sealed class PcmBuffer
    {
        public PcmBuffer(int frames, int channels, int sampleRate)
        {
            if (frames <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(frames));
            }

            if (channels < 1 || channels > 2)
            {
                throw new ArgumentOutOfRangeException(nameof(channels));
            }

            if (sampleRate <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(sampleRate));
            }

            Frames = frames;
            Channels = channels;
            SampleRate = sampleRate;
            Samples = new float[frames * channels];
        }

        public float[] Samples { get; }

        public int Frames { get; }

        public int Channels { get; }

        public int SampleRate { get; }

        public float DurationSeconds => Frames / (float)SampleRate;

        public void Add(int frame, int channel, float value)
        {
            Samples[(frame * Channels) + channel] += value;
        }

        public void Set(int frame, int channel, float value)
        {
            Samples[(frame * Channels) + channel] = value;
        }

        public float Get(int frame, int channel)
        {
            return Samples[(frame * Channels) + channel];
        }

        public void AddWrapped(long frame, int channel, float value)
        {
            long wrapped = frame % Frames;
            if (wrapped < 0)
            {
                wrapped += Frames;
            }

            Samples[(wrapped * Channels) + channel] += value;
        }

        public float MeasurePeak()
        {
            float peak = 0.0f;
            for (int i = 0; i < Samples.Length; i++)
            {
                float magnitude = Math.Abs(Samples[i]);
                if (magnitude > peak)
                {
                    peak = magnitude;
                }
            }

            return peak;
        }

        public double MeasureRms()
        {
            if (Samples.Length == 0)
            {
                return 0.0;
            }

            double sumSquares = 0.0;
            for (int i = 0; i < Samples.Length; i++)
            {
                double sample = Samples[i];
                sumSquares += sample * sample;
            }

            return Math.Sqrt(sumSquares / Samples.Length);
        }

        public double MeasureMeanAbs()
        {
            if (Samples.Length == 0)
            {
                return 0.0;
            }

            double sum = 0.0;
            for (int i = 0; i < Samples.Length; i++)
            {
                sum += Math.Abs(Samples[i]);
            }

            return sum / Samples.Length;
        }

        public void RemoveDcOffset()
        {
            for (int channel = 0; channel < Channels; channel++)
            {
                double mean = 0.0;
                for (int frame = 0; frame < Frames; frame++)
                {
                    mean += Get(frame, channel);
                }

                mean /= Frames;
                if (Math.Abs(mean) < 0.0000001)
                {
                    continue;
                }

                for (int frame = 0; frame < Frames; frame++)
                {
                    Add(frame, channel, (float)-mean);
                }
            }
        }

        public ulong ComputeStableHash()
        {
            unchecked
            {
                ulong hash = 14695981039346656037UL;
                for (int i = 0; i < Samples.Length; i++)
                {
                    int quantized = (int)Math.Round(Samples[i] * 8388608.0f);
                    hash ^= unchecked((uint)quantized);
                    hash *= 1099511628211UL;
                }

                return hash;
            }
        }
    }
}
