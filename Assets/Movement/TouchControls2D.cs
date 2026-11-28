using UnityEngine;

namespace OttMoonrise.Movement
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Canvas))]
    public sealed class TouchControls2D : MonoBehaviour
    {
        [SerializeField] private RectTransform safeArea;
        [SerializeField] private bool showInEditor = true;

        private Rect lastSafeArea;
        private Vector2Int lastScreenSize;

        private void Awake()
        {
            if (!Application.isMobilePlatform && !(Application.isEditor && showInEditor))
                gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            var screenSize = new Vector2Int(Screen.width, Screen.height);
            Rect screenSafeArea = Screen.safeArea;
            if (screenSize.x <= 0 || screenSize.y <= 0 || screenSafeArea.width <= 0f || screenSafeArea.height <= 0f
                || (screenSize == lastScreenSize && screenSafeArea == lastSafeArea))
                return;

            lastScreenSize = screenSize;
            lastSafeArea = screenSafeArea;
            safeArea.anchorMin = new Vector2(screenSafeArea.xMin / screenSize.x, screenSafeArea.yMin / screenSize.y);
            safeArea.anchorMax = new Vector2(screenSafeArea.xMax / screenSize.x, screenSafeArea.yMax / screenSize.y);
            safeArea.offsetMin = safeArea.offsetMax = Vector2.zero;
        }
    }
}
