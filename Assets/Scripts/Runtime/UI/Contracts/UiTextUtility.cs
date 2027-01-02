#nullable enable

using System;
using System.Text;

namespace StealEveryGem.UI
{
    public static class UiTextUtility
    {
        public static string NormalizeKey(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return string.Empty;
            }

            var builder = new StringBuilder(value.Length);
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (char.IsLetterOrDigit(c))
                {
                    builder.Append(char.ToLowerInvariant(c));
                }
            }

            return builder.ToString();
        }

        public static string HumanizeIdentifier(string identifier, string fallback = "Unknown")
        {
            if (string.IsNullOrWhiteSpace(identifier))
            {
                return fallback;
            }

            var builder = new StringBuilder(identifier.Length + 8);
            bool capitalizeNext = true;
            char previous = '\0';
            for (int i = 0; i < identifier.Length; i++)
            {
                char c = identifier[i];
                if (c == '_' || c == '-' || c == '.' || c == '/' || char.IsWhiteSpace(c))
                {
                    if (builder.Length > 0 && builder[builder.Length - 1] != ' ')
                    {
                        builder.Append(' ');
                    }

                    capitalizeNext = true;
                    previous = '\0';
                    continue;
                }

                if (char.IsUpper(c) && builder.Length > 0 && previous != '\0' && (char.IsLower(previous) || char.IsDigit(previous)))
                {
                    builder.Append(' ');
                }

                builder.Append(capitalizeNext ? char.ToUpperInvariant(c) : c);
                capitalizeNext = false;
                previous = c;
            }

            string result = builder.ToString().Trim();
            return result.Length == 0 ? fallback : result;
        }

        public static bool TryParseEnumLenient<TEnum>(string value, out TEnum result) where TEnum : struct
        {
            string normalized = NormalizeKey(value);
            string[] names = Enum.GetNames(typeof(TEnum));
            for (int i = 0; i < names.Length; i++)
            {
                if (string.Equals(NormalizeKey(names[i]), normalized, StringComparison.Ordinal))
                {
                    result = (TEnum)Enum.Parse(typeof(TEnum), names[i]);
                    return true;
                }
            }

            result = default;
            return false;
        }

        public static bool TryParseEnumTarget<TEnum>(string value, out TEnum result) where TEnum : struct
        {
            if (TryParseEnumLenient(value, out result))
            {
                return true;
            }

            if (!string.IsNullOrWhiteSpace(value))
            {
                int start = value.Length - 1;
                while (start >= 0)
                {
                    char c = value[start];
                    if (c == '.' || c == ':' || c == '/' || c == '_' || c == '-')
                    {
                        string suffix = value.Substring(start + 1);
                        if (TryParseEnumLenient(suffix, out result))
                        {
                            return true;
                        }
                    }

                    start--;
                }
            }

            result = default;
            return false;
        }

        public static string ProgressSuffix(long progress, long target)
        {
            if (target <= 0L)
            {
                return string.Empty;
            }

            return progress + "/" + target;
        }
    }
}
