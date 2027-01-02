#nullable enable

using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;
using UnityEngine;

namespace StealEveryGem.VFX
{
    public enum VfxCommandKind : byte
    {
        SpawnBurst = 0,
        BeginGemStream = 1,
        EndGemStream = 2,
        CraterPulse = 3,
        LayerSpectacle = 4,
        HatchReveal = 5,
        MachineState = 6,
        MachineProcessed = 7
    }

    public enum VfxCommandPriority : byte
    {
        Low = 0,
        Normal = 1,
        High = 2,
        Critical = 3
    }

    public enum VfxBurstKind : byte
    {
        Generic = 0,
        Scoop = 1,
        Vacuum = 2,
        Sparkle = 3,
        GemClatter = 4,
        ExcavationDust = 5,
        SalePour = 6,
        MachineSparks = 7,
        MachineSteam = 8,
        LayerSpectacle = 9,
        HatchDust = 10,
        RareGemReveal = 11,
        GeodeCrack = 12,
        FacetGlint = 13,
        PurchaseFlash = 14,
        ToolSwitchFlash = 15
    }

    public enum VfxStreamStyle : byte
    {
        ManualGrab = 0,
        ScoopArc = 1,
        VacuumRibbon = 2,
        NetArc = 3,
        IndustrialColumn = 4,
        DroneSwarm = 5,
        MachinePneumatic = 6,
        MachineAvalanche = 7
    }

    public enum VfxCameraImpulseKind : byte
    {
        ShakeSmall = 0,
        ShakeMedium = 1,
        ShakeLarge = 2,
        HitStop = 3,
        FovPunch = 4,
        FovSurge = 5,
        LayerThump = 6,
        HatchSlam = 7,
        BagFullNudge = 8,
        SaleKick = 9
    }

    /// <summary>
    /// Fixed-size presentation command. Keeping payloads in one large struct avoids per-event managed allocations and
    /// lets the command queue remain a preallocated ring buffer even when several lanes emit different effect shapes.
    /// </summary>
    public struct VfxCommand
    {
        public VfxCommandKind Kind;
        public VfxCommandPriority Priority;
        public VfxBurstKind BurstKind;
        public VfxStreamStyle StreamStyle;
        public MachineOperationalState MachineState;
        public MachineInstanceId Machine;
        public ChamberId Chamber;
        public ChamberId SecondaryChamber;
        public ToolId Tool;
        public GemId Gem;
        public Vector3 Position;
        public Vector3 SecondaryPosition;
        public Vector3 Normal;
        public Color32 Tint;
        public float Scale;
        public float Intensity;
        public float Duration;
        public long GemCount;
        public int Seed;
        public int StreamId;
        public long TickIndex;
        public int EffectKey;

        public static VfxCommand SpawnBurst(
            VfxBurstKind kind,
            Vector3 position,
            Vector3 normal,
            float scale,
            float intensity,
            Color32 tint,
            long gemCount,
            int seed,
            VfxCommandPriority priority = VfxCommandPriority.Normal)
        {
            return new VfxCommand
            {
                Kind = VfxCommandKind.SpawnBurst,
                Priority = priority,
                BurstKind = kind,
                Position = position,
                Normal = normal,
                Tint = tint,
                Scale = scale,
                Intensity = intensity,
                GemCount = gemCount,
                Seed = seed,
                EffectKey = (int)kind
            };
        }

        public static VfxCommand BeginGemStream(
            int streamId,
            VfxStreamStyle style,
            ChamberId chamber,
            ToolId tool,
            Vector3 source,
            Vector3 destination,
            long gemCount,
            float duration,
            float intensity,
            Color32 tint,
            int seed)
        {
            return new VfxCommand
            {
                Kind = VfxCommandKind.BeginGemStream,
                Priority = VfxCommandPriority.Normal,
                StreamId = streamId,
                StreamStyle = style,
                Chamber = chamber,
                Tool = tool,
                Position = source,
                SecondaryPosition = destination,
                Normal = Vector3.up,
                GemCount = gemCount,
                Duration = duration,
                Intensity = intensity,
                Tint = tint,
                Seed = seed,
                EffectKey = (int)style
            };
        }

