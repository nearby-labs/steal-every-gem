#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Threading;
using NUnit.Framework;
using StealEveryGem.PlayableCore;
using StealEveryGem.Player.Spike;
using StealEveryGem.UI;
using StealEveryGem.VerticalSlice;

namespace StealEveryGem.Tests.QA
{
    [TestFixture]
    public sealed class GameShellUxAdversarialQaTests
    {
        private string _tempDir = string.Empty;

        [SetUp]
        public void SetUp()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "seg_wave7_shell_qa_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        [TearDown]
        public void TearDown()
        {
            if (!string.IsNullOrEmpty(_tempDir) && Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, true);
            }
        }

        [Test]
        public void TitleTransitions_CorruptSaveDisablesContinue_AndMidRunTitleActionsAreIgnored()
        {
            var sim = new GameSimulation();
            string savePath = Path.Combine(_tempDir, "heist.json");
            File.WriteAllText(savePath, "{ \"Version\": 1, \"CurrentChamber\": \"corrupt\" ");

            Assert.IsFalse(VerticalSliceSaveProbe.TryInspectSaveFile(savePath, out VerticalSliceSaveSummary probeSummary));
            Assert.IsFalse(probeSummary.IsValid);

            var host = new AdversarialShellHost { ValidSave = false };
            using var composition = new VerticalSliceRuntimeComposition(sim, includeFoundationCatalogs: false, shellHost: host);
            VerticalSliceGameShellController shell = composition.Shell!;

            Assert.AreEqual(UiMenuState.Title, shell.CurrentState);
            Assert.IsFalse(shell.HasValidSave);
            Assert.IsFalse(shell.Capabilities.HasFlag(GameFlowCapabilities.Continue));

            // Attempting Continue with no valid save stays on Title with feedback.
            shell.RequestContinue();
            Assert.AreEqual(UiMenuState.Title, shell.CurrentState);
            Assert.AreEqual(0, host.ContinueCalls);
            Assert.IsNotEmpty(shell.FeedbackMessage);

            // Start new heist into Gameplay.
            shell.RequestNewHeist();
            Assert.AreEqual(UiMenuState.Gameplay, shell.CurrentState);
            Assert.IsTrue(shell.IsGameplayActive);
            Assert.AreEqual(1, host.NewHeistCalls);

            // Calling title-only actions during Gameplay must NOT freeze gameplay or invoke host.
            host.ValidSave = true;
            shell.RequestNewHeist();
            Assert.AreEqual(UiMenuState.Gameplay, shell.CurrentState);
            Assert.IsFalse(shell.IsConfirmingNewHeist, "RequestNewHeist during Gameplay must not arm title confirmation.");
            Assert.IsTrue(shell.IsGameplayActive);
            Assert.AreEqual(1, host.NewHeistCalls);

            shell.ConfirmNewHeist();
            shell.RequestContinue();
            Assert.AreEqual(UiMenuState.Gameplay, shell.CurrentState);
            Assert.AreEqual(1, host.NewHeistCalls);
            Assert.AreEqual(0, host.ContinueCalls);

            // Also ignored while in Pause or Settings.
            shell.Pause();
            Assert.AreEqual(UiMenuState.Pause, shell.CurrentState);
            shell.RequestNewHeist();
            shell.ConfirmNewHeist();
            shell.RequestContinue();
            Assert.AreEqual(UiMenuState.Pause, shell.CurrentState);
            Assert.IsFalse(shell.IsConfirmingNewHeist);
            Assert.AreEqual(1, host.NewHeistCalls);
            Assert.AreEqual(0, host.ContinueCalls);
        }

