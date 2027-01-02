#nullable enable

using System;

namespace StealEveryGem.Cinematic
{
    /// <summary>Unit-agnostic rectangle in the same coordinate units as its container.</summary>
    public readonly struct CinematicRectF
    {
        public readonly float X;
        public readonly float Y;
        public readonly float Width;
        public readonly float Height;

        public CinematicRectF(float x, float y, float width, float height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        public float Aspect => Height > 0f ? Width / Height : 0f;
    }

    /// <summary>Exact aspect-fit/letterbox math usable by UGUI, world-space quads, and tests without UnityEngine.</summary>
    public static class CinematicLetterbox
    {
        public static CinematicRectF Fit(float containerWidth, float containerHeight, float contentAspect)
        {
            Validate(containerWidth, containerHeight, contentAspect);
            float containerAspect = containerWidth / containerHeight;
            if (containerAspect > contentAspect)
            {
                float width = containerHeight * contentAspect;
                return new CinematicRectF((containerWidth - width) * 0.5f, 0f, width, containerHeight);
            }

            float height = containerWidth / contentAspect;
            return new CinematicRectF(0f, (containerHeight - height) * 0.5f, containerWidth, height);
        }

        public static CinematicRectF Cover(float containerWidth, float containerHeight, float contentAspect)
        {
            Validate(containerWidth, containerHeight, contentAspect);
            float containerAspect = containerWidth / containerHeight;
            if (containerAspect < contentAspect)
            {
                float width = containerHeight * contentAspect;
                return new CinematicRectF((containerWidth - width) * 0.5f, 0f, width, containerHeight);
            }

            float height = containerWidth / contentAspect;
            return new CinematicRectF(0f, (containerHeight - height) * 0.5f, containerWidth, height);
        }

        public static float HorizontalBarHeight(float containerWidth, float containerHeight, float contentAspect)
        {
            CinematicRectF fit = Fit(containerWidth, containerHeight, contentAspect);
            return Math.Max(0f, (containerHeight - fit.Height) * 0.5f);
        }

        public static float VerticalBarWidth(float containerWidth, float containerHeight, float contentAspect)
        {
            CinematicRectF fit = Fit(containerWidth, containerHeight, contentAspect);
            return Math.Max(0f, (containerWidth - fit.Width) * 0.5f);
        }

        private static void Validate(float containerWidth, float containerHeight, float contentAspect)
        {
            if (!(containerWidth > 0f) || !(containerHeight > 0f) || !(contentAspect > 0f) ||
                float.IsNaN(containerWidth) || float.IsNaN(containerHeight) || float.IsNaN(contentAspect) ||
                float.IsInfinity(containerWidth) || float.IsInfinity(containerHeight) || float.IsInfinity(contentAspect))
            {
                throw new ArgumentOutOfRangeException(nameof(contentAspect), "Container dimensions and content aspect must be finite positive values.");
            }
        }
    }
}
