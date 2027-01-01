#nullable enable

using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Time;

namespace StealEveryGem.Core.Services
{
    public interface IInitializableService
    {
        void Initialize(GameRuntimeContext context);
    }

    public interface IStartableService
    {
        void Start();
    }

    public interface ITickableService
    {
        void Tick(GameTick tick);
    }

    public interface IFixedTickableService
    {
        void FixedTick(FixedSimulationStep step);
    }

    public interface IShutdownService
    {
        void Shutdown();
    }
}
