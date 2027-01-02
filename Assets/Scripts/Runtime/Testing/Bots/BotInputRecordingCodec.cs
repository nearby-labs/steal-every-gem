#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace StealEveryGem.Testing.Bots
{
    /// <summary>
    /// Line-oriented canonical recording format. It is deliberately simple, diffable, endian-independent, and stable
    /// across platforms: header lines followed by comma-separated integer sample rows.
    /// </summary>
    public static class BotInputRecordingCodec
    {
        public const string FormatId = "seg-bot-input-v1";

        public static string Serialize(BotInputRecording recording)
        {
            if (recording == null)
            {
                throw new ArgumentNullException(nameof(recording));
            }

            var builder = new StringBuilder(256 + recording.Samples.Count * 64);
            builder.Append(FormatId).Append('\n');
            builder.Append("seed=").Append(recording.Seed.ToString(CultureInfo.InvariantCulture)).Append('\n');
            builder.Append("ticksPerSecond=").Append(recording.TicksPerSecond.ToString(CultureInfo.InvariantCulture)).Append('\n');
            builder.Append("tick,moveForwardMilli,moveRightMilli,lookYawMilliDegrees,lookPitchMilliDegrees,buttons,toolIndex\n");
            for (int i = 0; i < recording.Samples.Count; i++)
            {
                BotInputSample sample = recording.Samples[i];
                builder.Append(sample.Tick.ToString(CultureInfo.InvariantCulture)).Append(',')
                    .Append(sample.MoveForwardMilli.ToString(CultureInfo.InvariantCulture)).Append(',')
                    .Append(sample.MoveRightMilli.ToString(CultureInfo.InvariantCulture)).Append(',')
                    .Append(sample.LookYawMilliDegrees.ToString(CultureInfo.InvariantCulture)).Append(',')
                    .Append(sample.LookPitchMilliDegrees.ToString(CultureInfo.InvariantCulture)).Append(',')
                    .Append(((int)sample.Buttons).ToString(CultureInfo.InvariantCulture)).Append(',')
                    .Append(sample.ToolIndex.ToString(CultureInfo.InvariantCulture)).Append('\n');
            }

            return builder.ToString();
        }

        public static BotInputRecording Deserialize(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                throw new ArgumentException("Recording text is required.", nameof(text));
            }

            string[] lines = text.Replace("\r\n", "\n").Split('\n');
            if (lines.Length < 4 || !string.Equals(lines[0], FormatId, StringComparison.Ordinal))
            {
                throw new FormatException("Recording does not use the " + FormatId + " header.");
            }

            ulong seed = ParseKeyedUInt64(lines[1], "seed");
            int ticksPerSecond = ParseKeyedInt32(lines[2], "ticksPerSecond");
            if (!string.Equals(lines[3], "tick,moveForwardMilli,moveRightMilli,lookYawMilliDegrees,lookPitchMilliDegrees,buttons,toolIndex", StringComparison.Ordinal))
            {
                throw new FormatException("Recording sample header is invalid.");
            }

            var samples = new List<BotInputSample>();
            for (int lineIndex = 4; lineIndex < lines.Length; lineIndex++)
            {
                string line = lines[lineIndex];
                if (string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                string[] parts = line.Split(',');
                if (parts.Length != 7)
                {
                    throw new FormatException("Recording line " + (lineIndex + 1) + " does not contain seven fields.");
                }

                samples.Add(new BotInputSample(
                    ParseInt64(parts[0], lineIndex),
                    ParseInt32(parts[1], lineIndex),
                    ParseInt32(parts[2], lineIndex),
                    ParseInt32(parts[3], lineIndex),
                    ParseInt32(parts[4], lineIndex),
                    (BotInputButtons)ParseInt32(parts[5], lineIndex),
                    ParseInt32(parts[6], lineIndex)));
            }

            return new BotInputRecording(seed, ticksPerSecond, samples);
        }

        private static ulong ParseKeyedUInt64(string line, string key)
        {
            string prefix = key + "=";
            if (!line.StartsWith(prefix, StringComparison.Ordinal) || !ulong.TryParse(line.Substring(prefix.Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out ulong value))
            {
                throw new FormatException("Recording has an invalid " + key + " line.");
            }

            return value;
        }

        private static int ParseKeyedInt32(string line, string key)
        {
            string prefix = key + "=";
            if (!line.StartsWith(prefix, StringComparison.Ordinal) || !int.TryParse(line.Substring(prefix.Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value))
            {
                throw new FormatException("Recording has an invalid " + key + " line.");
            }

            return value;
        }

        private static int ParseInt32(string text, int lineIndex)
        {
            if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value))
            {
                throw new FormatException("Invalid integer on recording line " + (lineIndex + 1) + ".");
            }

            return value;
        }

        private static long ParseInt64(string text, int lineIndex)
        {
            if (!long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out long value))
            {
                throw new FormatException("Invalid integer on recording line " + (lineIndex + 1) + ".");
            }

            return value;
        }
    }
}
