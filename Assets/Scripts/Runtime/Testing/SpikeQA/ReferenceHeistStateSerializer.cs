using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace StealEveryGem.Testing.SpikeQA
{
    /// <summary>
    /// Strict canonical text serializer used by regression tests. It intentionally avoids reflection and culture-sensitive formatting.
    /// </summary>
    public static class ReferenceHeistStateSerializer
    {
        private const string Header = "SEG-QA-HEIST";
        private const string End = "END";

        private static readonly string[] RequiredKeys =
        {
            "format-version",
            "config-fingerprint",
            "ticks-per-second",
            "tick",
            "active-layer",
            "money-cents",
            "carats",
            "carat-progress-gems",
            "bag-tier",
            "equipped-tool-index",
            "owned-tool-mask",
            "collection-carry-microgems",
            "collection-rate-remainder-microgems",
            "geodes-cracked",
            "golden-fistful-count",
            "rng-state",
            "layer-remaining",
            "bag-gems",
            "fenced-gems"
        };

        public static string Serialize(ReferenceHeistSnapshot snapshot, ReferenceHeistConfig config)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            var builder = new StringBuilder(1024);
            builder.Append(Header).Append('\n');
            AppendKeyValue(builder, "format-version", "1");
            AppendKeyValue(builder, "config-fingerprint", config.Fingerprint);
            AppendKeyValue(builder, "ticks-per-second", config.TicksPerSecond.ToString(CultureInfo.InvariantCulture));
            AppendKeyValue(builder, "tick", snapshot.Tick.ToString(CultureInfo.InvariantCulture));
            AppendKeyValue(builder, "active-layer", snapshot.ActiveLayerIndex.ToString(CultureInfo.InvariantCulture));
            AppendKeyValue(builder, "money-cents", snapshot.MoneyCents.ToString(CultureInfo.InvariantCulture));
            AppendKeyValue(builder, "carats", snapshot.Carats.ToString(CultureInfo.InvariantCulture));
            AppendKeyValue(builder, "carat-progress-gems", snapshot.CaratProgressGems.ToString(CultureInfo.InvariantCulture));
            AppendKeyValue(builder, "bag-tier", snapshot.BagTier.ToString(CultureInfo.InvariantCulture));
            AppendKeyValue(builder, "equipped-tool-index", snapshot.EquippedToolIndex.ToString(CultureInfo.InvariantCulture));
            AppendKeyValue(builder, "owned-tool-mask", snapshot.OwnedToolMask.ToString(CultureInfo.InvariantCulture));
            AppendKeyValue(builder, "collection-carry-microgems", snapshot.CollectionCarryMicroGems.ToString(CultureInfo.InvariantCulture));
            AppendKeyValue(builder, "collection-rate-remainder-microgems", snapshot.CollectionRateRemainderMicroGems.ToString(CultureInfo.InvariantCulture));
            AppendKeyValue(builder, "geodes-cracked", snapshot.GeodesCracked.ToString(CultureInfo.InvariantCulture));
            AppendKeyValue(builder, "golden-fistful-count", snapshot.GoldenFistfulCount.ToString(CultureInfo.InvariantCulture));
            AppendKeyValue(builder, "rng-state", JoinRng(snapshot.RngState));
            AppendKeyValue(builder, "layer-remaining", JoinLongs(snapshot.LayerRemaining));
            AppendKeyValue(builder, "bag-gems", JoinLongs(snapshot.BagGems));
            AppendKeyValue(builder, "fenced-gems", JoinLongs(snapshot.FencedGems));
            builder.Append(End);
            return builder.ToString();
        }

        public static ReferenceHeistSnapshot Parse(string serializedState, ReferenceHeistConfig config)
        {
            if (serializedState == null)
            {
                throw new ArgumentNullException(nameof(serializedState));
            }

            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            string normalized = serializedState.Replace("\r\n", "\n").Replace('\r', '\n');
            if (normalized.EndsWith("\n", StringComparison.Ordinal))
            {
                normalized = normalized.Substring(0, normalized.Length - 1);
            }

            string[] lines = normalized.Split('\n');
            if (lines.Length < 3 || !string.Equals(lines[0], Header, StringComparison.Ordinal))
            {
                throw new FormatException("Serialized heist state has an invalid header.");
            }

            if (!string.Equals(lines[lines.Length - 1], End, StringComparison.Ordinal))
            {
                throw new FormatException("Serialized heist state is missing its END marker.");
            }

            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 1; i < lines.Length - 1; i++)
            {
                string line = lines[i];
                int separator = line.IndexOf('=');
                if (separator <= 0)
                {
                    throw new FormatException("Malformed key/value line at position " + i.ToString(CultureInfo.InvariantCulture) + ".");
                }

                string key = line.Substring(0, separator);
                string value = line.Substring(separator + 1);
                if (!values.TryAdd(key, value))
                {
                    throw new FormatException("Duplicate key '" + key + "' in serialized heist state.");
                }
            }

            if (values.Count != RequiredKeys.Length)
            {
                throw new FormatException("Serialized heist state does not contain the required key count.");
            }

            for (int i = 0; i < RequiredKeys.Length; i++)
            {
                if (!values.ContainsKey(RequiredKeys[i]))
                {
                    throw new FormatException("Serialized heist state is missing key '" + RequiredKeys[i] + "'.");
                }
            }

            if (!string.Equals(values["format-version"], "1", StringComparison.Ordinal))
            {
                throw new FormatException("Unsupported heist state format version.");
            }

            if (!string.Equals(values["config-fingerprint"], config.Fingerprint, StringComparison.Ordinal))
            {
                throw new FormatException("Serialized heist state belongs to a different configuration.");
            }

            int ticksPerSecond = ParseInt32(values["ticks-per-second"], "ticks-per-second");
            if (ticksPerSecond != config.TicksPerSecond)
            {
                throw new FormatException("Serialized heist state uses a different fixed-step rate.");
            }

            long[] layerRemaining = ParseLongArray(values["layer-remaining"], "layer-remaining");
            long[] bagGems = ParseLongArray(values["bag-gems"], "bag-gems");
            long[] fencedGems = ParseLongArray(values["fenced-gems"], "fenced-gems");
            ValidateGemArrayWithinQuota(layerRemaining, config.LayerGemQuotas, "layer-remaining");
            ValidateGemArrayWithinQuota(bagGems, config.LayerGemQuotas, "bag-gems");
            ValidateGemArrayWithinQuota(fencedGems, config.LayerGemQuotas, "fenced-gems");

            return new ReferenceHeistSnapshot(
                ParseInt64(values["tick"], "tick"),
                ParseInt32(values["active-layer"], "active-layer"),
                ParseInt64(values["money-cents"], "money-cents"),
                ParseInt64(values["carats"], "carats"),
                ParseInt64(values["carat-progress-gems"], "carat-progress-gems"),
                ParseInt32(values["bag-tier"], "bag-tier"),
                ParseInt32(values["equipped-tool-index"], "equipped-tool-index"),
                ParseInt32(values["owned-tool-mask"], "owned-tool-mask"),
                ParseInt64(values["collection-carry-microgems"], "collection-carry-microgems"),
                ParseInt64(values["collection-rate-remainder-microgems"], "collection-rate-remainder-microgems"),
                ParseInt32(values["geodes-cracked"], "geodes-cracked"),
                ParseInt32(values["golden-fistful-count"], "golden-fistful-count"),
                ParseRng(values["rng-state"]),
                layerRemaining,
                bagGems,
                fencedGems);
        }

        private static void AppendKeyValue(StringBuilder builder, string key, string value)
        {
            builder.Append(key).Append('=').Append(value).Append('\n');
        }

        private static void ValidateGemArrayWithinQuota(long[] values, IReadOnlyList<long> quotas, string key)
        {
            for (int i = 0; i < values.Length; i++)
            {
                if (values[i] > quotas[i])
                {
                    throw new FormatException(
                        "Key '" + key + "' exceeds the configured gem quota at index "
                        + i.ToString(CultureInfo.InvariantCulture) + ".");
                }
            }
        }

        private static string JoinLongs(IReadOnlyList<long> values)
        {
            var builder = new StringBuilder(values.Count * 8);
            for (int i = 0; i < values.Count; i++)
            {
                if (i > 0)
                {
                    builder.Append(',');
                }

                builder.Append(values[i].ToString(CultureInfo.InvariantCulture));
            }

            return builder.ToString();
        }

        private static string JoinRng(IReadOnlyList<uint> values)
        {
            var builder = new StringBuilder(values.Count * 9);
            for (int i = 0; i < values.Count; i++)
            {
                if (i > 0)
                {
                    builder.Append(',');
                }

                builder.Append(values[i].ToString("x8", CultureInfo.InvariantCulture));
            }

            return builder.ToString();
        }

        private static long[] ParseLongArray(string text, string key)
        {
            string[] parts = text.Split(',');
            if (parts.Length != 15)
            {
                throw new FormatException("Key '" + key + "' must contain exactly fifteen values.");
            }

            var values = new long[15];
            for (int i = 0; i < parts.Length; i++)
            {
                values[i] = ParseInt64(parts[i], key + "[" + i + "]");
            }

            return values;
        }

        private static uint[] ParseRng(string text)
        {
            string[] parts = text.Split(',');
            if (parts.Length != 4)
            {
                throw new FormatException("RNG state must contain exactly four values.");
            }

            var values = new uint[4];
            for (int i = 0; i < parts.Length; i++)
            {
                try
                {
                    values[i] = Convert.ToUInt32(parts[i], 16);
                }
                catch (Exception exception) when (exception is FormatException || exception is OverflowException)
                {
                    throw new FormatException("Invalid RNG state value at index " + i.ToString(CultureInfo.InvariantCulture) + ".", exception);
                }
            }

            return values;
        }

        private static int ParseInt32(string text, string key)
        {
            int value;
            if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value))
            {
                throw new FormatException("Key '" + key + "' is not a valid Int32.");
            }

            return value;
        }

        private static long ParseInt64(string text, string key)
        {
            long value;
            if (!long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value))
            {
                throw new FormatException("Key '" + key + "' is not a valid Int64.");
            }

            return value;
        }
    }
}
