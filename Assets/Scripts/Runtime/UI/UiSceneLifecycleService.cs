#nullable enable

using System;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Services;
using UnityEngine;

namespace StealEveryGem.UI
{
    /// <summary>
    /// Creates and owns the runtime-generated uGUI root when a normal interactive scene is running. Batch/edit-mode
    /// validation does not spawn scene UI, keeping deterministic tests independent of rendering.
    /// </summary>
    public sealed class UiSceneLifecycleService : IInitializableService, IStartableService, IShutdownService
    {
        private GameRuntimeContext? _context;
        private GameObject? _rootObject;
        private UiRootBehaviour? _root;

        public UiRootBehaviour? Root => _root;

        public void Initialize(GameRuntimeContext context)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
        }

        public void Start()
        {
            if (!Application.isPlaying || Application.isBatchMode)
            {
                return;
            }

            EnsureSceneUi();
        }

        public UiRootBehaviour? EnsureSceneUi()
        {
            if (_root != null)
            {
                return _root;
            }

            UiRootBehaviour existing = UnityEngine.Object.FindFirstObjectByType<UiRootBehaviour>();
            if (existing != null)
            {
                _root = existing;
                _rootObject = existing.gameObject;
                return _root;
            }

            GameRuntime? runtime = GameBootstrapper.Current;
            if (runtime == null)
            {
                return null;
            }

            _rootObject = new GameObject("Steal Every Gem UI", typeof(RectTransform), typeof(UiRootBehaviour));
            UnityEngine.Object.DontDestroyOnLoad(_rootObject);
            _root = _rootObject.GetComponent<UiRootBehaviour>();
            _root.Initialize(runtime);
            return _root;
        }

        public void Shutdown()
        {
            if (_rootObject != null)
            {
                UnityEngine.Object.Destroy(_rootObject);
            }

            _rootObject = null;
            _root = null;
        }
    }
}
