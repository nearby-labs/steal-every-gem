#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Data;
using UnityEngine;

namespace StealEveryGem.VFX
{
    /// <summary>License-independent invariants that editor tests and build validation can execute without rendering.</summary>
    public static class VfxValidationUtility
    {
        public static bool Validate(VfxTuning tuning, List<string> errors)
        {
            if (tuning == null)
            {
                throw new ArgumentNullException(nameof(tuning));
            }

            if (errors == null)
            {
                throw new ArgumentNullException(nameof(errors));
            }

            tuning.Validate(errors);
            ValidateUniqueIds(VfxEffectIds.AllEffectIds, "effect", errors);
            ValidateUniqueIds(VfxEffectIds.AllCameraImpulseIds, "camera impulse", errors);
            ValidateFallbackSpatialMapping(errors);
            ValidateVisualDensity(errors, tuning);
            return errors.Count == 0;
        }

        private static void ValidateUniqueIds(string[] ids, string label, List<string> errors)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < ids.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(ids[i]))
                {
                    errors.Add("VFX " + label + " id at index " + i + " is empty.");
                    continue;
                }

                if (!seen.Add(ids[i]))
                {
                    errors.Add("VFX " + label + " id is duplicated: " + ids[i]);
                }
            }
        }

        private static void ValidateFallbackSpatialMapping(List<string> errors)
        {
            var coordinate = new GemChunkCoordinate(ChamberId.Vault, 2, -1, 3);
            FallbackVfxSpatialBinding.ResolveChunkFallback(coordinate, out Vector3 position, out Vector3 normal);
            if (!Finite(position) || !Finite(normal))
            {
                errors.Add("Fallback chunk spatial mapping produced a non-finite vector.");
            }

            var machine = new MachineInstanceId(MachineKind.FloorChute, ChamberId.Hoard, 63);
            FallbackVfxSpatialBinding.ResolveMachineFallback(machine, out position, out normal);
            if (!Finite(position) || !Finite(normal))
            {
                errors.Add("Fallback machine spatial mapping produced a non-finite vector.");
            }
        }

        private static void ValidateVisualDensity(List<string> errors, VfxTuning tuning)
        {
            int small = VfxMath.EstimateStreamInstanceCount(1L, 0.2f, tuning.MaxStreamGemInstances);
            int large = VfxMath.EstimateStreamInstanceCount(100000000L, 1.0f, tuning.MaxStreamGemInstances);
            if (small <= 0)
            {
                errors.Add("One collected gem must still produce at least one stream instance.");
            }

            if (large > tuning.MaxStreamGemInstances)
            {
                errors.Add("Stream visual density exceeds the configured instance cap.");
            }

            if (large < small)
            {
                errors.Add("Stream visual density must increase monotonically for larger exact counts.");
            }
        }

        private static bool Finite(Vector3 value)
        {
            return VfxMath.IsFinite(value.x) && VfxMath.IsFinite(value.y) && VfxMath.IsFinite(value.z);
        }
    }
}
