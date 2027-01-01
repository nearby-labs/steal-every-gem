#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Services;

namespace StealEveryGem.Core.Save
{
    /// <summary>
    /// Coordinates versioned save sections owned by independent systems. The service validates and migrates every
    /// section before restoring any of them, then applies restores in deterministic key order.
    /// </summary>
    public sealed class JsonSaveGameService : ISaveGameService
    {
        private const int MaxMigrationSteps = 128;

        private readonly ISaveSlotStore _store;
        private readonly ISaveJsonSerializer _serializer;
        private readonly IServiceResolver _serviceResolver;
        private readonly string _gameVersion;
        private readonly Func<DateTimeOffset> _utcNow;

        public JsonSaveGameService(
            ISaveSlotStore store,
            ISaveJsonSerializer serializer,
            IServiceResolver serviceResolver,
            string gameVersion,
            Func<DateTimeOffset>? utcNow = null)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _serializer = serializer ?? throw new ArgumentNullException(nameof(serializer));
            _serviceResolver = serviceResolver ?? throw new ArgumentNullException(nameof(serviceResolver));
            _gameVersion = gameVersion ?? string.Empty;
            _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
        }

        public SaveOperationResult Save(string slotId, string? displayName = null)
        {
            if (!SaveNaming.IsValidSlotId(slotId))
            {
                return SaveOperationResult.Failed($"'{slotId}' is not a valid save slot id.");
            }

            Dictionary<string, ISaveSectionSource> sources;
            string sourceError;
            if (!TryGetSourceMap(out sources, out sourceError))
            {
                return SaveOperationResult.Failed(sourceError);
            }

            var sections = new List<SaveSection>(sources.Count);
            List<string> sourceKeys = SortedKeys(sources);
            for (int sourceIndex = 0; sourceIndex < sourceKeys.Count; sourceIndex++)
            {
                ISaveSectionSource source = sources[sourceKeys[sourceIndex]];
                if (source.SaveSectionVersion < 1)
                {
                    return SaveOperationResult.Failed($"Save section '{source.SaveSectionKey}' has invalid version {source.SaveSectionVersion}.");
                }

                string payload;
                try
                {
                    payload = source.CaptureSaveSection(_serializer) ?? string.Empty;
                }
                catch (Exception ex)
                {
                    return SaveOperationResult.Failed($"Failed to capture save section '{source.SaveSectionKey}': {ex.Message}");
                }

                if (string.IsNullOrEmpty(payload))
                {
                    return SaveOperationResult.Failed($"Save section '{source.SaveSectionKey}' captured an empty payload.");
                }

                sections.Add(new SaveSection
                {
                    Key = source.SaveSectionKey,
                    Version = source.SaveSectionVersion,
                    Json = payload,
                    Checksum = SaveIntegrity.ComputeSectionChecksum(source.SaveSectionKey, source.SaveSectionVersion, payload)
                });
            }

            long nowTicks = NowTicks();
            long createdTicks = nowTicks;
            TryReadCreatedTicks(slotId, ref createdTicks);

            var envelope = new SaveEnvelope
            {
                FormatVersion = SaveEnvelope.CurrentFormatVersion,
                Metadata = new SaveMetadata
                {
                    SaveId = slotId,
                    DisplayName = displayName ?? slotId,
                    GameVersion = _gameVersion,
                    CreatedUtcTicks = createdTicks,
                    ModifiedUtcTicks = nowTicks
                },
                Sections = sections.ToArray()
            };

            try
            {
                _store.Write(slotId, _serializer.Serialize(envelope));
            }
            catch (Exception ex)
            {
                return SaveOperationResult.Failed($"Failed to write save slot '{slotId}': {ex.Message}");
            }

            return SaveOperationResult.Successful();
        }

