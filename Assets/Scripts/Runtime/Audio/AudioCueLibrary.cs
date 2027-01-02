#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;

namespace StealEveryGem.Audio
{
    /// <summary>
    /// Built-in source-clean cue catalog. Every cue resolves to deterministic procedural synthesis; no external audio is required.
    /// </summary>
    public static class AudioCueLibrary
    {
        private static readonly AudioCueDefinition[] OrderedDefinitions;
        private static readonly Dictionary<string, AudioCueDefinition> ById;
        private static readonly GemId[] CanonicalGems =
        {
            GemId.Sapphire, GemId.Emerald, GemId.Amethyst, GemId.Ruby, GemId.Diamond,
            GemId.Topaz, GemId.Aquamarine, GemId.Garnet, GemId.Tanzanite, GemId.Alexandrite,
            GemId.Peridot, GemId.Spinel, GemId.FireOpal, GemId.BlackDiamond, GemId.RedDiamond
        };

        private static readonly float[] GemFrequencies =
        {
            1568.0f, 1397.0f, 1175.0f, 1046.0f, 1760.0f,
            988.0f, 1320.0f, 880.0f, 1480.0f, 1976.0f,
            1109.0f, 1245.0f, 932.0f, 740.0f, 2093.0f
        };

        private static readonly ToolId[] CanonicalTools =
        {
            ToolId.BareHands, ToolId.Bucket, ToolId.Suitcase, ToolId.GemVac, ToolId.BackpackVac,
            ToolId.CargoNet, ToolId.NetLauncher, ToolId.TubeLance, ToolId.LaserPointer
        };

        static AudioCueLibrary()
        {
            var definitions = new List<AudioCueDefinition>(128);

            AddMissing(definitions);
            AddGemCues(definitions);
            AddToolCues(definitions);
            AddMachineCues(definitions);
            AddUiAndRewardCues(definitions);
            AddLoopAndMusicCues(definitions);
            AddAmbientAndMovementCues(definitions);
            AddPlayerIntegrationCues(definitions);

            OrderedDefinitions = definitions.ToArray();
            ById = new Dictionary<string, AudioCueDefinition>(OrderedDefinitions.Length, StringComparer.Ordinal);
            for (int i = 0; i < OrderedDefinitions.Length; i++)
            {
                AudioCueDefinition definition = OrderedDefinitions[i];
                if (ById.ContainsKey(definition.CueId))
                {
                    throw new InvalidOperationException("Duplicate audio cue id " + definition.CueId);
                }

                definition.Index = i;
                ById.Add(definition.CueId, definition);
            }
        }

        public static IReadOnlyList<AudioCueDefinition> All => OrderedDefinitions;

        public static int Count => OrderedDefinitions.Length;

        public static bool TryGet(string cueId, out AudioCueDefinition definition)
        {
            if (cueId != null && ById.TryGetValue(cueId, out AudioCueDefinition? found))
            {
                definition = found;
                return true;
            }

            definition = ById[AudioCueIds.Missing];
            return false;
        }

        public static AudioCueDefinition Get(string cueId)
        {
            TryGet(cueId, out AudioCueDefinition definition);
            return definition;
        }

        private static void AddMissing(List<AudioCueDefinition> definitions)
        {
            definitions.Add(new AudioCueDefinition(
                AudioCueIds.Missing, AudioBusId.AccessibilityCues, ProceduralSoundKind.UiCue, AudioCueSubtypes.UiDeny,
                220.0f, 0.12f, 0.25f, 0.5f, 0.0f, false, false, 1,
                0.35f, 1.0f, 0.0f, 0.0f, 0.05f, 2, 100, AudioSpatialSettings.NonSpatial, "[unmapped audio]"));
        }

