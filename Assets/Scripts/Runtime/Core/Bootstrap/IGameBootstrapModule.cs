#nullable enable

using System;
using StealEveryGem.Core.Services;

namespace StealEveryGem.Core.Bootstrap
{
    /// <summary>
    /// Composition-root extension point. Add [GameBootstrapModule] to a parameterless implementation to have the
    /// bootstrap discover it without editing GameBootstrapper.
    /// </summary>
    public interface IGameBootstrapModule
    {
        int Order { get; }

        void ConfigureServices(IServiceRegistrar services, GameRuntimeContext context);
    }

    [AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
    public sealed class GameBootstrapModuleAttribute : Attribute
    {
        public bool Enabled { get; set; } = true;
    }

    public static class BootstrapOrders
    {
        public const int FoundationData = -1000;
        public const int Simulation = 0;
        public const int Presentation = 1000;
    }
}
