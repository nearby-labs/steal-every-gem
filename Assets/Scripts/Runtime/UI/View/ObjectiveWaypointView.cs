#nullable enable

using UnityEngine;
using UnityEngine.UI;

namespace StealEveryGem.UI
{
    /// <summary>
    /// Minimal objective waypoint marker. The world/player lane supplies positions through IWaypointPresentationSource;
    /// this view clamps off-screen targets to the display edge and never invents world locations.
    /// </summary>
    public sealed class ObjectiveWaypointView : MonoBehaviour
    {
        private ObjectiveFeedService? _objectives;
        private IWaypointPresentationSource? _waypoints;
        private int _lastObjectiveVersion = -1;
        private ObjectiveFeedSnapshot _snapshot = ObjectiveFeedSnapshot.Empty;
        private RectTransform? _root;
        private RectTransform? _marker;
        private Image? _diamond;
        private Text? _label;
        private string _activeWaypointId = string.Empty;

        public void Build(Transform parent)
        {
            _root = UiFactory.Stretch("Objective Waypoint", parent);
            _marker = UiFactory.CreateRect("Marker", _root);
            _marker.sizeDelta = new Vector2(120.0f, 48.0f);
            _diamond = UiFactory.CreateImage("Diamond", _marker, UiTheme.Focus);
            _diamond.rectTransform.anchorMin = new Vector2(0.5f, 1.0f);
            _diamond.rectTransform.anchorMax = new Vector2(0.5f, 1.0f);
            _diamond.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _diamond.rectTransform.sizeDelta = new Vector2(16.0f, 16.0f);
            _diamond.rectTransform.anchoredPosition = new Vector2(0.0f, -8.0f);
            _diamond.rectTransform.localRotation = Quaternion.Euler(0.0f, 0.0f, 45.0f);
            _label = UiFactory.CreateText("Label", _marker, string.Empty, 13, UiTheme.TextPrimary, TextAnchor.MiddleCenter, FontStyle.Bold);
            _label.rectTransform.anchorMin = new Vector2(0.0f, 0.0f);
            _label.rectTransform.anchorMax = new Vector2(1.0f, 0.55f);
            _label.rectTransform.offsetMin = Vector2.zero;
            _label.rectTransform.offsetMax = Vector2.zero;
            _marker.gameObject.SetActive(false);
            gameObject.SetActive(false);
        }

        public void Bind(ObjectiveFeedService objectives, IWaypointPresentationSource? waypoints)
        {
            _objectives = objectives;
            _waypoints = waypoints;
            _lastObjectiveVersion = -1;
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
            if (_objectives == null || _root == null || _marker == null || _label == null || _diamond == null)
            {
                return;
            }

            if (_objectives.StateVersion != _lastObjectiveVersion)
            {
                _lastObjectiveVersion = _objectives.StateVersion;
                _snapshot = _objectives.CaptureSnapshot();
                _activeWaypointId = FirstWaypointId(_snapshot);
            }

            Apply();
        }

        private void Apply()
        {
            if (_waypoints == null || string.IsNullOrWhiteSpace(_activeWaypointId) || Camera.main == null || _marker == null || _label == null || _root == null)
            {
                if (_marker != null)
                {
                    _marker.gameObject.SetActive(false);
                }

                return;
            }

            Vector3 world;
            string label;
            if (!_waypoints.TryGetWaypoint(_activeWaypointId, out world, out label))
            {
                _marker.gameObject.SetActive(false);
                return;
            }

            Camera camera = Camera.main;
            Vector3 screen = camera.WorldToScreenPoint(world);
            bool behind = screen.z < 0.0f;
            if (behind)
            {
                screen.x = Screen.width - screen.x;
                screen.y = Screen.height - screen.y;
                screen.z = Mathf.Abs(screen.z);
            }

            float margin = 42.0f;
            bool offscreen = behind || screen.x < margin || screen.x > Screen.width - margin || screen.y < margin || screen.y > Screen.height - margin;
            screen.x = Mathf.Clamp(screen.x, margin, Screen.width - margin);
            screen.y = Mathf.Clamp(screen.y, margin, Screen.height - margin);

            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, screen, null, out local))
            {
                _marker.gameObject.SetActive(false);
                return;
            }

            _marker.gameObject.SetActive(true);
            _marker.anchoredPosition = local;
            _label.text = string.IsNullOrWhiteSpace(label) ? "OBJECTIVE" : label.ToUpperInvariant();
            _label.color = offscreen ? UiTheme.Brass : UiTheme.TextPrimary;
            if (_diamond != null)
            {
                _diamond.color = offscreen ? UiTheme.Brass : UiTheme.Focus;
                if (offscreen)
                {
                    Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                    Vector2 direction = new Vector2(screen.x, screen.y) - center;
                    float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90.0f;
                    _diamond.rectTransform.localRotation = Quaternion.Euler(0.0f, 0.0f, angle + 45.0f);
                }
                else
                {
                    _diamond.rectTransform.localRotation = Quaternion.Euler(0.0f, 0.0f, 45.0f);
                }
            }
        }

        private static string FirstWaypointId(ObjectiveFeedSnapshot snapshot)
        {
            for (int i = 0; i < snapshot.Rows.Length; i++)
            {
                if (!string.IsNullOrWhiteSpace(snapshot.Rows[i].WaypointId) && snapshot.Rows[i].IsAvailable)
                {
                    return snapshot.Rows[i].WaypointId;
                }
            }

            return string.Empty;
        }
    }
}
