#nullable enable

using UnityEngine;
using UnityEngine.UI;

namespace StealEveryGem.UI
{
    /// <summary>
    /// Notification lanes: compact bottom-right event toasts and a rare celebratory top-center card. Snapshots are
    /// captured only when the queue changes; fade animation uses local elapsed time without additional state allocations.
    /// </summary>
    public sealed class ToastNotificationView : MonoBehaviour
    {
        private const int BottomCount = ToastNotificationService.MaxBottomRightVisible;
        private ToastNotificationService? _toasts;
        private int _lastVersion = -1;
        private ToastNotificationSnapshot _snapshot = ToastNotificationSnapshot.Empty;
        private float _capturedAtUnscaledTime;

        private RectTransform? _root;
        private ToastRow[] _bottomRows = new ToastRow[0];
        private ToastRow? _topRow;

        public void Build(Transform parent)
        {
            _root = UiFactory.Stretch("Toast Notifications", parent);
            _bottomRows = new ToastRow[BottomCount];
            for (int i = 0; i < BottomCount; i++)
            {
                RectTransform host = UiFactory.CreateRect("Bottom Host " + i, _root, new Vector2(1.0f, 0.0f), new Vector2(1.0f, 0.0f), new Vector2(1.0f, 0.0f), new Vector2(360.0f, 70.0f), new Vector2(-18.0f, 148.0f + i * 78.0f));
                _bottomRows[i] = CreateToastRow(host);
            }

            RectTransform topHost = UiFactory.CreateRect("Top Host", _root, new Vector2(0.5f, 1.0f), new Vector2(0.5f, 1.0f), new Vector2(0.5f, 1.0f), new Vector2(520.0f, 112.0f), new Vector2(0.0f, -18.0f));
            _topRow = CreateToastRow(topHost, true);
            gameObject.SetActive(false);
        }

        public void Bind(ToastNotificationService toasts)
        {
            _toasts = toasts;
            _lastVersion = -1;
        }

        public void SetGameplayVisible(bool visible)
        {
            if (_root != null)
            {
                _root.gameObject.SetActive(visible);
            }
        }

        private void Update()
        {
            if (_toasts == null)
            {
                return;
            }

            if (_toasts.StateVersion != _lastVersion)
            {
                _lastVersion = _toasts.StateVersion;
                _snapshot = _toasts.CaptureSnapshot();
                _capturedAtUnscaledTime = Time.unscaledTime;
            }

            Apply();
        }

        private void Apply()
        {
            float elapsedSinceCapture = Time.unscaledTime - _capturedAtUnscaledTime;
            int bottom = 0;
            for (int i = 0; i < _snapshot.BottomRightToasts.Length && bottom < _bottomRows.Length; i++)
            {
                ApplyRow(_bottomRows[bottom], _snapshot.BottomRightToasts[i], elapsedSinceCapture);
                bottom++;
            }

            for (int i = bottom; i < _bottomRows.Length; i++)
            {
                _bottomRows[i].Host.gameObject.SetActive(false);
            }

            if (_snapshot.TopCenterToasts.Length > 0 && _topRow != null)
            {
                ApplyRow(_topRow, _snapshot.TopCenterToasts[0], elapsedSinceCapture);
            }
            else if (_topRow != null)
            {
                _topRow.Host.gameObject.SetActive(false);
            }
        }

        private static void ApplyRow(ToastRow row, UiToastViewModel item, float elapsedSinceCapture)
        {
            row.Host.gameObject.SetActive(true);
            row.Panel.color = item.Kind == UiToastKind.RareGem ? new Color(0.14f, 0.10f, 0.25f, 0.97f) : UiTheme.Panel;
            row.Accent.color = AccentFor(item.Kind);
            row.Title.text = item.Title;
            row.Body.text = item.Body;
            row.Body.gameObject.SetActive(!string.IsNullOrWhiteSpace(item.Body));
            float age = Mathf.Max(0.0f, item.DurationSeconds - item.RemainingSeconds) + elapsedSinceCapture;
            float alpha = Mathf.Clamp01(age / 0.12f);
            row.Group.alpha = alpha;
            Vector2 basePosition = row.BasePosition;
            row.Host.anchoredPosition = new Vector2(basePosition.x + (1.0f - alpha) * 18.0f, basePosition.y);
        }

        private static Color32 AccentFor(UiToastKind kind)
        {
            switch (kind)
            {
                case UiToastKind.Objective:
                    return UiTheme.Focus;
                case UiToastKind.Achievement:
                    return UiTheme.Brass;
                case UiToastKind.Purchase:
                    return UiTheme.Success;
                case UiToastKind.RareGem:
                    return new Color32(192, 118, 255, 255);
                case UiToastKind.Warning:
                    return UiTheme.Warning;
                default:
                    return UiTheme.TextMuted;
            }
        }

        private static ToastRow CreateToastRow(RectTransform host, bool large = false)
        {
            Image panel = UiFactory.CreateImage("Panel", host, UiTheme.Panel);
            StretchFill(panel.rectTransform);
            Image accent = UiFactory.CreateImage("Accent", host, UiTheme.Brass);
            accent.rectTransform.anchorMin = new Vector2(0.0f, 0.0f);
            accent.rectTransform.anchorMax = new Vector2(0.0f, 1.0f);
            accent.rectTransform.pivot = new Vector2(0.0f, 0.5f);
            accent.rectTransform.sizeDelta = new Vector2(large ? 8.0f : 5.0f, 0.0f);
            accent.rectTransform.anchoredPosition = Vector2.zero;

            Text title = UiFactory.CreateText("Title", host, string.Empty, large ? 22 : 16, UiTheme.TextPrimary, TextAnchor.MiddleLeft, FontStyle.Bold);
            title.rectTransform.anchorMin = new Vector2(0.0f, large ? 0.54f : 0.50f);
            title.rectTransform.anchorMax = new Vector2(1.0f, 1.0f);
            title.rectTransform.offsetMin = new Vector2(16.0f, 0.0f);
            title.rectTransform.offsetMax = new Vector2(-12.0f, -4.0f);

            Text body = UiFactory.CreateText("Body", host, string.Empty, large ? 15 : 13, UiTheme.TextMuted, TextAnchor.UpperLeft);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.rectTransform.anchorMin = new Vector2(0.0f, 0.0f);
            body.rectTransform.anchorMax = new Vector2(1.0f, large ? 0.58f : 0.54f);
            body.rectTransform.offsetMin = new Vector2(16.0f, 4.0f);
            body.rectTransform.offsetMax = new Vector2(-12.0f, 0.0f);

            CanvasGroup group = host.gameObject.AddComponent<CanvasGroup>();
            host.gameObject.SetActive(false);
            return new ToastRow(host, panel, accent, title, body, group, host.anchoredPosition);
        }

        private static void StretchFill(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private sealed class ToastRow
        {
            public ToastRow(RectTransform host, Image panel, Image accent, Text title, Text body, CanvasGroup group, Vector2 basePosition)
            {
                Host = host;
                Panel = panel;
                Accent = accent;
                Title = title;
                Body = body;
                Group = group;
                BasePosition = basePosition;
            }

            public RectTransform Host { get; }

            public Image Panel { get; }

            public Image Accent { get; }

            public Text Title { get; }

            public Text Body { get; }

            public CanvasGroup Group { get; }

            public Vector2 BasePosition { get; }
        }
    }
}
