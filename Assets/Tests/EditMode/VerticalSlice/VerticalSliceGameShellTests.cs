#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using NUnit.Framework;
using StealEveryGem.PlayableCore;
using StealEveryGem.UI;
using StealEveryGem.VerticalSlice;
using UnityEngine;

namespace StealEveryGem.Tests.VerticalSlice
{
    [TestFixture]
    public sealed class VerticalSliceGameShellTests
    {
        private string _tempDirectory = string.Empty;

        [SetUp]
        public void SetUp()
        {
            _tempDirectory = Path.Combine(Path.GetTempPath(), "seg_shell_tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDirectory);
        }

        [TearDown]
        public void TearDown()
        {
            if (!string.IsNullOrEmpty(_tempDirectory) && Directory.Exists(_tempDirectory))
            {
                Directory.Delete(_tempDirectory, true);
            }
        }

        [Test]
        public void TitleFlow_StartsPaused_AndDisablesContinueWithoutValidSave()
        {
            var sim = new GameSimulation();
            var host = new FakeShellHost { ValidSave = false };
            var settingsStore = new VerticalSliceUserSettingsStore(Path.Combine(_tempDirectory, "settings.json"));

            using var composition = new VerticalSliceRuntimeComposition(
                sim,
                includeFoundationCatalogs: false,
                shellHost: host,
                settingsStore: settingsStore);

            VerticalSliceGameShellController shell = composition.Shell!;
            Assert.That(shell.CurrentState, Is.EqualTo(UiMenuState.Title));
            Assert.That(shell.IsGameplayActive, Is.False);
            Assert.That(shell.IsPaused, Is.True);
            Assert.That(shell.HasValidSave, Is.False);
            Assert.That(shell.Menus.HasCapability(GameFlowCapabilities.Continue), Is.False);
            Assert.That(shell.Menus.HasCapability(GameFlowCapabilities.NewVault), Is.True);
            Assert.That(shell.Menus.HasCapability(GameFlowCapabilities.Coop), Is.False);
            Assert.That(shell.Menus.HasCapability(GameFlowCapabilities.Leaderboards), Is.False);

            shell.RequestContinue();
            Assert.That(shell.CurrentState, Is.EqualTo(UiMenuState.Title));
            Assert.That(host.ContinueCount, Is.EqualTo(0));

            // With no valid save, New Heist starts immediately without confirmation dialog.
            shell.RequestNewHeist();
            Assert.That(shell.IsConfirmingNewHeist, Is.False);
            Assert.That(shell.CurrentState, Is.EqualTo(UiMenuState.Gameplay));
            Assert.That(shell.IsGameplayActive, Is.True);
            Assert.That(host.NewHeistCount, Is.EqualTo(1));
            Assert.That(host.PauseHistory, Is.EqualTo(new[] { false }));
        }

        [Test]
        public void TitleFlow_WithValidSave_RequiresConfirmationForNewHeist_AndAllowsContinue()
        {
            var sim = new GameSimulation();
            var host = new FakeShellHost
            {
                ValidSave = true,
                Summary = new VerticalSliceSaveSummary(true, "Strongroom", 125_000L, 4_200UL, 3)
            };

            using var composition = new VerticalSliceRuntimeComposition(
                sim,
                includeFoundationCatalogs: false,
                shellHost: host);

            VerticalSliceGameShellController shell = composition.Shell!;
            Assert.That(shell.HasValidSave, Is.True);
            Assert.That(shell.Menus.HasCapability(GameFlowCapabilities.Continue), Is.True);

            // Requesting New Heist arms confirmation without deleting or starting yet.
            shell.RequestNewHeist();
            Assert.That(shell.IsConfirmingNewHeist, Is.True);
            Assert.That(shell.CurrentState, Is.EqualTo(UiMenuState.Title));
            Assert.That(host.NewHeistCount, Is.EqualTo(0));

            // Escape cancels confirmation cleanly.
            shell.HandleEscape();
            Assert.That(shell.IsConfirmingNewHeist, Is.False);
            Assert.That(host.NewHeistCount, Is.EqualTo(0));

            // Continue enters gameplay using existing save.
            shell.RequestContinue();
            Assert.That(shell.CurrentState, Is.EqualTo(UiMenuState.Gameplay));
            Assert.That(shell.IsGameplayActive, Is.True);
            Assert.That(host.ContinueCount, Is.EqualTo(1));

            // Return to title, request New Heist again, and explicitly confirm.
            shell.ReturnToTitle();
            Assert.That(shell.CurrentState, Is.EqualTo(UiMenuState.Title));
            shell.RequestNewHeist();
            Assert.That(shell.IsConfirmingNewHeist, Is.True);
            shell.ConfirmNewHeist();
            Assert.That(shell.IsConfirmingNewHeist, Is.False);
            Assert.That(shell.CurrentState, Is.EqualTo(UiMenuState.Gameplay));
            Assert.That(host.NewHeistCount, Is.EqualTo(1));
        }

        [Test]
        public void PauseFlow_EscapeTogglesPause_AndSubMenusReturnToPause()
        {
            var sim = new GameSimulation();
            var host = new FakeShellHost { ValidSave = false };

            using var composition = new VerticalSliceRuntimeComposition(
                sim,
                includeFoundationCatalogs: false,
                shellHost: host);

            VerticalSliceGameShellController shell = composition.Shell!;
            shell.RequestNewHeist();
            Assert.That(shell.IsGameplayActive, Is.True);

            // Escape pauses gameplay.
            shell.HandleEscape();
            Assert.That(shell.CurrentState, Is.EqualTo(UiMenuState.Pause));
            Assert.That(shell.IsGameplayActive, Is.False);
            Assert.That(shell.IsPaused, Is.True);

            // Save from pause calls host and refreshes save availability.
            shell.SaveFromPause();
            Assert.That(host.SaveCount, Is.EqualTo(1));
            Assert.That(shell.HasValidSave, Is.True);

            // Controls opens and Escape returns to Pause (not Gameplay).
            shell.OpenControls();
            Assert.That(shell.IsControlsOpen, Is.True);
            Assert.That(shell.IsGameplayActive, Is.False);
            shell.HandleEscape();
            Assert.That(shell.IsControlsOpen, Is.False);
            Assert.That(shell.CurrentState, Is.EqualTo(UiMenuState.Pause));

            // Settings opens via MenuStateService and Escape returns to Pause.
            shell.OpenSettings();
            Assert.That(shell.CurrentState, Is.EqualTo(UiMenuState.Settings));
            shell.HandleEscape();
            Assert.That(shell.CurrentState, Is.EqualTo(UiMenuState.Pause));

            // Escape from Pause resumes Gameplay.
            shell.HandleEscape();
            Assert.That(shell.CurrentState, Is.EqualTo(UiMenuState.Gameplay));
            Assert.That(shell.IsGameplayActive, Is.True);
            Assert.That(host.PauseHistory, Is.EqualTo(new[] { false, true, false }));
        }

        [Test]
        public void SaveProbe_ValidatesRealSaveJson_AndRejectsCorruptOrMissingFiles()
        {
            string savePath = Path.Combine(_tempDirectory, "vertical_slice_save.json");
            Assert.That(VerticalSliceSaveProbe.TryInspectSaveFile(savePath, out _), Is.False);

            File.WriteAllText(savePath, "{ broken json");
            Assert.That(VerticalSliceSaveProbe.TryInspectSaveFile(savePath, out _), Is.False);

            var sim = new GameSimulation();
            sim.ExtractBurst();
            File.WriteAllText(savePath, SaveGameSerializer.CaptureJson(sim));

            bool valid = VerticalSliceSaveProbe.TryInspectSaveFile(savePath, out VerticalSliceSaveSummary summary);
            Assert.That(valid, Is.True);
            Assert.That(summary.IsValid, Is.True);
            Assert.That(summary.ChamberName, Is.EqualTo("The Vault"));
            Assert.That(summary.LifetimeExtractedGems, Is.GreaterThan(0UL));

            // StrictProduction invariants: tampered wallet exceeding lifetime fenced earnings must be rejected.
            GameSaveData tampered = System.Text.Json.JsonSerializer.Deserialize<GameSaveData>(SaveGameSerializer.CaptureJson(sim))!;
            tampered.WalletCents = tampered.LifetimeFencedCents + 1000L;
            File.WriteAllText(savePath, System.Text.Json.JsonSerializer.Serialize(tampered));
            Assert.That(VerticalSliceSaveProbe.TryInspectSaveFile(savePath, out VerticalSliceSaveSummary tamperedSummary), Is.False);
            Assert.That(tamperedSummary.IsValid, Is.False);
        }

        [Test]
        public void UserSettingsStore_RoundTripsClampsAndRecoversFromCorruptJson()
        {
            string settingsPath = Path.Combine(_tempDirectory, VerticalSliceUserSettingsStore.DefaultFileName);
            var store = new VerticalSliceUserSettingsStore(settingsPath);

            // Missing file returns defaults safely.
            VerticalSliceUserSettingsData initial = store.Load(out bool loaded, out string error);
            Assert.That(loaded, Is.False);
            Assert.That(error, Is.Empty);
            Assert.That(initial.MouseSensitivity, Is.EqualTo(1.0f).Within(0.001f));
            Assert.That(initial.QualityPreset, Is.EqualTo(VerticalSliceQualityPreset.Auto));

            // Persist custom values (including out-of-range values that must clamp).
            var custom = new VerticalSliceUserSettingsData
            {
                MouseSensitivity = 9.5f,
                InvertLookY = true,
                QualityPreset = VerticalSliceQualityPreset.Low,
                HudScale = 0.25f,
                HighContrastHud = true,
                ReducedMotion = true,
                AutoPauseOnFocusLoss = false
            };
            Assert.That(store.TrySave(custom, out string saveError), Is.True);
            Assert.That(saveError, Is.Empty);

            VerticalSliceUserSettingsData reloaded = store.Load(out loaded, out error);
            Assert.That(loaded, Is.True);
            Assert.That(error, Is.Empty);
            Assert.That(reloaded.MouseSensitivity, Is.EqualTo(VerticalSliceUserSettingsData.MaxMouseSensitivity).Within(0.001f));
            Assert.That(reloaded.InvertLookY, Is.True);
            Assert.That(reloaded.QualityPreset, Is.EqualTo(VerticalSliceQualityPreset.Low));
            Assert.That(reloaded.HudScale, Is.EqualTo(VerticalSliceUserSettingsData.MinHudScale).Within(0.001f));
            Assert.That(reloaded.HighContrastHud, Is.True);
            Assert.That(reloaded.ReducedMotion, Is.True);
            Assert.That(reloaded.AutoPauseOnFocusLoss, Is.False);

            // Corrupt JSON falls back cleanly to defaults without throwing.
            File.WriteAllText(settingsPath, "not-valid-json{{{");
            VerticalSliceUserSettingsData recovered = store.Load(out loaded, out error);
            Assert.That(loaded, Is.False);
            Assert.That(error, Is.Not.Empty);
            Assert.That(recovered.MouseSensitivity, Is.EqualTo(1.0f).Within(0.001f));
            Assert.That(recovered.AutoPauseOnFocusLoss, Is.True);
        }

        [Test]
        public void ShellSettings_PersistThroughStore_SyncUiSettingsService_AndSuppressCameraImpulsesWhenReducedMotion()
        {
            string settingsPath = Path.Combine(_tempDirectory, VerticalSliceUserSettingsStore.DefaultFileName);
            var store = new VerticalSliceUserSettingsStore(settingsPath);
            var sim = new GameSimulation();
            var host = new FakeShellHost();
            var cameraSink = new RecordingCameraSink();

            using (var composition = new VerticalSliceRuntimeComposition(
                sim,
                includeFoundationCatalogs: false,
                shellHost: host,
                settingsStore: store))
            {
                composition.CameraAdapter.AttachSink(cameraSink);
                VerticalSliceGameShellController shell = composition.Shell!;
                shell.SetMouseSensitivity(1.75f);
                shell.SetInvertLookY(true);
                shell.SetHudScale(1.15f);
                shell.SetHighContrastHud(true);
                shell.SetQualityPreset(VerticalSliceQualityPreset.Low);
                shell.SetReducedMotion(true);

                // Synced into UI lane's UiSettingsService.
                UiSettingsSnapshot ui = composition.Settings.Current;
                Assert.That(ui.MouseSensitivity, Is.EqualTo(1.75f).Within(0.001f));
                Assert.That(ui.InvertLookY, Is.True);
                Assert.That(ui.UiScale, Is.EqualTo(1.15f).Within(0.001f));
                Assert.That(ui.HighContrastHud, Is.True);
                Assert.That(ui.LowSpecMode, Is.True);
                Assert.That(ui.ReducedMotion, Is.True);

                // Camera impulse adapter honors ReducedMotion.
                composition.CameraAdapter.ReducedMotion = true;
                composition.NotifyClickExtraction(1, 5UL, Vector3.zero);
                Assert.That(cameraSink.KickCount, Is.EqualTo(0));

                composition.CameraAdapter.ReducedMotion = false;
                composition.NotifyClickExtraction(1, 5UL, Vector3.zero);
                Assert.That(cameraSink.KickCount, Is.EqualTo(1));
            }

            // Re-bootstrap and verify settings reload from disk.
            using (var reloadedComposition = new VerticalSliceRuntimeComposition(
                new GameSimulation(),
                includeFoundationCatalogs: false,
                shellHost: new FakeShellHost(),
                settingsStore: store))
            {
                VerticalSliceUserSettingsData loadedData = reloadedComposition.Shell!.LoadPersistedSettings(out bool loadedFromDisk, out string err);
                Assert.That(loadedFromDisk, Is.True);
                Assert.That(err, Is.Empty);
                Assert.That(loadedData.MouseSensitivity, Is.EqualTo(1.75f).Within(0.001f));
                Assert.That(loadedData.InvertLookY, Is.True);
                Assert.That(loadedData.HudScale, Is.EqualTo(1.15f).Within(0.001f));
                Assert.That(loadedData.QualityPreset, Is.EqualTo(VerticalSliceQualityPreset.Low));
            }
        }

        [Test]
        public void HudFormatting_UsesInvariantCommaGrouping_EvenUnderEuropeanLocale()
        {
            CultureInfo previous = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");
                var sim = new GameSimulation();
                sim.ExtractBurst(); // takes 3 gems -> 999,997 remaining

                var presenter = new VerticalSliceHudPresenter();
                VerticalSliceHudState state = presenter.BuildState(
                    sim,
                    new VerticalSliceHudContext(false, false, true, 1f));

                Assert.That(VerticalSliceHudPresenter.FormatCount(999_997UL), Is.EqualTo("999,997"));
                Assert.That(state.VaultText, Does.Contain("999,997"));
                Assert.That(state.VaultText, Does.Not.Contain("999.997"));
                Assert.That(state.WalletText, Does.Contain("$0.00"));
                Assert.That(VerticalSliceHudPresenter.FormatMoney(125_000_000L), Is.EqualTo("$1.25M"));
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = previous;
            }
        }

