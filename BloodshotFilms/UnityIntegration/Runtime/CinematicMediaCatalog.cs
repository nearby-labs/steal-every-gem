#nullable enable

using System;
using System.Collections.Generic;

namespace StealEveryGem.Cinematic
{
    public readonly struct CinematicMediaAsset
    {
        public readonly CinematicCueId Cue;
        public readonly string FilmId;
        public readonly string MasterRelativePath;
        public readonly string UnityRelativePath;
        public readonly double DurationSeconds;
        public readonly bool HasAudio;
        public readonly bool RequiredInUnity;

        public CinematicMediaAsset(
            CinematicCueId cue,
            string filmId,
            string masterRelativePath,
            string unityRelativePath,
            double durationSeconds,
            bool hasAudio,
            bool requiredInUnity)
        {
            Cue = cue;
            FilmId = filmId;
            MasterRelativePath = masterRelativePath;
            UnityRelativePath = unityRelativePath;
            DurationSeconds = durationSeconds;
            HasAudio = hasAudio;
            RequiredInUnity = requiredInUnity;
        }
    }

    /// <summary>
    /// Code-side mirror of BloodshotFilms/manifests/cinematic-manifest.json. validate_static.sh cross-checks
    /// the values so this table cannot silently drift from the render manifest.
    /// </summary>
    public static class CinematicMediaCatalog
    {
        private static readonly CinematicMediaAsset[] Assets =
        {
            new CinematicMediaAsset(CinematicCueId.IntroReveal, "vault_reveal", "master/mp4/vault_reveal.mp4", "unity/webm/vault_reveal.webm", 6.0, true, true),
            new CinematicMediaAsset(CinematicCueId.KeyArtMacro, "gem_macro", "master/mp4/gem_macro.mp4", "unity/webm/gem_macro.webm", 4.0, false, false),
            new CinematicMediaAsset(CinematicCueId.ToolVacuumStream, "vacuum_stream", "master/mp4/vacuum_stream.mp4", "unity/webm/vacuum_stream.webm", 6.0, true, false),
            new CinematicMediaAsset(CinematicCueId.LayerTransition, "layer_transition", "master/mp4/layer_transition.mp4", "unity/webm/layer_transition.webm", 5.0, true, true),
            new CinematicMediaAsset(CinematicCueId.VaultCompletion, "vault_completion", "master/mp4/vault_completion.mp4", "unity/webm/vault_completion.webm", 5.0, true, true),
            new CinematicMediaAsset(CinematicCueId.TitleCard, "zero_count_title", "master/mp4/zero_count_title.mp4", "unity/webm/zero_count_title.webm", 3.0, true, true)
        };

        public static IReadOnlyList<CinematicMediaAsset> All => Assets;

        public static bool TryGet(CinematicCueId cue, out CinematicMediaAsset asset)
        {
            for (int i = 0; i < Assets.Length; i++)
            {
                if (Assets[i].Cue == cue)
                {
                    asset = Assets[i];
                    return true;
                }
            }

            asset = default;
            return false;
        }

        public static bool TryGetByFilmId(string filmId, out CinematicMediaAsset asset)
        {
            if (!string.IsNullOrEmpty(filmId))
            {
                for (int i = 0; i < Assets.Length; i++)
                {
                    if (string.Equals(Assets[i].FilmId, filmId, StringComparison.Ordinal))
                    {
                        asset = Assets[i];
                        return true;
                    }
                }
            }

            asset = default;
            return false;
        }

        /// <summary>Validation is cold-path/editor/test code; playback does not allocate through this method.</summary>
        public static void Validate(List<string> errors)
        {
            if (errors == null)
            {
                throw new ArgumentNullException(nameof(errors));
            }

            for (int i = 0; i < Assets.Length; i++)
            {
                CinematicMediaAsset asset = Assets[i];
                if (asset.Cue == CinematicCueId.None)
                {
                    errors.Add($"Asset {i} uses CinematicCueId.None.");
                }
                if (string.IsNullOrWhiteSpace(asset.FilmId))
                {
                    errors.Add($"Asset {asset.Cue} has an empty film id.");
                }
                if (string.IsNullOrWhiteSpace(asset.MasterRelativePath) || !asset.MasterRelativePath.EndsWith(".mp4", StringComparison.Ordinal))
                {
                    errors.Add($"Asset {asset.Cue} has invalid master path '{asset.MasterRelativePath}'.");
                }
                if (string.IsNullOrWhiteSpace(asset.UnityRelativePath) || !asset.UnityRelativePath.EndsWith(".webm", StringComparison.Ordinal))
                {
                    errors.Add($"Asset {asset.Cue} has invalid Unity path '{asset.UnityRelativePath}'.");
                }
                if (!(asset.DurationSeconds > 0.0) || double.IsNaN(asset.DurationSeconds) || double.IsInfinity(asset.DurationSeconds))
                {
                    errors.Add($"Asset {asset.Cue} has invalid duration {asset.DurationSeconds}.");
                }

                for (int j = i + 1; j < Assets.Length; j++)
                {
                    if (Assets[j].Cue == asset.Cue)
                    {
                        errors.Add($"Duplicate cue {asset.Cue}.");
                    }
                    if (string.Equals(Assets[j].FilmId, asset.FilmId, StringComparison.Ordinal))
                    {
                        errors.Add($"Duplicate film id {asset.FilmId}.");
                    }
                }
            }
        }
    }
}
