using UnityEngine;

namespace NeonDash
{
    /// <summary>Lets the clouds drift, and tells the shaders how far the street has moved so their shadows stay where they are.</summary>
    [DefaultExecutionOrder(55)]
    public sealed class Atmosphere : MonoBehaviour
    {
        static readonly int Tex = Shader.PropertyToID("_NDCloudTex"), Cloud = Shader.PropertyToID("_NDCloud"), Travel = Shader.PropertyToID("_NDTravel"), Steps = Shader.PropertyToID("_NDCloudSteps");
        [SerializeField] RunnerMotor motor;
        [SerializeField] WeatherView view;
        [SerializeField] Texture2D noise;
        [SerializeField, Tooltip("Share of the cloud pattern per second. The wind comes in from the sea.")] Vector2 wind = new Vector2(0.0011f, 0.0016f);
        Vector2 drift;

        void OnEnable() { Shader.SetGlobalTexture(Tex, noise); drift = new Vector2(Random.value, Random.value); }
        void OnDisable() => Shader.SetGlobalVector(Cloud, Vector4.zero);

        void LateUpdate()
        {
            drift += wind * Time.deltaTime; drift.x = Mathf.Repeat(drift.x, 1f); drift.y = Mathf.Repeat(drift.y, 1f);
            Shader.SetGlobalVector(Cloud, new Vector4(view.Cover, view.CloudShadow, drift.x, drift.y));
            Shader.SetGlobalFloat(Travel, Mathf.Repeat(motor.Distance - motor.transform.position.z, 260f));
            Shader.SetGlobalFloat(Steps, GraphicsLevel.Current == 2 ? 10f : GraphicsLevel.Current == 1 ? 6f : 4f);
        }
    }
}
