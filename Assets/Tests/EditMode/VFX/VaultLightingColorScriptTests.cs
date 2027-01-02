#nullable enable

using NUnit.Framework;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Data;
using StealEveryGem.VFX;
using UnityEngine;

namespace StealEveryGem.Tests.VFX
{
    public sealed class VaultLightingColorScriptTests
    {
        [Test]
        public void ChamberPalettes_AreDistinctAndDeterministic()
        {
            VaultLightingPalette vaultA = VaultLightingColorScript.GetPalette(ChamberId.Vault, 1001u);
            VaultLightingPalette vaultB = VaultLightingColorScript.GetPalette(ChamberId.Vault, 1001u);
            VaultLightingPalette strongroom = VaultLightingColorScript.GetPalette(ChamberId.Strongroom, 1001u);
            VaultLightingPalette hoard = VaultLightingColorScript.GetPalette(ChamberId.Hoard, 1001u);

            Assert.AreEqual(vaultA.Accent, vaultB.Accent);
            Assert.AreNotEqual(vaultA.FillWash, strongroom.FillWash);
            Assert.AreNotEqual(strongroom.FillWash, hoard.FillWash);
            Assert.Greater(vaultA.SkylightIntensity, 1.0f);
            Assert.Greater(vaultA.AccentIntensity, 0.5f);
        }

        [Test]
        public void GemFocus_BlendsTowardGemColorWithoutReplacingChamberIdentity()
        {
            Color wash = new Color(0.1f, 0.2f, 0.7f);
            Color focused = VaultLightingColorScript.BlendGemFocus(wash, new Color32(200, 20, 40, 255), new Color32(255, 90, 100, 255), 0.5f);
            Assert.Greater(focused.r, wash.r);
            Assert.Greater(focused.b, focused.r * 0.2f, "Chamber wash should still contribute at partial focus.");
        }

        [Test]
        public void PulseIntensity_IsDeterministicAndBounded()
        {
            float first = VaultLightingColorScript.PulsedIntensity(1.5f, 12.25, 3);
            float second = VaultLightingColorScript.PulsedIntensity(1.5f, 12.25, 3);
            float other = VaultLightingColorScript.PulsedIntensity(1.5f, 12.25, 4);
            Assert.AreEqual(first, second);
            Assert.AreNotEqual(first, other);
            Assert.GreaterOrEqual(first, 1.5f * 0.88f);
            Assert.LessOrEqual(first, 1.5f * 1.0f);
        }

        [Test]
        public void LightingRig_CreatesNoLightsUntilAChamberIsConfigured()
        {
            int lightsBefore = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Length;
            GemCatalog catalog = GemCatalog.CreateDefault();
            using var runtime = new GameRuntime(new GameRuntimeOptions
            {
                RegisterDefaultSaveServices = false,
                UseFileSaveStore = false
            });
            using var rig = new VaultLightingRig(catalog);
            try
            {
                rig.Initialize(runtime.Context);

                Assert.AreEqual(lightsBefore, Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Length);
            }
            finally
            {
                Object.DestroyImmediate(catalog);
            }
        }
    }
}
