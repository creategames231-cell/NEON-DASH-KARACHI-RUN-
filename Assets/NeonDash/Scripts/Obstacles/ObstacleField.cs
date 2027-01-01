using System.Collections.Generic;
using UnityEngine;

namespace NeonDash
{
    /// <summary>How the runner got past something in or beside his lane: over it, under it, or out of its way at the last moment.</summary>
    public enum PassKind { Over, Under, Barely }

    /// <summary>Places planned obstacles from pools, drives the moving ones, and reports a crash. No physics engine involved.</summary>
    [DefaultExecutionOrder(0)]
    public sealed class ObstacleField : MonoBehaviour
    {
        [SerializeField] ObstacleSet set;
        [SerializeField] RunnerMotor runner;
        [SerializeField] GameFlow flow;
        [SerializeField, Tooltip("Optional: receives the coins and power-ups planned around the obstacles.")] PickupField pickups;
        [SerializeField, Tooltip("0 gives different obstacles every run.")] int seed;
        [SerializeField, Tooltip("Runner's half width. Smaller than he looks, so near misses count as misses.")] float runnerHalfWidth = 0.24f, runnerHalfLength = 0.2f, forgiveness = 0.12f;

        struct Live { public ObstacleSpawn spawn; public Transform t; public int pool; public float lastGap, risk; public bool passed, told; }

        readonly List<Live> live = new List<Live>();
        readonly List<ObstacleSpawn> row = new List<ObstacleSpawn>();
        readonly Queue<ObstacleSpawn> waiting = new Queue<ObstacleSpawn>();
        readonly List<Stack<Transform>> pools = new List<Stack<Transform>>();
        readonly List<GameObject> prefabs = new List<GameObject>();
        int[] firstPool;
        ObstaclePlanner planner;
        PickupPlanner pickupPlanner;
        readonly List<PickupSpawn> found = new List<PickupSpawn>();
        struct Flying { public Vector3 home; public Transform t, officer; public int pool; public Vector3 velocity, spin; public float left, aside; }
        readonly List<Flying> flying = new List<Flying>();

        /// <summary>Asked when the runner touches something. True: it is knocked away and the run goes on.</summary>
        public System.Func<bool> Absorb { get; set; }
        /// <summary>Asked after that, when nothing protected him. True: he only stumbles, the thing is knocked away as well.</summary>
        public System.Func<bool> Stumble { get; set; }
        public event System.Action<Vector3> Knocked;
        /// <summary>An announced event comes near enough to be noticed.</summary>
        public event System.Action<StreetEvent, Transform> Happens;
        /// <summary>The next announced event: where it is, how far, and the lane in which he will meet it. Null when there is none.</summary>
        public Transform EventAhead { get; private set; }
        public float EventGap { get; private set; }
        public int EventLane { get; private set; }
        public float EventTop { get; private set; }
        /// <summary>He got past something that was in his way.</summary>
        public event System.Action<PassKind, ObstacleType> Passed;
        [Tooltip("Out of the way this many seconds before a hit counts as a near miss."), SerializeField] float closeCall = 0.3f;
        /// <summary>The closest rickshaw driving on this side, for its engine sound. Null when there is none.</summary>
        public Transform NearestMoving { get; private set; }

        /// <summary>Everything with an engine that is on the road now. speed: metres a second along the street, away from the runner when positive, 0 while a bus stands. Filled anew each frame.</summary>
        public struct Vehicle { public Transform t; public ObstacleType type; public float gap, speed; }
        public List<Vehicle> Traffic { get; } = new List<Vehicle>(16);

        public int LiveCount => live.Count;
        public int Created { get; private set; }
        /// <summary>Name of the obstacle that ended the run.</summary>
        public string HitBy { get; private set; }
        /// <summary>He ran into a police naka.</summary>
        public bool Arrested { get; private set; }
        /// <summary>More traffic: Karachi's busy hours.</summary>
        public bool Rush { get; private set; }
        public ObstacleSet Set => set;
        public bool Invulnerable { get; set; }

        void Awake()
        {
            firstPool = new int[set.types.Length];
            for (int i = 0; i < set.types.Length; i++)
            {
                firstPool[i] = pools.Count;
                foreach (var v in set.types[i].variants)
                {
                    prefabs.Add(v); pools.Add(new Stack<Transform>());
                    for (int n = 0; n < 3; n++) pools[pools.Count - 1].Push(Create(pools.Count - 1));
                }
            }
            Begin();
        }

        void OnEnable() => flow.Restarted += Begin;
        void OnDisable() => flow.Restarted -= Begin;

