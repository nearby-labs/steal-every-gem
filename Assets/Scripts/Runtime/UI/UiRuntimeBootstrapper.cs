#nullable enable

using StealEveryGem.Core.Bootstrap;
using UnityEngine;

namespace StealEveryGem.UI
{
    /// <summary>
    /// Opt-in fallback for isolated UI development scenes. Integrated builds must not create a second
    /// runtime while the playable vertical slice owns presentation; define SEG_UI_ISOLATED_SLICE only in a
    /// deliberately isolated UI-only player.
    /// </summary>
    public static class UiRuntimeBootstrapper
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureRuntimeExists()
        {
#if SEG_UI_ISOLATED_SLICE
            if (!Application.isPlaying || Application.isBatchMode || GameBootstrapper.Current != null)
            {
                return;
            }

            var go = new GameObject("Game Bootstrapper", typeof(GameBootstrapper));
            Object.DontDestroyOnLoad(go);
#endif
        }
    }
}
