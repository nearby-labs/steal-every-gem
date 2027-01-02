#nullable enable

using System;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Save;
using StealEveryGem.Core.Services;

namespace StealEveryGem.UI
{
    public interface IUiSettingsService
    {
        UiSettingsSnapshot Current { get; }

        int Version { get; }

        void Apply(UiSettingsSnapshot settings);

        void Update(Action<UiSettingsSnapshot> mutate);

        void ResetToDefaults();
    }

    /// <summary>
    /// Presentation-owned settings store. It is deterministic, serializable as ui.settings, and broadcasts every
    /// validated change for rendering/audio/player adapters without implementing those lanes' behavior itself.
    /// </summary>
    public sealed class UiSettingsService : IUiSettingsService, IInitializableService, ISaveSectionSource
    {
        public const string SectionKey = "ui.settings";
        public const int SectionVersion = 1;

        private readonly UiSettingsSnapshot _current = UiSettingsSnapshot.CreateDefault();
        private IEventBus? _events;

        public UiSettingsSnapshot Current => _current.Clone();

        public int Version { get; private set; }

        public string SaveSectionKey => SectionKey;

        public int SaveSectionVersion => SectionVersion;

        public void Initialize(GameRuntimeContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            _events = context.Events;
        }

        public void Apply(UiSettingsSnapshot settings)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            UiSettingsSnapshot before = _current.Clone();
            UiSettingsSnapshot after = settings.Clone();
            after.ValidateAndClamp();
            if (SnapshotsEqual(before, after))
            {
                return;
            }

            _current.CopyFrom(after);
            Version++;
            _events?.Publish(new UiSettingsChangedEvent(before, after));
        }

        public void Update(Action<UiSettingsSnapshot> mutate)
        {
            if (mutate == null)
            {
                throw new ArgumentNullException(nameof(mutate));
            }

            UiSettingsSnapshot draft = _current.Clone();
            mutate(draft);
            Apply(draft);
        }

        public void ResetToDefaults()
        {
            Apply(UiSettingsSnapshot.CreateDefault());
        }

        public string CaptureSaveSection(ISaveJsonSerializer serializer)
        {
            if (serializer == null)
            {
                throw new ArgumentNullException(nameof(serializer));
            }

            return serializer.Serialize(_current);
        }

        public void RestoreSaveSection(string json, int version, ISaveJsonSerializer serializer)
        {
            if (serializer == null)
            {
                throw new ArgumentNullException(nameof(serializer));
            }

            if (version != SectionVersion)
            {
                throw new InvalidOperationException($"Unsupported ui.settings version {version}.");
            }

            UiSettingsSnapshot restored = serializer.Deserialize<UiSettingsSnapshot>(json ?? string.Empty);
            Apply(restored ?? UiSettingsSnapshot.CreateDefault());
        }

        private static bool SnapshotsEqual(UiSettingsSnapshot left, UiSettingsSnapshot right)
        {
            return left.UiScale == right.UiScale &&
                   left.HighContrastHud == right.HighContrastHud &&
                   left.ColorblindSafePalette == right.ColorblindSafePalette &&
                   left.ReducedMotion == right.ReducedMotion &&
                   left.ReducedFlashing == right.ReducedFlashing &&
                   left.ReducedParticles == right.ReducedParticles &&
                   left.ShowInputGlyphs == right.ShowInputGlyphs &&
                   left.NumberFormat == right.NumberFormat &&
                   left.TutorialVerbosity == right.TutorialVerbosity &&
                   left.InputGlyphStyle == right.InputGlyphStyle &&
                   left.UseMode == right.UseMode &&
                   left.OutlineMode == right.OutlineMode &&
                   left.MasterVolume == right.MasterVolume &&
                   left.EffectsVolume == right.EffectsVolume &&
                   left.MusicVolume == right.MusicVolume &&
                   left.UiVolume == right.UiVolume &&
                   left.MuteWhenUnfocused == right.MuteWhenUnfocused &&
                   left.MouseSensitivity == right.MouseSensitivity &&
                   left.StickSensitivity == right.StickSensitivity &&
                   left.FieldOfView == right.FieldOfView &&
                   left.InvertLookY == right.InvertLookY &&
                   left.HeadBob == right.HeadBob &&
                   left.ScreenShake == right.ScreenShake &&
                   left.ScreenShakeIntensity == right.ScreenShakeIntensity &&
                   left.ScreenEffects == right.ScreenEffects &&
                   left.LowSpecMode == right.LowSpecMode &&
                   left.RenderScale == right.RenderScale &&
                   left.SubtitleScale == right.SubtitleScale &&
                   left.AutoPauseOnFocusLoss == right.AutoPauseOnFocusLoss;
        }
    }
}