        private sealed class FakeShellHost : IVerticalSliceShellHost
        {
            public bool ValidSave { get; set; }
            public VerticalSliceSaveSummary Summary { get; set; } = VerticalSliceSaveSummary.None;
            public int ContinueCount { get; private set; }
            public int NewHeistCount { get; private set; }
            public int SaveCount { get; private set; }
            public List<bool> PauseHistory { get; } = new List<bool>();

            public bool HasValidSave(out VerticalSliceSaveSummary summary)
            {
                summary = ValidSave ? Summary : VerticalSliceSaveSummary.None;
                return ValidSave;
            }

            public bool TryContinueSavedHeist(out string errorMessage)
            {
                ContinueCount++;
                errorMessage = string.Empty;
                return ValidSave;
            }

            public bool TryStartNewHeist(out string errorMessage)
            {
                NewHeistCount++;
                ValidSave = false;
                errorMessage = string.Empty;
                return true;
            }

            public bool TrySaveCurrentHeist(out string errorMessage)
            {
                SaveCount++;
                ValidSave = true;
                Summary = new VerticalSliceSaveSummary(true, "Vault", 500L, 100UL, 0);
                errorMessage = string.Empty;
                return true;
            }

            public bool TryQuitApplication(out string errorMessage)
            {
                errorMessage = string.Empty;
                return true;
            }

            public void OnGameplayPauseChanged(bool paused)
            {
                PauseHistory.Add(paused);
            }
        }

        private sealed class RecordingCameraSink : IVerticalSliceCameraImpulseSink
        {
            public int KickCount { get; private set; }

            public void AddKick(Vector3 positionImpulse, Vector3 rotationImpulseDegreesPerSecond, float fovImpulseDegreesPerSecond)
            {
                KickCount++;
            }
        }
    }
}