        private static void AddGemCues(List<AudioCueDefinition> definitions)
        {
            for (int i = 0; i < CanonicalGems.Length; i++)
            {
                GemId gem = CanonicalGems[i];
                float frequency = GemFrequencies[i];
                float depth01 = i / (float)(CanonicalGems.Length - 1);
                float brilliance = 0.56f + depth01 * 0.34f;
                float decay = 0.16f + depth01 * 0.12f;

                definitions.Add(new AudioCueDefinition(
                    AudioCueIds.GetGemPickupCue(gem), AudioBusId.Gems, ProceduralSoundKind.GemClink, i,
                    frequency, decay, brilliance, 0.55f, 0.0f, true, false, 4,
                    0.58f, 1.0f, 22.0f, 1.4f, 0.012f, 12, 40, AudioSpatialSettings.Gem));

                definitions.Add(new AudioCueDefinition(
                    AudioCueIds.GetGemCascadeCue(gem), AudioBusId.Gems, ProceduralSoundKind.GemCascade, i,
                    frequency, 0.34f + depth01 * 0.08f, brilliance, 0.65f, 28.0f, true, false, 3,
                    0.72f, 1.0f, 18.0f, 1.2f, 0.035f, 7, 45, AudioSpatialSettings.Gem));

                definitions.Add(new AudioCueDefinition(
                    AudioCueIds.GetGemStreamCue(gem), AudioBusId.Gems, ProceduralSoundKind.GemStreamLoop, i,
                    frequency, 2.0f, brilliance, 0.62f, 58.0f + depth01 * 24.0f, true, true, 2,
                    0.64f, 1.0f, 8.0f, 0.8f, 0.0f, 4, 60, AudioSpatialSettings.Gem));
            }

            definitions.Add(new AudioCueDefinition(
                AudioCueIds.GemRare, AudioBusId.Stingers, ProceduralSoundKind.RareGem, 0,
                1320.0f, 0.9f, 0.95f, 0.9f, 0.0f, true, false, 2,
                0.78f, 1.0f, 10.0f, 0.8f, 0.25f, 2, 90, AudioSpatialSettings.Gem, "[rare gem]"));

            definitions.Add(new AudioCueDefinition(
                AudioCueIds.GemGeodeCrack, AudioBusId.Gameplay, ProceduralSoundKind.GeodeCrack, 0,
                980.0f, 0.72f, 0.72f, 0.85f, 0.0f, true, false, 3,
                0.82f, 1.0f, 18.0f, 1.4f, 0.12f, 3, 70, AudioSpatialSettings.Gem, "[geode cracked]"));
        }

        private static void AddToolCues(List<AudioCueDefinition> definitions)
        {
            for (int i = 0; i < CanonicalTools.Length; i++)
            {
                ToolId tool = CanonicalTools[i];
                int tier = i;
                float frequency = 520.0f + i * 115.0f;
                float oneShotDuration = 0.24f + i * 0.025f;
                if (tool == ToolId.CargoNet || tool == ToolId.NetLauncher)
                {
                    oneShotDuration = 0.48f;
                }

                definitions.Add(new AudioCueDefinition(
                    AudioCueIds.GetToolUseCue(tool), AudioBusId.ToolsPlayer, ProceduralSoundKind.ToolOneShot, tier,
                    frequency, oneShotDuration, 0.45f + i * 0.035f, 0.55f + i * 0.04f, 0.0f, true, false, 3,
                    0.72f, 1.0f, 28.0f, 1.6f, 0.055f, 4, 55, AudioSpatialSettings.PlayerTool));

                definitions.Add(new AudioCueDefinition(
                    AudioCueIds.GetToolLoopCue(tool), AudioBusId.ToolsPlayer, ProceduralSoundKind.ToolLoop, tier,
                    frequency, 2.0f, 0.52f + i * 0.03f, 0.56f, 7.0f + i * 1.5f, true, true, 1,
                    0.56f, 1.0f, 7.0f, 0.8f, 0.0f, 3, 55, AudioSpatialSettings.PlayerTool));
            }

            definitions.Add(new AudioCueDefinition(
                AudioCueIds.ToolSwitch, AudioBusId.ToolsPlayer, ProceduralSoundKind.UiCue, AudioCueSubtypes.UiConfirm,
                760.0f, 0.12f, 0.56f, 0.45f, 0.0f, false, false, 2,
                0.32f, 1.0f, 12.0f, 0.6f, 0.05f, 2, 50, AudioSpatialSettings.NonSpatial));

            definitions.Add(new AudioCueDefinition(
                AudioCueIds.BagFilled, AudioBusId.Ui, ProceduralSoundKind.UiCue, AudioCueSubtypes.UiDeny,
                260.0f, 0.18f, 0.35f, 0.65f, 0.0f, false, false, 1,
                0.5f, 1.0f, 0.0f, 0.0f, 0.5f, 1, 70, AudioSpatialSettings.NonSpatial, "[bag full]"));

            definitions.Add(new AudioCueDefinition(
                AudioCueIds.BagEmptied, AudioBusId.ToolsPlayer, ProceduralSoundKind.ToolOneShot, 2,
                340.0f, 0.22f, 0.38f, 0.5f, 0.0f, true, false, 2,
                0.44f, 1.0f, 15.0f, 0.8f, 0.12f, 2, 45, AudioSpatialSettings.PlayerTool));
        }

