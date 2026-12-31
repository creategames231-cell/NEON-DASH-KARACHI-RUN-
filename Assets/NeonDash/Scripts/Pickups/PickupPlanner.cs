using System.Collections.Generic;
using UnityEngine;

namespace NeonDash
{
    public struct PickupSpawn
    {
        /// <summary>-1 is a coin, otherwise a PowerUp.</summary>
        public int kind;
        /// <summary>Lane as -1..1. Fractions while a line of coins changes lane.</summary>
        public float lane;
        public float at, height;
    }

    /// <summary>Lays coins along the way through each row of obstacles: straight past, over a jump, under a slide, and across to the next lane.</summary>
    public sealed class PickupPlanner
    {
        public const float Spacing = 1.7f, GroundHeight = 0.85f, SlideHeight = 0.5f;
        readonly ObstacleSet set;
        readonly System.Random random;
        readonly float jumpHeight, jumpTime;
        float lastEnd, nextPower;
        int lastLane = 1; bool opened;

        public PickupPlanner(ObstacleSet set, RunnerConfig config, int seed)
        {
            this.set = set; jumpHeight = config.jumpHeight; jumpTime = config.jumpTime;
            random = new System.Random(seed); lastEnd = 14f; nextPower = set.firstPowerUp;
        }

        float Next() => (float)random.NextDouble();

        /// <summary>Call after every planned row. Coins never sit where a vehicle will drive.</summary>
        public void AfterRow(ObstaclePlanner planner, List<ObstacleSpawn> row, float rowStart, float speed, List<PickupSpawn> found)
        {
            found.Clear();
            if (!opened) Opening(planner, row, rowStart, found);
            float rowEnd = planner.Cursor;
            int way = Way(row, out var pass, out float centre);
            if (way < 0 || planner.BusyUntil(way) > rowEnd) { lastEnd = rowEnd; lastLane = way < 0 ? lastLane : way; return; }

            bool sameWay = false;
            foreach (var o in row) sameWay |= (o.motion == Motions.SameWay || o.motion == Motions.Stopping) && o.lane + 1 == lastLane;
            float from = lastEnd + 3f, until = rowStart - speed * 0.3f;
            // Lead from the last way through to this one.
            if (Mathf.Abs(way - lastLane) == 1 && !sameWay && Mathf.Max(planner.BusyUntil(lastLane), planner.BusyUntil(way)) <= from && until - from > 9f && Next() < 0.5f)
            {
                int n = Mathf.Min(9, (int)((until - from) / Spacing));
                for (int i = 0; i < n; i++)
                {
                    float t = n < 2 ? 1f : i / (n - 1f);
                    Coin(found, Mathf.Lerp(lastLane, way, t * t * (3f - 2f * t)) - 1f, from + i * Spacing, GroundHeight);
                }
                from += n * Spacing;
            }

            bool happens = false; foreach (var o in row) happens |= set.types[o.type].happening != StreetEvent.None;      // coins always show the safe way past an event
            if (Next() < set.coinShare || happens)
            {
                float jump = speed * jumpTime;
                if (pass == PassBy.Jump)
                {
                    int n = Mathf.Max(5, Mathf.RoundToInt(jump / Spacing));
                    for (int i = 0; i < n; i++)
                    {
                        float u = (i + 0.5f) / n;
                        Coin(found, way - 1f, centre + (u - 0.5f) * jump, GroundHeight + 4f * jumpHeight * u * (1f - u));
                    }
                }
                else
                {
                    int n = (happens ? 9 : 5) + random.Next(4);
                    float first = Mathf.Max(from, planner.BusyUntil(way), centre - (n - 1) * Spacing * 0.5f);      // not where a vehicle still comes along
                    for (int i = 0; i < n; i++) Coin(found, way - 1f, first + i * Spacing, pass == PassBy.Slide ? SlideHeight : GroundHeight);
                }
            }

            foreach (var o in row) if (o.motion == Motions.Walking) found.RemoveAll(p => Mathf.Abs(p.at - o.at) < set.types[o.type].halfLength + 0.45f);      // nobody walks through coins
            float end = rowEnd;
            foreach (var p in found) end = Mathf.Max(end, p.at);
            if (rowEnd >= nextPower)
            {
                found.Add(new PickupSpawn { kind = PickPower(), lane = way - 1f, at = end + 3.5f, height = 1f });
                nextPower = rowEnd + Mathf.Lerp(set.powerUpGap.x, set.powerUpGap.y, Next());
                end += 3.5f;
            }
            planner.Reserve(way, end);
            lastEnd = end; lastLane = way;
        }

        /// <summary>A first line right in front of the runner, so the street is not empty before the first obstacle.</summary>
        void Opening(ObstaclePlanner planner, List<ObstacleSpawn> row, float rowStart, List<PickupSpawn> found)
        {
            opened = true;
            foreach (var o in row) if (o.motion == Motions.SameWay && o.lane == 0) return;
            for (int i = 0; i < 8 && lastEnd + 3f + Spacing < rowStart - 6f; i++) { Coin(found, 0f, lastEnd + 3f, GroundHeight); lastEnd += Spacing; }
        }

        /// <summary>The lane the runner should use: a free one, preferably the one he is in, else one he can jump or slide through.</summary>
        int Way(List<ObstacleSpawn> row, out PassBy pass, out float centre)
        {
            pass = PassBy.Dodge; centre = 0f;
            int best = -1, bestCost = 99;
            for (int lane = 0; lane < 3; lane++)
            {
                int cost = Mathf.Abs(lane - lastLane) * 2 + random.Next(3); PassBy p = PassBy.Dodge; float at = 0f; bool shut = false;
                foreach (var o in row)
                {
                    at = Mathf.Max(at, o.at);
                    if (o.lane + 1 != lane) continue;
                    p = set.types[o.type].pass; shut = p == PassBy.Dodge; cost += 1; at = o.at; break;
                }
                if (shut || cost >= bestCost) continue;
                best = lane; bestCost = cost; pass = p; centre = at;
            }
            if (row.Count == 0) return -1;
            return best;
        }

        int PickPower()
        {
            float total = 0f; foreach (var w in set.powerUpWeights) total += w;
            float r = Next() * total;
            for (int i = 0; i < set.powerUpWeights.Length; i++) if ((r -= set.powerUpWeights[i]) <= 0f) return i;
            return 0;
        }

        static void Coin(List<PickupSpawn> to, float lane, float at, float height) => to.Add(new PickupSpawn { kind = -1, lane = lane, at = at, height = height });
    }
}
