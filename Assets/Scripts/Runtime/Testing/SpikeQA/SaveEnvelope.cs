using System;
using System.Text;

namespace StealEveryGem.Testing.SpikeQA
{
    public sealed class SaveEnvelope
    {
        public SaveEnvelope(string schemaId, int dataVersion, string payload)
        {
            ValidateSchemaId(schemaId);
            if (dataVersion < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(dataVersion), "Save versions cannot be negative.");
            }

            SchemaId = schemaId;
            DataVersion = dataVersion;
            Payload = payload ?? throw new ArgumentNullException(nameof(payload));
        }

        public string SchemaId { get; }
        public int DataVersion { get; }
        public string Payload { get; }

        internal static void ValidateSchemaId(string schemaId)
        {
            if (string.IsNullOrWhiteSpace(schemaId) || schemaId.Length > 128)
            {
                throw new ArgumentException("Save schema ids must be non-empty and at most 128 characters.", nameof(schemaId));
            }

            for (int i = 0; i < schemaId.Length; i++)
            {
                char c = schemaId[i];
                bool valid = (c >= 'a' && c <= 'z')
                    || (c >= 'A' && c <= 'Z')
                    || (c >= '0' && c <= '9')
                    || c == '.'
                    || c == '-'
                    || c == '_';
                if (!valid)
                {
                    throw new ArgumentException("Save schema ids may only contain letters, digits, '.', '-', and '_'.", nameof(schemaId));
                }
            }
        }
    }

    public sealed class SaveValidationResult
    {
        private SaveValidationResult(bool isValid, string error, SaveEnvelope envelope)
        {
            IsValid = isValid;
            Error = error ?? string.Empty;
            Envelope = envelope;
        }

        public bool IsValid { get; }
        public string Error { get; }
        public SaveEnvelope Envelope { get; }

        public static SaveValidationResult Valid(SaveEnvelope envelope)
        {
            return new SaveValidationResult(true, string.Empty, envelope);
        }

        public static SaveValidationResult Invalid(string error)
        {
            return new SaveValidationResult(false, error, null);
        }
    }

    /// <summary>
    /// Canonical QA save envelope for corruption/regression testing. It is intentionally independent of the coming
    /// core save format; adapters can wrap production payloads without changing these integrity utilities.
    /// </summary>
    public static class SaveEnvelopeCodec
    {
        private const string Header = "SEG-QA-SAVE";
        private const string End = "END";
        private static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

        public static string Serialize(SaveEnvelope envelope)
        {
            if (envelope == null)
            {
                throw new ArgumentNullException(nameof(envelope));
            }

            byte[] payloadBytes = StrictUtf8.GetBytes(envelope.Payload);
            string base64 = Convert.ToBase64String(payloadBytes);
            var builder = new StringBuilder(base64.Length + 192);
            builder.Append(Header).Append('\n');
            builder.Append("format-version=1\n");
            builder.Append("schema=").Append(envelope.SchemaId).Append('\n');
            builder.Append("data-version=").Append(envelope.DataVersion.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append('\n');
            builder.Append("payload-encoding=base64\n");
            builder.Append("payload-sha256=").Append(ChecksumUtility.Sha256Hex(payloadBytes)).Append('\n');
            builder.Append("payload-base64=").Append(base64).Append('\n');
            builder.Append(End);
            return builder.ToString();
        }

        public static SaveValidationResult DecodeAndValidate(string serializedEnvelope, string expectedSchemaId = null)
        {
            if (serializedEnvelope == null)
            {
                throw new ArgumentNullException(nameof(serializedEnvelope));
            }

            try
            {
                string normalized = serializedEnvelope.Replace("\r\n", "\n").Replace('\r', '\n');
                if (normalized.EndsWith("\n", StringComparison.Ordinal))
                {
                    normalized = normalized.Substring(0, normalized.Length - 1);
                }

                string[] lines = normalized.Split('\n');
                if (lines.Length != 8)
                {
                    return SaveValidationResult.Invalid("Save envelope must contain exactly eight lines.");
                }

                if (!string.Equals(lines[0], Header, StringComparison.Ordinal))
                {
                    return SaveValidationResult.Invalid("Save envelope header is invalid.");
                }

                if (!string.Equals(lines[1], "format-version=1", StringComparison.Ordinal))
                {
                    return SaveValidationResult.Invalid("Save envelope format version is unsupported.");
                }

                if (!string.Equals(lines[7], End, StringComparison.Ordinal))
                {
                    return SaveValidationResult.Invalid("Save envelope END marker is missing.");
                }

                string schema = RequireValue(lines[2], "schema");
                string dataVersionText = RequireValue(lines[3], "data-version");
                string encoding = RequireValue(lines[4], "payload-encoding");
                string checksum = RequireValue(lines[5], "payload-sha256");
                string base64 = RequireValue(lines[6], "payload-base64");

                try
                {
                    SaveEnvelope.ValidateSchemaId(schema);
                }
                catch (ArgumentException exception)
                {
                    return SaveValidationResult.Invalid(exception.Message);
                }

                if (expectedSchemaId != null && !string.Equals(schema, expectedSchemaId, StringComparison.Ordinal))
                {
                    return SaveValidationResult.Invalid("Save schema does not match the expected schema.");
                }

                int dataVersion;
                if (!int.TryParse(dataVersionText, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out dataVersion)
                    || dataVersion < 0)
                {
                    return SaveValidationResult.Invalid("Save data version is invalid.");
                }

                if (!string.Equals(encoding, "base64", StringComparison.Ordinal))
                {
                    return SaveValidationResult.Invalid("Save payload encoding is unsupported.");
                }

                byte[] payloadBytes;
                try
                {
                    payloadBytes = Convert.FromBase64String(base64);
                }
                catch (FormatException)
                {
                    return SaveValidationResult.Invalid("Save payload is not valid base64.");
                }

                string actualChecksum = ChecksumUtility.Sha256Hex(payloadBytes);
                if (!string.Equals(actualChecksum, checksum, StringComparison.Ordinal))
                {
                    return SaveValidationResult.Invalid("Save payload checksum mismatch.");
                }

                string payload;
                try
                {
                    payload = StrictUtf8.GetString(payloadBytes);
                }
                catch (DecoderFallbackException)
                {
                    return SaveValidationResult.Invalid("Save payload is not valid UTF-8.");
                }

                return SaveValidationResult.Valid(new SaveEnvelope(schema, dataVersion, payload));
            }
            catch (Exception exception) when (exception is FormatException || exception is ArgumentException || exception is InvalidOperationException)
            {
                return SaveValidationResult.Invalid("Malformed save envelope: " + exception.Message);
            }
        }

        private static string RequireValue(string line, string key)
        {
            string prefix = key + "=";
            if (!line.StartsWith(prefix, StringComparison.Ordinal))
            {
                throw new FormatException("Expected save key '" + key + "'.");
            }

            return line.Substring(prefix.Length);
        }
    }
}
