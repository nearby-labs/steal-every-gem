#nullable enable

using System;
using System.Collections.Generic;
using System.Text;
using StealEveryGem.Core.Save;

namespace StealEveryGem.Testing.SaveValidation
{
    /// <summary>
    /// Produces deterministic malformed save envelopes and evaluates loader behavior. Corruption is performed on a
    /// freshly deserialized copy of the valid control save; the original input string is never mutated.
    /// The load executor is expected to construct/reset an isolated runtime per case and return a post-load canonical
    /// digest whenever atomicity must be verified.
    /// </summary>
    public sealed class SaveCorruptionHarness
    {
        private readonly ISaveJsonSerializer _serializer;

        public SaveCorruptionHarness(ISaveJsonSerializer serializer)
        {
            _serializer = serializer ?? throw new ArgumentNullException(nameof(serializer));
        }

        public string ApplyCorruption(string validEnvelopeJson, SaveCorruptionCase corruptionCase)
        {
            if (string.IsNullOrWhiteSpace(validEnvelopeJson))
            {
                throw new ArgumentException("A valid save envelope JSON payload is required.", nameof(validEnvelopeJson));
            }

            if (corruptionCase == null)
            {
                throw new ArgumentNullException(nameof(corruptionCase));
            }

            if (corruptionCase.Kind == SaveCorruptionKind.TruncatedJson)
            {
                return validEnvelopeJson.Substring(0, Math.Max(1, validEnvelopeJson.Length / 2));
            }

            if (corruptionCase.Kind == SaveCorruptionKind.InvalidJson)
            {
                return "{not-valid-json";
            }

            SaveEnvelope envelope = _serializer.Deserialize<SaveEnvelope>(validEnvelopeJson);
            if (envelope == null)
            {
                throw new InvalidOperationException("Valid control save did not deserialize into an envelope.");
            }

            SaveSection[] sections = envelope.Sections ?? Array.Empty<SaveSection>();
            if (sections.Length == 0)
            {
                throw new InvalidOperationException("Valid control save has no sections and cannot exercise corruption cases.");
            }

            SaveSection target = FindTargetSection(sections, corruptionCase.TargetSectionKey);
            switch (corruptionCase.Kind)
            {
                case SaveCorruptionKind.ValidControl:
                    break;
                case SaveCorruptionKind.MissingChecksum:
                    target.Checksum = string.Empty;
                    break;
                case SaveCorruptionKind.WrongChecksum:
                    target.Checksum = Reverse(target.Checksum);
                    break;
                case SaveCorruptionKind.InvalidPayloadWithStaleChecksum:
                    target.Json = "{\"corrupted\":";
                    break;
                case SaveCorruptionKind.InvalidPayloadWithRepairedChecksum:
                    target.Json = "{\"corrupted\":";
                    RepairChecksum(target);
                    break;
                case SaveCorruptionKind.EmptyPayloadWithRepairedChecksum:
                    target.Json = string.Empty;
                    RepairChecksum(target);
                    break;
                case SaveCorruptionKind.ZeroSectionVersion:
                    target.Version = 0;
                    RepairChecksum(target);
                    break;
                case SaveCorruptionKind.NegativeSectionVersion:
                    target.Version = -1;
                    RepairChecksum(target);
                    break;
                case SaveCorruptionKind.FutureSectionVersion:
                    target.Version = int.MaxValue;
                    RepairChecksum(target);
                    break;
                case SaveCorruptionKind.UnsupportedFormatVersion:
                    envelope.FormatVersion = SaveEnvelope.CurrentFormatVersion + 1;
                    break;
                case SaveCorruptionKind.MissingMetadata:
                    envelope.Metadata = null!;
                    break;
                case SaveCorruptionKind.DuplicateSection:
                    envelope.Sections = AppendCopy(sections, target);
                    break;
                case SaveCorruptionKind.MissingSection:
                    envelope.Sections = RemoveFirst(sections, target);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(corruptionCase), "Unsupported save corruption kind " + corruptionCase.Kind + ".");
            }

            return _serializer.Serialize(envelope);
        }

        public SaveCorruptionMatrixResult RunMatrix(
            string validEnvelopeJson,
            string validBaselineDigest,
            Func<string, SaveCorruptionCase, SaveCorruptionLoadOutcome> loadExecutor,
            SaveCorruptionCase[]? cases = null)
        {
            if (loadExecutor == null)
            {
                throw new ArgumentNullException(nameof(loadExecutor));
            }

            cases = cases ?? SaveCorruptionCase.CreateDefaultMatrix();
            var results = new List<SaveCorruptionCaseResult>(cases.Length);
            int passed = 0;
            for (int i = 0; i < cases.Length; i++)
            {
                SaveCorruptionCaseResult result = RunCase(validEnvelopeJson, validBaselineDigest, cases[i], loadExecutor);
                results.Add(result);
                if (result.Passed)
                {
                    passed++;
                }
            }

            return new SaveCorruptionMatrixResult
            {
                Passed = passed == results.Count,
                CaseCount = results.Count,
                PassedCaseCount = passed,
                Cases = results.ToArray()
            };
        }

