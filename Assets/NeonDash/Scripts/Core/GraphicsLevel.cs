using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace NeonDash
{
    /// <summary>Low, medium and high. Phones start on medium, computers on high.</summary>
    public sealed class GraphicsLevel : MonoBehaviour
    {
        [SerializeField] Camera view;
        [SerializeField] Light sun;
        int shown = -1;

        public static int Current => Save.Data.graphics >= 0 ? Mathf.Clamp(Save.Data.graphics, 0, 2) : Application.isMobilePlatform ? 1 : 2;

        void Awake() => Application.targetFrameRate = Application.isMobilePlatform ? 60 : -1;
        void OnEnable() { Save.Changed += Apply; Apply(); }
        void OnDisable() => Save.Changed -= Apply;

        void Apply()
        {
            int level = Current;
            if (level == shown) return;
            shown = level;
            sun.shadows = level == 0 ? LightShadows.None : level == 1 ? LightShadows.Hard : LightShadows.Soft;
            var camera = view.GetUniversalAdditionalCameraData();
            camera.renderPostProcessing = level > 0;
            camera.antialiasing = level == 2 ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.None;
            if (level == 0) Shader.EnableKeyword("ND_FLAT"); else Shader.DisableKeyword("ND_FLAT");      // street without bumps
#if !UNITY_EDITOR   // in the Editor this would change the project's own asset
            if (UniversalRenderPipeline.asset != null) UniversalRenderPipeline.asset.renderScale = level == 0 ? 0.65f : level == 1 ? 0.85f : 1f;
#endif
        }
    }
}
