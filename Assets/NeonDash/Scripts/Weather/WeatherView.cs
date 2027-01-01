using System;
using UnityEngine;

namespace NeonDash
{
    /// <summary>Shows the weather: light, sky, haze, wet road, rain and breath. Changes only copies and scene values, never the project's assets.</summary>
    [DefaultExecutionOrder(50)]
    public sealed class WeatherView : MonoBehaviour
    {
        [Serializable] public struct Look
        {
            [Tooltip("Colour of the haze, and of the sky at the horizon.")] public Color haze;
            [Tooltip("Where the haze starts and where nothing can be seen any more.")] public Vector2 reach;
            public Color sunColor; public float sun, shadow;
            [Tooltip("Light from the sky, compared with a clear day.")] public Color ambient;
            [Tooltip("0 blue sky, 1 closed cloud."), Range(0f, 1f)] public float overcast;
            [Range(0f, 1f)] public float wet;
            [Tooltip("Trembling air and mirages on the road."), Range(0f, 1f)] public float heat;
            [Tooltip("Share of the sky in cloud, and how dark their shadows on the street are."), Range(0f, 1f)] public float clouds, cloudShadow;
            [Tooltip("Light the haze throws back when looking towards the sun.")] public Color glow;
            [Tooltip("How much of the far skyline can be seen."), Range(0f, 1f)] public float clear;
        }

        static readonly int Tint = Shader.PropertyToID("_Tint"), Grey = Shader.PropertyToID("_Grey"), Wet = Shader.PropertyToID("_NDWet"), Heat = Shader.PropertyToID("_NDHeat"), Glow = Shader.PropertyToID("_NDGlow"), Clear = Shader.PropertyToID("_Clear");
        [SerializeField] WeatherDirector director;
        [SerializeField] GameFlow flow;
        [SerializeField] RunnerMotor motor;
        [SerializeField] Light sun;
        [SerializeField] ParticleSystem rain, splashes, breath;
        [SerializeField, Tooltip("Water thrown up by his feet in a puddle, and drops of sweat.")] ParticleSystem spray, sweat;
        [SerializeField, Tooltip("In the order of the Weather enum.")] Look[] looks;
        [SerializeField] float changeTime = 1.4f;

        /// <summary>A flash was seen; the thunder follows.</summary>
        public event Action Flashed;
        /// <summary>He stepped into a puddle.</summary>
        public event Action Splashed;
        /// <summary>For the clouds: how many, and how dark below them.</summary>
        public float Cover => now.clouds;
        public float CloudShadow => now.cloudShadow;
        float stepIn;
        Look from, to, now; float t = 1f, flash, nextFlash = 12f; Weather shown = (Weather)(-1); Material sky; Color horizon, ambientSky, ambientSide, ambientGround;

        void Awake()
        {
            sky = new Material(RenderSettings.skybox); RenderSettings.skybox = sky; horizon = looks[0].haze;
            ambientSky = RenderSettings.ambientSkyColor; ambientSide = RenderSettings.ambientEquatorColor; ambientGround = RenderSettings.ambientGroundColor;
        }
        void OnEnable() { director.Changed += Refresh; Refresh(); }
        void OnDisable() { director.Changed -= Refresh; Shader.SetGlobalFloat(Wet, 0f); Shader.SetGlobalVector(Glow, Vector4.zero); Shader.SetGlobalFloat(Heat, 0f); }
        void OnDestroy() => Destroy(sky);

        void Refresh()
        {
            if (director.Current == shown) return;
            bool first = shown < 0; shown = director.Current; from = now; to = looks[(int)shown]; t = first ? 1f : 0f; if (first) Set(to);
            Toggle(rain, shown == Weather.Rain); Toggle(splashes, shown == Weather.Rain); Toggle(breath, shown == Weather.Cold); Toggle(sweat, shown == Weather.Hot); nextFlash = UnityEngine.Random.Range(9f, 16f);
        }
        static void Toggle(ParticleSystem p, bool on) { if (on) p.Play(true); else p.Stop(true, ParticleSystemStopBehavior.StopEmitting); }

