#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Random;
using StealEveryGem.Core.Save;
using StealEveryGem.Core.Services;
using StealEveryGem.Core.Time;
using UnityEngine;

namespace StealEveryGem.Core.Bootstrap
{
    /// <summary>
    /// Deterministic composition root. Modules register services, then lifecycle hooks run in registration order.
    /// Fixed simulation services run before fixed-step notifications; variable tick services run before tick notifications.
    /// </summary>
    public sealed class GameRuntime : IDisposable
    {
        private readonly ServiceRegistry _serviceRegistry;
        private readonly List<IGameBootstrapModule> _modules = new List<IGameBootstrapModule>();
        private IReadOnlyList<object> _serviceInstances = Array.Empty<object>();
        private bool _shutdown;

        public GameRuntime(GameRuntimeOptions? options = null)
        {
            options ??= new GameRuntimeOptions();
            if (options.RandomSeed == 0UL)
            {
                throw new ArgumentOutOfRangeException(nameof(options.RandomSeed), "The root random seed must be non-zero.");
            }

            EventBus = new EventBus();
            Clock = new DeterministicGameClock(options.FixedDeltaTime);
            Random = new XorShift64Random(options.RandomSeed);
            _serviceRegistry = new ServiceRegistry();
            Context = new GameRuntimeContext(_serviceRegistry, EventBus, Clock, Random);

            RegisterCoreServices(options);
        }

        public EventBus EventBus { get; }

        public DeterministicGameClock Clock { get; }

        public XorShift64Random Random { get; }

        public GameRuntimeContext Context { get; }

        public IServiceResolver Services => _serviceRegistry;

        public bool IsInitialized { get; private set; }

        public bool IsStarted { get; private set; }

        public bool IsShutdown => _shutdown;

        public void RegisterModule(IGameBootstrapModule module)
        {
            if (module == null)
            {
                throw new ArgumentNullException(nameof(module));
            }

            if (IsInitialized)
            {
                throw new InvalidOperationException("Modules must be registered before the runtime is initialized.");
            }

            _modules.Add(module);
        }

        public void Initialize()
        {
            if (IsInitialized)
            {
                throw new InvalidOperationException("The runtime has already been initialized.");
            }

            _modules.Sort(CompareModules);
            for (int i = 0; i < _modules.Count; i++)
            {
                IGameBootstrapModule module = _modules[i];
                try
                {
                    module.ConfigureServices(_serviceRegistry, Context);
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException($"Bootstrap module {module.GetType().FullName} failed while configuring services.", ex);
                }
            }

            _serviceRegistry.Freeze();
            _serviceInstances = _serviceRegistry.InstantiateRegisteredServices();
            for (int i = 0; i < _serviceInstances.Count; i++)
            {
                if (_serviceInstances[i] is IInitializableService initializable)
                {
                    initializable.Initialize(Context);
                }
            }

            IsInitialized = true;
            EventBus.Publish(new RuntimeInitializedEvent());
        }

        public void Start()
        {
            EnsureInitialized();
            if (IsStarted || _shutdown)
            {
                return;
            }

            for (int i = 0; i < _serviceInstances.Count; i++)
            {
                if (_serviceInstances[i] is IStartableService startable)
                {
                    startable.Start();
                }
            }

            IsStarted = true;
            EventBus.Publish(new RuntimeStartedEvent());
        }

        public void Tick(double unscaledDeltaTime)
        {
            EnsureInitialized();
            if (!IsStarted)
            {
                throw new InvalidOperationException("The runtime must be started before it can tick.");
            }

            if (_shutdown)
            {
                throw new InvalidOperationException("The runtime has been shut down.");
            }

            int fixedStepCount = Clock.Advance(unscaledDeltaTime);
            long firstNewStep = Clock.FixedStepIndex - fixedStepCount + 1;
            for (int i = 0; i < fixedStepCount; i++)
            {
                long stepIndex = firstNewStep + i;
                var step = new FixedSimulationStep(stepIndex, Clock.FixedDeltaTime, stepIndex * Clock.FixedDeltaTime);
                for (int serviceIndex = 0; serviceIndex < _serviceInstances.Count; serviceIndex++)
                {
                    if (_serviceInstances[serviceIndex] is IFixedTickableService fixedTickable)
                    {
                        fixedTickable.FixedTick(step);
                    }
                }

                EventBus.Publish(new FixedSimulationStepEvent(step));
            }

            var tick = new GameTick(
                Clock.TickIndex,
                Clock.DeltaTime,
                Clock.UnscaledDeltaTime,
                Clock.ScaledTime,
                Clock.UnscaledTime,
                Clock.TimeScale);

            for (int i = 0; i < _serviceInstances.Count; i++)
            {
                if (_serviceInstances[i] is ITickableService tickable)
                {
                    tickable.Tick(tick);
                }
            }

            EventBus.Publish(new GameTickedEvent(tick));
        }

