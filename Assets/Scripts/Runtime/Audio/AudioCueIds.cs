#nullable enable

using System;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;

namespace StealEveryGem.Audio
{
    /// <summary>Stable cue identifiers used by simulation/presentation integration. Do not rename once content ships.</summary>
    public static class AudioCueIds
    {
        public const string Missing = "core.missing_cue";
        public const string GemRare = "gem.rare";
        public const string GemGeodeCrack = "gem.geode_crack";
        public const string BagFilled = "bag.filled";
        public const string BagEmptied = "bag.emptied";
        public const string ToolSwitch = "tool.switch";
        public const string FootstepSoft = "movement.footstep_soft";
        public const string FootstepGrate = "movement.footstep_grate";

        // Player-lane presentation ids. These literals intentionally match docs/player/INTEGRATION.md contracts
        // without requiring the audio lane to compile against player-lane types before central integration.
        public const string PlayerGrab = "player.tool.grab";
        public const string PlayerScoop = "player.tool.scoop";
        public const string PlayerVacuum = "player.tool.vacuum";
        public const string PlayerNetThrow = "player.tool.net_throw";
        public const string PlayerNetFill = "player.tool.net_fill";
        public const string PlayerLance = "player.tool.lance";
        public const string PlayerPointer = "player.tool.pointer";
        public const string PlayerBagFull = "player.bag.full";
        public const string PlayerLand = "player.land";
        public const string PlayerJump = "player.jump";
        public const string PlayerDenied = "player.denied";

        public const string UiHover = "ui.hover";
        public const string UiConfirm = "ui.confirm";
        public const string UiBack = "ui.back";
        public const string UiDeny = "ui.deny";
        public const string UiPurchase = "ui.purchase";
        public const string UiPanelOpen = "ui.panel_open";
        public const string UiPanelClose = "ui.panel_close";
        public const string UiSliderTick = "ui.slider_tick";
        public const string UiAchievement = "ui.achievement";

        public const string StingerFirstSale = "stinger.first_sale";
        public const string StingerSale = "stinger.sale";
        public const string StingerLayer = "stinger.layer";
        public const string StingerToolUnlock = "stinger.tool_unlock";
        public const string StingerVaultCompletion = "stinger.vault_completion";
        public const string StingerHatch = "stinger.hatch";
        public const string StingerFinalCompletion = "stinger.final_completion";
        public const string StingerQuest = "stinger.quest";

        public const string AmbienceMetalTick = "ambience.oneshot.metal_tick";
        public const string AmbienceGemSettle = "ambience.oneshot.gem_settle";
        public const string AmbiencePipeKnock = "ambience.oneshot.pipe_knock";
        public const string AmbienceValveServo = "ambience.oneshot.valve_servo";

        public const string AmbienceLobbyLoop = "ambience.loop.lobby";
        public const string AmbienceVaultLoop = "ambience.loop.vault";
        public const string AmbienceStrongroomLoop = "ambience.loop.strongroom";
        public const string AmbienceHoardLoop = "ambience.loop.hoard";

        public const string MusicStemPulse = "music.stem.pulse";
        public const string MusicStemPluck = "music.stem.pluck";
        public const string MusicStemGroove = "music.stem.groove";
        public const string MusicStemMachinery = "music.stem.machinery";
        public const string MusicStemSparkle = "music.stem.sparkle";
        public const string MusicStemFinale = "music.stem.finale";

        public static string GetAmbienceLoopCue(ChamberId chamber)
        {
            switch (chamber)
            {
                case ChamberId.None: return AmbienceLobbyLoop;
                case ChamberId.Vault: return AmbienceVaultLoop;
                case ChamberId.Strongroom: return AmbienceStrongroomLoop;
                case ChamberId.Hoard: return AmbienceHoardLoop;
                default: throw new ArgumentOutOfRangeException(nameof(chamber), chamber, "No ambience loop cue exists for this chamber.");
            }
        }