        [Test]
        public void PauseSettingsControlsAndFocusLoss_GateToolUseBridgeAndClearStaleHoldState()
        {
            var sim = new GameSimulation();
            sim.Economy.RestoreWallet(50_000_000L, 50_000_000L);
            Assert.IsTrue(sim.Economy.TryPurchaseTool(ToolId.Bucket));
            Assert.IsTrue(sim.Economy.TryPurchaseTool(ToolId.Suitcase));
            Assert.IsTrue(sim.Economy.TryPurchaseTool(ToolId.GemVac));

            var host = new AdversarialShellHost { ValidSave = false };
            using var composition = new VerticalSliceRuntimeComposition(sim, includeFoundationCatalogs: false, shellHost: host);
            VerticalSliceGameShellController shell = composition.Shell!;
            var bridge = new VerticalSliceToolUseBridge(composition.Toolbelt, () => shell.IsGameplayActive);

            // On Title: tool input is blocked.
            bridge.OnToolEquipped(SpikeToolIds.GemVac);
            bridge.OnToolUseStarted(SpikeToolIds.GemVac);
            Assert.IsFalse(bridge.IsHoldActive);

            // Enter Gameplay: hold works, OpenSettings/OpenControls are ignored during active gameplay.
            shell.RequestNewHeist();
            Assert.IsTrue(shell.IsGameplayActive);
            shell.OpenSettings();
            shell.OpenControls();
            Assert.AreEqual(UiMenuState.Gameplay, shell.CurrentState);
            Assert.IsFalse(shell.IsControlsOpen);

            bridge.OnToolUseStarted(SpikeToolIds.GemVac);
            Assert.IsTrue(bridge.IsHoldActive);

            // Simulated focus-loss auto-pause while AutoPauseOnFocusLoss is true:
            Assert.IsTrue(composition.Settings.Current.AutoPauseOnFocusLoss);
            if (shell.IsGameplayActive && composition.Settings.Current.AutoPauseOnFocusLoss)
            {
                shell.Pause();
            }

            Assert.AreEqual(UiMenuState.Pause, shell.CurrentState);
            Assert.IsFalse(shell.IsGameplayActive);
            Assert.IsFalse(bridge.IsHoldActive, "Pausing must clear stale hold state in tool-use bridge.");

            // Open Controls from Pause, Escape closes Controls back to Pause; Open Settings, Escape closes back to Pause; Escape resumes Gameplay.
            shell.OpenControls();
            Assert.IsTrue(shell.IsControlsOpen);
            shell.HandleEscape();
            Assert.IsFalse(shell.IsControlsOpen);
            Assert.AreEqual(UiMenuState.Pause, shell.CurrentState);

            shell.OpenSettings();
            Assert.AreEqual(UiMenuState.Settings, shell.CurrentState);
            shell.HandleEscape();
            Assert.AreEqual(UiMenuState.Pause, shell.CurrentState);

            shell.HandleEscape();
            Assert.AreEqual(UiMenuState.Gameplay, shell.CurrentState);
            Assert.IsFalse(bridge.IsHoldActive, "Resuming after pause must not resurrect stale hold state.");
        }

