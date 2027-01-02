#nullable enable

using System;
using System.IO;
using System.Text.Json;
using StealEveryGem.PlayableCore;
using StealEveryGem.UI;

namespace StealEveryGem.VerticalSlice
{
    public readonly struct VerticalSliceSaveSummary
    {
        public VerticalSliceSaveSummary(
            bool isValid,
            string chamberName,
            long walletCents,
            ulong lifetimeExtractedGems,
            int cutFacetCount)
        {
            IsValid = isValid;
            ChamberName = chamberName ?? string.Empty;
            WalletCents = walletCents;
            LifetimeExtractedGems = lifetimeExtractedGems;
            CutFacetCount = cutFacetCount;
        }

        public bool IsValid { get; }
        public string ChamberName { get; }
        public long WalletCents { get; }
        public ulong LifetimeExtractedGems { get; }
        public int CutFacetCount { get; }

        public static VerticalSliceSaveSummary None => new VerticalSliceSaveSummary(false, string.Empty, 0L, 0UL, 0);
    }

    /// <summary>
    /// Validates a vertical-slice save file without mutating the active simulation.
    /// </summary>
    public static class VerticalSliceSaveProbe
    {
        public static bool TryInspectSaveFile(string saveFilePath, out VerticalSliceSaveSummary summary)
        {
            summary = VerticalSliceSaveSummary.None;
            if (string.IsNullOrWhiteSpace(saveFilePath) || !File.Exists(saveFilePath))
            {
                return false;
            }

            try
            {
                string json = File.ReadAllText(saveFilePath);
                if (string.IsNullOrWhiteSpace(json))
                {
                    return false;
                }

                GameSaveData? data = JsonSerializer.Deserialize<GameSaveData>(json);
                if (data == null)
                {
                    return false;
                }

                GameSimulation restored = SaveGameSerializer.Restore(data, SaveValidationMode.StrictProduction);
                ChamberDefinition chamber = GemCatalog.GetChamber(restored.CurrentChamber);
                summary = new VerticalSliceSaveSummary(
                    true,
                    chamber.DisplayName,
                    restored.Economy.WalletCents,
                    restored.LifetimeExtractedGems,
                    restored.Facets.CutCount);
                return true;
            }
            catch
            {
                summary = VerticalSliceSaveSummary.None;
                return false;
            }
        }
    }

    public interface IVerticalSliceShellHost
    {
        bool HasValidSave(out VerticalSliceSaveSummary summary);

        bool TryContinueSavedHeist(out string errorMessage);

        bool TryStartNewHeist(out string errorMessage);

        bool TrySaveCurrentHeist(out string errorMessage);

        bool TryQuitApplication(out string errorMessage);

        void OnGameplayPauseChanged(bool paused);
    }

    /// <summary>
    /// Coordinates the commercial title/pause/settings/controls shell on top of the UI lane's
    /// MenuStateService and UiSettingsService without mutating authoritative simulation state
    /// except through explicit host actions (Continue, New Heist, Save).
    /// </summary>
    public sealed class VerticalSliceGameShellController : IGameFlowUiGateway
    {
        private readonly IVerticalSliceShellHost _host;
        private readonly MenuStateService _menus;
        private readonly IUiSettingsService _settings;
        private readonly VerticalSliceUserSettingsStore? _settingsStore;

        private VerticalSliceQualityPreset _qualityPreset = VerticalSliceQualityPreset.Auto;
        private bool _hasValidSave;
        private VerticalSliceSaveSummary _saveSummary = VerticalSliceSaveSummary.None;
        private bool _isPaused = true;

        public VerticalSliceGameShellController(
            IVerticalSliceShellHost host,
            MenuStateService menus,
            IUiSettingsService settings,
            VerticalSliceUserSettingsStore? settingsStore = null)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
            _menus = menus ?? throw new ArgumentNullException(nameof(menus));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _settingsStore = settingsStore;
            RefreshSaveStatus();
        }

        public event Action<VerticalSliceUserSettingsData>? UserSettingsApplied;

        public MenuStateService Menus => _menus;

        public IUiSettingsService Settings => _settings;

        public UiMenuState CurrentState => _menus.CurrentState;

        public bool HasValidSave => _hasValidSave;

        public VerticalSliceSaveSummary SaveSummary => _saveSummary;

        public bool IsConfirmingNewHeist { get; private set; }

        public bool IsControlsOpen { get; private set; }

        public bool IsGameplayActive => CurrentState == UiMenuState.Gameplay && !IsControlsOpen && !IsConfirmingNewHeist;

        public bool IsPaused => _isPaused || !IsGameplayActive;

        public VerticalSliceQualityPreset QualityPreset => _qualityPreset;

        public string FeedbackMessage { get; private set; } = string.Empty;

