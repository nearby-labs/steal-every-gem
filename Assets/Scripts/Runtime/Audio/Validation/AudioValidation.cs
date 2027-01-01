#nullable enable

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;

namespace StealEveryGem.Audio.Validation
{
    public enum AudioValidationSeverity
    {
        Info = 0,
        Warning = 1,
        Error = 2
    }

    public readonly struct AudioValidationIssue
    {
        public AudioValidationIssue(AudioValidationSeverity severity, string cueId, string message)
        {
            Severity = severity;
            CueId = cueId ?? string.Empty;
            Message = message ?? string.Empty;
        }

        public AudioValidationSeverity Severity { get; }

        public string CueId { get; }

        public string Message { get; }

        public override string ToString()
        {
            return string.IsNullOrEmpty(CueId) ? Severity + ": " + Message : Severity + ": " + CueId + " - " + Message;
        }
    }

    public sealed class AudioValidationReport
    {
        private readonly List<AudioValidationIssue> _issues = new List<AudioValidationIssue>(64);

        public int CueCount { get; internal set; }

        public int RecipeCount { get; internal set; }

        public int RenderedClipCount { get; internal set; }

        public int LoopCount { get; internal set; }

        public long RenderedFrames { get; internal set; }

        public long RenderMilliseconds { get; internal set; }

        public IReadOnlyList<AudioValidationIssue> Issues => _issues;

        public int ErrorCount { get; private set; }

        public int WarningCount { get; private set; }

        public bool IsSuccess => ErrorCount == 0;

        internal void Add(AudioValidationSeverity severity, string cueId, string message)
        {
            _issues.Add(new AudioValidationIssue(severity, cueId, message));
            if (severity == AudioValidationSeverity.Error)
            {
                ErrorCount++;
            }
            else if (severity == AudioValidationSeverity.Warning)
            {
                WarningCount++;
            }
        }

        public string ToDetailedString()
        {
            var builder = new StringBuilder(4096);
            builder.AppendLine("Steal Every Gem audio validation report");
            builder.AppendLine("cues=" + CueCount.ToString(CultureInfo.InvariantCulture) +
                               ", recipes=" + RecipeCount.ToString(CultureInfo.InvariantCulture) +
                               ", rendered=" + RenderedClipCount.ToString(CultureInfo.InvariantCulture) +
                               ", loops=" + LoopCount.ToString(CultureInfo.InvariantCulture) +
                               ", frames=" + RenderedFrames.ToString(CultureInfo.InvariantCulture) +
                               ", renderMs=" + RenderMilliseconds.ToString(CultureInfo.InvariantCulture));
            builder.AppendLine("errors=" + ErrorCount.ToString(CultureInfo.InvariantCulture) + ", warnings=" + WarningCount.ToString(CultureInfo.InvariantCulture));
            for (int i = 0; i < _issues.Count; i++)
            {
                builder.AppendLine(_issues[i].ToString());
            }

            return builder.ToString();
        }
    }

    /// <summary>License-free structural and procedural-audio validation used by EditMode tests and editor utilities.</summary>
    public static class AudioCatalogValidator
    {
        public static AudioValidationReport ValidateCatalog(bool renderAudio, bool includeMusicStems = true, bool validateDeterminism = true)
        {
            var report = new AudioValidationReport();
            IReadOnlyList<AudioCueDefinition> definitions = AudioCueLibrary.All;
            report.CueCount = definitions.Count;
            ValidateStructuralCoverage(report, definitions);

            long started = Stopwatch.GetTimestamp();
            var loopMusicLengths = new Dictionary<int, int>();
            var loopMusicRates = new Dictionary<int, int>();
            int determinismChecked = 0;
            for (int i = 0; i < definitions.Count; i++)
            {
                AudioCueDefinition definition = definitions[i];
                report.RecipeCount += definition.VariantCount;
                ValidateDefinition(report, definition);
                if (!renderAudio)
                {
                    continue;
                }

                if (!includeMusicStems && definition.Kind == ProceduralSoundKind.MusicStem)
                {
                    continue;
                }

                var variantHashes = new HashSet<ulong>();
                for (int variant = 0; variant < definition.VariantCount; variant++)
                {
                    ProceduralSoundRecipe recipe = definition.CreateRecipe(variant);
                    PcmBuffer pcm = ProceduralSoundRenderer.Render(recipe);
                    report.RenderedClipCount++;
                    report.RenderedFrames += pcm.Frames;
                    ValidateRenderedPcm(report, definition, pcm);
                    ulong hash = pcm.ComputeStableHash();
                    if (!variantHashes.Add(hash) && definition.VariantCount > 1)
                    {
                        report.Add(AudioValidationSeverity.Warning, definition.CueId, "Two variants produced identical PCM hashes.");
                    }

                    if (validateDeterminism && determinismChecked < 16 && variant == 0)
                    {
                        PcmBuffer repeated = ProceduralSoundRenderer.Render(recipe);
                        if (repeated.ComputeStableHash() != hash)
                        {
                            report.Add(AudioValidationSeverity.Error, definition.CueId, "Rendering the same recipe twice produced different stable hashes.");
                        }

                        determinismChecked++;
                    }

                    if (definition.Kind == ProceduralSoundKind.MusicStem)
                    {
                        int key = definition.Subtype * 10 + variant;
                        loopMusicLengths[key] = pcm.Frames;
                        loopMusicRates[key] = pcm.SampleRate;
                    }
                }
            }

            if (includeMusicStems && renderAudio)
            {
                ValidateMusicStemSync(report, loopMusicLengths, loopMusicRates);
            }

            report.RenderMilliseconds = (Stopwatch.GetTimestamp() - started) * 1000L / Stopwatch.Frequency;
            return report;
        }

