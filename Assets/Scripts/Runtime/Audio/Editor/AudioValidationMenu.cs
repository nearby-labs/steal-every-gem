#nullable enable

using System.IO;
using StealEveryGem.Audio.Validation;
using UnityEditor;
using UnityEngine;

namespace StealEveryGem.Audio.Editor
{
    /// <summary>Editor entry points for structural and full procedural-audio validation. Writes a reviewable report under Assets/Audio.</summary>
    public static class AudioValidationMenu
    {
        private const string ReportPath = "Assets/Audio/audio_validation_report.txt";

        [MenuItem("Steal Every Gem/Audio/Validate Catalog Structure")]
        public static void ValidateStructure()
        {
            Run(renderAudio: false, includeMusicStems: false, writeReport: true);
        }

        [MenuItem("Steal Every Gem/Audio/Render and Validate All Audio")]
        public static void ValidateRenderedAudio()
        {
            Run(renderAudio: true, includeMusicStems: true, writeReport: true);
        }

        public static AudioValidationReport Run(bool renderAudio, bool includeMusicStems, bool writeReport)
        {
            AudioValidationReport report = AudioCatalogValidator.ValidateCatalog(renderAudio, includeMusicStems, validateDeterminism: true);
            string text = report.ToDetailedString();
            if (writeReport)
            {
                string? directory = Path.GetDirectoryName(ReportPath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                File.WriteAllText(ReportPath, text);
                AssetDatabase.ImportAsset(ReportPath);
            }

            if (report.IsSuccess)
            {
                Debug.Log("Audio validation passed. errors=" + report.ErrorCount + ", warnings=" + report.WarningCount +
                          ", cues=" + report.CueCount + ", recipes=" + report.RecipeCount);
            }
            else
            {
                Debug.LogError("Audio validation failed with " + report.ErrorCount + " errors. See " + ReportPath);
            }

            return report;
        }
    }
}
