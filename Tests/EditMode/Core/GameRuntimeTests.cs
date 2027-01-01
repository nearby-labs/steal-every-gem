#nullable enable

using NUnit.Framework;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Services;
using StealEveryGem.Core.Time;

namespace StealEveryGem.Tests.Core
{
    public sealed class GameRuntimeTests
    {
        [Test]
        public void Runtime_ConfiguresModuleAndRunsLifecycleDeterministically()
        {
            var runtime = new GameRuntime(new GameRuntimeOptions
            {
                UseFileSaveStore = false,
                RandomSeed = 123UL,
                FixedDeltaTime = 0.5
            });
            var module = new TestModule();
            runtime.RegisterModule(module);
            runtime.Initialize();
            runtime.Start();

            runtime.Tick(1.0);

            TestService service = runtime.Services.Resolve<TestService>();
            Assert.AreEqual(1, module.ConfigureCount);
            Assert.AreEqual(1, service.InitializeCount);
            Assert.AreEqual(1, service.StartCount);
            Assert.AreEqual(2, service.FixedTickCount);
            Assert.AreEqual(1, service.TickCount);

            int observedTicks = 0;
            using (runtime.EventBus.Subscribe<GameTickedEvent>(_ => observedTicks++))
            {
                runtime.Tick(1.0);
            }

            Assert.AreEqual(1, observedTicks);
            runtime.Dispose();
            Assert.AreEqual(1, service.ShutdownCount);
        }

        private sealed class TestModule : IGameBootstrapModule
        {
            public int ConfigureCount;

            public int Order => 0;

            public void ConfigureServices(IServiceRegistrar services, GameRuntimeContext context)
            {
                ConfigureCount++;
                services.RegisterSingleton<TestService>(new TestService());
            }
        }

        private sealed class TestService : IInitializableService, IStartableService, ITickableService, IFixedTickableService, IShutdownService
        {
            public int InitializeCount;
            public int StartCount;
            public int TickCount;
            public int FixedTickCount;
            public int ShutdownCount;

            public void Initialize(GameRuntimeContext context)
            {
                InitializeCount++;
            }

            public void Start()
            {
                StartCount++;
            }

            public void Tick(GameTick tick)
            {
                TickCount++;
            }

            public void FixedTick(FixedSimulationStep step)
            {
                FixedTickCount++;
            }

            public void Shutdown()
            {
                ShutdownCount++;
            }
        }
    }
}
