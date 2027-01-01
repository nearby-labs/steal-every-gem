#nullable enable

using System.Globalization;
using NUnit.Framework;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Random;
using StealEveryGem.Core.Services;
using StealEveryGem.Core.Time;
using StealEveryGem.UI;

namespace StealEveryGem.Tests.UI
{
    public sealed class UiPresentationLogicTests
    {
        [Test]
        public void Formatting_UsesIntegerUnitsAndDeterministicCompactText()
        {
            var formatting = new UiFormattingService(CultureInfo.InvariantCulture);

            Assert.AreEqual("$1,234.56", formatting.FormatDollarCents(123456, UiNumberFormatMode.Full));
            Assert.AreEqual("$1.23M", formatting.FormatDollarCents(123456789, UiNumberFormatMode.Compact));
            Assert.AreEqual("◆ 12,345.678 ct", formatting.FormatCaratMilliUnits(12345678, UiNumberFormatMode.Full));
            Assert.AreEqual("123,457", formatting.FormatGemCount(123457, UiNumberFormatMode.Full));
            Assert.AreEqual("123.5K", formatting.FormatGemCount(123457, UiNumberFormatMode.Compact));
            Assert.AreEqual("+123.5K GEMS", formatting.FormatSignedGemCount(123456, UiNumberFormatMode.Compact));
            Assert.AreEqual("NEED $4.00 MORE", formatting.FormatShortfall(1000, 600));
            Assert.AreEqual("1:02:03", formatting.FormatDuration(3723.0));
        }

        [Test]
        public void Settings_ApplyClampsAndPublishesOnlyValidatedValues()
        {
            GameRuntimeContext context = CreateContext(out _, out _, out _);
            var settings = new UiSettingsService();
            settings.Initialize(context);

            UiSettingsSnapshot draft = settings.Current;
            draft.UiScale = 99.0f;
            draft.FieldOfView = -20.0f;
            draft.MasterVolume = 2.0f;
            settings.Apply(draft);

            UiSettingsSnapshot applied = settings.Current;
            Assert.AreEqual(1.5f, applied.UiScale);
            Assert.AreEqual(55.0f, applied.FieldOfView);
            Assert.AreEqual(1.0f, applied.MasterVolume);

            settings.Update(value => value.ReducedMotion = true);
            Assert.IsTrue(settings.Current.ReducedMotion);
            Assert.AreEqual(2, settings.Version);
        }

        [Test]
        public void MenuFallback_PausesAndRestoresExplicitGameClock()
        {
            GameRuntimeContext context = CreateContext(out _, out DeterministicGameClock clock, out _);
            clock.SetTimeScale(1.25);
            var menus = new MenuStateService();
            menus.Initialize(context);
            menus.SetGameplay();

            menus.Pause();
            Assert.AreEqual(UiMenuState.Pause, menus.CurrentState);
            Assert.AreEqual(0.0, clock.TimeScale, 0.000001);

            menus.Resume();
            Assert.AreEqual(UiMenuState.Gameplay, menus.CurrentState);
            Assert.AreEqual(1.25, clock.TimeScale, 0.000001);
        }

        [Test]
        public void ToastQueue_LimitsRoutineRowsAndDeduplicatesRequests()
        {
            GameRuntimeContext context = CreateContext(out _, out _, out _);
            var toasts = new ToastNotificationService();
            toasts.Initialize(context);

            for (int i = 0; i < 4; i++)
            {
                toasts.Enqueue(new UiToastRequest("routine-" + i, UiToastKind.Objective, UiToastPlacement.BottomRight, "Objective " + i, string.Empty, 4.0f, false));
            }

            int duplicate = toasts.Enqueue(new UiToastRequest("routine-0", UiToastKind.Objective, UiToastPlacement.BottomRight, "Duplicate", string.Empty, 4.0f, false));
            toasts.Tick(new GameTick(1, 0.0, 0.0, 0.0, 0.0, 1.0));

            ToastNotificationSnapshot snapshot = toasts.CaptureSnapshot();
            Assert.AreEqual(-1, duplicate);
            Assert.AreEqual(2, snapshot.BottomRightToasts.Length);
            Assert.AreEqual(2, snapshot.QueuedCount);
            Assert.AreEqual(0, snapshot.TopCenterToasts.Length);
        }

        [Test]
        public void RareGemCase_HasNineCanonicalSlotsWithoutInventedBenefitCopy()
        {
            Assert.AreEqual(9, DefaultRareGemPresentationProvider.CanonicalRareGemIds.Length);

            var provider = new DefaultRareGemPresentationProvider();
            for (int i = 0; i < DefaultRareGemPresentationProvider.CanonicalRareGemIds.Length; i++)
            {
                string id = DefaultRareGemPresentationProvider.CanonicalRareGemIds[i];
                Assert.IsTrue(provider.TryGetPresentation(id, out RareGemPresentation presentation), id);
                Assert.IsFalse(string.IsNullOrWhiteSpace(presentation.DisplayName), id);
                Assert.IsTrue(string.IsNullOrWhiteSpace(presentation.BenefitText), id);
            }
        }

        [Test]
        public void TextUtility_ParsesStableEnumSuffixesAndHumanizesIds()
        {
            Assert.IsTrue(UiTextUtility.TryParseEnumTarget<UiMenuState>("menu.pause", out UiMenuState state));
            Assert.AreEqual(UiMenuState.Pause, state);
            Assert.AreEqual("Star Ruby", UiTextUtility.HumanizeIdentifier("star_ruby"));
            Assert.AreEqual(string.Empty, UiTextUtility.NormalizeKey(" --- "));
        }

        private static GameRuntimeContext CreateContext(out ServiceRegistry services, out DeterministicGameClock clock, out XorShift64Random random)
        {
            services = new ServiceRegistry();
            var events = new EventBus();
            clock = new DeterministicGameClock(1.0 / 60.0);
            random = new XorShift64Random(123456789UL);
            return new GameRuntimeContext(services, events, clock, random);
        }
    }
}
