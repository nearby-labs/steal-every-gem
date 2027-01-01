#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Progression.Content;
using StealEveryGem.Progression.Integration;

namespace StealEveryGem.Progression.Services
{
    /// <summary>
    /// Deterministic aggregation of registered progression effects. Rebuilt wholesale after rare/cut/geode changes,
    /// so modifier queries in gameplay hot paths are dictionary lookups with no allocation.
    /// </summary>
    public sealed class ProgressionModifierSet
    {
        private sealed class Bucket
        {
            public ProgressionEffectOperation Operation;
            public double Sum;
            public double Highest = double.NegativeInfinity;
            public double Lowest = double.PositiveInfinity;
            public double Product = 1.0;
            public int Count;

            public void Add(double value)
            {
                Sum += value;
                if (value > Highest) Highest = value;
                if (value < Lowest) Lowest = value;
                Product *= 1.0 + value;
                Count++;
            }

            public double Value
            {
                get
                {
                    if (Count == 0)
                    {
                        return 0.0;
                    }

                    switch (Operation)
                    {
                        case ProgressionEffectOperation.Highest: return Highest;
                        case ProgressionEffectOperation.Lowest: return Lowest;
                        case ProgressionEffectOperation.Multiply: return Product;
                        default: return Sum;
                    }
                }
            }
        }

        private readonly Dictionary<string, Bucket> _buckets = new Dictionary<string, Bucket>(StringComparer.Ordinal);
        private string[] _sortedKeys = Array.Empty<string>();
        private ProgressionModifierValue[] _sortedValues = Array.Empty<ProgressionModifierValue>();
        private bool _snapshotDirty = true;

        public int Count => _buckets.Count;

        public void Clear()
        {
            if (_buckets.Count == 0)
            {
                return;
            }

            _buckets.Clear();
            MarkDirty();
        }

        public void Add(ProgressionEffect effect)
        {
            if (string.IsNullOrEmpty(effect.Key))
            {
                return;
            }

            if (!ProgressionEffectCatalog.TryGet(effect.Key, out ProgressionEffectDefinition definition))
            {
                throw new ArgumentException("Unregistered progression effect key '" + effect.Key + "'.", nameof(effect));
            }

            if (!IsFinite(effect.Value))
            {
                throw new ArgumentOutOfRangeException(nameof(effect), "Progression effect values must be finite.");
            }

            if (!_buckets.TryGetValue(effect.Key, out Bucket? bucket))
            {
                bucket = new Bucket { Operation = definition.Operation };
                _buckets.Add(effect.Key, bucket);
            }
            else if (bucket.Operation != definition.Operation)
            {
                throw new InvalidOperationException("Progression effect operation mismatch for '" + effect.Key + "'.");
            }

            bucket.Add(effect.Value);
            MarkDirty();
        }

        public double GetValue(string effectKey)
        {
            return effectKey != null && _buckets.TryGetValue(effectKey, out Bucket? bucket) ? bucket.Value : 0.0;
        }

        public bool TryGetValue(string effectKey, out ProgressionModifierValue value)
        {
            if (effectKey != null && _buckets.TryGetValue(effectKey, out Bucket? bucket))
            {
                value = new ProgressionModifierValue(effectKey, bucket.Value, bucket.Count);
                return true;
            }

            value = default;
            return false;
        }

        public IReadOnlyList<ProgressionModifierValue> GetSortedValues()
        {
            EnsureSnapshot();
            return _sortedValues;
        }

        public void GetSortedKeyValueArrays(out string[] keys, out double[] values)
        {
            EnsureSnapshot();
            keys = (string[])_sortedKeys.Clone();
            values = new double[_sortedValues.Length];
            for (int i = 0; i < _sortedValues.Length; i++)
            {
                values[i] = _sortedValues[i].Value;
            }
        }

        private void EnsureSnapshot()
        {
            if (!_snapshotDirty)
            {
                return;
            }

            var keys = new List<string>(_buckets.Keys);
            keys.Sort(StringComparer.Ordinal);
            _sortedKeys = keys.ToArray();
            _sortedValues = new ProgressionModifierValue[_sortedKeys.Length];
            for (int i = 0; i < _sortedKeys.Length; i++)
            {
                Bucket bucket = _buckets[_sortedKeys[i]];
                _sortedValues[i] = new ProgressionModifierValue(_sortedKeys[i], bucket.Value, bucket.Count);
            }

            _snapshotDirty = false;
        }

        private void MarkDirty()
        {
            _snapshotDirty = true;
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }
}
