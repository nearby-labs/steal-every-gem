#nullable enable

using UnityEngine;
using UnityEngine.UI;

namespace StealEveryGem.UI
{
    /// <summary>
    /// Screen-space projection of ephemeral world-space extraction counts. The view pools text objects and reuses the
    /// last immutable state snapshot, so camera movement does not allocate.
    /// </summary>
    public sealed class FloatingGemTextView : MonoBehaviour
    {
        private const int PoolSize = 8;

        private FloatingGemTextService? _floating;
        private IUiSettingsService? _settings;
        private int _lastVersion = -1;
        private int _lastSettingsVersion = -1;
        private bool _reducedMotion;
        private FloatingGemTextSnapshot _snapshot = FloatingGemTextSnapshot.Empty;
        private RectTransform? _root;
        private Text[] _texts = new Text[0];

        public void Build(Transform parent)
        {
            _root = UiFactory.Stretch("Floating Gem Text", parent);
            _texts = new Text[PoolSize];
            for (int i = 0; i < PoolSize; i++)
            {
                Text text = UiFactory.CreateText("Popup " + i, _root, string.Empty, 22, UiTheme.Success, TextAnchor.MiddleCenter, FontStyle.Bold);
                text.rectTransform.sizeDelta = new Vector2(130.0f, 34.0f);
                text.gameObject.SetActive(false);
                _texts[i] = text;
            }

            gameObject.SetActive(false);
        }

        public void Bind(FloatingGemTextService floating, IUiSettingsService settings)
        {
            _floating = floating;
            _settings = settings;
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
            if (_floating == null || _settings == null || _root == null)
            {
                return;
            }

            if (_floating.StateVersion != _lastVersion)
            {
                _lastVersion = _floating.StateVersion;
                _snapshot = _floating.CaptureSnapshot();
            }

            if (_settings.Version != _lastSettingsVersion)
            {
                _lastSettingsVersion = _settings.Version;
                _reducedMotion = _settings.Current.ReducedMotion;
            }

            Apply(_reducedMotion);
        }

        private void Apply(bool reducedMotion)
        {
            Camera? camera = Camera.main;
            for (int i = 0; i < _texts.Length; i++)
            {
                Text text = _texts[i];
                bool visible = camera != null && i < _snapshot.Items.Length;
                if (!visible)
                {
                    text.gameObject.SetActive(false);
                    continue;
                }

                FloatingGemTextItem item = _snapshot.Items[i];
                Vector3 world = item.WorldPosition;
                if (!reducedMotion)
                {
                    world += new Vector3(item.HorizontalJitter, item.NormalizedAge * 0.85f, 0.0f);
                }

                Vector3 screen = camera!.WorldToScreenPoint(world);
                if (screen.z <= 0.0f)
                {
                    text.gameObject.SetActive(false);
                    continue;
                }

                Vector2 local;
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, screen, null, out local))
                {
                    text.gameObject.SetActive(false);
                    continue;
                }

                text.gameObject.SetActive(true);
                text.text = "+" + item.Count.ToString("N0");
                text.rectTransform.anchoredPosition = local;
                float alpha = 1.0f - Mathf.Clamp01((item.NormalizedAge - 0.62f) / 0.38f);
                Color color = UiTheme.Success;
                color.a = alpha;
                text.color = color;
            }
        }
    }
}