        void Begin()
        {
            foreach (var o in live) Release(o);
            foreach (var f in flying) Rest(f);
            live.Clear(); flying.Clear(); waiting.Clear(); HitBy = null; Arrested = false; Rush = WeatherRules.RushHour(System.DateTime.UtcNow);
            int s = seed != 0 ? seed : System.Environment.TickCount;
            planner = new ObstaclePlanner(set, s, Rush); pickupPlanner = new PickupPlanner(set, runner.Config, s + 1);
        }

        void Update()
        {
            float d = runner.Distance, z = runner.transform.position.z;
            while (planner.Cursor < d + set.visibleRange)
            {
                float speed = runner.Config.SpeedAt(planner.Cursor), before = planner.Cursor;
                planner.NextRow(speed, row);
                float start = planner.Cursor;
                foreach (var s in row) { waiting.Enqueue(s); start = Mathf.Min(start, s.at - set.types[s.type].halfLength); }
                if (pickups != null) { pickupPlanner.AfterRow(planner, row, start, speed, found); pickups.Add(found); }
            }
            while (waiting.Count > 0 && waiting.Peek().at < d + set.visibleRange) Show(waiting.Dequeue(), d);

            float feet = runner.Vertical.Y, head = runner.Top, x = runner.Lanes.X, width = runner.Config.laneWidth;
            MoveFlying(z, d);
            Traffic.Clear(); NearestMoving = null; EventAhead = null; EventGap = float.MaxValue; float nearest = 60f;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                var o = live[i];
                var type = set.types[o.spawn.type];
                float gap = o.spawn.TrackAt(d) - d, ox = o.spawn.LaneAt(d) * width;
                if (gap < -14f) { Release(o); live.RemoveAt(i); continue; }
                bool walks = o.spawn.motion == Motions.Walking, moving = o.spawn.motion != Motions.Parked && !walks && flow.State != GameState.GameOver;
                float turn = o.spawn.motion == Motions.Crossing ? (o.spawn.LaneAt(d + 0.5f) * width - ox) * 55f : 0f;
                o.t.SetPositionAndRotation(new Vector3(ox, moving ? Mathf.Abs(Mathf.Sin(Time.time * 31f + i)) * 0.012f : 0f, z + gap),
                    Quaternion.Euler(0f, walks ? -90f * o.spawn.fromLane : o.spawn.drift > 0f ? 180f - turn : turn, moving ? Mathf.Sin(Time.time * 23f + i) * 0.35f - turn * 0.12f : 0f));

                if (type.happening != StreetEvent.None)
                {
                    float to = o.spawn.at - d; if (to > 0f && to < EventGap) { EventGap = to; EventAhead = o.t; EventLane = o.spawn.lane; EventTop = type.top; }
                    if (!o.told && to < Mathf.Max(38f, runner.Speed * 3.2f) && flow.State == GameState.Running) { o.told = true; Happens?.Invoke(type.happening, o.t); }
                }
                if (moving && type.happening != StreetEvent.Cart) { bool stands = o.spawn.motion == Motions.Stopping && o.spawn.at - d <= o.spawn.crossEnd; Traffic.Add(new Vehicle { t = o.t, type = type, gap = gap, speed = stands ? 0f : -o.spawn.drift * runner.Speed }); }
                if (moving && Mathf.Abs(gap) < nearest) { nearest = Mathf.Abs(gap); NearestMoving = o.t; }

                // Swept along the track, so a slow frame cannot jump over a thin obstacle.
                float reach = type.halfLength + runnerHalfLength, near = Mathf.Min(gap, o.lastGap), far = Mathf.Max(gap, o.lastGap);
                o.lastGap = gap; bool inWay = Mathf.Abs(ox - x) < type.halfWidth + runnerHalfWidth; if (inWay && gap > reach) o.risk = gap - reach;       // metres left when he was last heading straight for it
                bool past = !o.passed && gap < -reach; if (past) o.passed = true; live[i] = o;
                if (past && flow.State == GameState.Running && runner.Vertical.Phase != VerticalPhase.Fly)
                {
                    if (inWay && type.pass != PassBy.Dodge) Passed?.Invoke(type.pass == PassBy.Jump ? PassKind.Over : PassKind.Under, type);
                    else if (!inWay && o.risk < runner.Speed * (1f + Mathf.Abs(o.spawn.drift)) * closeCall) Passed?.Invoke(PassKind.Barely, type);
                }
                if (flow.State != GameState.Running || Invulnerable) continue;
                if (near < reach && far > -reach && Mathf.Abs(ox - x) < type.halfWidth + runnerHalfWidth && feet < type.top - forgiveness && head > type.bottom + forgiveness)
                {
                    if ((Absorb != null && Absorb()) || !type.arrests && Stumbles(type.name))
                    {
                        float side = ox - x >= 0f ? 1f : -1f; if (Mathf.Abs(ox - x) < 0.1f && i % 2 == 0) side = -1f;
                        var officer = o.t.Find("Person"); Vector3 home = officer != null ? officer.localPosition : Vector3.zero; if (officer != null) officer.SetParent(transform, true);      // the barrier or the cart flies, the man stays where he is
                        flying.Add(new Flying { t = o.t, home = home, officer = officer, aside = Mathf.Abs(ox) > 0.5f ? Mathf.Sign(ox) : side, pool = o.pool, left = 1.1f, velocity = new Vector3(side * 7f, 8f, runner.Speed + 9f), spin = new Vector3(260f, 90f * side, -200f * side) });
                        live.RemoveAt(i); Knocked?.Invoke(o.t.position); continue;
                    }
                    HitBy = type.name; Arrested = type.arrests;
                    flow.Crash();
                }
            }
        }

