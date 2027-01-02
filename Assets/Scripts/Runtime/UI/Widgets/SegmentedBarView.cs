#nullable enable

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace StealEveryGem.UI
{
    /// <summary>
    /// Allocation-conscious proportional bag-composition strip. It uses color plus a stable per-gem letter tag; when
    /// more than five gem types are present it aggregates the tail into OTHER instead of hiding information.
    /// </summary>
    public sealed class SegmentedBarView : MonoBehaviour
    {
        private const int MaxLeadingSlices = 4;
        private const int PoolSize = 6;

        private readonly List<Segment> _segments = new List<Segment>(PoolSize);
        private RectTransform? _rect;

        public RectTransform RectTransform
        {
            get
            {
                EnsureBuilt();
                return _rect!;
            }
        }

        public void SetSlices(BagCompositionSlice[] slices, bool highContrast)
        {
            EnsureBuilt();
            slices ??= Array.Empty<BagCompositionSlice>();

            long total = 0L;
            for (int i = 0; i < slices.Length; i++)
            {
                total += slices[i].Count;
            }

            for (int i = 0; i < PoolSize; i++)
            {
                SetSegmentVisible(i, false, 0.0f, 1.0f, default, ' ', string.Empty, highContrast);
            }

            if (total <= 0L)
            {
                SetSegmentVisible(0, true, 0.0f, 1.0f, new Color32(30, 38, 42, 255), ' ', string.Empty, highContrast);
                return;
            }

            int leading = slices.Length > MaxLeadingSlices + 1 ? MaxLeadingSlices : slices.Length;
            float cursor = 0.0f;
            int segmentIndex = 0;
            for (int i = 0; i < leading && segmentIndex < PoolSize - 1; i++)
            {
                float width = slices[i].Count / (float)total;
                SetSegmentVisible(segmentIndex++, true, cursor, cursor + width, slices[i].PrimaryColor, slices[i].ShapeTag, slices[i].DisplayName, highContrast);
                cursor += width;
            }

            if (leading < slices.Length && segmentIndex < PoolSize)
            {
                long otherCount = 0L;
                for (int i = leading; i < slices.Length; i++)
                {
                    otherCount += slices[i].Count;
                }

                float width = otherCount / (float)total;
                SetSegmentVisible(segmentIndex++, true, cursor, cursor + width, new Color32(96, 111, 116, 255), '+', "Other", highContrast);
                cursor += width;
            }

            if (cursor < 0.999f && segmentIndex < PoolSize)
            {
                SetSegmentVisible(segmentIndex, true, cursor, 1.0f, new Color32(30, 38, 42, 255), ' ', string.Empty, highContrast);
            }
        }

        private void EnsureBuilt()
        {
            if (_rect != null)
            {
                return;
            }

            _rect = transform as RectTransform;
            if (_rect == null)
            {
                throw new InvalidOperationException("SegmentedBarView must be attached to a RectTransform.");
            }

            Image background = gameObject.AddComponent<Image>();
            background.color = new Color32(12, 18, 22, 255);
            background.raycastTarget = false;

            for (int i = 0; i < PoolSize; i++)
            {
                RectTransform segmentRect = UiFactory.CreateRect("Segment " + i, _rect);
                segmentRect.anchorMin = new Vector2(0.0f, 0.0f);
                segmentRect.anchorMax = new Vector2(0.0f, 1.0f);
                segmentRect.offsetMin = Vector2.zero;
                segmentRect.offsetMax = Vector2.zero;
                Image image = segmentRect.gameObject.AddComponent<Image>();
                image.raycastTarget = false;
                Text tag = UiFactory.CreateText("Tag", segmentRect, string.Empty, 12, UiTheme.TextPrimary, TextAnchor.MiddleCenter, FontStyle.Bold);
                tag.rectTransform.anchorMin = Vector2.zero;
                tag.rectTransform.anchorMax = Vector2.one;
                tag.rectTransform.offsetMin = Vector2.zero;
                tag.rectTransform.offsetMax = Vector2.zero;
                _segments.Add(new Segment(segmentRect, image, tag));
                segmentRect.gameObject.SetActive(false);
            }
        }

        private void SetSegmentVisible(int index, bool visible, float start, float end, Color32 color, char tag, string tooltipName, bool highContrast)
        {
            if (index < 0 || index >= _segments.Count)
            {
                return;
            }

            Segment segment = _segments[index];
            segment.Rect.gameObject.SetActive(visible);
            if (!visible)
            {
                return;
            }

            segment.Rect.anchorMin = new Vector2(Mathf.Clamp01(start), 0.0f);
            segment.Rect.anchorMax = new Vector2(Mathf.Clamp01(end), 1.0f);
            segment.Rect.offsetMin = Vector2.zero;
            segment.Rect.offsetMax = Vector2.zero;
            segment.Image.color = highContrast ? LiftContrast(color) : color;
            float width = Mathf.Clamp01(end) - Mathf.Clamp01(start);
            bool showTag = tag != ' ' && width >= 0.075f;
            segment.Tag.enabled = showTag;
            if (showTag)
            {
                segment.Tag.text = tag.ToString();
                segment.Tag.color = ReadableTextColor(color);
            }
        }

        private static Color32 LiftContrast(Color32 color)
        {
            return new Color32(
                (byte)Mathf.Min(255, color.r + 28),
                (byte)Mathf.Min(255, color.g + 28),
                (byte)Mathf.Min(255, color.b + 28),
                255);
        }

        private static Color32 ReadableTextColor(Color32 background)
        {
            float luminance = (0.2126f * background.r + 0.7152f * background.g + 0.0722f * background.b) / 255.0f;
            return luminance > 0.55f ? new Color32(4, 10, 12, 255) : UiTheme.TextPrimary;
        }

        private sealed class Segment
        {
            public Segment(RectTransform rect, Image image, Text tag)
            {
                Rect = rect;
                Image = image;
                Tag = tag;
            }

            public RectTransform Rect { get; }

            public Image Image { get; }

            public Text Tag { get; }
        }
    }
}
