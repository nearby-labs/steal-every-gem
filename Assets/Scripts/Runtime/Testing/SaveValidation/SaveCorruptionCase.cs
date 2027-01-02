#nullable enable

using System;

namespace StealEveryGem.Testing.SaveValidation
{
    [Serializable]
    public sealed class SaveCorruptionCase
    {
        public SaveCorruptionKind Kind = SaveCorruptionKind.ValidControl;
        public string TargetSectionKey = string.Empty;
        public bool ExpectLoadSuccess;
        public bool ExpectWarnings;
        public bool RequireNoStateMutationOnFailure = true;

        public static SaveCorruptionCase[] CreateDefaultMatrix()
        {
            return new[]
            {
                new SaveCorruptionCase { Kind = SaveCorruptionKind.ValidControl, ExpectLoadSuccess = true },
                new SaveCorruptionCase { Kind = SaveCorruptionKind.TruncatedJson },
                new SaveCorruptionCase { Kind = SaveCorruptionKind.InvalidJson },
                new SaveCorruptionCase { Kind = SaveCorruptionKind.MissingChecksum },
                new SaveCorruptionCase { Kind = SaveCorruptionKind.WrongChecksum },
                new SaveCorruptionCase { Kind = SaveCorruptionKind.InvalidPayloadWithStaleChecksum },
                new SaveCorruptionCase { Kind = SaveCorruptionKind.InvalidPayloadWithRepairedChecksum },
                new SaveCorruptionCase { Kind = SaveCorruptionKind.EmptyPayloadWithRepairedChecksum },
                new SaveCorruptionCase { Kind = SaveCorruptionKind.ZeroSectionVersion },
                new SaveCorruptionCase { Kind = SaveCorruptionKind.NegativeSectionVersion },
                new SaveCorruptionCase { Kind = SaveCorruptionKind.FutureSectionVersion },
                new SaveCorruptionCase { Kind = SaveCorruptionKind.UnsupportedFormatVersion },
                new SaveCorruptionCase { Kind = SaveCorruptionKind.MissingMetadata },
                new SaveCorruptionCase { Kind = SaveCorruptionKind.DuplicateSection },
                new SaveCorruptionCase { Kind = SaveCorruptionKind.MissingSection, ExpectLoadSuccess = true, ExpectWarnings = true, RequireNoStateMutationOnFailure = false }
            };
        }
    }

    [Serializable]
    public sealed class SaveCorruptionCaseResult
    {
        public SaveCorruptionKind Kind;
        public string TargetSectionKey = string.Empty;
        public bool ExpectedLoadSuccess;
        public bool ActualLoadSuccess;
        public bool Passed;
        public bool StateDigestStable;
        public string ErrorMessage = string.Empty;
        public string LoadErrorMessage = string.Empty;
        public int WarningCount;
    }

    [Serializable]
    public sealed class SaveCorruptionMatrixResult
    {
        public const int CurrentSchemaVersion = 1;

        public int SchemaVersion = CurrentSchemaVersion;
        public bool Passed;
        public int CaseCount;
        public int PassedCaseCount;
        public SaveCorruptionCaseResult[] Cases = Array.Empty<SaveCorruptionCaseResult>();
    }

    public sealed class SaveCorruptionLoadOutcome
    {
        public SaveCorruptionLoadOutcome(Core.Save.SaveOperationResult result, string postLoadDigest)
        {
            Result = result ?? throw new ArgumentNullException(nameof(result));
            PostLoadDigest = postLoadDigest ?? string.Empty;
        }

        public Core.Save.SaveOperationResult Result { get; }

        public string PostLoadDigest { get; }
    }
}
