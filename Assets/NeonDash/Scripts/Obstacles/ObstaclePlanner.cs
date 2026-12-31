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
        /// <summary>Remaining distance at which a lane crossing starts and is finished. Stopping: crossEnd is where the bus stands still. Walking: crossEnd is the metres the runner covers while the walker crosses one lane.</summary>
        public float crossStart, crossEnd;

        /// <summary>The pavement, counted in lanes from the middle.</summary>
        public const float Kerb = 2.55f;

        /// <summary>Position on the track. Tied to the runner's own progress, so the meeting point is exact at any speed.</summary>
        public float TrackAt(float distance) => at + (motion == Motions.Stopping ? Mathf.Max(0f, at - distance - crossEnd) : at - distance) * drift;
        public float LaneAt(float distance)
        {
            if (motion == Motions.Walking) return Mathf.Clamp(lane + fromLane * (at - distance) / crossEnd, -Kerb, Kerb);       // fromLane: the side he comes from, -1 or 1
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
        readonly List<int> naka = new List<int>();       // the types a police naka is made of
        readonly List<int> events = new List<int>(), bag = new List<int>();     // the announced ones, and those that have not come yet in this round
        readonly float moving, bias;
        float cursor, nextNaka, nextEvent; int lastOpen = -1, lastEvent = -1; bool second;
        ObstaclePattern pattern;
        int step;
        bool mirrored;

        /// <summary>rush: more of the traffic moves.</summary>
        public ObstaclePlanner(ObstacleSet set, int seed, bool rush = false)
        {
            this.set = set; random = new System.Random(seed); cursor = set.quietStart; nextNaka = set.firstNaka; moving = rush ? 0.85f : set.movingShare; bias = rush ? 1.7f : 1f;
            for (int i = 0; i < set.types.Length; i++) { if (set.types[i].arrests) naka.Add(i); if (set.types[i].happening != StreetEvent.None) events.Add(i); }
            nextEvent = set.firstEvent;
        }

        public float Cursor => cursor;
        /// <summary>Track distance up to which a vehicle still drives in this lane (0..2).</summary>
        public float BusyUntil(int lane) => driveUntil[lane];
        /// <summary>Something else, such as coins, lies in this lane up to here: no vehicle will be sent over it from behind.</summary>
        public void Reserve(int lane, float until) => usedUntil[lane] = Mathf.Max(usedUntil[lane], until);
        public string PatternName => pattern?.name;
        float Next() => (float)random.NextDouble();

        public void NextRow(float speed, List<ObstacleSpawn> row)
        {
            row.Clear();
            if (pattern == null && naka.Count > 0 && cursor >= nextNaka) { NakaRow(speed, row); return; }
            if (pattern == null && events.Count > 0 && cursor >= nextEvent) { EventRow(speed, row); return; }
            if (pattern == null && Next() < set.patternShare) StartPattern();
            if (pattern != null) { PatternRow(speed, row); return; }
            float hard = set.Difficulty(cursor);
            float at = cursor + Mathf.Max(set.minimumGap, speed * Mathf.Lerp(set.easyGap, set.hardGap, hard)) * Mathf.Lerp(1f, 1.25f, Next());
            int open = random.Next(3), blocked = Next() < Mathf.Lerp(0.35f, 0.8f, hard) ? 2 : 1;
            float half = 0f;

            int first = random.Next(2);
            for (int i = 0; i < 2 && blocked > 0; i++)
            {
                int lane = (open + 1 + (first + i) % 2) % 3;
                if (Place(at, lane, speed, Any, row, ref half)) blocked--;
            }
            // The way through is empty, or needs a jump or a slide.
            if (Next() < Mathf.Lerp(0.25f, 0.6f, hard)) Place(at, open, speed, Passable, row, ref half);
            Finish(at, half, row);
        }

        /// <summary>Long vehicles are met at their near end, so the row starts and ends clear of its neighbours.</summary>
        void Finish(float at, float half, List<ObstacleSpawn> row)
        {
            for (int i = 0; i < row.Count; i++) { var s = row[i]; s.at += half; row[i] = s; }
            cursor = at + 2f * half;
        }

        /// <summary>Two lanes are shut and one is open, with free road before it, so there is always time to change over.</summary>
        void NakaRow(float speed, List<ObstacleSpawn> row)
        {
            int open = random.Next(3), first = random.Next(naka.Count); if (second && open == lastOpen) open = (open + 1 + random.Next(2)) % 3; lastOpen = open; float at = cursor + Mathf.Max(set.minimumGap, speed * set.nakaRoom), half = 0f;
            for (int lane = 0; lane < 3; lane++) if (lane != open) at = Mathf.Max(at, driveUntil[lane] + 0.1f);
            for (int lane = 0, n = 0; lane < 3; lane++)
            {
                if (lane == open) continue;
                int type = naka[(first + n++) % naka.Count]; half = Mathf.Max(half, set.types[type].halfLength);
                row.Add(new ObstacleSpawn { type = type, motion = Motions.Parked, lane = lane - 1, fromLane = lane - 1, at = at });
            }
            Finish(at, half, row);
            // Now and then one lane is shut a little further on than the other.
            if (Next() < 0.4f) { var late = row[1]; late.at += 6f; row[1] = late; cursor += 6f; }
            for (int lane = 0; lane < 3; lane++) usedUntil[lane] = Mathf.Max(usedUntil[lane], cursor);
            second = !second && cursor > set.doubleNaka && Next() < set.doubleShare;
            nextNaka = second ? cursor : cursor + Mathf.Lerp(set.nakaGap.x, set.nakaGap.y, Next()); nextEvent = Mathf.Max(nextEvent, cursor + 60f);
        }

        /// <summary>One announced thing in one lane, and nothing else beside it: the other two lanes stay free.</summary>
        void EventRow(float speed, List<ObstacleSpawn> row)
        {
            nextEvent = cursor + Mathf.Lerp(set.eventGap.x, set.eventGap.y, Next());
            if (bag.Count == 0) bag.AddRange(events);
            int n = -1; for (int k = 0, first = random.Next(bag.Count); k < bag.Count && n < 0; k++) { int b = (first + k) % bag.Count; if (cursor >= set.types[bag[b]].from && (bag[b] != lastEvent || events.Count == 1)) n = b; }
            if (n < 0) return;                    // none of them so early in the run: the caller asks for another row
            int type = lastEvent = bag[n]; bag.RemoveAt(n); var t = set.types[type]; float at = cursor + Mathf.Max(set.minimumGap, speed * set.eventRoom), pace = t.pace > 0f ? t.pace : set.drive, reach = set.visibleRange * pace + 8f;
            int lane = random.Next(3); var s = new ObstacleSpawn { type = type, motion = t.motions };
            void Free(int l) => at = Mathf.Max(at, driveUntil[l] + 0.1f);
            switch (t.motions)
            {
                case Motions.Walking: for (int l = 0; l < 3; l++) Free(l); s.fromLane = Next() < 0.5f ? -1 : 1; s.crossEnd = speed * t.pace; break;
                case Motions.Stopping: lane = Next() < 0.5f ? 0 : 2; Free(lane); at = Mathf.Max(at, usedUntil[lane] + reach + 0.1f); s.fromLane = lane - 1; s.drift = -pace; s.crossEnd = speed * 1.7f; break;
                case Motions.Crossing: int from = lane == 1 ? (Next() < 0.5f ? 0 : 2) : 1; Free(lane); Free(from); s.fromLane = from - 1; s.drift = pace; s.crossStart = speed * 2.6f; s.crossEnd = speed * 1.25f; driveUntil[from] = usedUntil[from] = at + 2f * t.halfLength + reach; break;
                default: Free(lane); s.fromLane = lane - 1; s.drift = pace; break;
            }
            s.lane = lane - 1; s.at = at; row.Add(s); Finish(at, t.halfLength, row); if (s.drift > 0f) driveUntil[lane] = cursor + reach;
            for (int l = 0; l < 3; l++) usedUntil[l] = Mathf.Max(usedUntil[l], Mathf.Max(cursor, driveUntil[l]));
        }

        void StartPattern()
        {
            float total = 0f; foreach (var p in set.patterns) if (cursor >= p.from) total += p.weight;
            float r = Next() * total; step = 0; mirrored = Next() < 0.5f;
            foreach (var p in set.patterns) if (cursor >= p.from && p.weight > 0f && (r -= p.weight) <= 0f) { pattern = p; return; }
        }

        void PatternRow(float speed, List<ObstacleSpawn> row)
        {
            float at = cursor + Mathf.Max(set.minimumGap, speed * (step == 0 ? Mathf.Max(pattern.gap, 1.4f) : pattern.gap)), half = 0f;
            string want = pattern.rows[step];
            for (int i = 0; i < 3; i++)
                if (want[i] != '.') Place(at, mirrored ? 2 - i : i, speed, want[i], row, ref half);
            Finish(at, half, row);
            if (++step >= pattern.rows.Length) pattern = null;
        }

        const char Any = '*', Passable = '+';

        bool Place(float at, int lane, float speed, char want, List<ObstacleSpawn> row, ref float half)
        {
            if (at < driveUntil[lane]) return false;
            int type = Pick(at, want);
            if (type < 0) return false;
            var t = set.types[type];
            float reach = set.visibleRange * set.drive + 8f, end = at + 2f * t.halfLength;
            var s = new ObstacleSpawn { type = type, motion = Motions.Parked, lane = lane - 1, fromLane = lane - 1, at = at };

            bool parked = (t.motions & Motions.Parked) != 0;
            if (!parked || want == 'M' || want != 'P' && Next() < moving)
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

        int Pick(float at, char want)
        {
            float total = 0f;
            foreach (var t in set.types) if (Fits(t, at, want)) total += Weight(t);
            float r = Next() * total;
            for (int i = 0; i < set.types.Length; i++)
                if (Fits(set.types[i], at, want) && (r -= Weight(set.types[i])) <= 0f) return i;
            return -1;
        }

        float Weight(ObstacleType t) => t.motions == Motions.Parked ? t.weight : t.weight * bias;

        static bool Fits(ObstacleType t, float at, char want)
        {
            if (at < t.from || t.weight <= 0f || t.happening != StreetEvent.None) return false;
            switch (want)
            {
                case Passable: return t.pass != PassBy.Dodge;
                case 'J': return t.pass == PassBy.Jump;
                case 'S': return t.pass == PassBy.Slide;
                case 'D': return t.pass == PassBy.Dodge;
                case 'M': return t.pass == PassBy.Dodge && t.motions != Motions.Parked;
                case 'P': return t.pass == PassBy.Dodge && (t.motions & Motions.Parked) != 0;
                default: return true;
            }
        }
    }
}