        private static void ValidateStructuralCoverage(AudioValidationReport report, IReadOnlyList<AudioCueDefinition> definitions)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < definitions.Count; i++)
            {
                AudioCueDefinition definition = definitions[i];
                if (string.IsNullOrWhiteSpace(definition.CueId))
                {
                    report.Add(AudioValidationSeverity.Error, string.Empty, "A cue id is empty.");
                }
                else if (!ids.Add(definition.CueId))
                {
                    report.Add(AudioValidationSeverity.Error, definition.CueId, "Duplicate cue id.");
                }

                if (definition.Index != i)
                {
                    report.Add(AudioValidationSeverity.Error, definition.CueId, "Cue index does not match catalog order.");
                }
            }

            GemId[] gems =
            {
                GemId.Sapphire, GemId.Emerald, GemId.Amethyst, GemId.Ruby, GemId.Diamond,
                GemId.Topaz, GemId.Aquamarine, GemId.Garnet, GemId.Tanzanite, GemId.Alexandrite,
                GemId.Peridot, GemId.Spinel, GemId.FireOpal, GemId.BlackDiamond, GemId.RedDiamond
            };
            for (int i = 0; i < gems.Length; i++)
            {
                RequireCue(report, AudioCueIds.GetGemPickupCue(gems[i]));
                RequireCue(report, AudioCueIds.GetGemCascadeCue(gems[i]));
                RequireCue(report, AudioCueIds.GetGemStreamCue(gems[i]));
            }

            for (int tool = (int)ToolId.BareHands; tool <= (int)ToolId.LaserPointer; tool++)
            {
                RequireCue(report, AudioCueIds.GetToolUseCue((ToolId)tool));
                RequireCue(report, AudioCueIds.GetToolLoopCue((ToolId)tool));
            }

            for (int machine = (int)MachineKind.TubePort; machine <= (int)MachineKind.TeleportButton; machine++)
            {
                RequireCue(report, AudioCueIds.GetMachineOneShotCue((MachineKind)machine));
                RequireCue(report, AudioCueIds.GetMachineLoopCue((MachineKind)machine));
            }

