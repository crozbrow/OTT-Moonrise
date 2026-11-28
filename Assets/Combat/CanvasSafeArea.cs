using UnityEngine;

namespace OttMoonrise.Combat
{
    [RequireComponent(typeof(RectTransform))]
    public sealed class CanvasSafeArea : MonoBehaviour
    {
        private RectTransform panel;
        private Rect lastSafeArea;
        private Vector2Int lastSize;
        private ScreenOrientation previousOrientation;

        private void Awake()
        {
            panel = (RectTransform)transform;
            if (Application.isMobilePlatform)
            {
                previousOrientation = Screen.orientation;
                Screen.orientation = previousOrientation == ScreenOrientation.LandscapeRight
                    ? ScreenOrientation.LandscapeRight : ScreenOrientation.LandscapeLeft;
            }
            LateUpdate();
        }

        private void LateUpdate()
        {
            var size = new Vector2Int(Screen.width, Screen.height);
            Rect area = Screen.safeArea;
            if (size.x <= 0 || size.y <= 0 || area.width <= 0f || area.height <= 0f
                || (size == lastSize && area == lastSafeArea))
                return;
            lastSize = size;
            lastSafeArea = area;
            panel.anchorMin = new Vector2(area.xMin / size.x, area.yMin / size.y);
            panel.anchorMax = new Vector2(area.xMax / size.x, area.yMax / size.y);
            panel.offsetMin = panel.offsetMax = Vector2.zero;
        }

        private void OnDestroy()
        {
            if (Application.isMobilePlatform)
                Screen.orientation = previousOrientation;
        }
    }
}
