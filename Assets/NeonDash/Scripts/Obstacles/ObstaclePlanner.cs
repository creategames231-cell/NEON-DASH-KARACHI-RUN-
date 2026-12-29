using System.Collections.Generic;
using UnityEngine;

namespace NeonDash
{
    public struct ObstacleSpawn
    {
        public int type;
        public Motions motion;
        /// <summary>Lane when the runner meets it, and the lane it starts in (different only for Crossing).</summary>
        public int lane, fromLane;
        /// <summary>Track distance at which the runner meets it.</summary>
        public float at;
        /// <summary>Signed metres driven per metre the runner covers: positive comes towards the runner.</summary>
        public float drift;
        /// <summary>Remaining distance at which a lane crossing starts and is finished.</summary>
        public float crossStart, crossEnd;

        /// <summary>Position on the track. Tied to the runner's own progress, so the meeting point is exact at any speed.</summary>
        public float TrackAt(float distance) => at + (at - distance) * drift;
        public float LaneAt(float distance)
        {
            if (motion != Motions.Crossing) return lane;
            float t = Mathf.InverseLerp(crossStart, crossEnd, at - distance);
            return Mathf.Lerp(fromLane, lane, t * t * (3f - 2f * t));
        }
    }

    /// <summary>Plans rows of obstacles. Every row leaves a way through, and moving vehicles never drive through parked ones.</summary>
    public sealed class ObstaclePlanner
    {
        readonly ObstacleSet set;
        readonly System.Random random;
        readonly float[] driveUntil = new float[3];     // a vehicle is still coming down this lane up to here
        readonly float[] usedUntil = new float[3];      // last thing standing or driving in this lane
        float cursor;

        public ObstaclePlanner(ObstacleSet set, int seed) { this.set = set; random = new System.Random(seed); cursor = set.quietStart; }

        public float Cursor => cursor;
        float Next() => (float)random.NextDouble();

        public void NextRow(float speed, List<ObstacleSpawn> row)
        {
            row.Clear();
            float hard = set.Difficulty(cursor);
            float at = cursor + Mathf.Max(set.minimumGap, speed * Mathf.Lerp(set.easyGap, set.hardGap, hard)) * Mathf.Lerp(1f, 1.25f, Next());
            int open = random.Next(3), blocked = Next() < Mathf.Lerp(0.35f, 0.8f, hard) ? 2 : 1;
            float half = 0f;

            int first = random.Next(2);
            for (int i = 0; i < 2 && blocked > 0; i++)
            {
                int lane = (open + 1 + (first + i) % 2) % 3;
                if (Place(at, lane, speed, false, row, ref half)) blocked--;
            }
            // The way through is empty, or needs a jump or a slide.
            if (Next() < Mathf.Lerp(0.25f, 0.6f, hard)) Place(at, open, speed, true, row, ref half);
            // Long vehicles are met at their near end, so the row starts and ends clear of its neighbours.
            for (int i = 0; i < row.Count; i++) { var s = row[i]; s.at += half; row[i] = s; }
            cursor = at + 2f * half;
        }

        bool Place(float at, int lane, float speed, bool passable, List<ObstacleSpawn> row, ref float half)
        {
            if (at < driveUntil[lane]) return false;
            int type = Pick(at, passable);
            if (type < 0) return false;
            var t = set.types[type];
            float reach = set.visibleRange * set.drive + 8f, end = at + 2f * t.halfLength;
            var s = new ObstacleSpawn { type = type, motion = Motions.Parked, lane = lane - 1, fromLane = lane - 1, at = at };

            bool parked = (t.motions & Motions.Parked) != 0;
            if (!parked || Next() < set.movingShare)
            {
                var m = Motion(t.motions, at, lane, reach, row, out int from);
                if (m == Motions.Parked && !parked) return false;
                s.motion = m; s.fromLane = from - 1;
                s.drift = m == Motions.Parked ? 0f : m == Motions.SameWay ? -set.drive : set.drive;
                if (m == Motions.Crossing) { s.crossStart = speed * 2.6f; s.crossEnd = speed * 1.25f; driveUntil[from] = usedUntil[from] = end + reach; }
                if (s.drift > 0f) driveUntil[lane] = end + reach;
            }
            usedUntil[lane] = Mathf.Max(end, driveUntil[lane]);
            half = Mathf.Max(half, t.halfLength);
            row.Add(s);
            return true;
        }

        Motions Motion(Motions allowed, float at, int lane, float reach, List<ObstacleSpawn> row, out int from)
        {
            from = lane;
            float r = Next();
            if ((allowed & Motions.Crossing) != 0 && r < 0.4f)
            {
                int side = lane == 1 ? (Next() < 0.5f ? 0 : 2) : 1;
                bool taken = at < driveUntil[side];
                foreach (var o in row) taken |= o.lane + 1 == side || o.fromLane + 1 == side;
                if (!taken) { from = side; return Motions.Crossing; }
            }
            if ((allowed & Motions.SameWay) != 0 && r > 0.68f && usedUntil[lane] < at - reach) return Motions.SameWay;
            if ((allowed & Motions.Oncoming) != 0) return Motions.Oncoming;
            return Motions.Parked;
        }

        int Pick(float at, bool passable)
        {
            float total = 0f;
            foreach (var t in set.types) if (Fits(t, at, passable)) total += t.weight;
            float r = Next() * total;
            for (int i = 0; i < set.types.Length; i++)
                if (Fits(set.types[i], at, passable) && (r -= set.types[i].weight) <= 0f) return i;
            return -1;
        }

        static bool Fits(ObstacleType t, float at, bool passable) => at >= t.from && (!passable || t.pass != PassBy.Dodge) && t.weight > 0f;
    }
}
