using System.Collections.Generic;
using UnityEngine;

namespace NeonDash
{
    /// <summary>Endless track from pooled chunks. Nothing is instantiated once the pool has warmed up.</summary>
    [DefaultExecutionOrder(-10)]
    public sealed class TrackStreamer : MonoBehaviour
    {
        [SerializeField] TrackSettings settings;
        [SerializeField] Transform player;
        [SerializeField, Tooltip("Optional: rebuilds the track when a run restarts.")] GameFlow flow;
        [SerializeField, Tooltip("0 picks a new city every run.")] int seed;

        struct Placed { public int kind; public Transform t; }

        readonly Queue<Placed> live = new Queue<Placed>();
        Stack<Transform>[] pool;
        System.Random random;
        float nextZ;
        int lastKind = -1, placed;

        public int LiveCount => live.Count;
        public int Created { get; private set; }
        public int OriginShifts { get; private set; }
        public float FrontZ => nextZ;

        readonly Dictionary<Transform, MeshRenderer> renderers = new Dictionary<Transform, MeshRenderer>();

        void Awake()
        {
            random = seed == 0 ? new System.Random() : new System.Random(seed);
            pool = new Stack<Transform>[settings.chunks.Length];
            for (int i = 0; i < pool.Length; i++) pool[i] = new Stack<Transform>();
            // Chunks never repeat back to back, so half the live count per kind covers every case.
            int perKind = (settings.chunksAhead + settings.chunksBehind + 3) / 2;
            for (int i = 0; i < pool.Length; i++)
                for (int n = 0; n < perKind; n++) pool[i].Push(Create(i));
            Begin();
        }

        void OnEnable() { if (flow != null) flow.Restarted += Restart; }
        void OnDisable() { if (flow != null) flow.Restarted -= Restart; }

        void Restart()
        {
            while (live.Count > 0) Release(live.Dequeue());
            player.position = Vector3.zero;
            Begin();
        }

        void Begin()
        {
            nextZ = -settings.chunksBehind * settings.chunkLength;
            lastKind = -1; placed = 0;
            Fill();
        }

        void Update()
        {
            float shift = settings.originShiftChunks * settings.chunkLength;
            if (player.position.z >= shift) ShiftOrigin(shift);
            float keepFrom = player.position.z - settings.chunksBehind * settings.chunkLength;
            while (live.Count > 0 && live.Peek().t.position.z + settings.chunkLength < keepFrom) Release(live.Dequeue());
            Fill();
            Detail();
        }

        /// <summary>Streets further away are drawn with fewer triangles.</summary>
        void Detail()
        {
            if (settings.detailUntil.Length == 0) return;
            float reach = GraphicsLevel.Current == 2 ? 1f : GraphicsLevel.Current == 1 ? 0.75f : 0.5f;
            foreach (var p in live)
            {
                float ahead = p.t.position.z - player.position.z; short level = 0;
                foreach (float until in settings.detailUntil) if (ahead > until * reach) level++;
                var r = renderers[p.t]; if (r != null && r.forceMeshLod != level) r.forceMeshLod = level;
            }
        }

        void Fill()
        {
            float until = player.position.z + settings.chunksAhead * settings.chunkLength;
            while (nextZ < until)
            {
                int kind = random.Next(settings.chunks.Length);
                if (kind == lastKind && settings.chunks.Length > 1) kind = (kind + 1) % settings.chunks.Length;
                if (placed < settings.opening.Length) kind = settings.opening[placed];
                placed++;
                lastKind = kind;
                Transform t = pool[kind].Count > 0 ? pool[kind].Pop() : Create(kind);
                t.position = new Vector3(0f, 0f, nextZ);
                t.gameObject.SetActive(true);
                live.Enqueue(new Placed { kind = kind, t = t });
                nextZ += settings.chunkLength;
            }
        }

        Transform Create(int kind)
        {
            Created++;
            var go = Instantiate(settings.chunks[kind], transform);
            go.SetActive(false);
            renderers[go.transform] = go.GetComponent<MeshRenderer>();
            return go.transform;
        }

        void Release(Placed p) { p.t.gameObject.SetActive(false); pool[p.kind].Push(p.t); }

        void ShiftOrigin(float amount)
        {
            var back = new Vector3(0f, 0f, amount);
            player.position -= back;
            foreach (var p in live) p.t.position -= back;
            nextZ -= amount;
            OriginShifts++;
        }
    }
}
