#nullable enable

using System;
using System.Collections.Generic;

namespace StealEveryGem.Core.Services
{
    public interface IServiceRegistrar
    {
        void RegisterSingleton<TService>(TService instance) where TService : class;

        void RegisterSingleton<TService, TImplementation>()
            where TService : class
            where TImplementation : class, TService, new();

        void RegisterFactory<TService>(Func<IServiceResolver, TService> factory) where TService : class;

        bool IsRegistered<TService>() where TService : class;
    }

    public interface IServiceResolver
    {
        TService Resolve<TService>() where TService : class;

        bool TryResolve<TService>(out TService service) where TService : class;

        IReadOnlyList<TService> ResolveAll<TService>() where TService : class;
    }

    /// <summary>
    /// Small explicit service registry. Registrations are keyed by the exact service type supplied at registration.
    /// Register the same instance under every interface it intentionally exposes.
    /// </summary>
    public interface IServiceRegistry : IServiceRegistrar, IServiceResolver
    {
        bool IsFrozen { get; }

        void Freeze();
    }
}
