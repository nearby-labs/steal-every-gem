#nullable enable

using System;
using StealEveryGem.Core.Random;

namespace StealEveryGem.Audio
{
    public static partial class ProceduralSoundRenderer
    {
        private static void RenderGemClink(PcmBuffer buffer, ProceduralSoundRecipe recipe, XorShift64Random random)
        {
            AddModalTick(buffer, random, 0.002, recipe.BaseFrequency, recipe.DurationSeconds * 0.92f, 0.82f, recipe.Brightness, 0.0f, false);
            if (recipe.Brightness > 0.45f)
            {
                AddModalTick(buffer, random, 0.018 + random.NextDouble() * 0.012, recipe.BaseFrequency * 1.495f, recipe.DurationSeconds * 0.45f, 0.16f, recipe.Brightness, 0.12f, false);
            }
        }

        private static void RenderGemCascade(PcmBuffer buffer, ProceduralSoundRecipe recipe, XorShift64Random random)
        {
            int grains = Math.Max(3, (int)Math.Round(4.0 + recipe.Density * recipe.DurationSeconds));
            double spacing = recipe.DurationSeconds / Math.Max(1, grains);
            AddNoiseBurst(buffer, random, 0.0, Math.Min(0.16f, recipe.DurationSeconds * 0.45f), 0.13f + recipe.Intensity * 0.1f, recipe.Brightness * 0.65f, 0.0f, false, 0.8f);
            for (int i = 0; i < grains; i++)
            {
                double start = i * spacing + (random.NextDouble() - 0.5) * spacing * 0.65;
                if (start < 0.0)
                {
                    start = 0.0;
                }

                float cents = ((float)random.NextDouble() - 0.5f) * 300.0f;
                float frequency = recipe.BaseFrequency * AudioMath.CentsToPitch(cents);
                float pan = ((float)random.NextDouble() - 0.5f) * (0.4f + recipe.Brightness * 0.6f);
                float amplitude = 0.35f / (float)Math.Sqrt(Math.Max(1.0, grains * 0.25));
                AddModalTick(buffer, random, start, frequency, 0.08f + recipe.Brightness * 0.12f, amplitude, recipe.Brightness, pan, false);
            }
        }

        private static void RenderGemStreamLoop(PcmBuffer buffer, ProceduralSoundRecipe recipe, XorShift64Random random)
        {
            float density = Math.Max(4.0f, recipe.Density);
            AddCircularNoise(buffer, random, 0.06f + recipe.Intensity * 0.04f, 0.18f + recipe.Intensity * 0.25f, recipe.Brightness * 0.45f, 0.0f);
            int grains = Math.Max(4, (int)Math.Round(density * recipe.DurationSeconds));
            float overlapNormalization = 1.0f / (float)Math.Sqrt(Math.Max(1.0f, density / 18.0f));
            for (int i = 0; i < grains; i++)
            {
                double start = random.NextDouble() * recipe.DurationSeconds;
                float cents = ((float)random.NextDouble() - 0.5f) * 300.0f;
                float frequency = recipe.BaseFrequency * AudioMath.CentsToPitch(cents);
                float pan = ((float)random.NextDouble() - 0.5f) * (0.45f + recipe.Brightness * 0.55f);
                float brightness = AudioMath.Clamp01(recipe.Brightness * (1.0f - AudioMath.Clamp01(density / 160.0f) * 0.35f));
                AddModalTick(buffer, random, start, frequency, 0.055f + brightness * 0.11f, 0.25f * overlapNormalization, brightness, pan, true);
            }
        }

        private static void RenderRareGem(PcmBuffer buffer, ProceduralSoundRecipe recipe, XorShift64Random random)
        {
            float root = recipe.BaseFrequency;
            AddSineTone(buffer, 0.0, QuantizeFrequencyToLoop(root * 0.25f, 0.22f), 0.22f, 0.22f, 0.003f, 0.12f, 0.0f, false);
            AddModalTick(buffer, random, 0.015, root, 0.5f, 0.52f, 0.9f, -0.08f, false);
            AddModalTick(buffer, random, 0.105, root * 1.5f, 0.55f, 0.38f, 0.95f, 0.08f, false);
            AddModalTick(buffer, random, 0.21, root * 2.02f, 0.5f, 0.27f, 1.0f, 0.0f, false);
            AddNoiseBurst(buffer, random, 0.06, 0.42f, 0.06f, 0.9f, 0.0f, false, 0.25f);
        }