        public GameFlowCapabilities Capabilities
        {
            get
            {
                GameFlowCapabilities capabilities =
                    GameFlowCapabilities.NewVault
                    | GameFlowCapabilities.Pause
                    | GameFlowCapabilities.ReturnToTitle
                    | GameFlowCapabilities.Quit;
                if (_hasValidSave)
                {
                    capabilities |= GameFlowCapabilities.Continue;
                }

                return capabilities;
            }
        }

        public VerticalSliceUserSettingsData LoadPersistedSettings(out bool loadedFromDisk, out string error)
        {
            loadedFromDisk = false;
            error = string.Empty;
            VerticalSliceUserSettingsData data = _settingsStore != null
                ? _settingsStore.Load(out loadedFromDisk, out error)
                : VerticalSliceUserSettingsData.CreateDefault();
            ApplyUserSettingsData(data, persist: false);
            if (!string.IsNullOrEmpty(error))
            {
                FeedbackMessage = error;
            }

            return data;
        }

        public bool HandleApplicationFocusChanged(bool hasFocus)
        {
            if (hasFocus || !IsGameplayActive || !_settings.Current.AutoPauseOnFocusLoss)
            {
                return false;
            }

            Pause();
            return IsPaused;
        }

        public VerticalSliceUserSettingsData CaptureCurrentUserSettings()
        {
            return VerticalSliceUserSettingsData.FromUiSnapshot(_settings.Current, _qualityPreset);
        }

        public void RefreshSaveStatus()
        {
            _hasValidSave = _host.HasValidSave(out _saveSummary);
        }

        public void RequestContinue()
        {
            if (CurrentState != UiMenuState.Title)
            {
                return;
            }

            ClearTransientViews();
            RefreshSaveStatus();
            if (!_hasValidSave)
            {
                FeedbackMessage = "No valid saved heist found.";
                return;
            }

            _menus.ContinueRun();
            if (CurrentState != UiMenuState.Gameplay)
            {
                FeedbackMessage = _menus.StatusMessage;
            }
        }

        public void RequestNewHeist()
        {
            if (CurrentState != UiMenuState.Title)
            {
                return;
            }

            IsControlsOpen = false;
            FeedbackMessage = string.Empty;
            RefreshSaveStatus();
            if (_hasValidSave)
            {
                IsConfirmingNewHeist = true;
                return;
            }

            ConfirmNewHeist();
        }

        public void ConfirmNewHeist()
        {
            if (CurrentState != UiMenuState.Title)
            {
                return;
            }

            IsConfirmingNewHeist = false;
            IsControlsOpen = false;
            FeedbackMessage = string.Empty;
            _menus.StartNewVault();
            if (CurrentState != UiMenuState.Gameplay)
            {
                FeedbackMessage = _menus.StatusMessage;
            }
        }

        public void CancelNewHeistConfirmation()
        {
            IsConfirmingNewHeist = false;
            FeedbackMessage = string.Empty;
        }

        public void Pause()
        {
            if (CurrentState != UiMenuState.Gameplay)
            {
                return;
            }

            ClearTransientViews();
            _menus.Pause();
        }

        public void Resume()
        {
            if (CurrentState != UiMenuState.Pause)
            {
                return;
            }

            ClearTransientViews();
            _menus.Resume();
        }

        public void TogglePause()
        {
            if (CurrentState == UiMenuState.Pause)
            {
                Resume();
            }
            else if (CurrentState == UiMenuState.Gameplay)
            {
                Pause();
            }
        }

        public void SaveFromPause()
        {
            if (CurrentState != UiMenuState.Pause)
            {
                return;
            }

            if (_host.TrySaveCurrentHeist(out string error))
            {
                RefreshSaveStatus();
                FeedbackMessage = "Heist progress saved.";
            }
            else
            {
                FeedbackMessage = string.IsNullOrWhiteSpace(error) ? "Save failed." : error;
            }
        }

        public void OpenControls()
        {
            if (CurrentState != UiMenuState.Title && CurrentState != UiMenuState.Pause)
            {
                return;
            }

            IsConfirmingNewHeist = false;
            IsControlsOpen = true;
            FeedbackMessage = string.Empty;
        }

        public void CloseControls()
        {
            IsControlsOpen = false;
        }

        public void OpenSettings()
        {
            if (CurrentState != UiMenuState.Title && CurrentState != UiMenuState.Pause)
            {
                return;
            }

            ClearTransientViews();
            _menus.OpenSettings();
        }

        public void CloseSettings()
        {
            if (CurrentState == UiMenuState.Settings)
            {
                _menus.CloseSettings();
            }
        }

        public void ReturnToTitle()
        {
            ClearTransientViews();
            RefreshSaveStatus();
            _menus.ReturnToTitle();
        }

        public void Quit()
        {
            ClearTransientViews();
            _menus.QuitGame();
            if (!string.IsNullOrWhiteSpace(_menus.StatusMessage))
            {
                FeedbackMessage = _menus.StatusMessage;
            }
        }