        private static void AddMachineCues(List<AudioCueDefinition> definitions)
        {
            for (int machineValue = 0; machineValue <= (int)MachineKind.TeleportButton; machineValue++)
            {
                MachineKind machine = (MachineKind)machineValue;
                bool drone = machine == MachineKind.TransportDrone;
                float frequency = machine == MachineKind.IntakeBell ? 140.0f : 130.0f + machineValue * 55.0f;
                AudioBusId bus = drone ? AudioBusId.Drones : AudioBusId.Machines;
                AudioSpatialSettings spatial = drone ? AudioSpatialSettings.Drone : AudioSpatialSettings.Machine;

                definitions.Add(new AudioCueDefinition(
                    AudioCueIds.GetMachineOneShotCue(machine), bus, ProceduralSoundKind.MachineOneShot, machineValue,
                    frequency, 0.38f + (machine == MachineKind.FloorChute ? 0.35f : 0.0f), 0.48f, 0.68f, 0.0f, true, false, 2,
                    0.76f, 1.0f, 18.0f, 1.3f, 0.05f, 5, 58, spatial,
                    machine == MachineKind.TeleportButton ? "[teleport]" : string.Empty));

                definitions.Add(new AudioCueDefinition(
                    AudioCueIds.GetMachineLoopCue(machine), bus, ProceduralSoundKind.MachineLoop, machineValue,
                    frequency, 2.0f, 0.42f, machine == MachineKind.TransportDrone ? 0.62f : 0.52f, machine == MachineKind.FloorChute ? 5.0f : 2.0f,
                    true, true, 1,
                    machine == MachineKind.TransportDrone ? 0.42f : 0.5f, 1.0f, 5.0f, 0.5f, 0.0f, 5, 42, spatial));
            }
        }

