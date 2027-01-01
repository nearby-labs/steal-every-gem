#nullable enable

using System;

namespace StealEveryGem.Core.Save
{
    public static class SaveNaming
    {
        public static bool IsValidSlotId(string? slotId)
        {
            if (string.IsNullOrWhiteSpace(slotId) || slotId.Length > 64)
            {
                return false;
            }

            for (int i = 0; i < slotId.Length; i++)
            {
                char c = slotId[i];
                bool valid = (c >= 'a' && c <= 'z') ||
                             (c >= 'A' && c <= 'Z') ||
                             (c >= '0' && c <= '9') ||
                             c == '-' || c == '_' || c == '.';
                if (!valid)
                {
                    return false;
                }
            }

            return slotId != "." && slotId != "..";
        }

        public static bool IsValidSectionKey(string? key)
        {
            if (string.IsNullOrWhiteSpace(key) || key.Length > 96)
            {
                return false;
            }

            for (int i = 0; i < key.Length; i++)
            {
                char c = key[i];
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

        public static void RequireValidSlotId(string slotId)
        {
            if (!IsValidSlotId(slotId))
            {
                throw new ArgumentException("Slot ids may contain only letters, digits, '.', '_' and '-', and must be 1-64 characters.", nameof(slotId));
            }
        }

        /// <summary>
        /// Canonical form used by slot stores. Lower-casing makes logical slot identity independent
        /// of whether the underlying filesystem is case-sensitive.
        /// </summary>
        public static string NormalizeSlotId(string slotId)
        {
            RequireValidSlotId(slotId);
            return slotId.ToLowerInvariant();
        }
    }
}