        public SaveCorruptionCaseResult RunCase(
            string validEnvelopeJson,
            string validBaselineDigest,
            SaveCorruptionCase corruptionCase,
            Func<string, SaveCorruptionCase, SaveCorruptionLoadOutcome> loadExecutor)
        {
            if (corruptionCase == null)
            {
                throw new ArgumentNullException(nameof(corruptionCase));
            }

            if (loadExecutor == null)
            {
                throw new ArgumentNullException(nameof(loadExecutor));
            }

            var failure = new StringBuilder();
            string corruptedJson;
            try
            {
                corruptedJson = ApplyCorruption(validEnvelopeJson, corruptionCase);
            }
            catch (Exception ex)
            {
                return new SaveCorruptionCaseResult
                {
                    Kind = corruptionCase.Kind,
                    TargetSectionKey = corruptionCase.TargetSectionKey,
                    ExpectedLoadSuccess = corruptionCase.ExpectLoadSuccess,
                    ErrorMessage = "Corruption construction failed: " + ex.Message
                };
            }

            SaveCorruptionLoadOutcome outcome;
            try
            {
                outcome = loadExecutor(corruptedJson, corruptionCase);
                if (outcome == null)
                {
                    throw new InvalidOperationException("Load executor returned null.");
                }
            }
            catch (Exception ex)
            {
                outcome = new SaveCorruptionLoadOutcome(SaveOperationResult.Failed("Load executor threw: " + ex.Message), string.Empty);
            }

            bool actualSuccess = outcome.Result.Success;
            bool digestStable = true;
            if (!actualSuccess && corruptionCase.RequireNoStateMutationOnFailure && !string.IsNullOrEmpty(validBaselineDigest))
            {
                digestStable = string.IsNullOrEmpty(outcome.PostLoadDigest) || string.Equals(validBaselineDigest, outcome.PostLoadDigest, StringComparison.Ordinal);
                if (!digestStable)
                {
                    Append(failure, "state digest changed after rejected save; restore is not atomic");
                }
            }

            if (actualSuccess != corruptionCase.ExpectLoadSuccess)
            {
                Append(failure, "expected load success " + corruptionCase.ExpectLoadSuccess + " but got " + actualSuccess);
            }

            int warningCount = outcome.Result.Warnings == null ? 0 : outcome.Result.Warnings.Length;
            if (corruptionCase.ExpectWarnings && warningCount == 0)
            {
                Append(failure, "expected load warnings but none were reported");
            }

            bool passed = failure.Length == 0;
            return new SaveCorruptionCaseResult
            {
                Kind = corruptionCase.Kind,
                TargetSectionKey = corruptionCase.TargetSectionKey,
                ExpectedLoadSuccess = corruptionCase.ExpectLoadSuccess,
                ActualLoadSuccess = actualSuccess,
                Passed = passed,
                StateDigestStable = digestStable,
                ErrorMessage = failure.ToString(),
                LoadErrorMessage = outcome.Result.ErrorMessage ?? string.Empty,
                WarningCount = warningCount
            };
        }

        private static SaveSection FindTargetSection(SaveSection[] sections, string key)
        {
            if (!string.IsNullOrEmpty(key))
            {
                for (int i = 0; i < sections.Length; i++)
                {
                    if (string.Equals(sections[i].Key, key, StringComparison.Ordinal))
                    {
                        return sections[i];
                    }
                }

                throw new InvalidOperationException("Save corruption target section '" + key + "' does not exist.");
            }

            return sections[0];
        }

        private static void RepairChecksum(SaveSection section)
        {
            section.Checksum = SaveIntegrity.ComputeSectionChecksum(section.Key, section.Version, section.Json ?? string.Empty);
        }

        private static string Reverse(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return "corrupted-checksum";
            }

            var chars = value.ToCharArray();
            Array.Reverse(chars);
            return new string(chars);
        }

        private static SaveSection[] AppendCopy(SaveSection[] sections, SaveSection target)
        {
            var copy = new SaveSection
            {
                Key = target.Key,
                Version = target.Version,
                Json = target.Json,
                Checksum = target.Checksum
            };
            var result = new SaveSection[sections.Length + 1];
            Array.Copy(sections, result, sections.Length);
            result[sections.Length] = copy;
            return result;
        }

        private static SaveSection[] RemoveFirst(SaveSection[] sections, SaveSection target)
        {
            var result = new List<SaveSection>(sections.Length - 1);
            bool removed = false;
            for (int i = 0; i < sections.Length; i++)
            {
                if (!removed && ReferenceEquals(sections[i], target))
                {
                    removed = true;
                    continue;
                }

                result.Add(sections[i]);
            }

            return result.ToArray();
        }

        private static void Append(StringBuilder builder, string message)
        {
            if (builder.Length > 0)
            {
                builder.Append("; ");
            }

            builder.Append(message);
        }
    }
}
