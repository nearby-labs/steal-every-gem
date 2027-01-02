#nullable enable

using System;
using System.Text;
using StealEveryGem.Core.Save;
using StealEveryGem.Testing.Snapshots;

namespace StealEveryGem.Testing.SaveValidation
{
    [Serializable]
    public sealed class SaveRoundTripResult
    {
        public bool Passed;
        public bool SaveSucceeded;
        public bool LoadSucceeded;
        public bool DigestStable;
        public string FirstDifference = string.Empty;
        public string ErrorMessage = string.Empty;
    }

    /// <summary>
    /// Verifies that save does not mutate live state and that a later load restores the pre-save canonical state.
    /// A perturb callback can dirty the runtime after saving; without it this validator still catches serialization
    /// and restore failures but cannot prove that every field round-trips.
    /// </summary>
    public static class SaveRoundTripValidator
    {
        public static SaveRoundTripResult Validate(
            ISaveGameService saveGameService,
            string slotId,
            Func<CanonicalSimulationSnapshot> captureSnapshot,
            Action? perturbStateAfterSave = null)
        {
            if (saveGameService == null)
            {
                throw new ArgumentNullException(nameof(saveGameService));
            }

            if (captureSnapshot == null)
            {
                throw new ArgumentNullException(nameof(captureSnapshot));
            }

            var result = new SaveRoundTripResult();
            var failures = new StringBuilder();
            CanonicalSimulationSnapshot baseline;
            try
            {
                baseline = captureSnapshot();
            }
            catch (Exception ex)
            {
                result.ErrorMessage = "Baseline canonical capture failed: " + ex.Message;
                return result;
            }

            SaveOperationResult save = saveGameService.Save(slotId, "QA round-trip");
            result.SaveSucceeded = save.Success;
            if (!save.Success)
            {
                Append(failures, "save failed: " + save.ErrorMessage);
            }

            try
            {
                CanonicalSimulationSnapshot afterSave = captureSnapshot();
                CanonicalStateDifference saveMutation = CanonicalStateDiffer.Compare(baseline, afterSave);
                if (!saveMutation.Matches)
                {
                    Append(failures, "save operation mutated live state: " + saveMutation);
                }
            }
            catch (Exception ex)
            {
                Append(failures, "post-save canonical capture failed: " + ex.Message);
            }

            if (perturbStateAfterSave != null)
            {
                try
                {
                    perturbStateAfterSave();
                }
                catch (Exception ex)
                {
                    Append(failures, "state perturbation failed: " + ex.Message);
                }
            }

            SaveOperationResult load = saveGameService.Load(slotId);
            result.LoadSucceeded = load.Success;
            if (!load.Success)
            {
                Append(failures, "load failed: " + load.ErrorMessage);
            }

            try
            {
                CanonicalSimulationSnapshot afterLoad = captureSnapshot();
                CanonicalStateDifference difference = CanonicalStateDiffer.Compare(baseline, afterLoad);
                result.FirstDifference = difference.Matches ? string.Empty : difference.ToString();
                result.DigestStable = difference.Matches && string.Equals(baseline.Digest, afterLoad.Digest, StringComparison.Ordinal);
                if (!result.DigestStable)
                {
                    Append(failures, "round-trip state mismatch: " + result.FirstDifference);
                }
            }
            catch (Exception ex)
            {
                Append(failures, "post-load canonical capture failed: " + ex.Message);
            }

            result.ErrorMessage = failures.ToString();
            result.Passed = failures.Length == 0 && result.SaveSucceeded && result.LoadSucceeded && result.DigestStable;
            return result;
        }

        private static void Append(StringBuilder builder, string message)
        {
            if (builder.Length > 0)
            {
                builder.Append("; ");
            }

            builder.Append(message);
        }
    }
}
