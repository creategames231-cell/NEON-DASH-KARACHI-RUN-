using UnityEngine;

namespace NeonDash
{
    /// <summary>Exhaust smoke behind everything with an engine, dust from wheels and feet, and specks that float in the sun. Nothing is made while the game runs: three particle systems do it all.</summary>
    [DefaultExecutionOrder(20)]
    public sealed class StreetAir : MonoBehaviour
    {
        [SerializeField] RunnerMotor motor;
        [SerializeField] GameFlow flow;
        [SerializeField] ObstacleField obstacles;
        [SerializeField] WeatherDirector weather;
        [SerializeField] ParticleSystem smoke, dust, specks;
        [SerializeField, Tooltip("Metres ahead up to which traffic smokes.")] float reach = 55f;

        public int Puffs => smoke.particleCount;
        public int Dust => dust.particleCount;
        VerticalPhase phase; float stepIn, speckIn;

        void OnEnable() => flow.Restarted += Clear;
        void OnDisable() => flow.Restarted -= Clear;
        void Clear() { smoke.Clear(); dust.Clear(); specks.Clear(); }

        // The systems hang on a point of the track, not of the world: when the world's origin is moved, the smoke comes along.
        float Track(float worldZ) => worldZ - transform.position.z;

        void LateUpdate()
        {
            transform.position = new Vector3(0f, 0f, motor.transform.position.z - motor.Distance);
            float dt = Time.deltaTime; if (dt <= 0f) return;
            var w = weather.Current; bool dry = w != Weather.Rain; float much = GraphicsLevel.Current == 0 ? 0.45f : 1f;
            foreach (var v in obstacles.Traffic)
            {
                if (v.gap > reach || v.gap < -6f) continue;
                bool bus = v.type.halfLength > 2f, bike = v.type.halfWidth < 0.5f; Vector3 back = -v.t.forward, side = v.t.right;
                if (Happens((bus ? 24f : bike ? 12f : 20f) * much * dt)) Smoke(v, back, side, bus, bike, w == Weather.Cold);
                if (dry && Mathf.Abs(v.speed) > 3f && Happens((bus ? 11f : 6f) * much * dt)) WheelDust(v, back, side, w == Weather.Hot);
            }
            if (flow.State == GameState.Running && dry) Feet(dt, w == Weather.Hot);
            if (dry && w != Weather.Cold && flow.State != GameState.GameOver && (speckIn -= dt) <= 0f) { speckIn = 0.09f / much; Speck(); }
            phase = motor.Vertical.Phase;
        }

        static bool Happens(float chance) => Random.value < chance;

        void Smoke(ObstacleField.Vehicle v, Vector3 back, Vector3 side, bool bus, bool bike, bool cold)
        {
            Vector3 at = v.t.position + back * (v.type.halfLength + 0.05f) + side * (bus ? -1f : bike ? 0.25f : 0.6f) + Vector3.up * (bus ? 0.42f : 0.34f); at.z = Track(at.z);
            float grey = bus ? Random.Range(0.16f, 0.28f) : Random.Range(0.86f, 0.95f);
            var e = new ParticleSystem.EmitParams
            {
                position = at, velocity = back * Random.Range(0.7f, 1.5f) + Vector3.forward * (v.speed * 0.22f) + new Vector3(Random.Range(-0.7f, 0.9f), Random.Range(0.45f, 1.1f), 0f),
                startLifetime = Random.Range(1.2f, 2.1f) * (bus ? 1.25f : 1f), startSize = Random.Range(1.3f, 1.9f) * (bus ? 1.6f : bike ? 0.7f : 1f),
                startColor = new Color(grey, grey, grey * (bus ? 1f : 1.07f), (bus ? 0.85f : 0.62f) * (cold ? 1.35f : 1f)), rotation = Random.Range(0f, 360f), angularVelocity = Random.Range(-40f, 40f)
            };
            smoke.Emit(e, 1);
        }

        void WheelDust(ObstacleField.Vehicle v, Vector3 back, Vector3 side, bool hot)
        {
            Vector3 at = v.t.position + back * v.type.halfLength + side * (Random.value < 0.5f ? -0.75f : 0.75f) * v.type.halfWidth; at.y = 0.12f; at.z = Track(at.z);
            Puff(at, back * 0.6f + new Vector3(Random.Range(-0.4f, 0.4f), 0.28f, v.speed * 0.12f), Random.Range(0.7f, 1.2f), Random.Range(1.5f, 2.3f), hot ? 0.50f : 0.36f);
        }

        void Feet(float dt, bool hot)
        {
            var now = motor.Vertical.Phase; Vector3 me = motor.transform.position; var at = new Vector3(me.x, 0.06f, Track(me.z)); float a = hot ? 0.62f : 0.48f;
            if (now == VerticalPhase.Ground && phase == VerticalPhase.Air) for (int i = 0; i < 9; i++) { float r = i / 9f * 6.283f; Puff(at, new Vector3(Mathf.Cos(r) * 1.5f, 0.3f, Mathf.Sin(r) * 0.9f + motor.Speed * 0.3f), 0.75f, Random.Range(1.0f, 1.5f), a * 1.3f); }
            if (now == VerticalPhase.Slide) { if (Happens(34f * dt)) Puff(at + new Vector3(Random.Range(-0.2f, 0.2f), 0f, -0.1f), new Vector3(Random.Range(-0.8f, 0.8f), 0.45f, motor.Speed * 0.35f), 0.8f, Random.Range(1.1f, 1.6f), a * 1.3f); return; }
            if (now != VerticalPhase.Ground || motor.Speed < 3f || (stepIn -= dt) > 0f) return;
            stepIn = Mathf.Lerp(0.33f, 0.235f, Mathf.InverseLerp(motor.Config.startSpeed, motor.Config.maxSpeed, motor.Speed));
            for (int i = 0; i < 2; i++) Puff(at + new Vector3(Random.Range(-0.12f, 0.12f), 0f, -0.2f), new Vector3(Random.Range(-0.3f, 0.3f), 0.3f, motor.Speed * 0.12f), 0.6f, Random.Range(0.65f, 1.0f), a);
        }

        void Puff(Vector3 at, Vector3 velocity, float life, float size, float alpha) =>
            dust.Emit(new ParticleSystem.EmitParams { position = at, velocity = velocity, startLifetime = life, startSize = size, startColor = new Color(0.96f, 0.86f, 0.70f, alpha), rotation = Random.Range(0f, 360f), angularVelocity = Random.Range(-60f, 60f) }, 1);

        void Speck() => specks.Emit(new ParticleSystem.EmitParams
        {
            position = new Vector3(Random.Range(-5f, 5f), Random.Range(0.4f, 4f), motor.Distance + Random.Range(5f, 13f) + motor.Speed * 0.6f), velocity = new Vector3(Random.Range(-0.25f, 0.35f), Random.Range(-0.08f, 0.14f), Random.Range(-0.2f, 0.2f)),
            startLifetime = Random.Range(2f, 3.5f), startSize = Random.Range(0.018f, 0.045f), startColor = new Color(1f, 0.93f, 0.78f, Random.Range(0.35f, 0.8f))
        }, 1);
    }
}