        private static void RenderGeodeCrack(PcmBuffer buffer, ProceduralSoundRecipe recipe, XorShift64Random random)
        {
            AddNoiseBurst(buffer, random, 0.0, 0.055f, 0.72f, 0.32f, 0.0f, false, 0.9f);
            AddModalTick(buffer, random, 0.008, 135.0f, 0.22f, 0.42f, 0.18f, 0.0f, false);
            int splinters = 5 + random.NextInt32(0, 8);
            for (int i = 0; i < splinters; i++)
            {
                double start = 0.045 + random.NextDouble() * 0.21;
                float frequency = 260.0f + (float)random.NextDouble() * 650.0f;
                float pan = ((float)random.NextDouble() - 0.5f) * 0.8f;
                AddModalTick(buffer, random, start, frequency, 0.07f, 0.13f, 0.55f, pan, false);
            }

            int crystalPings = 3 + random.NextInt32(0, 5);
            for (int i = 0; i < crystalPings; i++)
            {
                double start = 0.22 + i * 0.055 + random.NextDouble() * 0.025;
                float frequency = recipe.BaseFrequency * (1.0f + i * 0.19f);
                AddModalTick(buffer, random, start, frequency, 0.22f, 0.2f, 0.9f, (i - crystalPings * 0.5f) / crystalPings, false);
            }
        }

        private static void RenderToolOneShot(PcmBuffer buffer, ProceduralSoundRecipe recipe, XorShift64Random random)
        {
            switch (recipe.Subtype)
            {
                case 0: // Bare hands: dry skin/fabric friction and tiny contacts.
                    AddNoiseBurst(buffer, random, 0.0, 0.065f, 0.25f, 0.28f, 0.0f, false, 0.92f);
                    AddModalTick(buffer, random, 0.035, recipe.BaseFrequency, 0.09f, 0.18f, 0.65f, 0.04f, false);
                    break;
                case 1: // Bucket: rim thunk, scrape, small pour.
                    AddMetallicHit(buffer, random, 0.0, 260.0f, 0.42f, 0.42f, 0.0f, false);
                    AddNoiseBurst(buffer, random, 0.025, 0.14f, 0.18f, 0.36f, 0.0f, false, 0.8f);
                    AddModalTick(buffer, random, 0.09, recipe.BaseFrequency, 0.1f, 0.16f, 0.7f, 0.08f, false);
                    break;
                case 2: // Suitcase: shell thump, fabric/zip, latch.
                    AddNoiseBurst(buffer, random, 0.0, 0.09f, 0.28f, 0.22f, 0.0f, false, 0.9f);
                    AddModalTick(buffer, random, 0.01, 170.0f, 0.16f, 0.3f, 0.2f, 0.0f, false);
                    AddMetallicHit(buffer, random, 0.11, 620.0f, 0.16f, 0.62f, 0.12f, false);
                    break;
                case 3: // Gem vac spool/suction pulse.
                    RenderVacuumPulse(buffer, recipe, random, 105.0f, 0.34f);
                    break;
                case 4: // Backpack vac, lower and heavier.
                    RenderVacuumPulse(buffer, recipe, random, 78.0f, 0.43f);
                    AddSineTone(buffer, 0.0, 52.0f, 0.22f, 0.1f, 0.015f, 0.16f, 0.0f, false);
                    break;
                case 5: // Cargo net throw/drag.
                    AddNoiseBurst(buffer, random, 0.0, 0.25f, 0.34f, 0.52f, 0.0f, false, 0.55f);
                    for (int i = 0; i < 5; i++)
                    {
                        AddNoiseBurst(buffer, random, 0.07 + i * 0.055, 0.035f, 0.09f, 0.25f, 0.0f, false, 0.9f);
                    }

                    AddModalTick(buffer, random, 0.19, recipe.BaseFrequency, 0.12f, 0.2f, 0.65f, 0.05f, false);
                    break;
                case 6: // Net launcher: compressed air, spring, unfurl.
                    AddNoiseBurst(buffer, random, 0.0, 0.07f, 0.55f, 0.76f, 0.0f, false, 0.55f);
                    AddMetallicHit(buffer, random, 0.025, 420.0f, 0.22f, 0.5f, 0.0f, false);
                    AddNoiseBurst(buffer, random, 0.07, 0.24f, 0.28f, 0.55f, 0.0f, false, 0.5f);
                    break;
                case 7: // Tube lance pressure valve and tube resonance.
                    AddNoiseBurst(buffer, random, 0.0, 0.08f, 0.42f, 0.62f, 0.0f, false, 0.6f);
                    AddModalTick(buffer, random, 0.03, 210.0f, 0.35f, 0.32f, 0.35f, 0.0f, false);
                    RenderVacuumPulse(buffer, recipe, random, 52.0f, 0.45f);
                    break;
                case 8: // Laser designator: precise chirp and quiet confirmation.
                    AddSineTone(buffer, 0.0, 880.0f, 0.07f, 0.16f, 0.004f, 0.035f, 0.0f, false);
                    AddSineTone(buffer, 0.055, 1320.0f, 0.06f, 0.12f, 0.003f, 0.035f, 0.0f, false);
                    AddModalTick(buffer, random, 0.13, recipe.BaseFrequency, 0.16f, 0.12f, 0.8f, 0.0f, false);
                    break;
                default:
                    AddNoiseBurst(buffer, random, 0.0, 0.08f, 0.3f, 0.5f, 0.0f, false);
                    break;
            }
        }

