#nullable enable

using StealEveryGem.Core.Contracts;
using UnityEngine;

namespace StealEveryGem.Player.Interaction
{
    /// <summary>
    /// Physics ray implementation. It preserves non-target hit information because gem-surface spatial mapping can still
    /// be valid even before a world object exposes an interaction component.
    /// </summary>
    public sealed class PhysicsInteractionProbe : IInteractionProbe
    {
        private readonly LayerMask _mask;
        private readonly QueryTriggerInteraction _triggerInteraction;

        public PhysicsInteractionProbe(LayerMask mask, QueryTriggerInteraction triggerInteraction = QueryTriggerInteraction.Collide)
        {
            _mask = mask;
            _triggerInteraction = triggerInteraction;
        }

        public InteractionScanResult Scan(in InteractionScanRequest request)
        {
            Vector3 direction = request.Direction;
            if (direction.sqrMagnitude <= 0.000001f)
            {
                return InteractionScanResult.None;
            }

            direction.Normalize();
            if (!Physics.Raycast(request.Origin, direction, out RaycastHit hit, request.MaxDistance, _mask, _triggerInteraction))
            {
                return InteractionScanResult.None;
            }

            IInteractionTarget? target = null;
            Component component = hit.collider.GetComponentInParent(typeof(IInteractionTarget));
            if (component is IInteractionTarget interactionTarget)
            {
                target = interactionTarget;
            }

            return new InteractionScanResult(true, hit.point, hit.normal, hit.distance, target, hit.collider);
        }
    }
}
