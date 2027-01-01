#nullable enable

namespace StealEveryGem.Core.Save
{
    /// <summary>
    /// Implemented by authoritative runtime systems that own one versioned save section.
    /// Keys should use lowercase dotted namespace-like names, for example "world.ledger".
    /// </summary>
    public interface ISaveSectionSource
    {
        string SaveSectionKey { get; }

        int SaveSectionVersion { get; }

        string CaptureSaveSection(ISaveJsonSerializer serializer);

        void RestoreSaveSection(string json, int version, ISaveJsonSerializer serializer);
    }
}
