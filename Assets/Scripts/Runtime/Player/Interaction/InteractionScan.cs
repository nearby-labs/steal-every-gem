#nullable enable

using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;
using UnityEngine;

namespace StealEveryGem.Player.Interaction
{
    public readonly struct InteractionScanRequest
    {
        public InteractionScanRequest(
            int playerIndex,
            Vector3 origin,
            Vector3 direction,
            float maxDistance,
            ToolId activeTool,
            long fixedStepIndex)
        {
            PlayerIndex = playerIndex;
            Origin = origin;
            Direction = direction;
            MaxDistance = maxDistance;
            ActiveTool = activeTool;
            FixedStepIndex = fixedStepIndex;
        }

        public int PlayerIndex { get; }

        public Vector3 Origin { get; }

        public Vector3 Direction { get; }

        public float MaxDistance { get; }

        public ToolId ActiveTool { get; }

        public long FixedStepIndex { get; }
    }

    public readonly struct InteractionScanResult
    {
        public InteractionScanResult(
            bool hasHit,
            Vector3 point,
            Vector3 normal,
            float distance,
            IInteractionTarget? target,
            Collider? hitCollider)
        {
            HasHit = hasHit;
            Point = point;
            Normal = normal;
            Distance = distance;
            Target = target;
            HitCollider = hitCollider;
        }

        public bool HasHit { get; }

        public Vector3 Point { get; }

        public Vector3 Normal { get; }

        public float Distance { get; }

        public IInteractionTarget? Target { get; }

        public Collider? HitCollider { get; }

        public bool HasTarget => Target != null;

        public static InteractionScanResult None => new InteractionScanResult(false, Vector3.zero, Vector3.up, 0.0f, null, null);
    }

    /// <summary>Ray/target provider abstraction. Physics is one implementation; tests can use analytic targets.</summary>
    public interface IInteractionProbe
    {
        InteractionScanResult Scan(in InteractionScanRequest request);
    }
}