        public void Shutdown()
        {
            if (_shutdown)
            {
                return;
            }

            _shutdown = true;
            var errors = new List<Exception>();
            try
            {
                EventBus.Publish(new RuntimeShutdownEvent());
            }
            catch (Exception ex)
            {
                errors.Add(ex);
            }

            for (int i = _serviceInstances.Count - 1; i >= 0; i--)
            {
                object service = _serviceInstances[i];
                try
                {
                    if (service is IShutdownService shutdownService)
                    {
                        shutdownService.Shutdown();
                    }

                    if (service is IDisposable disposable)
                    {
                        disposable.Dispose();
                    }
                }
                catch (Exception ex)
                {
                    errors.Add(ex);
                }
            }

            EventBus.Clear();
            if (errors.Count == 1)
            {
                throw errors[0];
            }

            if (errors.Count > 1)
            {
                throw new AggregateException("One or more services failed during shutdown.", errors);
            }
        }

        public void Dispose()
        {
            Shutdown();
        }

        private void RegisterCoreServices(GameRuntimeOptions options)
        {
            _serviceRegistry.RegisterSingleton<IEventBus>(EventBus);
            _serviceRegistry.RegisterSingleton<EventBus>(EventBus);
            _serviceRegistry.RegisterSingleton<IGameClock>(Clock);
            _serviceRegistry.RegisterSingleton<DeterministicGameClock>(Clock);
            _serviceRegistry.RegisterSingleton<IRandomSource>(Random);
            _serviceRegistry.RegisterSingleton<XorShift64Random>(Random);
            _serviceRegistry.RegisterSingleton<GameRuntimeContext>(Context);
            _serviceRegistry.RegisterSingleton<GameRuntime>(this);

            var runtimeSaveSection = new RuntimeStateSaveSection(Clock, Random);
            _serviceRegistry.RegisterSingleton<RuntimeStateSaveSection>(runtimeSaveSection);
            _serviceRegistry.RegisterSingleton<ISaveSectionSource>(runtimeSaveSection);

            if (!options.RegisterDefaultSaveServices)
            {
                return;
            }

            var serializer = new UnityJsonSaveSerializer();
            _serviceRegistry.RegisterSingleton<ISaveJsonSerializer>(serializer);
            _serviceRegistry.RegisterSingleton<UnityJsonSaveSerializer>(serializer);

            ISaveSlotStore store;
            if (options.UseFileSaveStore)
            {
                string directory = string.IsNullOrWhiteSpace(options.SaveDirectory)
                    ? Path.Combine(Application.persistentDataPath, "Saves")
                    : options.SaveDirectory!;
                var fileStore = new FileSaveSlotStore(directory);
                _serviceRegistry.RegisterSingleton<FileSaveSlotStore>(fileStore);
                store = fileStore;
            }
            else
            {
                var memoryStore = new InMemorySaveSlotStore();
                _serviceRegistry.RegisterSingleton<InMemorySaveSlotStore>(memoryStore);
                store = memoryStore;
            }

            _serviceRegistry.RegisterSingleton<ISaveSlotStore>(store);
            string gameVersion = options.GameVersion;
            _serviceRegistry.RegisterFactory<ISaveGameService>(resolver => new JsonSaveGameService(
                resolver.Resolve<ISaveSlotStore>(),
                resolver.Resolve<ISaveJsonSerializer>(),
                resolver,
                gameVersion));
        }

        private static int CompareModules(IGameBootstrapModule left, IGameBootstrapModule right)
        {
            int order = left.Order.CompareTo(right.Order);
            if (order != 0)
            {
                return order;
            }

            return string.CompareOrdinal(left.GetType().FullName, right.GetType().FullName);
        }

        private void EnsureInitialized()
        {
            if (!IsInitialized)
            {
                throw new InvalidOperationException("The runtime must be initialized first.");
            }
        }
    }
}
