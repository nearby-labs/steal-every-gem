#nullable enable

using UnityEngine;
using UnityEngine.UI;

namespace StealEveryGem.UI
{
    /// <summary>
    /// Compact top-right objective feed. At most two rows are visible so objectives teach the loop without crowding
    /// the first-person view; completed rows persist briefly before the service retires them.
    /// </summary>
    public sealed class ObjectiveFeedView : MonoBehaviour
    {
        private ObjectiveFeedService? _objectives;
        private int _lastVersion = -1;
        private RectTransform? _root;
        private ObjectiveRow[] _rows = new ObjectiveRow[0];

        public void Build(Transform parent)
        {
            _root = UiFactory.CreateRect("Objective Feed", parent, new Vector2(1.0f, 1.0f), new Vector2(1.0f, 1.0f), new Vector2(1.0f, 1.0f), new Vector2(350.0f, 128.0f), new Vector2(-18.0f, -94.0f));
            _rows = new ObjectiveRow[ObjectiveFeedService.MaxVisibleRows];
            for (int i = 0; i < _rows.Length; i++)
            {
                _rows[i] = CreateRow(_root, i);
            }

            gameObject.SetActive(false);
        }

        public void Bind(ObjectiveFeedService objectives)
        {
            _objectives = objectives;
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
            if (_objectives == null || _objectives.StateVersion == _lastVersion)
            {
                return;
            }

            _lastVersion = _objectives.StateVersion;
            Apply(_objectives.CaptureSnapshot());
        }

        private void Apply(ObjectiveFeedSnapshot snapshot)
        {
            for (int i = 0; i < _rows.Length; i++)
            {
                bool visible = i < snapshot.Rows.Length;
                _rows[i].Root.gameObject.SetActive(visible);
                if (!visible)
                {
                    continue;
                }

                ObjectiveFeedRow row = snapshot.Rows[i];
                _rows[i].Panel.color = row.IsCompleted ? new Color(0.06f, 0.19f, 0.12f, 0.94f) : UiTheme.Panel;
                _rows[i].Accent.color = row.IsCompleted ? (Color)UiTheme.Success : row.IsAvailable ? (Color)UiTheme.Focus : (Color)UiTheme.Locked;
                _rows[i].Title.text = row.Title;
                _rows[i].Title.color = row.IsAvailable || row.IsCompleted ? UiTheme.TextPrimary : UiTheme.TextMuted;
                _rows[i].Description.text = row.Description;
                _rows[i].Progress.text = row.ProgressText;
                _rows[i].Progress.gameObject.SetActive(!string.IsNullOrWhiteSpace(row.ProgressText));
            }
        }

        private static ObjectiveRow CreateRow(RectTransform parent, int index)
        {
            RectTransform root = UiFactory.CreateRect("Objective " + index, parent, new Vector2(0.0f, 1.0f), new Vector2(1.0f, 1.0f), new Vector2(1.0f, 1.0f), new Vector2(0.0f, 56.0f), new Vector2(0.0f, -index * 62.0f));
            Image panel = UiFactory.CreateImage("Panel", root, UiTheme.Panel);
            StretchFill(panel.rectTransform);
            Image accent = UiFactory.CreateImage("Accent", root, UiTheme.Focus);
            accent.rectTransform.anchorMin = new Vector2(0.0f, 0.0f);
            accent.rectTransform.anchorMax = new Vector2(0.0f, 1.0f);
            accent.rectTransform.pivot = new Vector2(0.0f, 0.5f);
            accent.rectTransform.sizeDelta = new Vector2(5.0f, 0.0f);
            accent.rectTransform.anchoredPosition = Vector2.zero;

            Text title = UiFactory.CreateText("Title", root, string.Empty, 16, UiTheme.TextPrimary, TextAnchor.MiddleLeft, FontStyle.Bold);
            title.rectTransform.anchorMin = new Vector2(0.0f, 0.52f);
            title.rectTransform.anchorMax = new Vector2(0.72f, 1.0f);
            title.rectTransform.offsetMin = new Vector2(14.0f, 0.0f);
            title.rectTransform.offsetMax = new Vector2(0.0f, -2.0f);

            Text description = UiFactory.CreateText("Description", root, string.Empty, 13, UiTheme.TextMuted, TextAnchor.MiddleLeft);
            description.rectTransform.anchorMin = new Vector2(0.0f, 0.0f);
            description.rectTransform.anchorMax = new Vector2(1.0f, 0.56f);
            description.rectTransform.offsetMin = new Vector2(14.0f, 2.0f);
            description.rectTransform.offsetMax = new Vector2(-10.0f, 0.0f);
            description.horizontalOverflow = HorizontalWrapMode.Wrap;

            Text progress = UiFactory.CreateText("Progress", root, string.Empty, 13, UiTheme.Brass, TextAnchor.MiddleRight, FontStyle.Bold);
            progress.rectTransform.anchorMin = new Vector2(0.70f, 0.52f);
            progress.rectTransform.anchorMax = new Vector2(1.0f, 1.0f);
            progress.rectTransform.offsetMin = new Vector2(0.0f, 0.0f);
            progress.rectTransform.offsetMax = new Vector2(-10.0f, -2.0f);
            root.gameObject.SetActive(false);
            return new ObjectiveRow(root, panel, accent, title, description, progress);
        }

        private static void StretchFill(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private sealed class ObjectiveRow
        {
            public ObjectiveRow(RectTransform root, Image panel, Image accent, Text title, Text description, Text progress)
            {
                Root = root;
                Panel = panel;
                Accent = accent;
                Title = title;
                Description = description;
                Progress = progress;
            }

            public RectTransform Root { get; }

            public Image Panel { get; }

            public Image Accent { get; }

            public Text Title { get; }

            public Text Description { get; }

            public Text Progress { get; }
        }
    }
}