        private static void RenderVacuumPulse(PcmBuffer buffer, ProceduralSoundRecipe recipe, XorShift64Random random, float motorFrequency, float duration)
        {
            AddNoiseBurst(buffer, random, 0.0, duration, 0.22f + recipe.Intensity * 0.16f, 0.68f, 0.0f, false, 0.45f);
            AddSineTone(buffer, 0.0, motorFrequency, duration * 0.82f, 0.2f, 0.09f, 0.16f, 0.0f, false);
            AddSineTone(buffer, 0.02, motorFrequency * 2.02f, duration * 0.65f, 0.08f, 0.06f, 0.12f, 0.05f, false);
            AddModalTick(buffer, random, duration * 0.35f, recipe.BaseFrequency, 0.13f, 0.16f, 0.7f, 0.08f, false);
        }

        private static void RenderToolLoop(PcmBuffer buffer, ProceduralSoundRecipe recipe, XorShift64Random random)
        {
            float duration = recipe.DurationSeconds;
            float motor = recipe.Subtype switch
            {
                3 => 112.0f,
                4 => 82.0f,
                5 => 48.0f,
                6 => 96.0f,
                7 => 48.0f,
                8 => 176.0f,
                _ => recipe.BaseFrequency
            };

            motor = QuantizeFrequencyToLoop(motor, duration);
            float suction = AudioMath.Clamp01(recipe.Intensity);
            AddCircularNoise(buffer, random, 0.06f + suction * 0.12f, 0.34f + suction * 0.34f, 0.65f, 0.0f);
            AddSineTone(buffer, 0.0, motor, duration, 0.12f + suction * 0.08f, 0.0f, 0.0f, 0.0f, true);
            AddSineTone(buffer, 0.0, QuantizeFrequencyToLoop(motor * 2.01f, duration), duration, 0.045f + suction * 0.04f, 0.0f, 0.0f, 0.04f, true);

            int rattleCount = Math.Max(2, (int)Math.Round((3.0 + suction * 16.0) * duration));
            for (int i = 0; i < rattleCount; i++)
            {
                double start = random.NextDouble() * duration;
                float frequency = recipe.BaseFrequency * (0.85f + (float)random.NextDouble() * 0.35f);
                float pan = ((float)random.NextDouble() - 0.5f) * 0.5f;
                AddModalTick(buffer, random, start, frequency, 0.06f, 0.08f + suction * 0.05f, 0.68f, pan, true);
            }
        }

