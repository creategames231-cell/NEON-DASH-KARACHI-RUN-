using UnityEngine;

namespace NeonDash
{
    /// <summary>Keeps its children clear of notches and rounded corners.</summary>
    public sealed class SafeArea : MonoBehaviour
    {
        Rect shown;
        void OnEnable() { shown = default; Update(); }
        void Update()
        {
            var s = Screen.safeArea;
            if (s == shown || Screen.width == 0 || Screen.height == 0) return;
            shown = s; var r = (RectTransform)transform;
            r.anchorMin = new Vector2(s.xMin / Screen.width, s.yMin / Screen.height); r.anchorMax = new Vector2(s.xMax / Screen.width, s.yMax / Screen.height);
            r.offsetMin = r.offsetMax = Vector2.zero;
        }
    }
}
