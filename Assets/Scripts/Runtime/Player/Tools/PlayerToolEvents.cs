#nullable enable

using StealEveryGem.Data;
using UnityEngine;

namespace StealEveryGem.Player.Tools
{
    public enum PlayerToolActionKind
    {
        Whiff = 0,
        BurstStarted = 1,
        BurstCompleted = 2,
        ContinuousStarted = 3,
       ContinuousBatch = 4,
        ContinuousStopped = 5,
        NetStarted = 6,
        NetCompleted = 7,
        PointerPreview = 8,
        PointerBeaconCommitted = 9,
        PointerCleared = 10,
        BagFull = 11,
        Blocked = 12
    }

    /// <summary>
    /// Exact-type simulation-to-presentation tool event. Viewmodels/audio/VFX subscribe; they do not mutate gameplay.
    /// </summary>
    public readonly struct PlayerToolActionEvent
    {
        public PlayerToolActionEvent(
            int playerIndex,
            ToolId tool,
            PlayerToolActionKind kind,
            Vector3 worldPosition,
            Vector3 normal,
            long gemCount,
            int operationSerial,
            long fixedStepIndex)
        {
            PlayerIndex = playerIndex;
            Tool = tool;
            Kind = kind;
            WorldPosition = worldPosition;
            Normal = normal;
            GemCount = gemCount;
            OperationSerial = operationSerial;
            FixedStepIndex = fixedStepIndex;
        }

        public int PlayerIndex { get; }

        public ToolId Tool { get; }

        public PlayerToolActionKind Kind { get; }

        public Vector3 WorldPosition { get; }

        public Vector3 Normal { get; }

        public long GemCount { get; }

        public int OperationSerial { get; }

        public long FixedStepIndex { get; }
    }

    public static class PlayerPresentationIds
    {
        public const string GrabAudio = "player.tool.grab";
        public const string ScoopAudio = "player.tool.scoop";
        public const string VacuumAudio = "player.tool.vacuum";
        public const string NetThrowAudio = "player.tool.net_throw";
        public const string NetFillAudio = "player.tool.net_fill";
        public const string LanceAudio = "player.tool.lance";
        public const string PointerAudio = "player.tool.pointer";
        public const string BagFullAudio = "player.bag.full";
        public const string LandAudio = "player.land";
        public const string JumpAudio = "player.jump";
        public const string DeniedAudio = "player.denied";

        public const string ImpactVfx = "player.tool.impact";
        public const string ScoopVfx = "player.tool.scoop";
        public const string NetVfx = "player.tool.net";
        public const string PointerVfx = "player.tool.pointer_beacon";
        public const string LandVfx = "player.land_dust";

        public const string BurstImpulse = "player.tool.burst";
        public const string ContinuousImpulse = "player.tool.continuous";
        public const string NetImpulse = "player.tool.net";
        public const string LandingImpulse = "player.land";
        public const string JumpImpulse = "player.jump";
    }
}