        [Test]
        public void SettingsStore_CorruptionPartialWriteClampingLocaleAndAtomicCleanup()
        {
            string settingsPath = Path.Combine(_tempDir, "user_settings.json");
            var store = new VerticalSliceUserSettingsStore(settingsPath);

            // 1. Missing file -> defaults, loadedFromDisk == false.
            VerticalSliceUserSettingsData missing = store.Load(out bool loaded, out string error);
            Assert.IsFalse(loaded);
            Assert.AreEqual(VerticalSliceUserSettingsData.DefaultMouseSensitivity, missing.MouseSensitivity);

            // 2. Empty, truncated/partial JSON, corrupt JSON, and "null" -> safe fallback to defaults.
            string[] badPayloads = { "", "   ", "{\"MouseSensitivity\": 1.5", "not-json", "null" };
            foreach (string payload in badPayloads)
            {
                File.WriteAllText(settingsPath, payload);
                VerticalSliceUserSettingsData fallback = store.Load(out loaded, out error);
                Assert.IsFalse(loaded, $"Expected corrupt payload '{payload}' to fall back to defaults.");
                Assert.IsNotEmpty(error);
                Assert.AreEqual(VerticalSliceUserSettingsData.DefaultHudScale, fallback.HudScale);
            }

            // 3. Clamping of NaN/Infinity/out-of-range values & invalid enum.
            var extreme = new VerticalSliceUserSettingsData
            {
                MouseSensitivity = float.NaN,
                HudScale = float.PositiveInfinity,
                QualityPreset = (VerticalSliceQualityPreset)99
            };
            extreme.ValidateAndClamp();
            Assert.AreEqual(VerticalSliceUserSettingsData.DefaultMouseSensitivity, extreme.MouseSensitivity);
            Assert.AreEqual(VerticalSliceUserSettingsData.DefaultHudScale, extreme.HudScale);
            Assert.AreEqual(VerticalSliceQualityPreset.Auto, extreme.QualityPreset);

            extreme.MouseSensitivity = -50f;
            extreme.HudScale = 99f;
            extreme.ValidateAndClamp();
            Assert.AreEqual(VerticalSliceUserSettingsData.MinMouseSensitivity, extreme.MouseSensitivity);
            Assert.AreEqual(VerticalSliceUserSettingsData.MaxHudScale, extreme.HudScale);

            // 4. Locale independence under de-DE (comma decimal separator).
            CultureInfo previousCulture = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
                var toSave = new VerticalSliceUserSettingsData
                {
                    MouseSensitivity = 1.75f,
                    HudScale = 1.15f,
                    HighContrastHud = true,
                    ReducedMotion = true,
                    InvertLookY = true,
                    AutoPauseOnFocusLoss = false,
                    QualityPreset = VerticalSliceQualityPreset.Low
                };
                Assert.IsTrue(store.TrySave(toSave, out error));
                Assert.IsFalse(File.Exists(settingsPath + ".tmp"), "Atomic move must leave no .tmp file.");

                VerticalSliceUserSettingsData reloaded = store.Load(out loaded, out error);
                Assert.IsTrue(loaded);
                Assert.AreEqual(1.75f, reloaded.MouseSensitivity, 0.0001f);
                Assert.AreEqual(1.15f, reloaded.HudScale, 0.0001f);
                Assert.IsTrue(reloaded.HighContrastHud);
                Assert.AreEqual(VerticalSliceQualityPreset.Low, reloaded.QualityPreset);
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = previousCulture;
            }

            // 5. Failed atomic replacement (target path is an existing directory): returns false, cleans up .tmp,
            // and ResetSettingsToDefaults preserves disk-failure FeedbackMessage.
            string dirTarget = Path.Combine(_tempDir, "blocked_dir");
            Directory.CreateDirectory(dirTarget);
            var failingStore = new VerticalSliceUserSettingsStore(dirTarget);
            Assert.IsFalse(failingStore.TrySave(VerticalSliceUserSettingsData.CreateDefault(), out error));
            Assert.IsNotEmpty(error);
            Assert.IsFalse(File.Exists(dirTarget + ".tmp"), "Failed TrySave must clean up orphan .tmp file.");

