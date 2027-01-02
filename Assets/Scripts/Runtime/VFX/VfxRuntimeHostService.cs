#nullable enable

using System;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Services;
using UnityEngine;

namespace StealEveryGem.VFX
{
    /// <summary>
    /// Creates the scene-side rendering adapter without requiring edits to shared scenes or the core bootstrapper.
    /// EditMode construction stays headless; hosts are created only while the application is playing.
    /// </summary>
    public sealed class VfxRuntimeHostService : IInitializableService, IShutdownService
    {
        private readonly VfxEventDirector _director;
        private readonly VfxTuning _tuning;
        private VfxRuntimeHost? _host;

        public VfxRuntimeHostService(VfxEventDirector director, VfxTuning tuning)
        {
            _director = director ?? throw new ArgumentNullException(nameof(director));
            _tuning = tuning ?? throw new ArgumentNullException(nameof(tuning));
        }

        public VfxRuntimeHost? Host => _host;

        public void Initialize(GameRuntimeContext context)
        {
            if (!_tuning.AutoCreateRuntimeHost || !Application.isPlaying)
            {
                return;
            }

            EnsureHost();
        }

        public VfxRuntimeHost EnsureHost()
        {
            if (_host != null)
            {
                return _host;
            }

            var hostObject = new GameObject("VFX Runtime Host");
            UnityEngine.Object.DontDestroyOnLoad(hostObject);
            _host = hostObject.AddComponent<VfxRuntimeHost>();
            _host.Initialize(_director, _tuning);
            return _host;
        }

        public void Shutdown()
        {
            if (_host == null)
            {
                return;
            }

            UnityEngine.Object.Destroy(_host.gameObject);
            _host = null;
        }
    }
}
