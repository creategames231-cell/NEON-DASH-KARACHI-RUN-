using System.Collections.Generic;
using UnityEngine;

namespace NeonDash
{
    /// <summary>Places planned obstacles from pools, drives the moving ones, and reports a crash. No physics engine involved.</summary>
    [DefaultExecutionOrder(0)]
    public sealed class ObstacleField : MonoBehaviour
    {
        [SerializeField] ObstacleSet set;
        [SerializeField] RunnerMotor runner;
        [SerializeField] GameFlow flow;
        [SerializeField, Tooltip("0 gives different obstacles every run.")] int seed;
        [SerializeField, Tooltip("Runner's half width. Smaller than he looks, so near misses count as misses.")] float runnerHalfWidth = 0.24f, runnerHalfLength = 0.2f, forgiveness = 0.12f;

        struct Live { public ObstacleSpawn spawn; public Transform t; public int pool; public float lastGap; }

        readonly List<Live> live = new List<Live>();
        readonly List<ObstacleSpawn> row = new List<ObstacleSpawn>();
        readonly Queue<ObstacleSpawn> waiting = new Queue<ObstacleSpawn>();
        readonly List<Stack<Transform>> pools = new List<Stack<Transform>>();
        readonly List<GameObject> prefabs = new List<GameObject>();
        int[] firstPool;
        ObstaclePlanner planner;

        public int LiveCount => live.Count;
        public int Created { get; private set; }
        /// <summary>Name of the obstacle that ended the run.</summary>
        public string HitBy { get; private set; }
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
            live.Clear(); waiting.Clear(); HitBy = null;
            planner = new ObstaclePlanner(set, seed != 0 ? seed : System.Environment.TickCount);
        }

        void Update()
        {
            float d = runner.Distance, z = runner.transform.position.z;
            while (planner.Cursor < d + set.visibleRange)
            {
                planner.NextRow(runner.Config.SpeedAt(planner.Cursor), row);
                foreach (var s in row) waiting.Enqueue(s);
            }
            while (waiting.Count > 0 && waiting.Peek().at < d + set.visibleRange) Show(waiting.Dequeue(), d);

            float feet = runner.Vertical.Y, head = runner.Top, x = runner.Lanes.X, width = runner.Config.laneWidth;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                var o = live[i];
                var type = set.types[o.spawn.type];
                float gap = o.spawn.TrackAt(d) - d, ox = o.spawn.LaneAt(d) * width;
                if (gap < -14f) { Release(o); live.RemoveAt(i); continue; }
                bool moving = o.spawn.motion != Motions.Parked && flow.State != GameState.GameOver;
                float turn = o.spawn.motion == Motions.Crossing ? (o.spawn.LaneAt(d + 0.5f) * width - ox) * 55f : 0f;
                o.t.SetPositionAndRotation(new Vector3(ox, moving ? Mathf.Abs(Mathf.Sin(Time.time * 31f + i)) * 0.012f : 0f, z + gap),
                    Quaternion.Euler(0f, o.spawn.drift > 0f ? 180f - turn : turn, moving ? Mathf.Sin(Time.time * 23f + i) * 0.35f - turn * 0.12f : 0f));

                // Swept along the track, so a slow frame cannot jump over a thin obstacle.
                float reach = type.halfLength + runnerHalfLength, near = Mathf.Min(gap, o.lastGap), far = Mathf.Max(gap, o.lastGap);
                o.lastGap = gap; live[i] = o;
                if (flow.State != GameState.Running || Invulnerable) continue;
                if (near < reach && far > -reach && Mathf.Abs(ox - x) < type.halfWidth + runnerHalfWidth && feet < type.top - forgiveness && head > type.bottom + forgiveness)
                {
                    HitBy = type.name;
                    flow.Crash();
                }
            }
        }

        void Show(ObstacleSpawn s, float distance)
        {
            var type = set.types[s.type];
            int p = firstPool[s.type] + (type.variants.Length > 1 ? Random.Range(0, type.variants.Length) : 0);
            var t = pools[p].Count > 0 ? pools[p].Pop() : Create(p);
            t.gameObject.SetActive(true);
            live.Add(new Live { spawn = s, t = t, pool = p, lastGap = s.TrackAt(distance) - distance });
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