        private static void RenderMachineOneShot(PcmBuffer buffer, ProceduralSoundRecipe recipe, XorShift64Random random)
        {
            switch (recipe.Subtype)
            {
                case 0: // Tube port.
                    AddNoiseBurst(buffer, random, 0.0, 0.11f, 0.4f, 0.62f, 0.0f, false, 0.55f);
                    AddMetallicHit(buffer, random, 0.03, 210.0f, 0.34f, 0.38f, 0.0f, false);
                    AddNoiseBurst(buffer, random, 0.11, 0.25f, 0.25f, 0.72f, 0.0f, false, 0.35f);
                    break;
                case 1: // Intake bell activation.
                    AddMetallicHit(buffer, random, 0.0, recipe.BaseFrequency, 0.62f, 0.5f, 0.0f, false);
                    AddModalTick(buffer, random, 0.025, recipe.BaseFrequency * 2.02f, 0.8f, 0.24f, 0.6f, 0.04f, false);
                    AddNoiseBurst(buffer, random, 0.0, 0.08f, 0.12f, 0.62f, 0.0f, false, 0.55f);
                    break;
                case 2: // Floor chute row.
                    AddNoiseBurst(buffer, random, 0.0, 0.28f, 0.48f, 0.28f, 0.0f, false, 0.85f);
                    AddMetallicHit(buffer, random, 0.21, 105.0f, 0.5f, 0.25f, 0.0f, false);
                    AddNoiseBurst(buffer, random, 0.28, 0.4f, 0.18f, 0.2f, 0.0f, false, 0.95f);
                    break;
                case 3: // Transport drone servo/pickup.
                    AddSineTone(buffer, 0.0, 360.0f, 0.09f, 0.16f, 0.005f, 0.04f, 0.0f, false);
                    AddSineTone(buffer, 0.07, 295.0f, 0.12f, 0.13f, 0.008f, 0.06f, 0.0f, false);
                    AddNoiseBurst(buffer, random, 0.05, 0.12f, 0.12f, 0.5f, 0.0f, false, 0.6f);
                    break;
                case 4: // Phantom copy.
                    AddModalTick(buffer, random, 0.0, recipe.BaseFrequency * 0.5f, 0.38f, 0.22f, 0.8f, -0.08f, false);
                    AddNoiseBurst(buffer, random, 0.04, 0.24f, 0.08f, 0.8f, 0.08f, false, 0.2f);
                    break;
                case 5: // Floor fence/register endpoint.
                    AddMetallicHit(buffer, random, 0.0, 185.0f, 0.38f, 0.42f, 0.0f, false);
                    AddMetallicHit(buffer, random, 0.12, 740.0f, 0.2f, 0.74f, 0.04f, false);
                    break;
                case 6: // Cargo lift.
                    AddNoiseBurst(buffer, random, 0.0, 0.32f, 0.26f, 0.3f, 0.0f, false, 0.8f);
                    AddSineTone(buffer, 0.0, 72.0f, 0.3f, 0.18f, 0.04f, 0.12f, 0.0f, false);
                    AddMetallicHit(buffer, random, 0.27, 155.0f, 0.24f, 0.35f, 0.0f, false);
                    break;
                case 7: // Teleport button.
                    AddMetallicHit(buffer, random, 0.0, 620.0f, 0.17f, 0.62f, 0.0f, false);
                    AddModalTick(buffer, random, 0.055, 1180.0f, 0.32f, 0.2f, 0.95f, 0.0f, false);
                    break;
                default:
                    AddMetallicHit(buffer, random, 0.0, recipe.BaseFrequency, 0.3f, 0.5f, 0.0f, false);
                    break;
            }
        }

        private static void RenderMachineLoop(PcmBuffer buffer, ProceduralSoundRecipe recipe, XorShift64Random random)
        {
            float duration = recipe.DurationSeconds;
            float fundamental = recipe.Subtype switch
            {
                0 => 64.0f,
                1 => Math.Max(70.0f, recipe.BaseFrequency * 0.5f),
                2 => 38.0f,
                3 => 150.0f,
                4 => 96.0f,
                5 => 58.0f,
                6 => 62.0f,
                7 => 220.0f,
                _ => recipe.BaseFrequency
            };

            fundamental = QuantizeFrequencyToLoop(fundamental, duration);
            AddSineTone(buffer, 0.0, fundamental, duration, 0.08f + recipe.Intensity * 0.07f, 0.0f, 0.0f, 0.0f, true);
            AddSineTone(buffer, 0.0, QuantizeFrequencyToLoop(fundamental * 1.995f, duration), duration, 0.025f + recipe.Intensity * 0.04f, 0.0f, 0.0f, 0.03f, true);

            float noiseCutoff = recipe.Subtype == 2 ? 0.14f : 0.32f + recipe.Intensity * 0.25f;
            AddCircularNoise(buffer, random, 0.035f + recipe.Intensity * 0.055f, noiseCutoff, recipe.Brightness * 0.6f, 0.0f);

            if (recipe.Subtype == 3)
            {
                float modulation = QuantizeFrequencyToLoop(44.0f, duration);
                AddSineTone(buffer, 0.0, modulation, duration, 0.018f, 0.0f, 0.0f, 0.0f, true);
            }

            int ticks = Math.Max(1, (int)Math.Round(recipe.Density * duration));
            for (int i = 0; i < ticks; i++)
            {
                double start = random.NextDouble() * duration;
                float frequency = recipe.BaseFrequency * (0.75f + (float)random.NextDouble() * 0.5f);
                AddModalTick(buffer, random, start, frequency, 0.05f, 0.035f + recipe.Intensity * 0.035f, 0.55f, 0.0f, true);
            }
        }