        bool Stumbles(string what) { if (Stumble == null) return false; HitBy = what; return Stumble(); }

        /// <summary>The next police naka. open: its free lane, -1 to 1. gap: metres to it.</summary>
        public bool NakaAhead(out int open, out float gap)
        {
            int shut = 0; gap = float.MaxValue; open = 0; float d = runner.Distance;
            foreach (var o in live) if (set.types[o.spawn.type].arrests && o.spawn.at - d > -0.5f) gap = Mathf.Min(gap, o.spawn.at - d);
            foreach (var o in live) if (set.types[o.spawn.type].arrests && Mathf.Abs(o.spawn.at - d - gap) < 11f) shut |= 1 << (o.spawn.lane + 1);      // both lanes, also when one of them is shut a little further on
            if (shut == 0) return false;
            open = (shut & 1) == 0 ? -1 : (shut & 2) == 0 ? 0 : 1; return true;
        }

        /// <summary>The next parked thing in somebody's way at a point of the road, for the officer. gap: metres to its middle.</summary>
        public bool Next(float at, float across, float halfWidth, out ObstacleType type, out float gap)
        {
            type = null; gap = 30f; float d = runner.Distance, width = runner.Config.laneWidth;
            foreach (var o in live)
            {
                var t = set.types[o.spawn.type]; float to = o.spawn.TrackAt(d) - at;
                if (o.spawn.motion != Motions.Parked || to < -t.halfLength - 0.3f || to >= gap || Mathf.Abs(o.spawn.LaneAt(d) * width - across) > t.halfWidth + halfWidth) continue;
                type = t; gap = to;
            }
            return type != null;
        }

        float lastZ, lastD;
        void MoveFlying(float z, float d)
        {
            float shift = (z - lastZ) - (d - lastD); lastZ = z; lastD = d;      // the world jumps back when the origin is moved
            for (int i = flying.Count - 1; i >= 0; i--)
            {
                var f = flying[i]; float dt = Time.deltaTime;
                if ((f.left -= dt) <= 0f) { Rest(f); flying.RemoveAt(i); continue; }
                if (f.officer != null)      // he leaps out of the way
                {
                    float t = Mathf.Clamp01((1.1f - f.left) / 0.35f), last = Mathf.Clamp01((1.1f - f.left - dt) / 0.35f); var at = f.officer.position; at.x += f.aside * 1.25f * (t - last); at.y = 0.9f * t * (1f - t);
                    if (Mathf.Abs(shift) > 1f) at.z += shift; f.officer.position = at;
                }
                f.velocity += Vector3.down * (20f * dt);
                f.t.position += f.velocity * dt + Vector3.forward * (Mathf.Abs(shift) > 1f ? shift : 0f); f.t.Rotate(f.spin * dt, Space.World);
                flying[i] = f;
            }
        }

        void Rest(Flying f)
        {
            if (f.officer != null) { f.officer.SetParent(f.t, false); f.officer.SetLocalPositionAndRotation(f.home, Quaternion.identity); }
            f.t.gameObject.SetActive(false); pools[f.pool].Push(f.t);
        }

        void Show(ObstacleSpawn s, float distance)
        {
            var type = set.types[s.type];
            int p = firstPool[s.type] + (type.variants.Length > 1 ? Random.Range(0, type.variants.Length) : 0);
            var t = pools[p].Count > 0 ? pools[p].Pop() : Create(p);
            t.gameObject.SetActive(true);
            live.Add(new Live { spawn = s, t = t, pool = p, lastGap = s.TrackAt(distance) - distance, risk = float.MaxValue });
        }

        Transform Create(int pool)
        {
            Created++;
            var go = Instantiate(prefabs[pool], transform);
            go.SetActive(false);
            return go.transform;
        }

        void Release(Live o) { o.t.gameObject.SetActive(false); pools[o.pool].Push(o.t); }
    }
}