            RequireCue(report, AudioCueIds.PlayerGrab);
            RequireCue(report, AudioCueIds.PlayerScoop);
            RequireCue(report, AudioCueIds.PlayerVacuum);
            RequireCue(report, AudioCueIds.PlayerNetThrow);
            RequireCue(report, AudioCueIds.PlayerNetFill);
            RequireCue(report, AudioCueIds.PlayerLance);
            RequireCue(report, AudioCueIds.PlayerPointer);
            RequireCue(report, AudioCueIds.PlayerBagFull);
            RequireCue(report, AudioCueIds.PlayerLand);
            RequireCue(report, AudioCueIds.PlayerJump);
            RequireCue(report, AudioCueIds.PlayerDenied);
        }

        private static void RequireCue(AudioValidationReport report, string cueId)
        {
            if (!AudioCueLibrary.TryGet(cueId, out AudioCueDefinition definition) || definition.CueId != cueId)
            {
                report.Add(AudioValidationSeverity.Error, cueId, "Required cue is missing.");
            }
        }

        private static void ValidateDefinition(AudioValidationReport report, AudioCueDefinition definition)
        {
            if (!AudioMath.IsFinite(definition.DurationSeconds) || definition.DurationSeconds <= 0.0f)
            {
                report.Add(AudioValidationSeverity.Error, definition.CueId, "Duration is invalid.");
            }

            if (!AudioMath.IsFinite(definition.BaseFrequency) || definition.BaseFrequency < 20.0f || definition.BaseFrequency > 12000.0f)
            {
                report.Add(AudioValidationSeverity.Warning, definition.CueId, "Base frequency is outside the expected musical/foley range.");
            }

            if (definition.VariantCount < 1 || definition.VariantCount > 8)
            {
                report.Add(AudioValidationSeverity.Error, definition.CueId, "Variant count is outside the supported range.");
            }

            if (definition.MaxInstances < 1 || definition.MaxInstances > 16)
            {
                report.Add(AudioValidationSeverity.Warning, definition.CueId, "Max instance count is unusual.");
            }

            if (definition.SpatialSettings.MaxDistance < definition.SpatialSettings.MinDistance)
            {
                report.Add(AudioValidationSeverity.Error, definition.CueId, "Spatial max distance is smaller than min distance.");
            }

            if (definition.Priority >= 70 && !definition.HasCaption && definition.Kind != ProceduralSoundKind.MusicStem)
            {
                report.Add(AudioValidationSeverity.Warning, definition.CueId, "High-importance cue has no accessibility caption.");
            }
        }

        private static void ValidateRenderedPcm(AudioValidationReport report, AudioCueDefinition definition, PcmBuffer pcm)
        {
            if (pcm.Frames <= 0 || pcm.Samples.Length != pcm.Frames * pcm.Channels)
            {
                report.Add(AudioValidationSeverity.Error, definition.CueId, "PCM frame/channel layout is invalid.");
                return;
            }

            bool finite = true;
            double sumSquares = 0.0;
            float peak = 0.0f;
            for (int i = 0; i < pcm.Samples.Length; i++)
            {
                float sample = pcm.Samples[i];
                if (float.IsNaN(sample) || float.IsInfinity(sample))
                {
                    finite = false;
                    break;
                }

                float magnitude = Math.Abs(sample);
                if (magnitude > peak)
                {
                    peak = magnitude;
                }

                sumSquares += sample * sample;
            }

            if (!finite)
            {
                report.Add(AudioValidationSeverity.Error, definition.CueId, "PCM contains NaN or infinity.");
                return;
            }

            if (peak > 0.825f)
            {
                report.Add(AudioValidationSeverity.Error, definition.CueId, "PCM exceeds the normalized peak ceiling.");
            }

            double rms = Math.Sqrt(sumSquares / pcm.Samples.Length);
            if (rms < 0.00025)
            {
                report.Add(AudioValidationSeverity.Error, definition.CueId, "PCM is effectively silent.");
            }

            if (definition.IsLoop)
            {
                report.LoopCount++;
                ValidateLoopBoundary(report, definition, pcm);
            }
        }

        private static void ValidateLoopBoundary(AudioValidationReport report, AudioCueDefinition definition, PcmBuffer pcm)
        {
            int window = Math.Min(96, Math.Max(8, pcm.Frames / 16));
            for (int channel = 0; channel < pcm.Channels; channel++)
            {
                float maxLocalStep = 0.0f;
                for (int i = 1; i < window; i++)
                {
                    maxLocalStep = Math.Max(maxLocalStep, Math.Abs(pcm.Get(i, channel) - pcm.Get(i - 1, channel)));
                    int endA = pcm.Frames - i;
                    int endB = pcm.Frames - i - 1;
                    maxLocalStep = Math.Max(maxLocalStep, Math.Abs(pcm.Get(endA, channel) - pcm.Get(endB, channel)));
                }

                float boundaryStep = Math.Abs(pcm.Get(0, channel) - pcm.Get(pcm.Frames - 1, channel));
                float allowed = Math.Max(0.018f, maxLocalStep * 2.75f);
                if (boundaryStep > allowed)
                {
                    report.Add(AudioValidationSeverity.Warning, definition.CueId,
                        "Loop boundary step " + boundaryStep.ToString("0.0000", CultureInfo.InvariantCulture) +
                        " exceeds local continuity heuristic " + allowed.ToString("0.0000", CultureInfo.InvariantCulture) + ".");
                }
            }
        }

        private static void ValidateMusicStemSync(AudioValidationReport report, Dictionary<int, int> lengths, Dictionary<int, int> sampleRates)
        {
            for (int layer = 0; layer < AdaptiveMusicDirector.LayerCount; layer++)
            {
                int frames = -1;
                int rate = -1;
                for (int chamber = 0; chamber < 3; chamber++)
                {
                    int key = layer * 10 + chamber;
                    if (!lengths.TryGetValue(key, out int foundFrames) || !sampleRates.TryGetValue(key, out int foundRate))
                    {
                        report.Add(AudioValidationSeverity.Error, "music", "Missing rendered music stem for layer " + layer + " chamber " + chamber + ".");
                        continue;
                    }

                    if (frames < 0)
                    {
                        frames = foundFrames;
                        rate = foundRate;
                    }
                    else if (frames != foundFrames || rate != foundRate)
                    {
                        report.Add(AudioValidationSeverity.Error, "music", "Music stem lengths/sample rates differ across chamber arrangements for layer " + layer + ".");
                    }
                }
            }
        }
    }
}