        public static VfxCommand EndGemStream(int streamId, Vector3 destination, Color32 tint, long gemCount, int seed)
        {
            return new VfxCommand
            {
                Kind = VfxCommandKind.EndGemStream,
                Priority = VfxCommandPriority.High,
                StreamId = streamId,
                Position = destination,
                SecondaryPosition = destination,
                Normal = Vector3.up,
                Tint = tint,
                GemCount = gemCount,
                Seed = seed
            };
        }

        public static VfxCommand CraterPulse(Vector3 position, Vector3 normal, float radius, float intensity, Color32 tint, int seed)
        {
            return new VfxCommand
            {
                Kind = VfxCommandKind.CraterPulse,
                Priority = VfxCommandPriority.Normal,
                Position = position,
                Normal = normal,
                Scale = radius,
                Intensity = intensity,
                Tint = tint,
                Seed = seed,
                EffectKey = VfxEffectIds.StableTextHash32(VfxEffectIds.ExcavationCrater)
            };
        }

        public static VfxCommand LayerSpectacle(ChamberId chamber, GemId gem, Vector3 position, float scale, Color32 tint, int seed, long tickIndex)
        {
            return new VfxCommand
            {
                Kind = VfxCommandKind.LayerSpectacle,
                Priority = VfxCommandPriority.High,
                Chamber = chamber,
                Gem = gem,
                Position = position,
                Normal = Vector3.up,
                Scale = scale,
                Intensity = 1.0f,
                Tint = tint,
                Seed = seed,
                TickIndex = tickIndex,
                EffectKey = VfxEffectIds.StableTextHash32(VfxEffectIds.LayerTransition)
            };
        }

        public static VfxCommand HatchReveal(ChamberId chamber, ChamberId destinationChamber, Vector3 position, float scale, int seed, long tickIndex)
        {
            return new VfxCommand
            {
                Kind = VfxCommandKind.HatchReveal,
                Priority = VfxCommandPriority.Critical,
                Chamber = chamber,
                SecondaryChamber = destinationChamber,
                Gem = GemId.None,
                Position = position,
                Normal = Vector3.up,
                Scale = scale,
                Intensity = 1.0f,
                Seed = seed,
                TickIndex = tickIndex,
                EffectKey = VfxEffectIds.StableTextHash32(VfxEffectIds.HatchReveal)
            };
        }

        public static VfxCommand MachineStateChanged(MachineInstanceId machine, MachineOperationalState state, Vector3 position, Vector3 normal, float intensity, int seed, long tickIndex)
        {
            return new VfxCommand
            {
                Kind = VfxCommandKind.MachineState,
                Priority = VfxCommandPriority.Normal,
                Machine = machine,
                MachineState = state,
                Chamber = machine.Chamber,
                Position = position,
                Normal = normal,
                Intensity = intensity,
                Seed = seed,
                TickIndex = tickIndex,
                EffectKey = (int)machine.Kind
            };
        }

        public static VfxCommand MachineProcessed(MachineInstanceId machine, Vector3 position, Vector3 normal, long gemCount, float intensity, Color32 tint, int seed, long tickIndex)
        {
            return new VfxCommand
            {
                Kind = VfxCommandKind.MachineProcessed,
                Priority = VfxCommandPriority.Normal,
                Machine = machine,
                Chamber = machine.Chamber,
                Position = position,
                Normal = normal,
                GemCount = gemCount,
                Intensity = intensity,
                Tint = tint,
                Seed = seed,
                TickIndex = tickIndex,
                EffectKey = (int)machine.Kind
            };
        }
    }
}