        public static string GetMusicStemCue(MusicLayerId layer)
        {
            switch (layer)
            {
                case MusicLayerId.Pulse: return MusicStemPulse;
                case MusicLayerId.Pluck: return MusicStemPluck;
                case MusicLayerId.Groove: return MusicStemGroove;
                case MusicLayerId.Machinery: return MusicStemMachinery;
                case MusicLayerId.Sparkle: return MusicStemSparkle;
                case MusicLayerId.Finale: return MusicStemFinale;
                default: throw new ArgumentOutOfRangeException(nameof(layer), layer, "No music stem cue exists for this layer.");
            }
        }

        public static string GetGemPickupCue(GemId gem)
        {
            return "gem.pickup." + GetGemToken(gem);
        }

        public static string GetGemCascadeCue(GemId gem)
        {
            return "gem.cascade." + GetGemToken(gem);
        }

        public static string GetGemStreamCue(GemId gem)
        {
            return "gem.stream." + GetGemToken(gem);
        }

        public static string GetToolUseCue(ToolId tool)
        {
            return "tool.use." + GetToolToken(tool);
        }

        public static string GetToolLoopCue(ToolId tool)
        {
            return "tool.loop." + GetToolToken(tool);
        }

        public static string GetMachineOneShotCue(MachineKind machine)
        {
            return "machine.oneshot." + GetMachineToken(machine);
        }

        public static string GetMachineLoopCue(MachineKind machine)
        {
            return "machine.loop." + GetMachineToken(machine);
        }

        public static string GetGemToken(GemId gem)
        {
            switch (gem)
            {
                case GemId.Sapphire: return "sapphire";
                case GemId.Emerald: return "emerald";
                case GemId.Amethyst: return "amethyst";
                case GemId.Ruby: return "ruby";
                case GemId.Diamond: return "diamond";
                case GemId.Topaz: return "topaz";
                case GemId.Aquamarine: return "aquamarine";
                case GemId.Garnet: return "garnet";
                case GemId.Tanzanite: return "tanzanite";
                case GemId.Alexandrite: return "alexandrite";
                case GemId.Peridot: return "peridot";
                case GemId.Spinel: return "spinel";
                case GemId.FireOpal: return "fire_opal";
                case GemId.BlackDiamond: return "black_diamond";
                case GemId.RedDiamond: return "red_diamond";
                default: throw new ArgumentOutOfRangeException(nameof(gem), gem, "No audio cue token exists for this gem.");
            }
        }

        public static string GetToolToken(ToolId tool)
        {
            switch (tool)
            {
                case ToolId.BareHands: return "bare_hands";
                case ToolId.Bucket: return "bucket";
                case ToolId.Suitcase: return "suitcase";
                case ToolId.GemVac: return "gem_vac";
                case ToolId.BackpackVac: return "backpack_vac";
                case ToolId.CargoNet: return "cargo_net";
                case ToolId.NetLauncher: return "net_launcher";
                case ToolId.TubeLance: return "tube_lance";
                case ToolId.LaserPointer: return "laser_pointer";
                default: throw new ArgumentOutOfRangeException(nameof(tool), tool, "No audio cue token exists for this tool.");
            }
        }

        public static string GetMachineToken(MachineKind machine)
        {
            switch (machine)
            {
                case MachineKind.TubePort: return "tube_port";
                case MachineKind.IntakeBell: return "intake_bell";
                case MachineKind.FloorChute: return "floor_chute";
                case MachineKind.TransportDrone: return "transport_drone";
                case MachineKind.Phantom: return "phantom";
                case MachineKind.FloorFence: return "floor_fence";
                case MachineKind.CargoLift: return "cargo_lift";
                case MachineKind.TeleportButton: return "teleport_button";
                default: throw new ArgumentOutOfRangeException(nameof(machine), machine, "No audio cue token exists for this machine.");
            }
        }
    }
}
