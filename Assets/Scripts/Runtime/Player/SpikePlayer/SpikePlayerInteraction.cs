using System;
using UnityEngine;

namespace StealEveryGem.Player.Spike
{
    public struct SpikeInteractionHit
    {
        public bool HasCollider;
        public Collider Collider;
        public ISpikeInteractable Target;
        public Vector3 Point;
        public Vector3 Normal;
        public float Distance;

        public bool HasTarget => Target != null;
    }

    /// <summary>
    /// Camera-centered interaction scanner. It respects occlusion by only considering the
    /// nearest non-player collider and avoids allocating during per-frame raycasts.
    /// </summary>
    public sealed class SpikePlayerInteraction : MonoBehaviour
    {
        private const int MaximumHits = 32;

        [SerializeField] private Transform rayOrigin;
        [SerializeField] private Transform ignoredRoot;
        [SerializeField] private LayerMask interactionMask = Physics.DefaultRaycastLayers;
        [SerializeField] private QueryTriggerInteraction triggerInteraction = QueryTriggerInteraction.Collide;
        [SerializeField, Min(0.1f)] private float maximumDistance = 3.2f;

        private readonly RaycastHit[] _hits = new RaycastHit[MaximumHits];

        public SpikeInteractionHit CurrentHit { get; private set; }
        public ISpikeInteractable FocusedTarget => CurrentHit.Target;
        public string FocusedVerb { get; private set; } = string.Empty;
        public float MaximumDistance
        {
            get => maximumDistance;
            set => maximumDistance = Mathf.Max(0.1f, value);
        }

        public event Action<ISpikeInteractable> FocusChanged;
        public event Action<ISpikeInteractable, SpikeInteractionContext> InteractionPerformed;

        public void Configure(Transform origin, Transform ignoreRoot)
        {
            rayOrigin = origin;
            ignoredRoot = ignoreRoot;
        }

        /// <summary>
        /// Scans and performs a pressed interaction. Returns true while a valid interactable
        /// occupies the aim point, meaning tool-use input should stay suppressed.
        /// </summary>
        public bool Tick(SpikePlayerController player, in PlayerInputFrame input)
        {
            Scan(player);
            if (!CurrentHit.HasTarget)
            {
                return false;
            }

            SpikeInteractionContext context = CreateContext(player, CurrentHit);
            if (input.InteractPressed && CurrentHit.Target.CanInteract(context))
            {
                CurrentHit.Target.Interact(context);
                InteractionPerformed?.Invoke(CurrentHit.Target, context);
            }

            return true;
        }

        public bool Scan(SpikePlayerController player = null)
        {
            Transform origin = rayOrigin != null ? rayOrigin : transform;
            Ray ray = new Ray(origin.position, origin.forward);
            int hitCount = Physics.RaycastNonAlloc(ray, _hits, maximumDistance, interactionMask, triggerInteraction);
            int nearestIndex = -1;
            float nearestDistance = float.MaxValue;

            for (int i = 0; i < hitCount; i++)
            {
                Collider collider = _hits[i].collider;
                if (collider == null)
                {
                    continue;
                }

                if (ignoredRoot != null && collider.transform.IsChildOf(ignoredRoot))
                {
                    continue;
                }

                if (_hits[i].distance < nearestDistance)
                {
                    nearestDistance = _hits[i].distance;
                    nearestIndex = i;
                }
            }

            ISpikeInteractable previousTarget = FocusedTarget;
            if (nearestIndex < 0)
            {
                CurrentHit = new SpikeInteractionHit();
                FocusedVerb = string.Empty;
            }
            else
            {
                RaycastHit hit = _hits[nearestIndex];
                SpikeInteractionHit result = new SpikeInteractionHit();
                result.HasCollider = true;
                result.Collider = hit.collider;
                result.Target = hit.collider.GetComponentInParent<ISpikeInteractable>(true);
                result.Point = hit.point;
                result.Normal = hit.normal;
                result.Distance = hit.distance;
                CurrentHit = result;
                FocusedVerb = string.Empty;

                if (result.Target != null)
                {
                    SpikeInteractionContext context = CreateContext(player, result);
                    FocusedVerb = result.Target.GetInteractionVerb(context) ?? string.Empty;
                }
            }

            if (!ReferenceEquals(previousTarget, FocusedTarget))
            {
                FocusChanged?.Invoke(FocusedTarget);
            }

            return CurrentHit.HasTarget;
        }

        public SpikeInteractionContext CreateContext(SpikePlayerController player, SpikeInteractionHit hit)
        {
            return new SpikeInteractionContext(
                player,
                rayOrigin != null ? rayOrigin : transform,
                hit.Collider,
                hit.Point,
                hit.Normal,
                hit.Distance);
        }
    }
}
