#nullable enable

using System;
using System.Collections.Generic;
using UnityEngine;

namespace StealEveryGem.Data
{
    [Serializable]
    public sealed class ChamberLayerDefinition
    {
        [SerializeField] private GemId gem;
        [SerializeField] private long gemCount;
        [SerializeField] private float nominalDepthStart;
        [SerializeField] private float nominalDepthEnd;

        public ChamberLayerDefinition()
        {
        }

        public ChamberLayerDefinition(GemId gem, long gemCount, float nominalDepthStart, float nominalDepthEnd)
        {
            this.gem = gem;
            this.gemCount = gemCount;
            this.nominalDepthStart = nominalDepthStart;
            this.nominalDepthEnd = nominalDepthEnd;
        }

        public GemId Gem => gem;

        public long GemCount => gemCount;

        /// <summary>Nominal start in normalized chamber depth. Runtime lodes may locally rise or fall around it.</summary>
        public float NominalDepthStart => nominalDepthStart;

        public float NominalDepthEnd => nominalDepthEnd;
    }

    [Serializable]
    public sealed class ChamberDefinition
    {
        [SerializeField] private ChamberId id;
        [SerializeField] private string displayName = string.Empty;
        [SerializeField] private long totalGemCount;
        [SerializeField] private List<ChamberLayerDefinition> layers = new List<ChamberLayerDefinition>();

        public ChamberDefinition()
        {
        }

        public ChamberDefinition(ChamberId id, string displayName, long totalGemCount, IEnumerable<ChamberLayerDefinition> layers)
        {
            this.id = id;
            this.displayName = displayName;
            this.totalGemCount = totalGemCount;
            this.layers = new List<ChamberLayerDefinition>(layers);
        }

        public ChamberId Id => id;

        public string DisplayName => displayName;

        public long TotalGemCount => totalGemCount;

        public IReadOnlyList<ChamberLayerDefinition> Layers => layers;

        public bool Validate(List<string> errors)
        {
            if (errors == null)
            {
                throw new ArgumentNullException(nameof(errors));
            }

            if (id == ChamberId.None)
            {
                errors.Add("Chamber id cannot be None.");
            }

            if (string.IsNullOrWhiteSpace(displayName))
            {
                errors.Add($"Chamber {id} display name is empty.");
            }

            if (totalGemCount <= 0)
            {
                errors.Add($"Chamber {id} total gem count must be positive.");
            }

            if (layers == null || layers.Count != 5)
            {
                errors.Add($"Chamber {id} must contain exactly five layers; found {(layers == null ? 0 : layers.Count)}.");
                return false;
            }

            long sum = 0L;
            float expectedStart = 0.0f;
            for (int i = 0; i < layers.Count; i++)
            {
                ChamberLayerDefinition layer = layers[i];
                if (layer == null)
                {
                    errors.Add($"Chamber {id} layer {i} is null.");
                    continue;
                }

                if (layer.Gem == GemId.None)
                {
                    errors.Add($"Chamber {id} layer {i} has no gem id.");
                }

                if (layer.GemCount <= 0)
                {
                    errors.Add($"Chamber {id} layer {i} must have a positive gem count.");
                }

                if (!IsFinite(layer.NominalDepthStart) || !IsFinite(layer.NominalDepthEnd) ||
                    layer.NominalDepthStart < 0.0f || layer.NominalDepthEnd > 1.0f || layer.NominalDepthEnd <= layer.NominalDepthStart)
                {
                    errors.Add($"Chamber {id} layer {i} has invalid normalized depth range.");
                }
                else
                {
                    if (Mathf.Abs(layer.NominalDepthStart - expectedStart) > 0.0001f)
                    {
                        errors.Add($"Chamber {id} layer {i} does not start at expected normalized depth {expectedStart}.");
                    }

                    expectedStart = layer.NominalDepthEnd;
                }

                sum += layer.GemCount;
            }

            if (sum != totalGemCount)
            {
                errors.Add($"Chamber {id} layer sum {sum} does not equal total {totalGemCount}.");
            }

            if (Mathf.Abs(expectedStart - 1.0f) > 0.0001f)
            {
                errors.Add($"Chamber {id} layer depth ranges must end at 1.0; found {expectedStart}.");
            }

            return errors.Count == 0;
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
