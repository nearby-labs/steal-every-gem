namespace StealEveryGem.Player.Spike
{
    /// <summary>
    /// Small interaction contract for physical machines, buttons, treasure props, and
    /// integration adapters. Implementations own their gameplay effect; the player lane
    /// only discovers, focuses, prompts, and invokes them.
    /// </summary>
    public interface ISpikeInteractable
    {
        bool CanInteract(SpikeInteractionContext context);
        string GetInteractionVerb(SpikeInteractionContext context);
        void Interact(SpikeInteractionContext context);
    }
}
