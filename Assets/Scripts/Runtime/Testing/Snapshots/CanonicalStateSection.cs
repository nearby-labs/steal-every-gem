#nullable enable

using System;

namespace StealEveryGem.Testing.Snapshots
{
    [Serializable]
    public sealed class CanonicalStateSection
    {
        public string Key = string.Empty;
        public string Json = string.Empty;

        public CanonicalStateSection()
        {
        }

        public CanonicalStateSection(string key, string json)
        {
            Key = key ?? string.Empty;
            Json = json ?? string.Empty;
        }
    }

    [Serializable]
    public sealed class CanonicalSimulationSnapshot
    {
        public const int CurrentSchemaVersion = 1;

        public int SchemaVersion = CurrentSchemaVersion;
        public string Digest = string.Empty;
        public CanonicalStateSection[] Sections = Array.Empty<CanonicalStateSection>();
    }
}