        public SaveOperationResult Load(string slotId)
        {
            if (!SaveNaming.IsValidSlotId(slotId))
            {
                return SaveOperationResult.Failed($"'{slotId}' is not a valid save slot id.");
            }

            SaveEnvelope envelope;
            try
            {
                envelope = _serializer.Deserialize<SaveEnvelope>(_store.Read(slotId));
            }
            catch (Exception ex)
            {
                return SaveOperationResult.Failed($"Failed to read save slot '{slotId}': {ex.Message}");
            }

            string envelopeError = ValidateEnvelope(envelope);
            if (!string.IsNullOrEmpty(envelopeError))
            {
                return SaveOperationResult.Failed(envelopeError);
            }

            Dictionary<string, ISaveSectionSource> sources;
            string sourceError;
            if (!TryGetSourceMap(out sources, out sourceError))
            {
                return SaveOperationResult.Failed(sourceError);
            }

            IReadOnlyList<ISaveMigration> migrations = _serviceResolver.ResolveAll<ISaveMigration>();
            var warnings = new List<string>();
            var planned = new List<PendingRestore>();
            var presentKeys = new HashSet<string>(StringComparer.Ordinal);

            SaveSection[] sections = envelope.Sections ?? Array.Empty<SaveSection>();
            Array.Sort(sections, (a, b) => string.CompareOrdinal(a.Key, b.Key));
            for (int i = 0; i < sections.Length; i++)
            {
                SaveSection section = sections[i];
                presentKeys.Add(section.Key);
                ISaveSectionSource? source;
                if (!sources.TryGetValue(section.Key, out source))
                {
                    warnings.Add($"Save section '{section.Key}' has no registered source and was ignored.");
                    continue;
                }

                string payload = section.Json ?? string.Empty;
                int version = section.Version;
                int steps = 0;
                while (version != source.SaveSectionVersion)
                {
                    if (version > source.SaveSectionVersion)
                    {
                        return SaveOperationResult.Failed(
                            $"Save section '{section.Key}' is version {version}, newer than supported version {source.SaveSectionVersion}.",
                            warnings.ToArray());
                    }

                    if (++steps > MaxMigrationSteps)
                    {
                        return SaveOperationResult.Failed($"Migration chain for save section '{section.Key}' exceeded {MaxMigrationSteps} steps.", warnings.ToArray());
                    }

                    ISaveMigration? migration = FindMigration(migrations, section.Key, version);
                    if (migration == null)
                    {
                        return SaveOperationResult.Failed(
                            $"No migration registered for save section '{section.Key}' from version {version} to {source.SaveSectionVersion}.",
                            warnings.ToArray());
                    }

                    try
                    {
                        payload = migration.Migrate(payload, _serializer) ?? string.Empty;
                    }
                    catch (Exception ex)
                    {
                        return SaveOperationResult.Failed($"Migration failed for save section '{section.Key}' version {version}: {ex.Message}", warnings.ToArray());
                    }

                    if (migration.ToVersion <= version)
                    {
                        return SaveOperationResult.Failed($"Migration for save section '{section.Key}' does not advance the version.", warnings.ToArray());
                    }

                    version = migration.ToVersion;
                }

                planned.Add(new PendingRestore(source, payload, version));
            }

            List<string> registeredKeys = SortedKeys(sources);
            for (int keyIndex = 0; keyIndex < registeredKeys.Count; keyIndex++)
            {
                if (!presentKeys.Contains(registeredKeys[keyIndex]))
                {
                    warnings.Add($"Registered save section '{registeredKeys[keyIndex]}' was absent from this save.");
                }
            }

            planned.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
            for (int i = 0; i < planned.Count; i++)
            {
                PendingRestore restore = planned[i];
                try
                {
                    restore.Source.RestoreSaveSection(restore.Json, restore.Version, _serializer);
                }
                catch (Exception ex)
                {
                    return SaveOperationResult.Failed($"Failed to restore save section '{restore.Key}': {ex.Message}", warnings.ToArray());
                }
            }

            return SaveOperationResult.Successful(warnings.ToArray());
        }

        public bool TryGetMetadata(string slotId, out SaveMetadata? metadata)
        {
            metadata = null;
            if (!SaveNaming.IsValidSlotId(slotId) || !_store.Exists(slotId))
            {
                return false;
            }

            try
            {
                SaveEnvelope envelope = _serializer.Deserialize<SaveEnvelope>(_store.Read(slotId));
                if (!string.IsNullOrEmpty(ValidateEnvelope(envelope)))
                {
                    return false;
                }

                metadata = envelope.Metadata;
                return true;
            }
            catch
            {
                return false;
            }
        }

        public IReadOnlyList<SaveSlotSummary> ListSlots()
        {
            IReadOnlyList<string> slots;
            try
            {
                slots = _store.ListSlots();
            }
            catch (Exception ex)
            {
                return new List<SaveSlotSummary> { new SaveSlotSummary(string.Empty, false, null, ex.Message) };
            }

            var result = new List<SaveSlotSummary>(slots.Count);
            for (int i = 0; i < slots.Count; i++)
            {
                SaveMetadata? metadata;
                if (TryGetMetadata(slots[i], out metadata) && metadata != null)
                {
                    result.Add(new SaveSlotSummary(slots[i], true, metadata, string.Empty));
                }
                else
                {
                    result.Add(new SaveSlotSummary(slots[i], false, null, "Unreadable or incompatible save envelope."));
                }
            }

            return result;
        }