        private static void AddUiAndRewardCues(List<AudioCueDefinition> definitions)
        {
            AddUi(definitions, AudioCueIds.UiHover, AudioCueSubtypes.UiHover, 0.06f, 0.16f, 1, 0.025f, 3, 25);
            AddUi(definitions, AudioCueIds.UiConfirm, AudioCueSubtypes.UiConfirm, 0.12f, 0.34f, 2, 0.035f, 3, 45);
            AddUi(definitions, AudioCueIds.UiBack, AudioCueSubtypes.UiBack, 0.12f, 0.28f, 2, 0.035f, 3, 40);
            AddUi(definitions, AudioCueIds.UiDeny, AudioCueSubtypes.UiDeny, 0.16f, 0.38f, 1, 0.12f, 2, 55);
            AddUi(definitions, AudioCueIds.UiPurchase, AudioCueSubtypes.UiPurchase, 0.38f, 0.56f, 2, 0.18f, 2, 65);
            AddUi(definitions, AudioCueIds.UiPanelOpen, AudioCueSubtypes.UiPanelOpen, 0.15f, 0.28f, 2, 0.06f, 3, 35);
            AddUi(definitions, AudioCueIds.UiPanelClose, AudioCueSubtypes.UiPanelClose, 0.13f, 0.24f, 2, 0.06f, 3, 35);
            AddUi(definitions, AudioCueIds.UiSliderTick, AudioCueSubtypes.UiSliderTick, 0.04f, 0.13f, 1, 0.025f, 4, 20);
            AddUi(definitions, AudioCueIds.UiAchievement, AudioCueSubtypes.UiAchievement, 0.48f, 0.52f, 2, 0.35f, 2, 75, "[achievement]");

            AddStinger(definitions, AudioCueIds.StingerFirstSale, AudioCueSubtypes.StingerFirstSale, 1.55f, 0.78f, "[first sale]");
            AddStinger(definitions, AudioCueIds.StingerSale, AudioCueSubtypes.StingerSale, 1.05f, 0.62f, "[sale completed]");
            AddStinger(definitions, AudioCueIds.StingerLayer, AudioCueSubtypes.StingerLayer, 0.95f, 0.64f, "[new layer]");
            AddStinger(definitions, AudioCueIds.StingerToolUnlock, AudioCueSubtypes.StingerToolUnlock, 0.82f, 0.58f, "[tool unlocked]");
            AddStinger(definitions, AudioCueIds.StingerVaultCompletion, AudioCueSubtypes.StingerVaultCompletion, 1.85f, 0.86f, "[vault completed]");
            AddStinger(definitions, AudioCueIds.StingerHatch, AudioCueSubtypes.StingerHatch, 1.05f, 0.82f, "[hatch opening]");
            AddStinger(definitions, AudioCueIds.StingerFinalCompletion, AudioCueSubtypes.StingerFinalCompletion, 2.2f, 0.9f, "[final gem secured]");
            AddStinger(definitions, AudioCueIds.StingerQuest, AudioCueSubtypes.StingerQuest, 0.52f, 0.48f, "[objective complete]");
        }

        private static void AddUi(
            List<AudioCueDefinition> definitions,
            string cueId,
            int subtype,
            float duration,
            float volume,
            int variants,
            float cooldown,
            int maxInstances,
            int priority,
            string caption = "")
        {
            definitions.Add(new AudioCueDefinition(
                cueId, AudioBusId.Ui, ProceduralSoundKind.UiCue, subtype,
                980.0f, duration, 0.68f, 0.5f, 0.0f, false, false, variants,
                volume, 1.0f, 4.0f, 0.25f, cooldown, maxInstances, priority, AudioSpatialSettings.NonSpatial, caption));
        }

        private static void AddStinger(List<AudioCueDefinition> definitions, string cueId, int subtype, float duration, float volume, string caption)
        {
            definitions.Add(new AudioCueDefinition(
                cueId, AudioBusId.Stingers, ProceduralSoundKind.Stinger, subtype,
                1046.0f, duration, 0.82f, 0.85f, 0.0f, true, false, 1,
                volume, 1.0f, 0.0f, 0.0f, 0.2f, 2, 95, AudioSpatialSettings.NonSpatial, caption));
        }

        private static void AddLoopAndMusicCues(List<AudioCueDefinition> definitions)
        {
            AddAmbienceLoop(definitions, AudioCueIds.AmbienceLobbyLoop, AudioCueSubtypes.AmbienceLobby, 82.0f);
            AddAmbienceLoop(definitions, AudioCueIds.AmbienceVaultLoop, AudioCueSubtypes.AmbienceVault, 96.0f);
            AddAmbienceLoop(definitions, AudioCueIds.AmbienceStrongroomLoop, AudioCueSubtypes.AmbienceStrongroom, 74.0f);
            AddAmbienceLoop(definitions, AudioCueIds.AmbienceHoardLoop, AudioCueSubtypes.AmbienceHoard, 61.0f);

            AddMusicStem(definitions, AudioCueIds.MusicStemPulse, MusicLayerId.Pulse, AudioBusId.MusicPulse);
            AddMusicStem(definitions, AudioCueIds.MusicStemPluck, MusicLayerId.Pluck, AudioBusId.MusicPluck);
            AddMusicStem(definitions, AudioCueIds.MusicStemGroove, MusicLayerId.Groove, AudioBusId.MusicGroove);
            AddMusicStem(definitions, AudioCueIds.MusicStemMachinery, MusicLayerId.Machinery, AudioBusId.MusicMachinery);
            AddMusicStem(definitions, AudioCueIds.MusicStemSparkle, MusicLayerId.Sparkle, AudioBusId.MusicSparkle);
            AddMusicStem(definitions, AudioCueIds.MusicStemFinale, MusicLayerId.Finale, AudioBusId.MusicFinale);
        }

