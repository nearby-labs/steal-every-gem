#nullable enable

using System;
using StealEveryGem.Data;
using StealEveryGem.Player.Interaction;
using UnityEngine;

namespace StealEveryGem.Player.Tools
{
    /// <summary>Central player-tool feel constants not already owned by the data catalog.</summary>
    [Serializable]
    public sealed class PlayerToolTuning
    {
        [Min(0.0f)] public float InputBufferSeconds = 0.16f;
        [Min(0.1f)] public float BaseInteractionDistance = 4.0f;
        [Min(0.0f)] public float TargetGraceSeconds = 0.12f;
        [Min(0.02f)] public float ContinuousBatchSeconds = 0.10f;
        [Min(0.1f)] public float MomentumBuildSeconds = 1.4f;
        [Min(0.1f)] public float MomentumDecaySeconds = 0.55f;
        [Min(0.05f)] public float PointerPreviewSeconds = 0.20f;
        [Min(0.1f)] public float FloatingTextMinSeconds = 0.20f;
        [Min(1)] public int ContinuousFloatingTextMinimumCount = 5;
        [Min(0.02f)] public float CollectionStreamMinSeconds = 0.12f;
        [Min(0.1f)] public float CollectionStreamMaxSeconds = 0.85f;
        [Min(0.1f)] public float FloatingTextScale = 0.85f;
        [Range(0.0f, 1.0f)] public float ContinuousImpulseStrength = 0.08f;
        [Range(0.0f, 1.0f)] public float BurstImpulseStrength = 0.18f;

        public static PlayerToolTuning CreateDefault()
        {
            return new PlayerToolTuning();
        }

        public bool Validate()
        {
            return FiniteNonNegative(InputBufferSeconds) && FinitePositive(BaseInteractionDistance) &&
                   FiniteNonNegative(TargetGraceSeconds) && FinitePositive(ContinuousBatchSeconds) &&
                   FinitePositive(MomentumBuildSeconds) && FinitePositive(MomentumDecaySeconds) &&
                   FinitePositive(PointerPreviewSeconds) && FinitePositive(FloatingTextMinSeconds) &&
                   ContinuousFloatingTextMinimumCount >= 1 && FinitePositive(CollectionStreamMinSeconds) &&
                   CollectionStreamMaxSeconds >= CollectionStreamMinSeconds && FinitePositive(CollectionStreamMaxSeconds) &&
                   FinitePositive(FloatingTextScale) && FiniteNonNegative(ContinuousImpulseStrength) && ContinuousImpulseStrength <= 1.0f &&
                   FiniteNonNegative(BurstImpulseStrength) && BurstImpulseStrength <= 1.0f;
        }

        private static bool FinitePositive(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value) && value > 0.0f;
        }

        private static bool FiniteNonNegative(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value) && value >= 0.0f;
        }
    }

    public readonly struct PlayerToolFrame
    {
        public PlayerToolFrame(
            int playerIndex,
            ToolDefinition definition,
            bool primaryHeld,
            bool primaryPressed,
            bool secondaryPressed,
            in InteractionScanResult aim,
            Vector3 eyePosition,
            Vector3 toolOutputPosition,
            double deltaTime,
            double simulationTime,
            long fixedStepIndex)
        {
            PlayerIndex = playerIndex;
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
            PrimaryHeld = primaryHeld;
            PrimaryPressed = primaryPressed;
            SecondaryPressed = secondaryPressed;
            Aim = aim;
            EyePosition = eyePosition;
            ToolOutputPosition = toolOutputPosition;
            DeltaTime = deltaTime;
            SimulationTime = simulationTime;
            FixedStepIndex = fixedStepIndex;
        }

        public int PlayerIndex { get; }

        public ToolDefinition Definition { get; }

        public bool PrimaryHeld { get; }

        public bool PrimaryPressed { get; }

        public bool SecondaryPressed { get; }

        public InteractionScanResult Aim { get; }

        public Vector3 EyePosition { get; }

        public Vector3 ToolOutputPosition { get; }

        public double DeltaTime { get; }

        public double SimulationTime { get; }

        public long FixedStepIndex { get; }
    }

    [Serializable]
    public sealed class PlayerToolState
    {
        public float CooldownRemaining;
        public double RateAccumulator;
        public double BatchAccumulatorSeconds;
        public float HeldSeconds;
        public float Momentum01;
        public int NetPhase;
        public double NetElapsedSeconds;
        public Vector3 NetTargetPoint;
        public Vector3 NetTargetNormal;
        public bool HasNetTarget;
        public bool ContinuousEngaged;
        public bool PointerPreviewActive;
        public double LastPointerPreviewTime = -1.0e9;
        public GemChunkCoordinateLite LastPointerChunk;
        public int OperationSerial;
        public double LastFloatingTextTime = -1.0e9;
        public long LastExtractedTotal;
        public long TotalExtractedByPlayer;

        public PlayerToolState Clone()
        {
            return new PlayerToolState
            {
                CooldownRemaining = CooldownRemaining,
                RateAccumulator = RateAccumulator,
                BatchAccumulatorSeconds = BatchAccumulatorSeconds,
                HeldSeconds = HeldSeconds,
                Momentum01 = Momentum01,
                NetPhase = NetPhase,
                NetElapsedSeconds = NetElapsedSeconds,
                NetTargetPoint = NetTargetPoint,
                NetTargetNormal = NetTargetNormal,
                HasNetTarget = HasNetTarget,
                ContinuousEngaged = ContinuousEngaged,
                PointerPreviewActive = PointerPreviewActive,
                LastPointerPreviewTime = LastPointerPreviewTime,
                LastPointerChunk = LastPointerChunk,
                OperationSerial = OperationSerial,
                LastFloatingTextTime = LastFloatingTextTime,
                LastExtractedTotal = LastExtractedTotal,
                TotalExtractedByPlayer = TotalExtractedByPlayer
            };
        }

        public void CopyFrom(PlayerToolState source)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            CooldownRemaining = source.CooldownRemaining;
            RateAccumulator = source.RateAccumulator;
            BatchAccumulatorSeconds = source.BatchAccumulatorSeconds;
            HeldSeconds = source.HeldSeconds;
            Momentum01 = source.Momentum01;
            NetPhase = source.NetPhase;
            NetElapsedSeconds = source.NetElapsedSeconds;
            NetTargetPoint = source.NetTargetPoint;
            NetTargetNormal = source.NetTargetNormal;
            HasNetTarget = source.HasNetTarget;
            ContinuousEngaged = source.ContinuousEngaged;
            PointerPreviewActive = source.PointerPreviewActive;
            LastPointerPreviewTime = source.LastPointerPreviewTime;
            LastPointerChunk = source.LastPointerChunk;
            OperationSerial = source.OperationSerial;
            LastFloatingTextTime = source.LastFloatingTextTime;
            LastExtractedTotal = source.LastExtractedTotal;
            TotalExtractedByPlayer = source.TotalExtractedByPlayer;
        }
    }

    /// <summary>Serializable lightweight chunk coordinate used inside player save DTOs.</summary>
    [Serializable]
    public struct GemChunkCoordinateLite
    {
        public ChamberId Chamber;
        public int X;
        public int Y;
        public int Z;

        public GemChunkCoordinateLite(ChamberId chamber, int x, int y, int z)
        {
            Chamber = chamber;
            X = x;
            Y = y;
            Z = z;
        }
    }
}
