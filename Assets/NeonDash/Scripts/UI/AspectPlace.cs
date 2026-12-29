using UnityEngine;

namespace NeonDash
{
    /// <summary>One place on wide screens, another on tall phones.</summary>
    public sealed class AspectPlace : MonoBehaviour
    {
        [System.Serializable] public struct Place { public Vector2 anchor, position; public float scale; }
        public Place wide, tall;
        int shown = -1;

        void OnEnable() { shown = -1; Update(); }
        void Update()
        {
            int now = Screen.width >= Screen.height ? 1 : 0;
            if (now == shown) return;
            shown = now; var p = now == 1 ? wide : tall; var r = (RectTransform)transform;
            if (p.scale <= 0f) return;
            r.anchorMin = r.anchorMax = r.pivot = p.anchor; r.anchoredPosition = p.position; r.localScale = Vector3.one * p.scale;
        }
    }
}