        private static void AddAmbienceLoop(List<AudioCueDefinition> definitions, string cueId, int subtype, float baseFrequency)
        {
            definitions.Add(new AudioCueDefinition(
                cueId, AudioBusId.AmbienceBeds, ProceduralSoundKind.AmbienceLoop, subtype,
                baseFrequency, 4.0f, 0.42f, 0.35f, 2.0f, false, true, 1,
                0.74f, 1.0f, 0.0f, 0.0f, 0.0f, 2, 70, AudioSpatialSettings.NonSpatial));
        }

        private static void AddMusicStem(List<AudioCueDefinition> definitions, string cueId, MusicLayerId layer, AudioBusId bus)
        {
            definitions.Add(new AudioCueDefinition(
                cueId, bus, ProceduralSoundKind.MusicStem, (int)layer,
                110.0f, (float)ProceduralSoundRenderer.MusicLoopSeconds, 0.55f, 0.5f, 0.0f, false, true, 3,
                0.92f, 1.0f, 0.0f, 0.0f, 0.0f, 1, 90, AudioSpatialSettings.NonSpatial));
        }

        private static void AddPlayerIntegrationCues(List<AudioCueDefinition> definitions)
        {
            AddPlayerToolCue(definitions, AudioCueIds.PlayerGrab, 0, 260.0f, 0.18f, 0.5f, 0.045f, 4, 46);
            AddPlayerToolCue(definitions, AudioCueIds.PlayerScoop, 1, 340.0f, 0.26f, 0.62f, 0.05f, 4, 48);
            AddPlayerToolCue(definitions, AudioCueIds.PlayerVacuum, 3, 610.0f, 0.24f, 0.58f, 0.07f, 4, 44);
            AddPlayerToolCue(definitions, AudioCueIds.PlayerNetThrow, 6, 720.0f, 0.38f, 0.62f, 0.09f, 3, 48);
            AddPlayerToolCue(definitions, AudioCueIds.PlayerNetFill, 5, 520.0f, 0.34f, 0.66f, 0.08f, 3, 45);
            AddPlayerToolCue(definitions, AudioCueIds.PlayerLance, 7, 830.0f, 0.28f, 0.6f, 0.06f, 4, 46);
            AddPlayerToolCue(definitions, AudioCueIds.PlayerPointer, 8, 1320.0f, 0.14f, 0.38f, 0.08f, 3, 42);

            definitions.Add(new AudioCueDefinition(
                AudioCueIds.PlayerBagFull, AudioBusId.Ui, ProceduralSoundKind.UiCue, AudioCueSubtypes.UiDeny,
                260.0f, 0.18f, 0.35f, 0.65f, 0.0f, false, false, 1,
                0.5f, 1.0f, 0.0f, 0.0f, 0.5f, 1, 70, AudioSpatialSettings.NonSpatial, "[bag full]"));

            definitions.Add(new AudioCueDefinition(
                AudioCueIds.PlayerLand, AudioBusId.Movement, ProceduralSoundKind.MachineOneShot, 5,
                180.0f, 0.16f, 0.32f, 0.55f, 0.0f, true, false, 3,
                0.55f, 1.0f, 25.0f, 1.4f, 0.12f, 3, 52, AudioSpatialSettings.PlayerTool));

            definitions.Add(new AudioCueDefinition(
                AudioCueIds.PlayerJump, AudioBusId.Movement, ProceduralSoundKind.ToolOneShot, 0,
                230.0f, 0.11f, 0.3f, 0.35f, 0.0f, false, false, 2,
                0.3f, 1.0f, 22.0f, 1.0f, 0.12f, 2, 30, AudioSpatialSettings.NonSpatial));

            definitions.Add(new AudioCueDefinition(
                AudioCueIds.PlayerDenied, AudioBusId.Ui, ProceduralSoundKind.UiCue, AudioCueSubtypes.UiDeny,
                220.0f, 0.16f, 0.3f, 0.58f, 0.0f, false, false, 1,
                0.46f, 1.0f, 0.0f, 0.0f, 0.2f, 2, 62, AudioSpatialSettings.NonSpatial));
        }