        void Update()
        {
            if (t < 1f) { t = Mathf.Min(1f, t + Time.unscaledDeltaTime / changeTime); Set(Mix(from, to, Mathf.SmoothStep(0f, 1f, t))); }
            if (shown != Weather.Rain || Time.deltaTime <= 0f) { if (flash > 0f) { flash = 0f; Set(now); } return; }
            Feet();
            // the faster he runs, the more the rain comes at him
            float lean = Mathf.Lerp(8f, 38f, motor.Speed / 26f); rain.transform.localRotation = Quaternion.Euler(90f + lean, 0f, 0f);
            if ((nextFlash -= Time.deltaTime) <= 0f) { nextFlash = UnityEngine.Random.Range(14f, 30f); flash = 1f; Flashed?.Invoke(); }
            if (flash > 0f) { flash = Mathf.Max(0f, flash - Time.deltaTime * 3.2f); Set(now); }
        }

        void Feet()
        {
            stepIn -= Time.deltaTime; if (stepIn > 0f || flow.State != GameState.Running || motor.Vertical.Phase == VerticalPhase.Air || motor.Vertical.Phase == VerticalPhase.Fly) return;
            var at = motor.transform.position; if (Puddle(at.x, at.z) < 0.45f) return;
            stepIn = 0.2f; spray.transform.position = new Vector3(at.x, 0.05f, at.z + 0.25f); spray.Emit(14); Splashed?.Invoke();
        }

        /// <summary>How deep the puddle is at a place of the road, 0 to 1. The same sum as in Street.shader, which draws them.</summary>
        public static float Puddle(float x, float z)
        {
            const float K = 0.15707963f; x *= K; z *= K;
            return Mathf.Clamp01((Mathf.Sin(x * 6f + 2f * Mathf.Sin(z * 3f)) * Mathf.Sin(z * 5f + 1.7f * Mathf.Sin(x * 9f)) + 0.35f * Mathf.Sin(x * 23f + z * 14f)) * 2.2f - 0.5f);
        }

        void Set(Look l)
        {
            now = l; float f = flash * flash * 0.45f; Color haze = Color.Lerp(l.haze, Color.white, f * 0.5f), lit = l.ambient * (1f + f);
            RenderSettings.fogColor = haze; RenderSettings.fogStartDistance = l.reach.x; RenderSettings.fogEndDistance = l.reach.y;
            RenderSettings.ambientSkyColor = ambientSky * lit; RenderSettings.ambientEquatorColor = ambientSide * lit; RenderSettings.ambientGroundColor = ambientGround * lit;
            sun.color = l.sunColor; sun.intensity = l.sun; sun.shadowStrength = l.shadow;
            // the picture's horizon has the colour of the clear day's haze: this makes it meet the haze of this day
            Color h = horizon.linear; float g = h.r * 0.2126f + h.g * 0.7152f + h.b * 0.0722f; h = Color.Lerp(h, new Color(g, g, g), l.overcast); Color w = haze.linear;
            sky.SetVector(Tint, new Vector4(w.r / h.r, w.g / h.g, w.b / h.b, 1f)); sky.SetFloat(Grey, l.overcast); sky.SetFloat(Clear, l.clear); Color air = l.glow.linear; air.a = 1f - l.overcast; Shader.SetGlobalVector(Glow, air);
            Shader.SetGlobalFloat(Wet, l.wet); Shader.SetGlobalFloat(Heat, l.heat);
        }

        static Look Mix(Look a, Look b, float t) => new Look
        {
            haze = Color.Lerp(a.haze, b.haze, t), reach = Vector2.Lerp(a.reach, b.reach, t), sunColor = Color.Lerp(a.sunColor, b.sunColor, t), sun = Mathf.Lerp(a.sun, b.sun, t), shadow = Mathf.Lerp(a.shadow, b.shadow, t),
            ambient = Color.Lerp(a.ambient, b.ambient, t), overcast = Mathf.Lerp(a.overcast, b.overcast, t), wet = Mathf.Lerp(a.wet, b.wet, t), heat = Mathf.Lerp(a.heat, b.heat, t),
            clouds = Mathf.Lerp(a.clouds, b.clouds, t), cloudShadow = Mathf.Lerp(a.cloudShadow, b.cloudShadow, t), glow = Color.Lerp(a.glow, b.glow, t), clear = Mathf.Lerp(a.clear, b.clear, t)
        };
    }
}
