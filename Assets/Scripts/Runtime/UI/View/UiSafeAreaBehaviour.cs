#nullable enable

using UnityEngine;

namespace StealEveryGem.UI
{
    /// <summary>
    /// Keeps critical UI inside the device safe area plus a configurable proportional margin.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class UiSafeAreaBehaviour : MonoBehaviour
    {
        [Range(0.0f, 0.1f)] public float additionalMargin01 = 0.01f;

        private RectTransform? _rect;
        private Rect _lastSafeArea;
        private Vector2Int _lastScreenSize;

        private void Awake()
        {
            _rect = (RectTransform)transform;
        }

        private void Update()
        {
            Vector2Int size = new Vector2Int(Screen.width, Screen.height);
            if (_lastSafeArea != Screen.safeArea || _lastScreenSize != size)
            {
                _lastSafeArea = Screen.safeArea;
                _lastScreenSize = size;
                Apply();
            }
        }

        public void ApplyNow()
        {
            _lastSafeArea = Screen.safeArea;
            _lastScreenSize = new Vector2Int(Screen.width, Screen.height);
            Apply();
        }

        private void Apply()
        {
            if (_rect == null || Screen.width <= 0 || Screen.height <= 0)
            {
                return;
            }

            Rect safe = Screen.safeArea;
            float marginX = Screen.width * additionalMargin01;
            float marginY = Screen.height * additionalMargin01;
            float xMin = (safe.xMin + marginX) / Screen.width;
            float yMin = (safe.yMin + marginY) / Screen.height;
            float xMax = (safe.xMax - marginX) / Screen.width;
            float yMax = (safe.yMax - marginY) / Screen.height;
            _rect.anchorMin = new Vector2(Mathf.Clamp01(xMin), Mathf.Clamp01(yMin));
            _rect.anchorMax = new Vector2(Mathf.Clamp01(xMax), Mathf.Clamp01(yMax));
            _rect.offsetMin = Vector2.zero;
            _rect.offsetMax = Vector2.zero;
        }
    }
}