        private static void RenderUiCue(PcmBuffer buffer, ProceduralSoundRecipe recipe, XorShift64Random random)
        {
            switch (recipe.Subtype)
            {
                case AudioCueSubtypes.UiHover:
                    AddModalTick(buffer, random, 0.0, 1750.0f, 0.04f, 0.09f, 0.75f, 0.0f, false);
                    break;
                case AudioCueSubtypes.UiConfirm:
                    AddModalTick(buffer, random, 0.0, 920.0f, 0.07f, 0.2f, 0.65f, -0.04f, false);
                    AddModalTick(buffer, random, 0.045, 1380.0f, 0.06f, 0.12f, 0.8f, 0.04f, false);
                    break;
                case AudioCueSubtypes.UiBack:
                    AddModalTick(buffer, random, 0.0, 1180.0f, 0.06f, 0.13f, 0.68f, 0.03f, false);
                    AddModalTick(buffer, random, 0.04, 780.0f, 0.08f, 0.14f, 0.55f, -0.03f, false);
                    break;
                case AudioCueSubtypes.UiDeny:
                    AddModalTick(buffer, random, 0.0, 180.0f, 0.12f, 0.22f, 0.2f, 0.0f, false);
                    AddNoiseBurst(buffer, random, 0.0, 0.05f, 0.09f, 0.2f, 0.0f, false, 0.85f);
                    break;
                case AudioCueSubtypes.UiPurchase:
                    RenderPurchaseCue(buffer, recipe, random);
                    break;
                case AudioCueSubtypes.UiPanelOpen:
                    AddNoiseBurst(buffer, random, 0.0, 0.11f, 0.12f, 0.45f, 0.0f, false, 0.55f);
                    AddModalTick(buffer, random, 0.055, 760.0f, 0.08f, 0.1f, 0.58f, 0.0f, false);
                    break;
                case AudioCueSubtypes.UiPanelClose:
                    AddModalTick(buffer, random, 0.0, 760.0f, 0.06f, 0.09f, 0.55f, 0.0f, false);
                    AddNoiseBurst(buffer, random, 0.025, 0.09f, 0.1f, 0.35f, 0.0f, false, 0.7f);
                    break;
                case AudioCueSubtypes.UiSliderTick:
                    AddModalTick(buffer, random, 0.0, 1280.0f, 0.025f, 0.07f, 0.7f, 0.0f, false);
                    break;
                case AudioCueSubtypes.UiAchievement:
                    AddModalTick(buffer, random, 0.0, 1180.0f, 0.2f, 0.23f, 0.9f, -0.06f, false);
                    AddModalTick(buffer, random, 0.09, 1770.0f, 0.24f, 0.2f, 0.95f, 0.06f, false);
                    break;
                default:
                    AddModalTick(buffer, random, 0.0, 1000.0f, 0.05f, 0.12f, 0.65f, 0.0f, false);
                    break;
            }
        }

        private static void RenderPurchaseCue(PcmBuffer buffer, ProceduralSoundRecipe recipe, XorShift64Random random)
        {
            AddMetallicHit(buffer, random, 0.0, 310.0f, 0.24f, 0.42f, 0.0f, false);
            int coins = 4 + random.NextInt32(0, 4);
            for (int i = 0; i < coins; i++)
            {
                AddModalTick(buffer, random, 0.045 + i * 0.025 + random.NextDouble() * 0.01, 980.0f + i * 80.0f, 0.09f, 0.09f, 0.8f, (i - coins * 0.5f) / coins, false);
            }

            AddModalTick(buffer, random, 0.16, 1320.0f, 0.14f, 0.16f, 0.86f, 0.0f, false);
        }

