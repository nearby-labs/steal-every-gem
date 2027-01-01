#nullable enable

using StealEveryGem.Core.Services;
using UnityEngine;

namespace StealEveryGem.Core.Bootstrap
{
    /// <summary>
    /// Optional scene-authored module base for cases where reflection discovery is not appropriate.
    /// </summary>
    public abstract class GameBootstrapModuleBehaviour : MonoBehaviour, IGameBootstrapModule
    {
        [SerializeField] private int order = 0;

        public virtual int Order => order;

        public abstract void ConfigureServices(IServiceRegistrar services, GameRuntimeContext context);
    }
}
