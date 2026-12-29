using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeonDash
{
    /// <summary>Coins and power-ups on the road. Coins are drawn in one instanced call, so a hundred of them cost about as much as one.</summary>
    [DefaultExecutionOrder(5)]
    public sealed class PickupField : MonoBehaviour
    {
        const int MaxCoins = 256;
        [SerializeField] RunnerMotor runner;
        [SerializeField] GameFlow flow;
        [SerializeField] RunnerPowers powers;
        [SerializeField] Mesh coinMesh;
        [SerializeField] Material coinMaterial;
        [SerializeField, Tooltip("In the order of the PowerUp enum.")] GameObject[] powerPrefabs;
        [SerializeField] ParticleSystem sparkle;
        [SerializeField] float magnetReach = 13f, magnetPull = 16f;

        struct Coin { public float x, y, at; public bool pulled; }
        struct Item { public PowerUp kind; public float x, y, at; public Transform t; }

        readonly List<Coin> coins = new List<Coin>(MaxCoins);
        readonly List<Item> items = new List<Item>();
        readonly Stack<Transform>[] pool = new Stack<Transform>[PowerTimers.Kinds];
        readonly Matrix4x4[] matrices = new Matrix4x4[MaxCoins];
        float lastDistance;

        /// <summary>Position is in the scene; used for sound and sparkle.</summary>
        public event Action<Vector3> CoinTaken;
        public event Action<PowerUp> PowerTaken;
        public int LiveCoins => coins.Count;
        public int LiveItems => items.Count;

        void Awake()
        {
            for (int i = 0; i < pool.Length; i++) { pool[i] = new Stack<Transform>(); pool[i].Push(Create(i)); }
        }

        void OnEnable() => flow.Restarted += Clear;
        void OnDisable() => flow.Restarted -= Clear;

        Transform Create(int kind) { var go = Instantiate(powerPrefabs[kind], transform); go.SetActive(false); return go.transform; }

        void Clear()
        {
            coins.Clear(); lastDistance = 0f;
            foreach (var i in items) Release(i);
            items.Clear();
        }

        void Release(Item i) { i.t.gameObject.SetActive(false); pool[(int)i.kind].Push(i.t); }

        public void Add(List<PickupSpawn> spawns)
        {
            foreach (var s in spawns)
            {
                float x = s.lane * runner.Config.laneWidth;
                if (s.kind < 0) { if (coins.Count < MaxCoins) coins.Add(new Coin { x = x, y = s.height, at = s.at }); continue; }
                var t = pool[s.kind].Count > 0 ? pool[s.kind].Pop() : Create(s.kind);
                t.gameObject.SetActive(true);
                items.Add(new Item { kind = (PowerUp)s.kind, x = x, y = s.height, at = s.at, t = t });
            }
        }

        /// <summary>A winding line of coins in the air for a flight.</summary>
        public void AddSkyCoins(float from, float until, float height)
        {
            for (float at = from; at < until && coins.Count < MaxCoins; at += 2.1f)
            {
                float wave = Mathf.Sin((at - from) * 0.055f) * 1.45f;
                coins.Add(new Coin { x = Mathf.Clamp(wave, -1f, 1f) * runner.Config.laneWidth, y = height, at = at });
            }
        }

        void Update()
        {
            float d = runner.Distance, z = runner.transform.position.z, dt = Time.deltaTime, before = Mathf.Min(lastDistance, d); lastDistance = d;
            Vector3 me = new Vector3(runner.Lanes.X, runner.Vertical.Y, z);
            float middle = (runner.Vertical.Y + runner.Top) * 0.5f;
            bool playing = flow.State == GameState.Running, magnet = playing && powers.Timers.Has(PowerUp.Magnet);

            for (int i = coins.Count - 1; i >= 0; i--)
            {
                var c = coins[i];
                if (magnet && !c.pulled && c.at - d < magnetReach && c.at - d > -1f) c.pulled = true;
                if (c.pulled && playing)
                {
                    // Flies to the runner faster than he runs, so it always arrives.
                    Vector3 to = new Vector3(me.x - c.x, middle - c.y, d - c.at); float step = (magnetPull + runner.Speed) * dt, far = to.magnitude;
                    if (far <= step + 0.5f) { Take(i, new Vector3(me.x, middle, z)); continue; }
                    to *= step / far; c.x += to.x; c.y += to.y; c.at += to.z; coins[i] = c;
                }
                else if (playing && Touches(c.x, c.y, c.at, before, d, 0.75f)) { Take(i, new Vector3(c.x, c.y, z + c.at - d)); continue; }
                if (c.at < d - 9f) { coins[i] = coins[coins.Count - 1]; coins.RemoveAt(coins.Count - 1); }
            }
            for (int i = items.Count - 1; i >= 0; i--)
            {
                var it = items[i];
                bool taken = playing && Touches(it.x, it.y, it.at, before, d, 0.9f);
                if (taken || it.at < d - 9f)
                {
                    Release(it); items.RemoveAt(i);
                    if (taken) { Sparkle(new Vector3(it.x, it.y, z + it.at - d), 26); powers.Take(it.kind); PowerTaken?.Invoke(it.kind); }
                    continue;
                }
                it.t.SetPositionAndRotation(new Vector3(it.x, it.y + 0.12f * Mathf.Sin(Time.time * 3f), z + it.at - d), Quaternion.Euler(0f, 30f * Mathf.Sin(Time.time * 2.2f), 0f));
            }
            Draw(d, z);
        }

        bool Touches(float x, float y, float at, float before, float now, float reach) =>
            at > before - reach && at < now + reach && Mathf.Abs(x - runner.Lanes.X) < 0.95f && y > runner.Vertical.Y - 0.35f && y < runner.Top + 0.45f;

        void Take(int i, Vector3 at)
        {
            coins[i] = coins[coins.Count - 1]; coins.RemoveAt(coins.Count - 1);
            Sparkle(at, 5); CoinTaken?.Invoke(at);
        }

        void Sparkle(Vector3 at, int count) { sparkle.transform.position = at; sparkle.Emit(count); }

        void Draw(float d, float z)
        {
            int n = coins.Count; if (n == 0) return;
            for (int i = 0; i < n; i++)
            {
                var c = coins[i];
                matrices[i] = Matrix4x4.TRS(new Vector3(c.x, c.y, z + c.at - d), Quaternion.Euler(0f, Time.time * 170f + c.at * 14f, 0f), Vector3.one);
            }
            var p = new RenderParams(coinMaterial) { worldBounds = new Bounds(new Vector3(0f, 2f, z + 60f), new Vector3(20f, 14f, 200f)) };
            Graphics.RenderMeshInstanced(p, coinMesh, 0, matrices, n);
        }
    }
}
