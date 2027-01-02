#nullable enable

using System;
using System.IO;
using System.Text.Json;
using StealEveryGem.UI;

namespace StealEveryGem.VerticalSlice
{
    public enum VerticalSliceQualityPreset
    {
        Auto = 0,
        Low = 1,
        High = 2
    }

    /// <summary>
    /// Local user preferences persisted independently from authoritative heist save files.
    /// Every field maps directly to an active vertical-slice runtime control.
    /// </summary>
    public sealed class VerticalSliceUserSettingsData
    {
        public const int CurrentVersion = 1;
        public const float MinMouseSensitivity = 0.20f;
        public const float MaxMouseSensitivity = 3.00f;
        public const float DefaultMouseSensitivity = 1.00f;
        public const float MinHudScale = 0.80f;
        public const float MaxHudScale = 1.30f;
        public const float DefaultHudScale = 1.00f;

        public int Version { get; set; } = CurrentVersion;
        public float MouseSensitivity { get; set; } = DefaultMouseSensitivity;
        public bool InvertLookY { get; set; }
        public VerticalSliceQualityPreset QualityPreset { get; set; } = VerticalSliceQualityPreset.Auto;
        public float HudScale { get; set; } = DefaultHudScale;
        public bool HighContrastHud { get; set; }
        public bool ReducedMotion { get; set; }
        public bool AutoPauseOnFocusLoss { get; set; } = true;

        public static VerticalSliceUserSettingsData CreateDefault()
        {
            return new VerticalSliceUserSettingsData();
        }

        public VerticalSliceUserSettingsData Clone()
        {
            return new VerticalSliceUserSettingsData
            {
                Version = Version,
                MouseSensitivity = MouseSensitivity,
                InvertLookY = InvertLookY,
                QualityPreset = QualityPreset,
                HudScale = HudScale,
                HighContrastHud = HighContrastHud,
                ReducedMotion = ReducedMotion,
                AutoPauseOnFocusLoss = AutoPauseOnFocusLoss
            };
        }

        public void ValidateAndClamp()
        {
            Version = CurrentVersion;
            MouseSensitivity = ClampFinite(MouseSensitivity, MinMouseSensitivity, MaxMouseSensitivity, DefaultMouseSensitivity);
            HudScale = ClampFinite(HudScale, MinHudScale, MaxHudScale, DefaultHudScale);
            if (!Enum.IsDefined(typeof(VerticalSliceQualityPreset), QualityPreset))
            {
                QualityPreset = VerticalSliceQualityPreset.Auto;
            }
        }

        public void ApplyToUiSnapshot(UiSettingsSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            ValidateAndClamp();
            snapshot.MouseSensitivity = MouseSensitivity;
            snapshot.InvertLookY = InvertLookY;
            snapshot.UiScale = HudScale;
            snapshot.HighContrastHud = HighContrastHud;
            snapshot.ReducedMotion = ReducedMotion;
            snapshot.AutoPauseOnFocusLoss = AutoPauseOnFocusLoss;
            snapshot.LowSpecMode = QualityPreset == VerticalSliceQualityPreset.Low;
            snapshot.ValidateAndClamp();
        }

        public static VerticalSliceUserSettingsData FromUiSnapshot(
            UiSettingsSnapshot snapshot,
            VerticalSliceQualityPreset qualityPreset)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            var data = new VerticalSliceUserSettingsData
            {
                MouseSensitivity = snapshot.MouseSensitivity,
                InvertLookY = snapshot.InvertLookY,
                QualityPreset = qualityPreset,
                HudScale = snapshot.UiScale,
                HighContrastHud = snapshot.HighContrastHud,
                ReducedMotion = snapshot.ReducedMotion,
                AutoPauseOnFocusLoss = snapshot.AutoPauseOnFocusLoss
            };
            data.ValidateAndClamp();
            return data;
        }

        private static float ClampFinite(float value, float min, float max, float fallback)
        {
            if (!float.IsFinite(value))
            {
                return fallback;
            }

            if (value < min)
            {
                return min;
            }

            return value > max ? max : value;
        }
    }

    /// <summary>
    /// Safe atomic JSON persistence for user settings stored separately from save-game integrity files.
    /// </summary>
    public sealed class VerticalSliceUserSettingsStore
    {
        public const string DefaultFileName = "vertical_slice_settings.json";

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true
        };

        public VerticalSliceUserSettingsStore(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                throw new ArgumentException("Settings file path must not be empty.", nameof(filePath));
            }

            FilePath = filePath;
        }

        public string FilePath { get; }

        public VerticalSliceUserSettingsData Load(out bool loadedFromDisk, out string error)
        {
            loadedFromDisk = false;
            error = string.Empty;

            if (!File.Exists(FilePath))
            {
                return VerticalSliceUserSettingsData.CreateDefault();
            }

            try
            {
                string json = File.ReadAllText(FilePath);
                if (string.IsNullOrWhiteSpace(json))
                {
                    error = "Settings file was empty; restored defaults.";
                    return VerticalSliceUserSettingsData.CreateDefault();
                }

                VerticalSliceUserSettingsData? parsed = JsonSerializer.Deserialize<VerticalSliceUserSettingsData>(json);
                if (parsed == null)
                {
                    error = "Settings file was invalid; restored defaults.";
                    return VerticalSliceUserSettingsData.CreateDefault();
                }

                if (parsed.Version != VerticalSliceUserSettingsData.CurrentVersion)
                {
                    error = $"Unsupported settings version {parsed.Version} (expected {VerticalSliceUserSettingsData.CurrentVersion}); restored defaults.";
                    return VerticalSliceUserSettingsData.CreateDefault();
                }

                parsed.ValidateAndClamp();
                loadedFromDisk = true;
                return parsed;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return VerticalSliceUserSettingsData.CreateDefault();
            }
        }

        public bool TrySave(VerticalSliceUserSettingsData settings, out string error)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            error = string.Empty;
            VerticalSliceUserSettingsData sanitized = settings.Clone();
            sanitized.ValidateAndClamp();

            string tempPath = FilePath + ".tmp";
            try
            {
                string? directory = Path.GetDirectoryName(FilePath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                File.WriteAllText(tempPath, JsonSerializer.Serialize(sanitized, JsonOptions));
                File.Move(tempPath, FilePath, true);
                return true;
            }
            catch (Exception ex)
            {
                try
                {
                    if (File.Exists(tempPath))
                    {
                        File.Delete(tempPath);
                    }
                }
                catch
                {
                    // Best-effort cleanup of failed temp write.
                }

                error = ex.Message;
                return false;
            }
        }
    }
}
