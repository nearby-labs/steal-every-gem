#nullable enable

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace StealEveryGem.Audio
{
    /// <summary>Deterministic procedural AudioClip cache. Clips are generated once and shared by every pooled voice.</summary>
    public sealed class ProceduralAudioClipCache : IDisposable
    {
        private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>(StringComparer.Ordinal);
        private readonly Dictionary<string, ProceduralSoundRecipe> _recipes = new Dictionary<string, ProceduralSoundRecipe>(StringComparer.Ordinal);
        private bool _disposed;

        public int ClipCount => _clips.Count;

        public long EstimatedMemoryBytes { get; private set; }

        public AudioClip GetClip(ProceduralSoundRecipe recipe)
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(ProceduralAudioClipCache));
            }

            if (_clips.TryGetValue(recipe.CacheKey, out AudioClip? cached) && cached != null)
            {
                return cached;
            }

            PcmBuffer pcm = ProceduralSoundRenderer.Render(recipe);
            return GetClip(recipe, pcm);
        }

        /// <summary>Creates or retrieves a clip using PCM rendered by a caller-controlled batch/parallel pipeline.</summary>
        public AudioClip GetClip(ProceduralSoundRecipe recipe, PcmBuffer pcm)
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(ProceduralAudioClipCache));
            }

            if (_clips.TryGetValue(recipe.CacheKey, out AudioClip? cached) && cached != null)
            {
                return cached;
            }

            var clip = AudioClip.Create(recipe.CacheKey, pcm.Frames, pcm.Channels, pcm.SampleRate, false);
            clip.SetData(pcm.Samples, 0);
            clip.hideFlags = HideFlags.DontSave;
            _clips.Add(recipe.CacheKey, clip);
            _recipes.Add(recipe.CacheKey, recipe);
            EstimatedMemoryBytes += (long)pcm.Samples.Length * sizeof(float);
            return clip;
        }

        public bool TryGetRecipe(string cacheKey, out ProceduralSoundRecipe recipe)
        {
            return _recipes.TryGetValue(cacheKey, out recipe);
        }

        /// <summary>Renders independent PCM buffers in parallel, then performs all Unity object creation on the calling thread.</summary>
        public void PrewarmRecipes(IReadOnlyList<ProceduralSoundRecipe> recipes)
        {
            if (recipes == null)
            {
                throw new ArgumentNullException(nameof(recipes));
            }

            var rendered = new PcmBuffer[recipes.Count];
            Parallel.For(0, recipes.Count, i =>
            {
                rendered[i] = ProceduralSoundRenderer.Render(recipes[i]);
            });

            for (int i = 0; i < recipes.Count; i++)
            {
                GetClip(recipes[i], rendered[i]);
            }
        }

        public void Prewarm(AudioCueDefinition definition)
        {
            if (definition == null)
            {
                return;
            }

            for (int variant = 0; variant < definition.VariantCount; variant++)
            {
                GetClip(definition.CreateRecipe(variant));
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            foreach (KeyValuePair<string, AudioClip> pair in _clips)
            {
                if (pair.Value == null)
                {
                    continue;
                }

                if (Application.isPlaying)
                {
                    UnityEngine.Object.Destroy(pair.Value);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(pair.Value);
                }
            }

            _clips.Clear();
            _recipes.Clear();
            EstimatedMemoryBytes = 0L;
        }
    }
}