        private static void AddPlayerToolCue(List<AudioCueDefinition> definitions, string cueId, int subtype, float frequency, float duration, float volume, float cooldown, int maxInstances, int priority)
        {
            definitions.Add(new AudioCueDefinition(
                cueId, AudioBusId.ToolsPlayer, ProceduralSoundKind.ToolOneShot, subtype,
                frequency, duration, 0.52f, 0.58f, 0.0f, true, false, 3,
                volume, 1.0f, 24.0f, 1.4f, cooldown, maxInstances, priority, AudioSpatialSettings.PlayerTool));
        }

        private static void AddAmbientAndMovementCues(List<AudioCueDefinition> definitions)
        {
            definitions.Add(new AudioCueDefinition(
                AudioCueIds.AmbienceMetalTick, AudioBusId.AmbienceOneShots, ProceduralSoundKind.MachineOneShot, 5,
                620.0f, 0.18f, 0.5f, 0.35f, 0.0f, true, false, 3,
                0.18f, 1.0f, 45.0f, 1.8f, 0.0f, 4, 10, AudioSpatialSettings.Machine));

            definitions.Add(new AudioCueDefinition(
                AudioCueIds.AmbienceGemSettle, AudioBusId.AmbienceOneShots, ProceduralSoundKind.GemCascade, 0,
                1250.0f, 0.32f, 0.58f, 0.28f, 9.0f, true, false, 3,
                0.15f, 1.0f, 35.0f, 1.8f, 0.0f, 4, 10, AudioSpatialSettings.Gem));

            definitions.Add(new AudioCueDefinition(
                AudioCueIds.AmbiencePipeKnock, AudioBusId.AmbienceOneShots, ProceduralSoundKind.MachineOneShot, 6,
                210.0f, 0.28f, 0.35f, 0.35f, 0.0f, true, false, 2,
                0.2f, 1.0f, 35.0f, 1.5f, 0.0f, 3, 10, AudioSpatialSettings.Machine));

            definitions.Add(new AudioCueDefinition(
                AudioCueIds.AmbienceValveServo, AudioBusId.AmbienceOneShots, ProceduralSoundKind.MachineOneShot, 3,
                330.0f, 0.22f, 0.48f, 0.32f, 0.0f, true, false, 2,
                0.18f, 1.0f, 24.0f, 1.0f, 0.0f, 3, 10, AudioSpatialSettings.Machine));

            definitions.Add(new AudioCueDefinition(
                AudioCueIds.FootstepSoft, AudioBusId.Movement, ProceduralSoundKind.ToolOneShot, 0,
                180.0f, 0.09f, 0.24f, 0.35f, 0.0f, false, false, 4,
                0.28f, 1.0f, 35.0f, 1.7f, 0.04f, 4, 28, AudioSpatialSettings.PlayerTool));

            definitions.Add(new AudioCueDefinition(
                AudioCueIds.FootstepGrate, AudioBusId.Movement, ProceduralSoundKind.MachineOneShot, 5,
                290.0f, 0.11f, 0.38f, 0.4f, 0.0f, false, false, 4,
                0.3f, 1.0f, 30.0f, 1.6f, 0.04f, 4, 30, AudioSpatialSettings.PlayerTool));
        }
    }
}
