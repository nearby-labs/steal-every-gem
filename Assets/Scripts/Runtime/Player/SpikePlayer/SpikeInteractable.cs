using System;
using UnityEngine;
using UnityEngine.Events;

namespace StealEveryGem.Player.Spike
{
    [Serializable]
    public sealed class SpikeInteractionEvent : UnityEvent<SpikeInteractionContext>
    {
    }

    /// <summary>
    /// Concrete interactable relay for prototype scenes and validation harnesses.
    /// Gameplay systems can either subscribe to <see cref="Interacted"/> or implement
    /// <see cref="ISpikeInteractable"/> directly on their own component.
    /// </summary>
    public class SpikeInteractable : MonoBehaviour, ISpikeInteractable
    {
        [SerializeField] private string interactionVerb = "USE";
        [SerializeField] private bool interactionEnabled = true;
        [SerializeField] private SpikeInteractionEvent interacted = new SpikeInteractionEvent();

        public string InteractionVerb => interactionVerb;
        public bool InteractionEnabled
        {
            get => interactionEnabled;
            set => interactionEnabled = value;
        }

        public SpikeInteractionEvent Interacted => interacted;

        public virtual bool CanInteract(SpikeInteractionContext context)
        {
            return interactionEnabled && isActiveAndEnabled;
        }

        public virtual string GetInteractionVerb(SpikeInteractionContext context)
        {
            return interactionVerb;
        }

        public virtual void Interact(SpikeInteractionContext context)
        {
            interacted.Invoke(context);
        }
    }
}
