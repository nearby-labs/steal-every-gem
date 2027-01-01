#nullable enable

using System;

namespace StealEveryGem.Netcode
{
    /// <summary>
    /// Stable player identity used for bags, dedupe, reconnect adoption, automation ownership, and migration.
    /// It deliberately is not a NetworkId, Entity, slot index, or transport connection id.
    /// </summary>
    public readonly struct CoopPlayerKey : IEquatable<CoopPlayerKey>
    {
        public CoopPlayerKey(string value)
        {
            if (!IsValidValue(value))
            {
                throw new ArgumentException("Stable player keys must be 3-64 chars using letters, digits, '-', '_' or '.'.", nameof(value));
            }

            Value = value;
        }

        public string Value { get; }

        public bool IsValid => IsValidValue(Value);

        public static CoopPlayerKey Invalid => default;

        public static bool IsValidValue(string? value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return false;
            }

            string candidate = value!;
            if (candidate.Length < 3 || candidate.Length > CoopNetworkConstants.MaxStableKeyLength)
            {
                return false;
            }

            for (int i = 0; i < candidate.Length; i++)
            {
                char c = candidate[i];
                bool valid = (c >= 'a' && c <= 'z') ||
                             (c >= 'A' && c <= 'Z') ||
                             (c >= '0' && c <= '9') ||
                             c == '-' || c == '_' || c == '.';
                if (!valid)
                {
                    return false;
                }
            }

            return true;
        }

        public bool Equals(CoopPlayerKey other)
        {
            return string.Equals(Value, other.Value, StringComparison.Ordinal);
        }

        public override bool Equals(object? obj)
        {
            return obj is CoopPlayerKey other && Equals(other);
        }

        public override int GetHashCode()
        {
            return Value == null ? 0 : StringComparer.Ordinal.GetHashCode(Value);
        }

        public override string ToString()
        {
            return Value ?? string.Empty;
        }

        public static bool operator ==(CoopPlayerKey left, CoopPlayerKey right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(CoopPlayerKey left, CoopPlayerKey right)
        {
            return !left.Equals(right);
        }
    }
}
