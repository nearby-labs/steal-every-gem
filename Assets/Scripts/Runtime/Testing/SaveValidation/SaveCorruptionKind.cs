#nullable enable

namespace StealEveryGem.Testing.SaveValidation
{
    public enum SaveCorruptionKind
    {
        ValidControl = 0,
        TruncatedJson = 1,
        InvalidJson = 2,
        MissingChecksum = 3,
        WrongChecksum = 4,
        InvalidPayloadWithStaleChecksum = 5,
        InvalidPayloadWithRepairedChecksum = 6,
        EmptyPayloadWithRepairedChecksum = 7,
        ZeroSectionVersion = 8,
        NegativeSectionVersion = 9,
        FutureSectionVersion = 10,
        UnsupportedFormatVersion = 11,
        MissingMetadata = 12,
        DuplicateSection = 13,
        MissingSection = 14
    }
}
