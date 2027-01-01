using System;
using System.Collections.Generic;

namespace StealEveryGem.Testing.SpikeQA
{
    /// <summary>
    /// Small migration harness for testing forward-only save payload transforms without owning the production save format.
    /// </summary>
    public sealed class SaveMigrationChain
    {
        private readonly Dictionary<int, Func<string, string>> _migrationsBySourceVersion = new Dictionary<int, Func<string, string>>();

        public void RegisterMigration(int fromVersion, Func<string, string> migration)
        {
            if (fromVersion < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(fromVersion));
            }

            if (migration == null)
            {
                throw new ArgumentNullException(nameof(migration));
            }

            if (_migrationsBySourceVersion.ContainsKey(fromVersion))
            {
                throw new InvalidOperationException("A migration is already registered for version " + fromVersion + ".");
            }

            _migrationsBySourceVersion.Add(fromVersion, migration);
        }

        public SaveEnvelope Migrate(SaveEnvelope envelope, int targetVersion)
        {
            if (envelope == null)
            {
                throw new ArgumentNullException(nameof(envelope));
            }

            if (targetVersion < envelope.DataVersion)
            {
                throw new ArgumentOutOfRangeException(nameof(targetVersion), "Backward save migration is not supported by this harness.");
            }

            int version = envelope.DataVersion;
            string payload = envelope.Payload;
            while (version < targetVersion)
            {
                Func<string, string> migration;
                if (!_migrationsBySourceVersion.TryGetValue(version, out migration))
                {
                    throw new InvalidOperationException(
                        "No migration path exists from save version " + version + " to " + targetVersion + ".");
                }

                string migrated = migration(payload);
                if (migrated == null)
                {
                    throw new InvalidOperationException("Save migration from version " + version + " returned null.");
                }

                payload = migrated;
                version++;
            }

            return new SaveEnvelope(envelope.SchemaId, targetVersion, payload);
        }
    }
}
