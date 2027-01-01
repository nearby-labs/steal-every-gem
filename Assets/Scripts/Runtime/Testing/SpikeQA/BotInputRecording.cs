using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace StealEveryGem.Testing.SpikeQA
{
    public sealed class BotInputRecording
    {
        public BotInputRecording(uint seed, int ticksPerSecond, IList<BotInputSample> samples)
        {
            if (ticksPerSecond <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(ticksPerSecond));
            }

            if (samples == null)
            {
                throw new ArgumentNullException(nameof(samples));
            }

            var ordered = new List<BotInputSample>(samples);
            for (int i = 1; i < ordered.Count; i++)
            {
                if (ordered[i].Tick <= ordered[i - 1].Tick)
                {
                    throw new ArgumentException("Input samples must be ordered by strictly increasing tick.", nameof(samples));
                }
            }

            Seed = seed;
            TicksPerSecond = ticksPerSecond;
            Samples = new ReadOnlyCollection<BotInputSample>(ordered);
        }

        public uint Seed { get; }
        public int TicksPerSecond { get; }
        public ReadOnlyCollection<BotInputSample> Samples { get; }

        public BotInputSample GetSampleAtTick(long tick)
        {
            if (tick < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(tick));
            }

            BotInputSample active = BotInputSample.Neutral;
            for (int i = 0; i < Samples.Count; i++)
            {
                if (Samples[i].Tick > tick)
                {
                    break;
                }

                active = Samples[i];
            }

            return active;
        }

        public string ComputeCanonicalHash()
        {
            return ChecksumUtility.Sha256Hex(BotInputRecordingCodec.Serialize(this));
        }
    }

    public sealed class BotInputRecorder
    {
        private readonly uint _seed;
        private readonly int _ticksPerSecond;
        private readonly List<BotInputSample> _samples = new List<BotInputSample>();

        public BotInputRecorder(uint seed, int ticksPerSecond)
        {
            if (ticksPerSecond <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(ticksPerSecond));
            }

            _seed = seed;
            _ticksPerSecond = ticksPerSecond;
        }

        public void Record(BotInputSample sample)
        {
            if (_samples.Count > 0 && sample.Tick <= _samples[_samples.Count - 1].Tick)
            {
                throw new InvalidOperationException("Recorded input samples must use strictly increasing ticks.");
            }

            _samples.Add(sample);
        }

        public BotInputRecording Complete()
        {
            return new BotInputRecording(_seed, _ticksPerSecond, _samples);
        }
    }
}
