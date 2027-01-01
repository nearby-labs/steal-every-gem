#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace StealEveryGem.Core.Save
{
    /// <summary>
    /// File-backed slot store using one JSON file per slot. Slot ids are deliberately restricted so they cannot escape
    /// the configured save directory.
    /// </summary>
    public sealed class FileSaveSlotStore : ISaveSlotStore
    {
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);
        private readonly object _gate = new object();
        private readonly string _directory;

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
            SaveNaming.RequireValidSlotId(slotId);
            lock (_gate)
            {
                return File.Exists(GetPath(slotId));
            }
        }

        public void Write(string slotId, string envelopeJson)
        {
            SaveNaming.RequireValidSlotId(slotId);
            if (envelopeJson == null)
            {
                throw new ArgumentNullException(nameof(envelopeJson));
            }

            lock (_gate)
            {
                Directory.CreateDirectory(_directory);
                string path = GetPath(slotId);
                string temporaryPath = path + ".tmp";
                File.WriteAllText(temporaryPath, envelopeJson, Utf8NoBom);
                if (File.Exists(path))
                {
                    File.Delete(path);
                }

                File.Move(temporaryPath, path);
            }
        }

        public string Read(string slotId)
        {
            SaveNaming.RequireValidSlotId(slotId);
            lock (_gate)
            {
                string path = GetPath(slotId);
                if (!File.Exists(path))
                {
                    throw new InvalidOperationException($"Save slot '{slotId}' does not exist.");
                }

                return File.ReadAllText(path, Encoding.UTF8);
            }
        }

        public void Delete(string slotId)
        {
            SaveNaming.RequireValidSlotId(slotId);
            lock (_gate)
            {
                string path = GetPath(slotId);
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
        }

        public IReadOnlyList<string> ListSlots()
        {
            lock (_gate)
            {
                var result = new List<string>();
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
                        result.Add(name);
                    }
                }

                result.Sort(StringComparer.Ordinal);
                return result;
            }
        }

        private string GetPath(string slotId)
        {
            return Path.Combine(_directory, slotId + ".json");
        }
    }
}
