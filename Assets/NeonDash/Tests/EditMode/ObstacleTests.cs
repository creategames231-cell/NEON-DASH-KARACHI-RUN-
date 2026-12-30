using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace NeonDash.Tests
{
    public sealed class ObstacleTests
    {
        const float Dt = 1f / 60f;
        static VerticalMover Mover() => new VerticalMover(1.75f, 0.72f, 0.75f, 0.18f);

        [Test]
        public void AirProgressFollowsTheFlight()
        {
            var v = Mover(); v.Jump(); Assert.AreEqual(0f, v.AirProgress, 0.001f); float last = 0f, atTop = 0f, top = 0f;
            for (int i = 0; i < 200 && v.Phase == VerticalPhase.Air; i++)
            {
                Assert.GreaterOrEqual(v.AirProgress, last); last = v.AirProgress;
                if (v.Y > top) { top = v.Y; atTop = v.AirProgress; }
                v.Tick(0.005f);
            }
            Assert.AreEqual(0.5f, atTop, 0.02f); Assert.Greater(last, 0.97f);
            v.Fly(3.35f); for (int i = 0; i < 300; i++) v.Tick(0.01f); v.Drop(); Assert.AreEqual(0.5f, v.AirProgress, 0.001f);      // a drop starts from the top
        }

        [Test]
        public void SlideInTheAirDivesUntilLanding()
        {
            var v = Mover(); v.Jump(); v.Tick(0.2f); Assert.IsFalse(v.Diving); v.Slide(); Assert.IsTrue(v.Diving);
            for (int i = 0; i < 200 && v.Phase == VerticalPhase.Air; i++) v.Tick(0.005f);
            Assert.AreEqual(VerticalPhase.Slide, v.Phase); Assert.IsFalse(v.Diving);
        }

        [Test] public void JumpReachesHeightAndLandsOnTime()
        {
            var v = Mover(); v.Jump(); float top = 0f, t = 0f;
            while (v.Phase == VerticalPhase.Air && t < 2f) { v.Tick(Dt); t += Dt; top = Mathf.Max(top, v.Y); }
            Assert.AreEqual(1.75f, top, 0.02f); Assert.AreEqual(0.72f, t, 0.03f); Assert.AreEqual(0f, v.Y);
        }

        [Test] public void SlideEndsByItself()
        {
            var v = Mover(); v.Slide(); Assert.AreEqual(VerticalPhase.Slide, v.Phase);
            for (float t = 0; t < 0.8f; t += Dt) v.Tick(Dt);
            Assert.AreEqual(VerticalPhase.Ground, v.Phase);
        }

        [Test] public void SlideInTheAirDropsAndSlides()
        {
            var v = Mover(); v.Jump(); for (int i = 0; i < 15; i++) v.Tick(Dt);
            v.Slide(); float t = 0f; while (v.Phase == VerticalPhase.Air && t < 1f) { v.Tick(Dt); t += Dt; }
            Assert.Less(t, 0.2f); Assert.AreEqual(VerticalPhase.Slide, v.Phase);
        }

        [Test] public void EarlyJumpFiresOnLandingButAnOldOneDoesNot()
        {
            var v = Mover(); v.Jump(); for (float t = 0; t < 0.6f; t += Dt) v.Tick(Dt);
            v.Jump(); for (float t = 0; t < 0.2f; t += Dt) v.Tick(Dt);
            Assert.AreEqual(VerticalPhase.Air, v.Phase);
            v = Mover(); v.Jump(); v.Tick(Dt); v.Jump(); for (float t = 0; t < 0.8f; t += Dt) v.Tick(Dt);
            Assert.AreEqual(VerticalPhase.Ground, v.Phase);
        }

        static ObstacleSet Set()
        {
            var s = ScriptableObject.CreateInstance<ObstacleSet>();
            const Motions all = Motions.Parked | Motions.Oncoming | Motions.SameWay | Motions.Crossing;
            s.types = new[]
            {
                new ObstacleType { name = "rickshaw", pass = PassBy.Dodge, motions = Motions.Oncoming | Motions.SameWay | Motions.Crossing, halfLength = 1.4f, weight = 3 },
                new ObstacleType { name = "bus", pass = PassBy.Dodge, motions = all, halfLength = 3.1f, from = 200 },
                new ObstacleType { name = "barrier", pass = PassBy.Jump, halfLength = 0.3f, weight = 2 },
                new ObstacleType { name = "frame", pass = PassBy.Slide, halfLength = 0.4f, bottom = 1.1f, top = 2f, weight = 2 },
            };
            return s;
        }

        /// <summary>The made-up set above, or the one the game really uses, with its patterns.</summary>
        static ObstacleSet Set(bool real) => real ? UnityEditor.AssetDatabase.LoadAssetAtPath<ObstacleSet>("Assets/NeonDash/Data/Obstacles_Karachi.asset") : Set();

        static List<List<ObstacleSpawn>> Plan(ObstacleSet set, int seed, float metres)
        {
            var c = ScriptableObject.CreateInstance<RunnerConfig>(); var p = new ObstaclePlanner(set, seed); var rows = new List<List<ObstacleSpawn>>();
            while (p.Cursor < metres) { var r = new List<ObstacleSpawn>(); p.NextRow(c.SpeedAt(p.Cursor), r); rows.Add(r); }
            return rows;
        }

        [Test] public void EveryRowLeavesAWayThrough([Values(1, 2, 3, 4, 5)] int seed, [Values] bool real)
        {
            var set = Set(real);
            foreach (var row in Plan(set, seed, 20000f))
            {
                int shut = 0, seen = 0;
                foreach (var s in row)
                {
                    Assert.IsTrue(s.lane >= -1 && s.lane <= 1); Assert.AreEqual(0, seen & (1 << (s.lane + 1)), "two obstacles in one lane"); seen |= 1 << (s.lane + 1);
                    if (set.types[s.type].pass == PassBy.Dodge) shut++;
                }
                Assert.Less(shut, 3);
            }
        }

        [Test] public void RowsLeaveTimeToReact([Values(1, 2, 3)] int seed, [Values] bool real)
        {
            var set = Set(real); var c = ScriptableObject.CreateInstance<RunnerConfig>(); float end = set.quietStart;
            foreach (var row in Plan(set, seed, 20000f))
            {
                if (row.Count == 0) continue;
                float start = float.MaxValue, stop = 0f;
                foreach (var s in row) { float h = set.types[s.type].halfLength; start = Mathf.Min(start, s.at - h); stop = Mathf.Max(stop, s.at + h); }
                Assert.GreaterOrEqual((start - end) / c.SpeedAt(start), 1.0f, $"at {start:F0} m");
                end = stop;
            }
        }

        /// <summary>Replays the street and checks no two visible obstacles ever overlap in front of the runner.</summary>
        [Test] public void NothingDrivesThroughAnythingElse([Values(1, 2, 3)] int seed, [Values] bool real)
        {
            var set = Set(real); var all = new List<ObstacleSpawn>();
            foreach (var r in Plan(set, seed, 6000f)) all.AddRange(r);
            int crossings = 0, moving = 0;
            foreach (var s in all) { if (s.motion == Motions.Crossing) crossings++; if (s.motion != Motions.Parked) moving++; }
            Assert.Greater(crossings, 5); Assert.Greater(moving, 40);
            for (float d = 0; d < 5800f; d += 2f)
            {
                var near = all.FindAll(s => s.at < d + set.visibleRange && s.at > d - 2f);
                for (int i = 0; i < near.Count; i++)
                    for (int j = i + 1; j < near.Count; j++)
                    {
                        if (Mathf.Abs(near[i].LaneAt(d) - near[j].LaneAt(d)) > 0.55f) continue;
                        float need = set.types[near[i].type].halfLength + set.types[near[j].type].halfLength;
                        Assert.Greater(Mathf.Abs(near[i].TrackAt(d) - near[j].TrackAt(d)), need, $"{set.types[near[i].type].name} {near[i].motion} at {near[i].at:F0} meets {set.types[near[j].type].name} {near[j].motion} at {near[j].at:F0}, runner at {d:F0}");
                    }
            }
        }

        [Test] public void MovingObstacleIsMetExactlyWherePlanned()
        {
            var s = new ObstacleSpawn { at = 500f, drift = 0.32f, motion = Motions.Oncoming };
            Assert.AreEqual(500f, s.TrackAt(500f)); Assert.Greater(s.TrackAt(400f), 500f);
        }
    }
}
