#nullable enable

using System;
using UnityEngine;

namespace StealEveryGem.UI
{
    public readonly struct FloatingGemTextItem
    {
        public FloatingGemTextItem(int id, long count, Vector3 worldPosition, float ageSeconds, float durationSeconds, float horizontalJitter)
        {
            Id = id;
            Count = count;
            WorldPosition = worldPosition;
            AgeSeconds = Mathf.Max(0.0f, ageSeconds);
            DurationSeconds = Mathf.Max(0.01f, durationSeconds);
            HorizontalJitter = horizontalJitter;
        }

        public int Id { get; }

        public long Count { get; }

        public Vector3 WorldPosition { get; }

        public float AgeSeconds { get; }

        public float DurationSeconds { get; }

        public float NormalizedAge => Mathf.Clamp01(AgeSeconds / DurationSeconds);

        public float HorizontalJitter { get; }
    }

    public readonly struct FloatingGemTextSnapshot
    {
        public FloatingGemTextSnapshot(FloatingGemTextItem[] items, int stateVersion)
        {
            Items = items ?? Array.Empty<FloatingGemTextItem>();
            StateVersion = stateVersion;
        }

        public FloatingGemTextItem[] Items { get; }

        public int StateVersion { get; }

        public static FloatingGemTextSnapshot Empty => new FloatingGemTextSnapshot(Array.Empty<FloatingGemTextItem>(), 0);
    }
}
