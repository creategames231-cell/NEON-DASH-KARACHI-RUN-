using UnityEngine;

namespace NeonDash
{
    /// <summary>Where across the road the runner was at every metre, so whoever follows him takes the same free way.</summary>
    public sealed class RunnerTrail
    {
        readonly Vector2[] steps = new Vector2[256];        // x: along the road, y: across it
        int count, last = -1;

        public void Clear() { count = 0; last = -1; }

        public void Add(float distance, float across)
        {
            var s = new Vector2(distance, across);
            if (count > 0 && distance <= steps[last].x) { steps[last] = s; return; }
            last = (last + 1) % steps.Length; steps[last] = s; if (count < steps.Length) count++;
        }

        public float At(float distance)
        {
            if (count == 0) return 0f;
            var after = steps[last]; if (distance >= after.x) return after.y;
            for (int i = 1; i < count; i++)
            {
                var s = steps[(last - i + steps.Length) % steps.Length];
                if (s.x <= distance) return Mathf.Lerp(s.y, after.y, Mathf.InverseLerp(s.x, after.x, distance));
                after = s;
            }
            return after.y;
        }
    }
}
