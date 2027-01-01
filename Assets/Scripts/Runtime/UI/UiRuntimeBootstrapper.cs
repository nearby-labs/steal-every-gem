#nullable enable

using StealEveryGem.Core.Bootstrap;
using UnityEngine;

namespace StealEveryGem.UI
{
    /// <summary>
    /// Isolation fallback for UI vertical-slice scenes. Integrated builds should place GameBootstrapper in the bootstrap
    /// scene; this only creates one when no runtime owner already exists, and never runs in batch test execution.
    /// </summary>
    public static class UiRuntimeBootstrapper
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureRuntimeExists()
        {
            if (!Application.isPlaying || Application.isBatchMode || GameBootstrapper.Current != null)
            {
                return;
            }

            var go = new GameObject("Game Bootstrapper", typeof(GameBootstrapper));
            Object.DontDestroyOnLoad(go);
        }
    }
}