        private static void RenderStinger(PcmBuffer buffer, ProceduralSoundRecipe recipe, XorShift64Random random)
        {
            switch (recipe.Subtype)
            {
                case AudioCueSubtypes.StingerFirstSale:
                    RenderSaleSequence(buffer, recipe, random, true);
                    break;
                case AudioCueSubtypes.StingerSale:
                    RenderSaleSequence(buffer, recipe, random, false);
                    break;
                case AudioCueSubtypes.StingerLayer:
                    AddNoiseBurst(buffer, random, 0.0, 0.28f, 0.1f, 0.25f, 0.0f, false, 0.85f);
                    AddModalTick(buffer, random, 0.11, recipe.BaseFrequency, 0.52f, 0.34f, 0.92f, 0.0f, false);
                    AddModalTick(buffer, random, 0.25, recipe.BaseFrequency * 1.5f, 0.42f, 0.18f, 0.9f, 0.08f, false);
                    break;
                case AudioCueSubtypes.StingerToolUnlock:
                    AddMetallicHit(buffer, random, 0.0, 260.0f, 0.28f, 0.45f, 0.0f, false);
                    AddFmPluck(buffer, 0.12, 392.0f, 0.4f, 0.22f, 0.7f, -0.04f, false);
                    AddFmPluck(buffer, 0.22, 587.0f, 0.42f, 0.18f, 0.75f, 0.04f, false);
                    break;
                case AudioCueSubtypes.StingerVaultCompletion:
                    AddModalTick(buffer, random, 0.0, recipe.BaseFrequency, 0.7f, 0.42f, 0.95f, 0.0f, false);
                    AddNoiseBurst(buffer, random, 0.18, 0.45f, 0.12f, 0.3f, 0.0f, false, 0.9f);
                    AddMetallicHit(buffer, random, 0.62, 82.0f, 0.55f, 0.28f, 0.0f, false);
                    AddFmPluck(buffer, 0.83, 392.0f, 0.65f, 0.22f, 0.75f, -0.08f, false);
                    AddFmPluck(buffer, 1.0, 523.25f, 0.72f, 0.2f, 0.8f, 0.08f, false);
                    break;
                case AudioCueSubtypes.StingerHatch:
                    AddNoiseBurst(buffer, random, 0.0, 0.36f, 0.32f, 0.25f, 0.0f, false, 0.9f);
                    AddMetallicHit(buffer, random, 0.18, 96.0f, 0.48f, 0.25f, 0.0f, false);
                    AddSineTone(buffer, 0.24, 42.0f, 0.58f, 0.18f, 0.03f, 0.32f, 0.0f, false);
                    break;
                case AudioCueSubtypes.StingerFinalCompletion:
                    RenderFinalCompletion(buffer, recipe, random);
                    break;
                case AudioCueSubtypes.StingerQuest:
                    AddModalTick(buffer, random, 0.0, 1046.0f, 0.2f, 0.18f, 0.88f, -0.04f, false);
                    AddModalTick(buffer, random, 0.095, 1568.0f, 0.24f, 0.16f, 0.92f, 0.04f, false);
                    break;
                default:
                    AddModalTick(buffer, random, 0.0, recipe.BaseFrequency, 0.35f, 0.2f, 0.8f, 0.0f, false);
                    break;
            }
        }

        private static void RenderSaleSequence(PcmBuffer buffer, ProceduralSoundRecipe recipe, XorShift64Random random, bool firstSale)
        {
            int pourTicks = firstSale ? 12 : 8;
            for (int i = 0; i < pourTicks; i++)
            {
                double start = 0.01 + i * 0.026 + random.NextDouble() * 0.012;
                float pan = ((float)random.NextDouble() - 0.5f) * 0.45f;
                AddModalTick(buffer, random, start, recipe.BaseFrequency * (0.8f + (float)random.NextDouble() * 0.4f), 0.09f, 0.1f, 0.72f, pan, false);
            }

            int ratchets = firstSale ? 9 : 6;
            for (int i = 0; i < ratchets; i++)
            {
                AddMetallicHit(buffer, random, 0.27 + i * 0.045 + random.NextDouble() * 0.008, 1800.0f + i * 24.0f, 0.08f, 0.72f, 0.0f, false);
            }

            AddMetallicHit(buffer, random, 0.66, 185.0f, 0.24f, 0.35f, 0.0f, false);
            AddModalTick(buffer, random, 0.76, 740.0f, 0.45f, firstSale ? 0.28f : 0.2f, 0.82f, 0.0f, false);
            if (firstSale)
            {
                AddFmPluck(buffer, 0.91, 523.25f, 0.45f, 0.18f, 0.76f, -0.04f, false);
                AddFmPluck(buffer, 1.06, 659.25f, 0.5f, 0.16f, 0.8f, 0.05f, false);
            }
        }

