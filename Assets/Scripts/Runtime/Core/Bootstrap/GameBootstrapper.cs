#nullable enable

using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace StealEveryGem.Core.Bootstrap
{
    /// <summary>
    /// Thin Unity adapter around GameRuntime. New lanes should normally add a parameterless
    /// [GameBootstrapModule] implementation instead of editing this shell.
    /// </summary>
    [DefaultExecutionOrder(-10000)]
    public sealed class GameBootstrapper : MonoBehaviour
    {
        [SerializeField] private long randomSeed = 123456789123456789L;
        [SerializeField] private double fixedDeltaTime = 1.0 / 60.0;
        [SerializeField] private bool autoTick = true;
        [SerializeField] private bool dontDestroyOnLoad = true;
        [SerializeField] private bool autoDiscoverModules = true;
        [SerializeField] private bool useFileSaveStore = true;
        [SerializeField] private string saveDirectory = string.Empty;
        [SerializeField] private string gameVersion = "0.1.0";
        [SerializeField] private GameBootstrapModuleBehaviour[] moduleBehaviours = Array.Empty<GameBootstrapModuleBehaviour>();

        private GameRuntime? _runtime;
        private bool _ownsRuntime;

        public static GameRuntime? Current { get; private set; }

        public GameRuntime? Runtime => _runtime;

        private void Awake()
        {
            if (Current != null)
            {
                Destroy(gameObject);
                return;
            }

            var options = new GameRuntimeOptions
            {
                RandomSeed = unchecked((ulong)randomSeed),
                FixedDeltaTime = fixedDeltaTime,
                UseFileSaveStore = useFileSaveStore,
                SaveDirectory = string.IsNullOrWhiteSpace(saveDirectory) ? null : saveDirectory,
                GameVersion = gameVersion
            };

            _runtime = new GameRuntime(options);
            for (int i = 0; i < moduleBehaviours.Length; i++)
            {
                if (moduleBehaviours[i] != null)
                {
                    _runtime.RegisterModule(moduleBehaviours[i]);
                }
            }

            if (autoDiscoverModules)
            {
                IReadOnlyList<IGameBootstrapModule> discovered = DiscoverModules();
                for (int i = 0; i < discovered.Count; i++)
                {
                    _runtime.RegisterModule(discovered[i]);
                }
            }

            _runtime.Initialize();
            Current = _runtime;
            _ownsRuntime = true;

            if (dontDestroyOnLoad)
            {
                DontDestroyOnLoad(gameObject);
            }
        }

        private void Start()
        {
            if (_ownsRuntime && _runtime != null)
            {
                _runtime.Start();
            }
        }

        private void Update()
        {
            if (autoTick && _ownsRuntime && _runtime != null)
            {
                _runtime.Tick(UnityEngine.Time.deltaTime);
            }
        }

        /// <summary>
        /// Explicitly advances the runtime. Set Auto Tick off when driving the game from tests, replay, or fast-forward.
        /// </summary>
        public void TickManually(double unscaledDeltaTime)
        {
            if (_ownsRuntime && _runtime != null)
            {
                _runtime.Tick(unscaledDeltaTime);
            }
        }

        private void OnDestroy()
        {
            if (!_ownsRuntime || _runtime == null)
            {
                return;
            }

            _runtime.Dispose();
            if (ReferenceEquals(Current, _runtime))
            {
                Current = null;
            }

            _runtime = null;
            _ownsRuntime = false;
        }

        public static IReadOnlyList<IGameBootstrapModule> DiscoverModules()
        {
            var result = new List<IGameBootstrapModule>();
            var seenTypes = new HashSet<Type>();
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int assemblyIndex = 0; assemblyIndex < assemblies.Length; assemblyIndex++)
            {
                Type[] types = GetLoadableTypes(assemblies[assemblyIndex]);
                for (int typeIndex = 0; typeIndex < types.Length; typeIndex++)
                {
                    Type type = types[typeIndex];
                    if (!typeof(IGameBootstrapModule).IsAssignableFrom(type) || type.IsAbstract || type.IsInterface)
                    {
                        continue;
                    }

                    GameBootstrapModuleAttribute? attribute = type.GetCustomAttribute<GameBootstrapModuleAttribute>(false);
                    if (attribute == null || !attribute.Enabled || !seenTypes.Add(type))
                    {
                        continue;
                    }

                    ConstructorInfo? constructor = type.GetConstructor(Type.EmptyTypes);
                    if (constructor == null)
                    {
                        throw new InvalidOperationException($"Bootstrap module {type.FullName} must have a public parameterless constructor.");
                    }

                    result.Add((IGameBootstrapModule)constructor.Invoke(null));
                }
            }

            result.Sort((left, right) =>
            {
                int order = left.Order.CompareTo(right.Order);
                return order != 0 ? order : string.CompareOrdinal(left.GetType().FullName, right.GetType().FullName);
            });
            return result;
        }

        private static Type[] GetLoadableTypes(Assembly assembly)
        {
            try
            {
                return assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                var types = new List<Type>();
                for (int i = 0; i < ex.Types.Length; i++)
                {
                    if (ex.Types[i] != null)
                    {
                        types.Add(ex.Types[i]!);
                    }
                }

                return types.ToArray();
            }
            catch
            {
                return Array.Empty<Type>();
            }
        }
    }
}
