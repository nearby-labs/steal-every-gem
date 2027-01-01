#nullable enable

using System;

namespace StealEveryGem.Core.Save
{
    [Serializable]
    public sealed class SaveMetadata
    {
        public string SaveId = string.Empty;
        public string DisplayName = string.Empty;
        public string GameVersion = string.Empty;
        public long CreatedUtcTicks;
        public long ModifiedUtcTicks;
    }

    [Serializable]
    public sealed class SaveSection
    {
        public string Key = string.Empty;
        public int Version;
        public string Json = string.Empty;
        public string Checksum = string.Empty;
    }

    [Serializable]
    public sealed class SaveEnvelope
    {
        public const int CurrentFormatVersion = 1;

        public int FormatVersion = CurrentFormatVersion;
        public SaveMetadata Metadata = new SaveMetadata();
        public SaveSection[] Sections = Array.Empty<SaveSection>();
    }

    public sealed class SaveSlotSummary
    {
        public SaveSlotSummary(string slotId, bool isValid, SaveMetadata? metadata, string errorMessage)
        {
            SlotId = slotId;
            IsValid = isValid;
            Metadata = metadata;
            ErrorMessage = errorMessage;
        }

        public string SlotId { get; }

        public bool IsValid { get; }

        public SaveMetadata? Metadata { get; }

        public string ErrorMessage { get; }
    }

    public sealed class SaveOperationResult
    {
        private static readonly string[] NoWarnings = Array.Empty<string>();

        private SaveOperationResult(bool success, string errorMessage, string[] warnings)
        {
            Success = success;
            ErrorMessage = errorMessage;
            Warnings = warnings;
        }

        public bool Success { get; }

        public string ErrorMessage { get; }

        public string[] Warnings { get; }

        public static SaveOperationResult Successful(params string[] warnings)
        {
            return new SaveOperationResult(true, string.Empty, warnings ?? NoWarnings);
        }

        public static SaveOperationResult Failed(string errorMessage, params string[] warnings)
        {
            return new SaveOperationResult(false, errorMessage ?? "Unknown save failure.", warnings ?? NoWarnings);
        }
    }
}
