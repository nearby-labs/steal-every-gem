#nullable enable

using System;
using UnityEngine;

namespace StealEveryGem.UI
{
    /// <summary>
    /// Serializable presentation/accessibility settings owned by the UI lane. Values that affect rendering, audio,
    /// or player feel are published through UiSettingsChangedEvent so those lanes can consume them without UI owning
    /// their rules.
    /// </summary>
    [Serializable]
    public sealed class UiSettingsSnapshot
    {
        public float UiScale = 1.0f;
        public bool HighContrastHud;
        public bool ColorblindSafePalette;
        public bool ReducedMotion;
        public bool ReducedFlashing;
        public bool ReducedParticles;
        public bool ShowInputGlyphs = true;
        public UiNumberFormatMode NumberFormat = UiNumberFormatMode.Compact;
        public UiTutorialVerbosity TutorialVerbosity = UiTutorialVerbosity.Full;
        public UiInputGlyphStyle InputGlyphStyle = UiInputGlyphStyle.Auto;
        public UiUseMode UseMode = UiUseMode.Hold;
        public UiOutlineMode OutlineMode = UiOutlineMode.On;

        public float MasterVolume = 1.0f;
        public float EffectsVolume = 1.0f;
        public float MusicVolume = 1.0f;
        public float UiVolume = 1.0f;
        public bool MuteWhenUnfocused = true;

        public float MouseSensitivity = 1.0f;
        public float StickSensitivity = 1.0f;
        public float FieldOfView = 75.0f;
        public bool InvertLookY;
        public bool HeadBob = true;
        public bool ScreenShake = true;
        public float ScreenShakeIntensity = 1.0f;

        public bool ScreenEffects = true;
        public bool LowSpecMode;
        public float RenderScale = 1.0f;
        public float SubtitleScale = 1.0f;
        public bool AutoPauseOnFocusLoss = true;

        public static UiSettingsSnapshot CreateDefault()
        {
            return new UiSettingsSnapshot();
        }

        public UiSettingsSnapshot Clone()
        {
            return (UiSettingsSnapshot)MemberwiseClone();
        }

        public void CopyFrom(UiSettingsSnapshot other)
        {
            if (other == null)
            {
                throw new ArgumentNullException(nameof(other));
            }

            UiScale = other.UiScale;
            HighContrastHud = other.HighContrastHud;
            ColorblindSafePalette = other.ColorblindSafePalette;
            ReducedMotion = other.ReducedMotion;
            ReducedFlashing = other.ReducedFlashing;
            ReducedParticles = other.ReducedParticles;
            ShowInputGlyphs = other.ShowInputGlyphs;
            NumberFormat = other.NumberFormat;
            TutorialVerbosity = other.TutorialVerbosity;
            InputGlyphStyle = other.InputGlyphStyle;
            UseMode = other.UseMode;
            OutlineMode = other.OutlineMode;
            MasterVolume = other.MasterVolume;
            EffectsVolume = other.EffectsVolume;
            MusicVolume = other.MusicVolume;
            UiVolume = other.UiVolume;
            MuteWhenUnfocused = other.MuteWhenUnfocused;
            MouseSensitivity = other.MouseSensitivity;
            StickSensitivity = other.StickSensitivity;
            FieldOfView = other.FieldOfView;
            InvertLookY = other.InvertLookY;
            HeadBob = other.HeadBob;
            ScreenShake = other.ScreenShake;
            ScreenShakeIntensity = other.ScreenShakeIntensity;
            ScreenEffects = other.ScreenEffects;
            LowSpecMode = other.LowSpecMode;
            RenderScale = other.RenderScale;
            SubtitleScale = other.SubtitleScale;
            AutoPauseOnFocusLoss = other.AutoPauseOnFocusLoss;
        }

        public void ValidateAndClamp()
        {
            UiScale = Mathf.Clamp(UiScale, 0.75f, 1.5f);
            MasterVolume = Clamp01(MasterVolume);
            EffectsVolume = Clamp01(EffectsVolume);
            MusicVolume = Clamp01(MusicVolume);
            UiVolume = Clamp01(UiVolume);
            MouseSensitivity = Mathf.Clamp(MouseSensitivity, 0.1f, 5.0f);
            StickSensitivity = Mathf.Clamp(StickSensitivity, 0.1f, 5.0f);
            FieldOfView = Mathf.Clamp(FieldOfView, 55.0f, 110.0f);
            ScreenShakeIntensity = Clamp01(ScreenShakeIntensity);
            RenderScale = Mathf.Clamp(RenderScale, 0.5f, 1.5f);
            SubtitleScale = Mathf.Clamp(SubtitleScale, 0.75f, 2.0f);

            if (!Enum.IsDefined(typeof(UiNumberFormatMode), NumberFormat))
            {
                NumberFormat = UiNumberFormatMode.Compact;
            }

            if (!Enum.IsDefined(typeof(UiTutorialVerbosity), TutorialVerbosity))
            {
                TutorialVerbosity = UiTutorialVerbosity.Full;
            }

            if (!Enum.IsDefined(typeof(UiInputGlyphStyle), InputGlyphStyle))
            {
                InputGlyphStyle = UiInputGlyphStyle.Auto;
            }

            if (!Enum.IsDefined(typeof(UiUseMode), UseMode))
            {
                UseMode = UiUseMode.Hold;
            }

            if (!Enum.IsDefined(typeof(UiOutlineMode), OutlineMode))
            {
                OutlineMode = UiOutlineMode.On;
            }
        }

        private static float Clamp01(float value)
        {
            return Mathf.Clamp01(float.IsNaN(value) ? 0.0f : value);
        }
    }
}
