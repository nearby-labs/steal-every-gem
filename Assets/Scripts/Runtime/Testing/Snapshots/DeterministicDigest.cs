#nullable enable

using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace StealEveryGem.Testing.Snapshots
{
    /// <summary>
    /// Stable cryptographic digests used by replay, fast-forward, save validation, and QA artifacts.
    /// Sectioned digests length-prefix keys and payloads so concatenation cannot produce collisions.
    /// </summary>
    public static class DeterministicDigest
    {
        public static string ComputeUtf8Hex(string text)
        {
            if (text == null)
            {
                throw new ArgumentNullException(nameof(text));
            }

            return ComputeBytesHex(Encoding.UTF8.GetBytes(text));
        }

        public static string ComputeBytesHex(byte[] bytes)
        {
            if (bytes == null)
            {
                throw new ArgumentNullException(nameof(bytes));
            }

            using (SHA256 sha256 = SHA256.Create())
            {
                return ToLowerHex(sha256.ComputeHash(bytes));
            }
        }

        public static string ComputeSectionedHex(CanonicalStateSection[] sections)
        {
            if (sections == null)
            {
                throw new ArgumentNullException(nameof(sections));
            }

            var builder = new StringBuilder(256);
            builder.Append("seg-canonical-v1\n");
            builder.Append(sections.Length.ToString(CultureInfo.InvariantCulture)).Append('\n');
            for (int i = 0; i < sections.Length; i++)
            {
                CanonicalStateSection section = sections[i] ?? new CanonicalStateSection();
                string key = section.Key ?? string.Empty;
                string json = section.Json ?? string.Empty;
                builder.Append(key.Length.ToString(CultureInfo.InvariantCulture)).Append(':').Append(key).Append('\n');
                builder.Append(json.Length.ToString(CultureInfo.InvariantCulture)).Append(':').Append(json).Append('\n');
            }

            return ComputeUtf8Hex(builder.ToString());
        }

        public static string ToLowerHex(byte[] hash)
        {
            if (hash == null)
            {
                throw new ArgumentNullException(nameof(hash));
            }

            var builder = new StringBuilder(hash.Length * 2);
            for (int i = 0; i < hash.Length; i++)
            {
                builder.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
            }

            return builder.ToString();
        }
    }
}
