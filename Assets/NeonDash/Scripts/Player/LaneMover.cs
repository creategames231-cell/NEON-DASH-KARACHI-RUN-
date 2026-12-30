using UnityEngine;

namespace NeonDash
{
    /// <summary>Three-lane sideways movement. Plain class, so it can be tested without a scene.</summary>
    public sealed class LaneMover
    {
        const float SettleTime = 0.38f;
        readonly float laneWidth, laneTime, slip;
        float fromX, toX, over, elapsed, duration;

        /// <summary>slip: metres he slides too far on a wet road before he comes back to the lane.</summary>
        public LaneMover(float laneWidth, float laneTime, float slip = 0f) { this.laneWidth = laneWidth; this.laneTime = laneTime; this.slip = slip; }

        /// <summary>-1 left, 0 centre, 1 right: the lane being moved to.</summary>
        public int Lane { get; private set; }
        public float X { get; private set; }
        public float Velocity { get; private set; }

        /// <summary>Returns false at the outer edge. A new press mid-move redirects at once, so quick double taps cross two lanes.</summary>
        public bool Shift(int direction)
        {
            int next = Mathf.Clamp(Lane + direction, -1, 1);
            if (next == Lane) return false;
            Lane = next;
            fromX = X;
            toX = next * laneWidth;
            elapsed = 0f; over = Mathf.Sign(toX - fromX) * slip;
            // Longer trips take longer, but less than proportionally: double taps stay snappy.
            duration = laneTime * Mathf.Sqrt(Mathf.Abs(toX - fromX) / laneWidth);
            return true;
        }

        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            float before = X;
            if (elapsed < duration)
            {
                elapsed = Mathf.Min(elapsed + dt, duration);
                float t = 1f - elapsed / duration;
                X = Mathf.Lerp(fromX, toX + over, 1f - t * t);     // responds on the first frame, settles softly
            }
            else if (over != 0f && elapsed < duration + SettleTime)
            {
                elapsed += dt; X = toX + over * (1f - Mathf.SmoothStep(0f, 1f, (elapsed - duration) / SettleTime));
            }
            else X = toX;
            Velocity = (X - before) / dt;
        }
    }
}
