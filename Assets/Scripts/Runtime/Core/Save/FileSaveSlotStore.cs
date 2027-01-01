#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace StealEveryGem.Core.Save
{
    /// <summary>
    /// File-backed slot store using one JSON file per slot. Slot ids are deliberately restricted so they cannot escape
    /// the configured save directory. Logical slot identity is case-insensitive so behavior is stable across filesystems.
    /// </summary>
    public sealed class FileSaveSlotStore : ISaveSlotStore
    {
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);
        private readonly object _gate = new object();
        private readonly string _directory;
        private bool _legacyMigrationComplete;

        public FileSaveSlotStore(string directory)
        {
            if (string.IsNullOrWhiteSpace(directory))
            {
                throw new ArgumentException("Save directory must not be empty.", nameof(directory));
            }

            _directory = directory;
        }

        public string DirectoryPath => _directory;

        public bool Exists(string slotId)
        {
            slotId = SaveNaming.NormalizeSlotId(slotId);
            lock (_gate)
            {
                EnsureLegacyCaseGroupsMigrated();
                return File.Exists(GetPath(slotId)) || FindLegacyPath(slotId) != null;
            }
        }

        public void Write(string slotId, string envelopeJson)
        {
            slotId = SaveNaming.NormalizeSlotId(slotId);
            if (envelopeJson == null)
            {
                throw new ArgumentNullException(nameof(envelopeJson));
            }

            lock (_gate)
            {
                Directory.CreateDirectory(_directory);
                EnsureLegacyCaseGroupsMigrated();

                string path = GetPath(slotId);
                string? legacyPath = FindLegacyPath(slotId);
                if (legacyPath != null && !File.Exists(path))
                {
                    File.Move(legacyPath, path);
                }

                string temporaryPath = path + ".tmp";
                File.WriteAllText(temporaryPath, envelopeJson, Utf8NoBom);
                File.Move(temporaryPath, path, true);
            }
        }

        public string Read(string slotId)
        {
            slotId = SaveNaming.NormalizeSlotId(slotId);
            lock (_gate)
            {
                EnsureLegacyCaseGroupsMigrated();
                string path = GetPath(slotId);
                if (!File.Exists(path))
                {
                    path = FindLegacyPath(slotId) ?? path;
                }

                if (!File.Exists(path))
                {
                    throw new InvalidOperationException($"Save slot '{slotId}' does not exist.");
                }

                return File.ReadAllText(path, Encoding.UTF8);
            }
        }

        public void Delete(string slotId)
        {
            slotId = SaveNaming.NormalizeSlotId(slotId);
            lock (_gate)
            {
                EnsureLegacyCaseGroupsMigrated();
                DeleteIfExists(GetPath(slotId));
                if (Directory.Exists(_directory))
                {
                    string[] files = Directory.GetFiles(_directory, "*.json", SearchOption.TopDirectoryOnly);
                    for (int i = 0; i < files.Length; i++)
                    {
                        string name = Path.GetFileNameWithoutExtension(files[i]);
                        if (string.Equals(name, slotId, StringComparison.OrdinalIgnoreCase))
                        {
                            DeleteIfExists(files[i]);
                        }
                    }
                }
            }
        }

        public IReadOnlyList<string> ListSlots()
        {
            lock (_gate)
            {
                EnsureLegacyCaseGroupsMigrated();
                var result = new List<string>();
                var seen = new HashSet<string>(StringComparer.Ordinal);
                if (!Directory.Exists(_directory))
                {
                    return result;
                }

                string[] files = Directory.GetFiles(_directory, "*.json", SearchOption.TopDirectoryOnly);
                for (int i = 0; i < files.Length; i++)
                {
                    string name = Path.GetFileNameWithoutExtension(files[i]);
                    if (SaveNaming.IsValidSlotId(name))
                    {
                        string canonicalName = SaveNaming.NormalizeSlotId(name);
                        if (seen.Add(canonicalName))
                        {
                            result.Add(canonicalName);
                        }
                    }
                }

                result.Sort(StringComparer.Ordinal);
                return result;
            }
        }

        private void EnsureLegacyCaseGroupsMigrated()
        {
            if (_legacyMigrationComplete)
            {
                return;
            }

            _legacyMigrationComplete = true;
            if (!Directory.Exists(_directory))
            {
                return;
            }

            string[] files = Directory.GetFiles(_directory, "*.json", SearchOption.TopDirectoryOnly);
            var groups = new Dictionary<string, List<KeyValuePair<string, string>>>(StringComparer.Ordinal);
            for (int i = 0; i < files.Length; i++)
            {
                string name = Path.GetFileNameWithoutExtension(files[i]);
                if (!SaveNaming.IsValidSlotId(name))
                {
                    continue;
                }

                string canonicalName = SaveNaming.NormalizeSlotId(name);
                if (!groups.TryGetValue(canonicalName, out List<KeyValuePair<string, string>>? group))
                {
                    group = new List<KeyValuePair<string, string>>();
                    groups.Add(canonicalName, group);
                }

                group.Add(new KeyValuePair<string, string>(name, files[i]));
            }

            foreach (KeyValuePair<string, List<KeyValuePair<string, string>>> pair in groups)
            {
                List<KeyValuePair<string, string>> group = pair.Value;
                if (group.Count <= 1)
                {
                    continue;
                }

                group.Sort((left, right) => string.CompareOrdinal(left.Key, right.Key));
                string canonicalName = pair.Key;
                bool hasCanonicalFile = false;
                for (int i = 0; i < group.Count; i++)
                {
                    if (string.Equals(group[i].Key, canonicalName, StringComparison.Ordinal))
                    {
                        hasCanonicalFile = true;
                        break;
                    }
                }

                int startIndex = 0;
                if (!hasCanonicalFile)
                {
                    string canonicalPath = GetPath(canonicalName);
                    if (!File.Exists(canonicalPath))
                    {
                        File.Move(group[0].Value, canonicalPath);
                    }

                    startIndex = 1;
                }

                int suffix = 1;
                for (int i = startIndex; i < group.Count; i++)
                {
                    if (string.Equals(group[i].Key, canonicalName, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    string migratedName = FindAvailableLegacyMigrationName(canonicalName, ref suffix);
                    File.Move(group[i].Value, GetPath(migratedName));
                }
            }
        }

        private string FindAvailableLegacyMigrationName(string canonicalName, ref int suffix)
        {
            while (true)
            {
                string suffixText = "-legacy-" + suffix.ToString(System.Globalization.CultureInfo.InvariantCulture);
                int baseLength = Math.Min(canonicalName.Length, 64 - suffixText.Length);
                string candidate = canonicalName.Substring(0, baseLength) + suffixText;
                suffix++;
                if (SaveNaming.IsValidSlotId(candidate) && !FileExistsAnyCase(candidate))
                {
                    return candidate;
                }
            }
        }

        private bool FileExistsAnyCase(string slotId)
        {
            if (!Directory.Exists(_directory))
            {
                return false;
            }

            string[] files = Directory.GetFiles(_directory, "*.json", SearchOption.TopDirectoryOnly);
            for (int i = 0; i < files.Length; i++)
            {
                string name = Path.GetFileNameWithoutExtension(files[i]);
                if (string.Equals(name, slotId, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private string? FindLegacyPath(string normalizedSlotId)
        {
            if (!Directory.Exists(_directory))
            {
                return null;
            }

            string? result = null;
            string[] files = Directory.GetFiles(_directory, "*.json", SearchOption.TopDirectoryOnly);
            for (int i = 0; i < files.Length; i++)
            {
                string name = Path.GetFileNameWithoutExtension(files[i]);
                if (!string.Equals(name, normalizedSlotId, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(name, normalizedSlotId, StringComparison.Ordinal))
                {
                    continue;
                }

                if (result == null || string.CompareOrdinal(files[i], result) < 0)
                {
                    result = files[i];
                }
            }

            return result;
        }

        private static void DeleteIfExists(string path)
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }

        private string GetPath(string slotId)
        {
            return Path.Combine(_directory, slotId + ".json");
        }
    }
}