        public SaveOperationResult Delete(string slotId)
        {
            if (!SaveNaming.IsValidSlotId(slotId))
            {
                return SaveOperationResult.Failed($"'{slotId}' is not a valid save slot id.");
            }

            try
            {
                _store.Delete(slotId);
                return SaveOperationResult.Successful();
            }
            catch (Exception ex)
            {
                return SaveOperationResult.Failed($"Failed to delete save slot '{slotId}': {ex.Message}");
            }
        }

        private bool TryGetSourceMap(out Dictionary<string, ISaveSectionSource> sources, out string error)
        {
            sources = new Dictionary<string, ISaveSectionSource>(StringComparer.Ordinal);
            error = string.Empty;
            IReadOnlyList<ISaveSectionSource> found = _serviceResolver.ResolveAll<ISaveSectionSource>();
            for (int i = 0; i < found.Count; i++)
            {
                ISaveSectionSource source = found[i];
                if (!SaveNaming.IsValidSectionKey(source.SaveSectionKey))
                {
                    error = $"Save section key '{source.SaveSectionKey}' is invalid.";
                    return false;
                }

                if (sources.ContainsKey(source.SaveSectionKey))
                {
                    error = $"Duplicate save section key '{source.SaveSectionKey}'.";
                    return false;
                }

                sources.Add(source.SaveSectionKey, source);
            }

            return true;
        }

        private static List<string> SortedKeys(Dictionary<string, ISaveSectionSource> sources)
        {
            var keys = new List<string>(sources.Keys);
            keys.Sort(StringComparer.Ordinal);
            return keys;
        }

        private static ISaveMigration? FindMigration(IReadOnlyList<ISaveMigration> migrations, string sectionKey, int fromVersion)
        {
            ISaveMigration? best = null;
            for (int i = 0; i < migrations.Count; i++)
            {
                ISaveMigration migration = migrations[i];
                if (!string.Equals(migration.SectionKey, sectionKey, StringComparison.Ordinal) || migration.FromVersion != fromVersion)
                {
                    continue;
                }

                if (best == null || migration.ToVersion < best.ToVersion)
                {
                    best = migration;
                }
            }

            return best;
        }

        private static string ValidateEnvelope(SaveEnvelope envelope)
        {
            if (envelope == null)
            {
                return "Save envelope is missing.";
            }

            if (envelope.FormatVersion != SaveEnvelope.CurrentFormatVersion)
            {
                return $"Save format {envelope.FormatVersion} is not supported by format reader {SaveEnvelope.CurrentFormatVersion}.";
            }

            if (envelope.Metadata == null)
            {
                return "Save envelope metadata is missing.";
            }

            if (envelope.Sections == null)
            {
                return "Save envelope sections are missing.";
            }

            var keys = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < envelope.Sections.Length; i++)
            {
                SaveSection section = envelope.Sections[i];
                if (section == null || !SaveNaming.IsValidSectionKey(section.Key))
                {
                    return "Save envelope contains an invalid section key.";
                }

                if (!keys.Add(section.Key))
                {
                    return $"Save envelope contains duplicate section '{section.Key}'.";
                }

                if (section.Version < 1)
                {
                    return $"Save section '{section.Key}' has invalid version {section.Version}.";
                }

                if (!SaveIntegrity.VerifySection(section))
                {
                    return $"Save section '{section.Key}' failed checksum validation.";
                }
            }

            return string.Empty;
        }

        private void TryReadCreatedTicks(string slotId, ref long createdTicks)
        {
            try
            {
                if (!_store.Exists(slotId))
                {
                    return;
                }

                SaveEnvelope existing = _serializer.Deserialize<SaveEnvelope>(_store.Read(slotId));
                if (existing != null && existing.Metadata != null && existing.Metadata.CreatedUtcTicks > 0)
                {
                    createdTicks = existing.Metadata.CreatedUtcTicks;
                }
            }
            catch
            {
                // An unreadable previous save must not prevent a new valid save from being written.
            }
        }

        private long NowTicks()
        {
            return _utcNow().UtcDateTime.Ticks;
        }

        private sealed class PendingRestore
        {
            public PendingRestore(ISaveSectionSource source, string json, int version)
            {
                Source = source;
                Json = json;
                Version = version;
            }

            public ISaveSectionSource Source { get; }

            public string Json { get; }

            public int Version { get; }

            public string Key => Source.SaveSectionKey;
        }
    }
}