            var host = new AdversarialShellHost();
            using var composition = new VerticalSliceRuntimeComposition(new GameSimulation(), includeFoundationCatalogs: false, shellHost: host, settingsStore: failingStore);
            composition.Shell!.ResetSettingsToDefaults();
            StringAssert.Contains("Settings save failed", composition.Shell.FeedbackMessage);
        }

        [Test]
        public void SaveProbe_MatchesStrictProductionInvariantsAndRejectsTamperedSaves()
        {
            var sim = new GameSimulation();
            sim.ExtractBurst();
            sim.FenceBag();
            string validPath = Path.Combine(_tempDir, "valid.json");
            File.WriteAllText(validPath, SaveGameSerializer.CaptureJson(sim));

            Assert.IsTrue(VerticalSliceSaveProbe.TryInspectSaveFile(validPath, out VerticalSliceSaveSummary summary));
            Assert.IsTrue(summary.IsValid);
            Assert.AreEqual("The Vault", summary.ChamberName);
            Assert.AreEqual(sim.Economy.WalletCents, summary.WalletCents);
            Assert.AreEqual(sim.LifetimeExtractedGems, summary.LifetimeExtractedGems);

            // Tampered wallet > lifetime fenced must be rejected by probe (StrictProduction).
            GameSaveData badWallet = JsonSerializer.Deserialize<GameSaveData>(SaveGameSerializer.CaptureJson(sim))!;
            badWallet.WalletCents = badWallet.LifetimeFencedCents + 100L;
            string badWalletPath = Path.Combine(_tempDir, "bad_wallet.json");
            File.WriteAllText(badWalletPath, JsonSerializer.Serialize(badWallet));
            Assert.IsFalse(VerticalSliceSaveProbe.TryInspectSaveFile(badWalletPath, out _));

            // Tampered premature tool ownership must be rejected by probe.
            GameSaveData badTool = JsonSerializer.Deserialize<GameSaveData>(SaveGameSerializer.CaptureJson(sim))!;
            for (int i = 0; i <= (int)ToolId.NetLauncher; i++)
            {
                badTool.OwnedTools[i] = true;
            }
            string badToolPath = Path.Combine(_tempDir, "bad_tool.json");
            File.WriteAllText(badToolPath, JsonSerializer.Serialize(badTool));
            Assert.IsFalse(VerticalSliceSaveProbe.TryInspectSaveFile(badToolPath, out _));

            // Tampered over-cap burst accumulator must be rejected by probe.
            GameSaveData badBurst = JsonSerializer.Deserialize<GameSaveData>(SaveGameSerializer.CaptureJson(sim))!;
            badBurst.BurstAccumulatorMicroGems[(int)ToolId.BareHands] = GameSimulation.MicroGemsPerGem;
            string badBurstPath = Path.Combine(_tempDir, "bad_burst.json");
            File.WriteAllText(badBurstPath, JsonSerializer.Serialize(badBurst));
            Assert.IsFalse(VerticalSliceSaveProbe.TryInspectSaveFile(badBurstPath, out _));
        }

        [Test]
        public void MenuGatewayFailures_PreserveStateAndNeverMutateSimulation()
        {
            var sim = new GameSimulation();
            ulong extracted = sim.ExtractBurst();
            Assert.Greater(extracted, 0UL);
            ulong bagBefore = sim.Economy.BagTotal;
            long walletBefore = sim.Economy.WalletCents;

            var host = new AdversarialShellHost
            {
                ValidSave = true,
                FailContinue = true,
                FailNewHeist = true,
                FailSave = true,
                FailQuit = true
            };

            using var composition = new VerticalSliceRuntimeComposition(sim, includeFoundationCatalogs: false, shellHost: host);
            VerticalSliceGameShellController shell = composition.Shell!;
            IGameFlowUiGateway gateway = shell;

            // Failed Continue stays on Title and surfaces error.
            shell.RequestContinue();
            Assert.AreEqual(UiMenuState.Title, shell.CurrentState);
            StringAssert.Contains("Continue failed", shell.FeedbackMessage);

            // Failed New Heist stays on Title and surfaces error.
            shell.RequestNewHeist();
            Assert.IsTrue(shell.IsConfirmingNewHeist);
            shell.ConfirmNewHeist();
            Assert.AreEqual(UiMenuState.Title, shell.CurrentState);
            StringAssert.Contains("New heist failed", shell.FeedbackMessage);

            // Failed Quit surfaces error.
            shell.Quit();
            StringAssert.Contains("Quit blocked", shell.FeedbackMessage);

            // Unsupported gateway features fail cleanly.
            Assert.IsFalse(gateway.TryOpenCoopLobby(out string coopErr));
            Assert.IsNotEmpty(coopErr);
            Assert.IsFalse(gateway.TryOpenLeaderboards(out string lbErr));
            Assert.IsNotEmpty(lbErr);

            // Allow start into gameplay, pause, then test failed SaveFromPause.
            host.FailNewHeist = false;
            shell.RequestNewHeist();
            shell.ConfirmNewHeist();
            Assert.AreEqual(UiMenuState.Gameplay, shell.CurrentState);
            shell.Pause();
            shell.SaveFromPause();
            StringAssert.Contains("Disk full", shell.FeedbackMessage);

            // Simulation state was never mutated by shell failures.
            Assert.AreEqual(bagBefore, sim.Economy.BagTotal);
            Assert.AreEqual(walletBefore, sim.Economy.WalletCents);
        }

        [Test]
        public void HudFormattingAndSettingsScaleContrast_AreLocaleInvariantAndPropagateToUiSnapshot()
        {
            CultureInfo previous = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
                Assert.AreEqual("1,000,000", VerticalSliceHudPresenter.FormatCount(1_000_000UL));
                Assert.AreEqual("$4.50", VerticalSliceHudPresenter.FormatMoney(450L));
                Assert.AreEqual("$12.5K", VerticalSliceHudPresenter.FormatMoney(1_250_000L));
                Assert.AreEqual("$1.25M", VerticalSliceHudPresenter.FormatMoney(125_000_000L));
                Assert.AreEqual("$2.5B", VerticalSliceHudPresenter.FormatMoney(250_000_000_000L));

                var sim = new GameSimulation();
                sim.Economy.RestoreWallet(125_000_000L, 125_000_000L);
                var presenter = new VerticalSliceHudPresenter();
                VerticalSliceHudState hud = presenter.BuildState(sim, new VerticalSliceHudContext(false, false, true, 0f));
                StringAssert.Contains("$1.25M", hud.WalletText);
                StringAssert.Contains("1,000,000", hud.VaultText);
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = previous;
            }

            // Settings scale/contrast/quality propagation & negative wrap on CycleQualityPreset.
            var host = new AdversarialShellHost();
            using var composition = new VerticalSliceRuntimeComposition(new GameSimulation(), includeFoundationCatalogs: false, shellHost: host);
            VerticalSliceGameShellController shell = composition.Shell!;

            shell.SetHudScale(1.25f);
            shell.SetHighContrastHud(true);
            shell.SetReducedMotion(true);
            shell.CycleQualityPreset(-1); // Auto (0) -> High (2)
            Assert.AreEqual(VerticalSliceQualityPreset.High, shell.QualityPreset);
            Assert.IsFalse(composition.Settings.Current.LowSpecMode);

            shell.CycleQualityPreset(-1); // High (2) -> Low (1)
            Assert.AreEqual(VerticalSliceQualityPreset.Low, shell.QualityPreset);
            Assert.IsTrue(composition.Settings.Current.LowSpecMode);
            Assert.AreEqual(1.25f, composition.Settings.Current.UiScale, 0.0001f);
            Assert.IsTrue(composition.Settings.Current.HighContrastHud);
            Assert.IsTrue(composition.Settings.Current.ReducedMotion);
        }

        private sealed class AdversarialShellHost : IVerticalSliceShellHost
        {
            public bool ValidSave { get; set; }
            public bool FailContinue { get; set; }
            public bool FailNewHeist { get; set; }
            public bool FailSave { get; set; }
            public bool FailQuit { get; set; }

            public int ContinueCalls { get; private set; }
            public int NewHeistCalls { get; private set; }
            public List<bool> PauseHistory { get; } = new List<bool>();

            public bool HasValidSave(out VerticalSliceSaveSummary summary)
            {
                summary = ValidSave
                    ? new VerticalSliceSaveSummary(true, "The Vault", 10_000L, 100UL, 0)
                    : VerticalSliceSaveSummary.None;
                return ValidSave;
            }

            public bool TryContinueSavedHeist(out string errorMessage)
            {
                ContinueCalls++;
                if (FailContinue)
                {
                    errorMessage = "Continue failed: corrupt slot.";
                    return false;
                }

                errorMessage = string.Empty;
                return true;
            }

            public bool TryStartNewHeist(out string errorMessage)
            {
                NewHeistCalls++;
                if (FailNewHeist)
                {
                    errorMessage = "New heist failed: IO locked.";
                    return false;
                }

                errorMessage = string.Empty;
                return true;
            }

            public bool TrySaveCurrentHeist(out string errorMessage)
            {
                if (FailSave)
                {
                    errorMessage = "Disk full.";
                    return false;
                }

                errorMessage = string.Empty;
                return true;
            }

            public bool TryQuitApplication(out string errorMessage)
            {
                if (FailQuit)
                {
                    errorMessage = "Quit blocked in editor.";
                    return false;
                }

                errorMessage = string.Empty;
                return true;
            }

            public void OnGameplayPauseChanged(bool paused)
            {
                PauseHistory.Add(paused);
            }
        }
    }
}