        public void HandleEscape()
        {
            if (IsConfirmingNewHeist)
            {
                CancelNewHeistConfirmation();
                return;
            }

            if (IsControlsOpen)
            {
                CloseControls();
                return;
            }

            switch (CurrentState)
            {
                case UiMenuState.Settings:
                    CloseSettings();
                    break;
                case UiMenuState.Pause:
                    Resume();
                    break;
                case UiMenuState.Gameplay:
                    Pause();
                    break;
            }
        }

        public void SetMouseSensitivity(float value)
        {
            MutateUserSettings(s => s.MouseSensitivity = value);
        }

        public void SetInvertLookY(bool value)
        {
            MutateUserSettings(s => s.InvertLookY = value);
        }

        public void SetHudScale(float value)
        {
            MutateUserSettings(s => s.HudScale = value);
        }

        public void SetHighContrastHud(bool value)
        {
            MutateUserSettings(s => s.HighContrastHud = value);
        }

        public void SetReducedMotion(bool value)
        {
            MutateUserSettings(s => s.ReducedMotion = value);
        }

        public void SetAutoPauseOnFocusLoss(bool value)
        {
            MutateUserSettings(s => s.AutoPauseOnFocusLoss = value);
        }

        public void SetQualityPreset(VerticalSliceQualityPreset preset)
        {
            MutateUserSettings(s => s.QualityPreset = preset);
        }

        public void CycleQualityPreset(int delta)
        {
            int count = 3;
            int next = ((int)_qualityPreset + delta) % count;
            if (next < 0)
            {
                next += count;
            }

            SetQualityPreset((VerticalSliceQualityPreset)next);
        }

        public void ResetSettingsToDefaults()
        {
            ApplyUserSettingsData(VerticalSliceUserSettingsData.CreateDefault(), persist: true);
            if (string.IsNullOrEmpty(FeedbackMessage))
            {
                FeedbackMessage = "Settings reset to defaults.";
            }
        }

        bool IGameFlowUiGateway.TryStartNewVault(out string errorMessage)
        {
            if (!_host.TryStartNewHeist(out errorMessage))
            {
                return false;
            }

            RefreshSaveStatus();
            SetGameplayPaused(false);
            return true;
        }

        bool IGameFlowUiGateway.TryContinue(out string errorMessage)
        {
            RefreshSaveStatus();
            if (!_hasValidSave)
            {
                errorMessage = "No valid saved heist exists.";
                return false;
            }

            if (!_host.TryContinueSavedHeist(out errorMessage))
            {
                return false;
            }

            SetGameplayPaused(false);
            return true;
        }

        bool IGameFlowUiGateway.TryOpenCoopLobby(out string errorMessage)
        {
            errorMessage = "Co-op is not available in the vertical slice.";
            return false;
        }

        bool IGameFlowUiGateway.TryOpenLeaderboards(out string errorMessage)
        {
            errorMessage = "Leaderboards are not available in the vertical slice.";
            return false;
        }

        bool IGameFlowUiGateway.TryReturnToTitle(out string errorMessage)
        {
            errorMessage = string.Empty;
            SetGameplayPaused(true);
            RefreshSaveStatus();
            return true;
        }

        bool IGameFlowUiGateway.TryQuit(out string errorMessage)
        {
            return _host.TryQuitApplication(out errorMessage);
        }

        bool IGameFlowUiGateway.TrySetPaused(bool paused, out string errorMessage)
        {
            errorMessage = string.Empty;
            SetGameplayPaused(paused);
            return true;
        }

        private void MutateUserSettings(Action<VerticalSliceUserSettingsData> mutate)
        {
            VerticalSliceUserSettingsData data = CaptureCurrentUserSettings();
            mutate(data);
            ApplyUserSettingsData(data, persist: true);
        }

        private void ApplyUserSettingsData(VerticalSliceUserSettingsData data, bool persist)
        {
            VerticalSliceUserSettingsData sanitized = data.Clone();
            sanitized.ValidateAndClamp();
            _qualityPreset = sanitized.QualityPreset;
            _settings.Update(snapshot => sanitized.ApplyToUiSnapshot(snapshot));

            if (persist && _settingsStore != null)
            {
                if (!_settingsStore.TrySave(sanitized, out string saveError))
                {
                    FeedbackMessage = string.IsNullOrWhiteSpace(saveError)
                        ? "Unable to save settings."
                        : "Settings save failed: " + saveError;
                }
                else
                {
                    FeedbackMessage = string.Empty;
                }
            }

            UserSettingsApplied?.Invoke(sanitized);
        }

        private void SetGameplayPaused(bool paused)
        {
            _isPaused = paused;
            _host.OnGameplayPauseChanged(paused);
        }

        private void ClearTransientViews()
        {
            IsConfirmingNewHeist = false;
            IsControlsOpen = false;
            FeedbackMessage = string.Empty;
        }
    }
}