        private static void RenderFinalCompletion(PcmBuffer buffer, ProceduralSoundRecipe recipe, XorShift64Random random)
        {
            int grains = 22;
            for (int i = 0; i < grains; i++)
            {
                double start = i * 0.035 + random.NextDouble() * 0.018;
                float pan = ((float)i / grains - 0.5f) * 1.2f;
                float frequency = 740.0f * (1.0f + i * 0.035f);
                AddModalTick(buffer, random, start, frequency, 0.16f, 0.09f, 0.85f, pan, false);
            }

            float[] notes = { 293.66f, 369.99f, 440.0f, 587.33f };
            for (int i = 0; i < notes.Length; i++)
            {
                AddFmPluck(buffer, 0.76 + i * 0.16, notes[i], 0.72f, 0.19f, 0.78f, (i - 1.5f) * 0.08f, false);
            }

            AddNoiseBurst(buffer, random, 1.18, 0.9f, 0.06f, 0.8f, 0.0f, false, 0.2f);
        }

        private static void RenderAmbienceLoop(PcmBuffer buffer, ProceduralSoundRecipe recipe, XorShift64Random random)
        {
            float duration = recipe.DurationSeconds;
            float noiseCutoff;
            float noiseAmplitude;
            float droneFrequency;
            int ticks;
            switch (recipe.Subtype)
            {
                case AudioCueSubtypes.AmbienceLobby:
                    noiseCutoff = 0.12f;
                    noiseAmplitude = 0.045f;
                    droneFrequency = 96.0f;
                    ticks = 2;
                    break;
                case AudioCueSubtypes.AmbienceVault:
                    noiseCutoff = 0.16f;
                    noiseAmplitude = 0.04f;
                    droneFrequency = 58.0f;
                    ticks = 5;
                    break;
                case AudioCueSubtypes.AmbienceStrongroom:
                    noiseCutoff = 0.22f;
                    noiseAmplitude = 0.055f;
                    droneFrequency = 82.0f;
                    ticks = 7;
                    break;
                case AudioCueSubtypes.AmbienceHoard:
                    noiseCutoff = 0.1f;
                    noiseAmplitude = 0.065f;
                    droneFrequency = 36.0f;
                    ticks = 8;
                    break;
                default:
                    noiseCutoff = 0.15f;
                    noiseAmplitude = 0.04f;
                    droneFrequency = 60.0f;
                    ticks = 3;
                    break;
            }

            AddCircularNoise(buffer, random, noiseAmplitude, noiseCutoff, recipe.Brightness * 0.45f, 0.0f);
            droneFrequency = QuantizeFrequencyToLoop(droneFrequency, duration);
            AddSineTone(buffer, 0.0, droneFrequency, duration, 0.035f + recipe.Intensity * 0.025f, 0.0f, 0.0f, 0.0f, true);
            AddSineTone(buffer, 0.0, QuantizeFrequencyToLoop(droneFrequency * 0.5f, duration), duration, 0.025f, 0.0f, 0.0f, 0.0f, true);

            for (int i = 0; i < ticks; i++)
            {
                double start = random.NextDouble() * duration;
                float frequency = recipe.BaseFrequency * (0.7f + (float)random.NextDouble() * 0.6f);
                float pan = ((float)random.NextDouble() - 0.5f) * 0.9f;
                AddModalTick(buffer, random, start, frequency, 0.08f + recipe.Brightness * 0.08f, 0.025f + recipe.Intensity * 0.02f, 0.5f, pan, true);
            }
        }

        internal static float QuantizeFrequencyToLoop(float frequency, float durationSeconds)
        {
            if (durationSeconds <= 0.0f)
            {
                return frequency;
            }

            double cycles = Math.Max(1.0, Math.Round(frequency * durationSeconds));
            return (float)(cycles / durationSeconds);
        }
    }
}
