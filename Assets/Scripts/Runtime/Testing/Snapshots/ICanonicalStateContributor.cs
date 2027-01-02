#nullable enable

using StealEveryGem.Core.Save;

namespace StealEveryGem.Testing.Snapshots
{
    /// <summary>
    /// Optional QA extension point for systems whose authoritative state is not captured by one of the foundation
    /// contracts. Implementations must return stable, deterministic JSON with no wall-clock or presentation state.
    /// </summary>
    public interface ICanonicalStateContributor
    {
        string CanonicalStateKey { get; }

        string CaptureCanonicalStateJson(ISaveJsonSerializer serializer);
    }
}
