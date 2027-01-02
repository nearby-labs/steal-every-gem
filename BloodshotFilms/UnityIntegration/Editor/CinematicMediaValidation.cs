#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace StealEveryGem.Cinematic.EditorTools
{
    /// <summary>Cold-path editor validation for generated Bloodshot derivatives and catalog consistency.</summary>
    public static class CinematicMediaValidation
    {
        [MenuItem("Steal Every Gem/Cinematic/Validate Generated Media")]
        public static void ValidateGeneratedMedia()
        {
            var errors = new List<string>();
            CinematicMediaCatalog.Validate(errors);

            string projectRoot = Directory.GetParent(Application.dataPath)!.FullName;
            for (int i = 0; i < CinematicMediaCatalog.All.Count; i++)
            {
                CinematicMediaAsset asset = CinematicMediaCatalog.All[i];
                string unityFile = Path.Combine(projectRoot, "Artifacts", "Cinematics", asset.UnityRelativePath.Replace('/', Path.DirectorySeparatorChar));
                string masterFile = Path.Combine(projectRoot, "Artifacts", "Cinematics", asset.MasterRelativePath.Replace('/', Path.DirectorySeparatorChar));
                if (asset.RequiredInUnity && !File.Exists(unityFile))
                {
                    errors.Add($"Missing required Unity derivative for {asset.Cue}: {unityFile}");
                }
                if (!File.Exists(masterFile))
                {
                    errors.Add($"Missing master render for {asset.Cue}: {masterFile}");
                }
            }

            if (errors.Count == 0)
            {
                Debug.Log("Cinematic media validation passed: catalog is consistent and generated media files exist.");
                return;
            }

            for (int i = 0; i < errors.Count; i++)
            {
                Debug.LogError(errors[i]);
            }

            throw new InvalidOperationException($"Cinematic media validation failed with {errors.Count} error(s).");
        }
    }
}
