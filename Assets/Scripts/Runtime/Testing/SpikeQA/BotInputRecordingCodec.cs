using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace StealEveryGem.Testing.SpikeQA
{
    public static class BotInputRecordingCodec
    {
        private const string Header = "SEG-QA-BOT";
        private const string End = "END";

        public static string Serialize(BotInputRecording recording)
        {
            if (recording == null)
            {
                throw new ArgumentNullException(nameof(recording));
            }

            var builder = new StringBuilder(256 + recording.Samples.Count * 64);
            builder.Append(Header).Append('\n');
            builder.Append("format-version=1\n");
            builder.Append("seed=").Append(recording.Seed.ToString(CultureInfo.InvariantCulture)).Append('\n');
            builder.Append("ticks-per-second=").Append(recording.TicksPerSecond.ToString(CultureInfo.InvariantCulture)).Append('\n');
            builder.Append("sample-count=").Append(recording.Samples.Count.ToString(CultureInfo.InvariantCulture)).Append('\n');

            for (int i = 0; i < recording.Samples.Count; i++)
            {
                BotInputSample sample = recording.Samples[i];
                builder.Append("sample=")
                    .Append(sample.Tick.ToString(CultureInfo.InvariantCulture)).Append(',')
                    .Append(sample.MoveForwardMilli.ToString(CultureInfo.InvariantCulture)).Append(',')
                    .Append(sample.MoveRightMilli.ToString(CultureInfo.InvariantCulture)).Append(',')
                    .Append(sample.LookYawMilliDegrees.ToString(CultureInfo.InvariantCulture)).Append(',')
                    .Append(sample.LookPitchMilliDegrees.ToString(CultureInfo.InvariantCulture)).Append(',')
                    .Append(((int)sample.Buttons).ToString(CultureInfo.InvariantCulture)).Append(',')
                    .Append(sample.ToolIndex.ToString(CultureInfo.InvariantCulture))
                    .Append('\n');
            }

            builder.Append(End);
            return builder.ToString();
        }

        public static BotInputRecording Parse(string serializedRecording)
        {
            if (serializedRecording == null)
            {
                throw new ArgumentNullException(nameof(serializedRecording));
            }

            string normalized = serializedRecording.Replace("\r\n", "\n").Replace('\r', '\n');
            if (normalized.EndsWith("\n", StringComparison.Ordinal))
            {
                normalized = normalized.Substring(0, normalized.Length - 1);
            }

            string[] lines = normalized.Split('\n');
            if (lines.Length < 6 || !string.Equals(lines[0], Header, StringComparison.Ordinal))
            {
                throw new FormatException("Bot recording has an invalid header.");
            }

            if (!string.Equals(lines[1], "format-version=1", StringComparison.Ordinal))
            {
                throw new FormatException("Unsupported bot recording format version.");
            }

            if (!string.Equals(lines[lines.Length - 1], End, StringComparison.Ordinal))
            {
                throw new FormatException("Bot recording is missing its END marker.");
            }

            uint seed = ParseUIntValue(lines[2], "seed");
            int ticksPerSecond = ParseIntValue(lines[3], "ticks-per-second");
            int sampleCount = ParseIntValue(lines[4], "sample-count");
            if (sampleCount < 0)
            {
                throw new FormatException("Sample count cannot be negative.");
            }

            if (lines.Length != sampleCount + 6)
            {
                throw new FormatException("Bot recording sample count does not match its serialized lines.");
            }

            var samples = new List<BotInputSample>(sampleCount);
            long previousTick = -1L;
            for (int i = 0; i < sampleCount; i++)
            {
                string line = lines[5 + i];
                if (!line.StartsWith("sample=", StringComparison.Ordinal))
                {
                    throw new FormatException("Expected sample line at index " + i.ToString(CultureInfo.InvariantCulture) + ".");
                }

                string[] parts = line.Substring("sample=".Length).Split(',');
                if (parts.Length != 7)
                {
                    throw new FormatException("Bot sample lines must contain seven comma-separated values.");
                }

                long tick = ParseInt64(parts[0], "tick");
                if (tick <= previousTick)
                {
                    throw new FormatException("Bot sample ticks must strictly increase.");
                }

                var sample = new BotInputSample(
                    tick,
                    ParseInt32(parts[1], "moveForwardMilli"),
                    ParseInt32(parts[2], "moveRightMilli"),
                    ParseInt32(parts[3], "lookYawMilliDegrees"),
                    ParseInt32(parts[4], "lookPitchMilliDegrees"),
                    (BotInputButtons)ParseInt32(parts[5], "buttons"),
                    ParseInt32(parts[6], "toolIndex"));

                samples.Add(sample);
                previousTick = tick;
            }

            return new BotInputRecording(seed, ticksPerSecond, samples);
        }

        private static uint ParseUIntValue(string line, string key)
        {
            string value = RequireKeyValue(line, key);
            uint parsed;
            if (!uint.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out parsed))
            {
                throw new FormatException("Bot recording key '" + key + "' is not a valid UInt32.");
            }

            return parsed;
        }

        private static int ParseIntValue(string line, string key)
        {
            string value = RequireKeyValue(line, key);
            return ParseInt32(value, key);
        }

        private static string RequireKeyValue(string line, string key)
        {
            string prefix = key + "=";
            if (!line.StartsWith(prefix, StringComparison.Ordinal))
            {
                throw new FormatException("Expected bot recording key '" + key + "'.");
            }

            return line.Substring(prefix.Length);
        }

        private static int ParseInt32(string text, string key)
        {
            int value;
            if (!int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value))
            {
                throw new FormatException("Bot recording value '" + key + "' is not a valid Int32.");
            }

            return value;
        }

        private static long ParseInt64(string text, string key)
        {
            long value;
            if (!long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value))
            {
                throw new FormatException("Bot recording value '" + key + "' is not a valid Int64.");
            }

            return value;
        }
    }
}
