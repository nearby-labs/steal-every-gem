#nullable enable

namespace StealEveryGem.Core.Save
{
    /// <summary>
    /// Migrates one section payload from an older version. Migrations are chained deterministically by version.
    /// </summary>
    public interface ISaveMigration
    {
        string SectionKey { get; }

        int FromVersion { get; }

        int ToVersion { get; }

        string Migrate(string json, ISaveJsonSerializer serializer);
    }
}
