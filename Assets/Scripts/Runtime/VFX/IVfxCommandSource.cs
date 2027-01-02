#nullable enable

namespace StealEveryGem.VFX
{
    /// <summary>Read side of the presentation command ring used by render adapters and validation harnesses.</summary>
    public interface IVfxCommandSource
    {
        int PendingCommandCount { get; }

        bool TryDequeueCommand(out VfxCommand command);
    }
}
