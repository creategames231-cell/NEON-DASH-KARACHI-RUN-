using System;
using UnityEngine;

namespace NeonDash
{
    /// <summary>When the police officer is behind the runner, how close, and how many hits are left. Plain class, so it can be tested without a scene.</summary>
    [Serializable]
    public sealed class ChaseRules
    {
        [Tooltip("The officer catches him on this hit."), Min(1)] public int hits = 3;
        [Tooltip("Metres behind the runner while he chases: normally, and when the next hit is the last."), Min(0.1f)] public float far = 1.5f, near = 0.8f;
        [Tooltip("Where he comes from when a run starts."), Min(1f)] public float start = 8.5f;
        [Tooltip("Just out of the camera: from here he comes back after a hit."), Min(1f)] public float edge = 4.7f;
        [Tooltip("Where he waits, out of sight, while all goes well."), Min(1f)] public float away = 7f;
        [Tooltip("Seconds he keeps up at the start of a run, and after a hit."), Min(0f)] public float chase = 5f, again = 6f;
        [Tooltip("Metres a second he loses when he gives up."), Min(0.1f)] public float leave = 2.2f;
        [Tooltip("Metres without a hit that win one back."), Min(1f)] public float forgive = 260f;

        /// <summary>Hits that count against the runner now.</summary>
        public int Strikes { get; private set; }
        /// <summary>Metres between the two.</summary>
        public float Gap { get; private set; }
        public bool Caught => Strikes >= hits;
        /// <summary>He is in the picture or about to be.</summary>
        public bool Near => Gap < edge + 0.3f || left > 0f;
        float clean, left;

        public void Begin() { Strikes = 0; clean = 0f; Gap = start; left = chase; }

        /// <summary>The runner hit something. False: that was one too many.</summary>
        public bool Hit() { if (!Caught) Strikes++; clean = 0f; left = again; Gap = Mathf.Min(Gap, edge); return !Caught; }

        /// <summary>The gap he keeps while he chases.</summary>
        public float Close => Mathf.Lerp(far, near, hits < 3 ? 0f : Strikes / (hits - 1f));

        /// <summary>running: false during the opening scene, which does not count as chase time.</summary>
        public void Tick(float dt, float speed, bool flying = false, bool running = true)
        {
            if (dt <= 0f || Caught) return;
            if (running) left -= dt;
            float target = flying || left <= 0f ? away : Close;
            if (Gap > target) Gap = Mathf.Max(target, Gap - Mathf.Clamp((Gap - target) * 3f, 0.5f, 6f) * dt);
            else Gap = Mathf.Min(target, Gap + (flying ? Mathf.Max(leave, speed * 0.5f) : leave) * dt);
            if (Strikes > 0 && (clean += speed * dt) >= forgive) { Strikes--; clean = 0f; }
        }

        /// <summary>After the catch he closes in on the runner where he fell.</summary>
        public void CloseIn(float dt, float to) => Gap = Mathf.MoveTowards(Mathf.Min(Gap, edge), to, 4.2f * dt);
    }
}
