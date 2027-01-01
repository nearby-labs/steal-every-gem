#nullable enable

using System;
using System.Security.Cryptography;
using System.Text;

namespace StealEveryGem.Core.Save
{
    public static class SaveIntegrity
    {
        public static string ComputeSectionChecksum(string key, int version, string json)
        {
            if (key == null)
            {
                throw new ArgumentNullException(nameof(key));
            }

            string canonical = key + "\n" + version.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\n" + (json ?? string.Empty);
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(canonical));
                var builder = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                {
                    builder.Append(hash[i].ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
                }

                return builder.ToString();
            }
        }

        public static bool VerifySection(SaveSection section)
        {
            if (section == null)
            {
                return false;
            }

            string expected = ComputeSectionChecksum(section.Key, section.Version, section.Json ?? string.Empty);
            return string.Equals(expected, section.Checksum, StringComparison.OrdinalIgnoreCase);
        }
    }
}
