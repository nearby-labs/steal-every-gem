#nullable enable

using System;
using System.Collections.Generic;

namespace StealEveryGem.Core.Services
{
    /// <summary>
    /// Thread-safe explicit registry with deterministic registration-order lifecycle enumeration.
    /// It intentionally does not perform constructor injection; factories make dependencies visible.
    /// </summary>
    public sealed class ServiceRegistry : IServiceRegistry
    {
        private readonly object _gate = new object();
        private readonly List<Registration> _registrations = new List<Registration>();
        private readonly Dictionary<Type, List<Registration>> _registrationsByType = new Dictionary<Type, List<Registration>>();

        public bool IsFrozen { get; private set; }

        public void RegisterSingleton<TService>(TService instance) where TService : class
        {
            if (instance == null)
            {
                throw new ArgumentNullException(nameof(instance));
            }

            Register(new Registration(typeof(TService), instance, null));
        }

        public void RegisterSingleton<TService, TImplementation>()
            where TService : class
            where TImplementation : class, TService, new()
        {
            RegisterFactory<TService>(_ => new TImplementation());
        }

        public void RegisterFactory<TService>(Func<IServiceResolver, TService> factory) where TService : class
        {
            if (factory == null)
            {
                throw new ArgumentNullException(nameof(factory));
            }

            Register(new Registration(typeof(TService), null, resolver => factory(resolver)!));
        }

        public bool IsRegistered<TService>() where TService : class
        {
            lock (_gate)
            {
                return _registrationsByType.TryGetValue(typeof(TService), out List<Registration>? registrations) && registrations.Count > 0;
            }
        }

        public TService Resolve<TService>() where TService : class
        {
            IReadOnlyList<TService> matches = ResolveAll<TService>();
            if (matches.Count == 0)
            {
                throw new ServiceResolutionException($"No service is registered for {typeof(TService).FullName}.");
            }

            if (matches.Count > 1)
            {
                throw new ServiceResolutionException($"Multiple services are registered for {typeof(TService).FullName}; use ResolveAll instead.");
            }

            return matches[0];
        }

        public bool TryResolve<TService>(out TService service) where TService : class
        {
            try
            {
                service = Resolve<TService>();
                return true;
            }
            catch (ServiceResolutionException)
            {
                service = null!;
                return false;
            }
        }

        public IReadOnlyList<TService> ResolveAll<TService>() where TService : class
        {
            List<Registration> registrations;
            lock (_gate)
            {
                if (!_registrationsByType.TryGetValue(typeof(TService), out List<Registration>? found))
                {
                    return new List<TService>();
                }

                registrations = new List<Registration>(found);
            }

            var services = new List<TService>(registrations.Count);
            for (int i = 0; i < registrations.Count; i++)
            {
                object instance = registrations[i].GetInstance(this);
                if (instance is TService typed)
                {
                    services.Add(typed);
                }
                else
                {
                    throw new ServiceResolutionException(
                        $"Factory for {typeof(TService).FullName} returned incompatible instance {(instance == null ? "<null>" : instance.GetType().FullName)}.");
                }
            }

            return services;
        }

        public void Freeze()
        {
            lock (_gate)
            {
                IsFrozen = true;
            }
        }

        /// <summary>
        /// Instantiates every lazy singleton once and returns distinct instances in deterministic registration order.
        /// Intended for the composition root, not ordinary consumers.
        /// </summary>
        public IReadOnlyList<object> InstantiateRegisteredServices()
        {
            List<Registration> registrations;
            lock (_gate)
            {
                registrations = new List<Registration>(_registrations);
            }

            var result = new List<object>(registrations.Count);
            for (int i = 0; i < registrations.Count; i++)
            {
                object instance = registrations[i].GetInstance(this);
                bool alreadyPresent = false;
                for (int j = 0; j < result.Count; j++)
                {
                    if (ReferenceEquals(result[j], instance))
                    {
                        alreadyPresent = true;
                        break;
                    }
                }

                if (!alreadyPresent)
                {
                    result.Add(instance);
                }
            }

            return result;
        }

        private void Register(Registration registration)
        {
            lock (_gate)
            {
                if (IsFrozen)
                {
                    throw new ServiceRegistrationException($"Cannot register {registration.ServiceType.FullName}; the registry is frozen.");
                }

                _registrations.Add(registration);
                if (!_registrationsByType.TryGetValue(registration.ServiceType, out List<Registration>? registrations))
                {
                    registrations = new List<Registration>();
                    _registrationsByType.Add(registration.ServiceType, registrations);
                }

                registrations.Add(registration);
            }
        }

        private sealed class Registration
        {
            private readonly object _sync = new object();
            private readonly Func<IServiceResolver, object>? _factory;
            private object? _instance;
            private bool _isCreating;

            public Registration(Type serviceType, object? instance, Func<IServiceResolver, object>? factory)
            {
                ServiceType = serviceType ?? throw new ArgumentNullException(nameof(serviceType));
                _instance = instance;
                _factory = factory;
            }

            public Type ServiceType { get; }

            public object GetInstance(IServiceResolver resolver)
            {
                lock (_sync)
                {
                    if (_instance != null)
                    {
                        return _instance;
                    }

                    if (_factory == null)
                    {
                        throw new ServiceResolutionException($"Registration for {ServiceType.FullName} has neither an instance nor a factory.");
                    }

                    if (_isCreating)
                    {
                        throw new ServiceResolutionException($"Circular service dependency while resolving {ServiceType.FullName}.");
                    }

                    _isCreating = true;
                    try
                    {
                        object created = _factory(resolver) ?? throw new ServiceResolutionException($"Factory for {ServiceType.FullName} returned null.");
                        _instance = created;
                        return created;
                    }
                    catch (ServiceResolutionException)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        throw new ServiceResolutionException($"Factory for {ServiceType.FullName} failed.", ex);
                    }
                    finally
                    {
                        _isCreating = false;
                    }
                }
            }
        }
    }
}
