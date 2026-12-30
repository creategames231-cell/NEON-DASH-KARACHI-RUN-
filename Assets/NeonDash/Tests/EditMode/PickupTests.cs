using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace NeonDash.Tests
{
    public sealed class PickupTests
    {
        static ObstacleSet Set => AssetDatabase.LoadAssetAtPath<ObstacleSet>("Assets/NeonDash/Data/Obstacles_Karachi.asset");
        static ShopCatalog Catalog => AssetDatabase.LoadAssetAtPath<ShopCatalog>("Assets/NeonDash/Data/ShopCatalog.asset");

        static void Plan(int seed, float metres, List<ObstacleSpawn> obstacles, List<PickupSpawn> pickups, HashSet<string> patterns = null)
        {
            var set = Set; var c = ScriptableObject.CreateInstance<RunnerConfig>(); var p = new ObstaclePlanner(set, seed); var q = new PickupPlanner(set, c, seed + 1);
            var row = new List<ObstacleSpawn>(); var found = new List<PickupSpawn>();
            while (p.Cursor < metres)
            {
                float speed = c.SpeedAt(p.Cursor); p.NextRow(speed, row); float start = p.Cursor; if (p.PatternName != null) patterns?.Add(p.PatternName);
                foreach (var s in row) start = Mathf.Min(start, s.at - set.types[s.type].halfLength);
                q.AfterRow(p, row, start, speed, found); obstacles.AddRange(row); pickups.AddRange(found);
            }
        }

        [Test] public void NoCoinIsEverInsideAnObstacle([Values(1, 2, 3, 4)] int seed)
        {
            var o = new List<ObstacleSpawn>(); var c = new List<PickupSpawn>(); Plan(seed, 6000f, o, c); var set = Set;
            Assert.Greater(c.Count, 600);
            for (float d = 0; d < 5800f; d += 2f)
            {
                var near = o.FindAll(s => s.at < d + set.visibleRange && s.at > d - 2f);
                foreach (var p in c)
                {
                    if (p.at < d || p.at > d + set.visibleRange) continue;
                    foreach (var s in near)
                    {
                        var t = set.types[s.type]; if (Mathf.Abs(s.LaneAt(d) - p.lane) * 2.5f > t.halfWidth + 0.3f || Mathf.Abs(s.TrackAt(d) - p.at) > t.halfLength + 0.1f) continue;
                        Assert.IsTrue(p.height - 0.3f > t.top - 0.25f || p.height + 0.3f < t.bottom + 0.1f, $"{(p.kind < 0 ? "coin" : ((PowerUp)p.kind).ToString())} at {p.at:F0} lane {p.lane:F1} height {p.height:F1} inside {t.name} {s.motion}, runner at {d:F0}");
                    }
                }
            }
        }

        [Test] public void EveryPatternAndPowerUpTurnsUp()
        {
            var names = new HashSet<string>(); var kinds = new HashSet<int>();
            for (int seed = 1; seed < 6; seed++) { var c = new List<PickupSpawn>(); Plan(seed, 8000f, new List<ObstacleSpawn>(), c, names); foreach (var p in c) kinds.Add(p.kind); }
            foreach (var p in Set.patterns) Assert.Contains(p.name, new List<string>(names));
            Assert.AreEqual(PowerTimers.Kinds + 1, kinds.Count);
        }

        [Test] public void PowerUpsRunOutAndRefill()
        {
            var t = new PowerTimers(); int ended = 0; t.Ended += _ => ended++;
            t.Start(PowerUp.Magnet, 2f); t.Tick(1.5f); Assert.AreEqual(0.25f, t.Share(PowerUp.Magnet), 0.01f);
            t.Start(PowerUp.Magnet, 2f); t.Tick(1.5f); Assert.IsTrue(t.Has(PowerUp.Magnet)); t.Tick(0.6f); Assert.IsFalse(t.Has(PowerUp.Magnet)); Assert.AreEqual(1, ended);
        }

        [Test] public void FlyingAndBoostingReplaceEachOther()
        {
            var t = new PowerTimers(); t.Start(PowerUp.SpeedBoost, 5f); t.Start(PowerUp.Jetpack, 5f);
            Assert.IsFalse(t.Has(PowerUp.SpeedBoost)); Assert.IsTrue(t.Has(PowerUp.Jetpack));
        }

        [Test] public void JetpackRisesHoldsAndComesDown()
        {
            var v = new VerticalMover(1.75f, 0.72f, 0.75f, 0.18f); v.Fly(3.35f); v.Jump(); v.Slide();
            for (int i = 0; i < 120; i++) v.Tick(1f / 60f);
            Assert.AreEqual(VerticalPhase.Fly, v.Phase); Assert.AreEqual(3.35f, v.Y, 0.05f);
            v.Drop(); float t = 0f; while (v.Phase == VerticalPhase.Air && t < 3f) { v.Tick(1f / 60f); t += 1f / 60f; }
            Assert.AreEqual(VerticalPhase.Ground, v.Phase); Assert.Less(t, 1f);
        }

        [Test] public void ShopTakesTheRightMoneyAndNeverMore()
        {
            var c = Catalog; var d = new SaveData { coins = c.upgradeCost[0] - 1 };
            Assert.IsFalse(c.TryUpgrade(PowerUp.Shield, d)); Assert.AreEqual(0, d.upgrades[1]);
            d.coins = 1000000; int spent = 0; foreach (int cost in c.upgradeCost) spent += cost;
            for (int i = 0; i < 20; i++) c.TryUpgrade(PowerUp.Shield, d);
            Assert.AreEqual(c.MaxLevel, d.upgrades[1]); Assert.AreEqual(1000000 - spent, d.coins); Assert.Greater(c.Seconds(PowerUp.Shield, d), c.Seconds(PowerUp.Shield, new SaveData()));
            int before = d.coins; Assert.IsTrue(c.TryWear(1, d)); Assert.IsTrue(c.TryWear(0, d)); Assert.IsTrue(c.TryWear(1, d)); Assert.AreEqual(before - c.outfits[1].price, d.coins); Assert.AreEqual(1, d.outfit);
            Assert.IsFalse(c.TryWear(99, d)); Assert.IsFalse(c.TryWear(2, new SaveData()));
        }

        [Test] public void ProgressSurvivesAndBadDataDoesNotCrash()
        {
            try
            {
                Save.UseSlot("neondash.test"); Save.Data.coins = 77; Save.Data.upgrades[3] = 2; Save.Write();
                Save.UseSlot("neondash.test"); Assert.AreEqual(77, Save.Data.coins); Assert.AreEqual(2, Save.Data.upgrades[3]);
                PlayerPrefs.SetString("neondash.test", "{broken"); UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, "Saved progress could not be read; starting fresh.");
                Save.UseSlot("neondash.test"); Assert.AreEqual(0, Save.Data.coins); Assert.IsTrue(Save.Data.Owns(0));
            }
            finally { PlayerPrefs.DeleteKey("neondash.test"); Save.UseSlot(null); }
        }

        [Test] public void ScoreAddsUp() => Assert.AreEqual(100 + 10 * 5 + 2 * 25, RunScore.Points(100, 10, 2));

        [Test] public void JetpacksAreBoughtUpToTheLimit()
        {
            var c = ScriptableObject.CreateInstance<ShopCatalog>(); var d = new SaveData { coins = c.jetPrice * 2 - 1 };
            Assert.IsTrue(c.TryBuyJet(d)); Assert.AreEqual(1, d.jets); Assert.AreEqual(c.jetPrice - 1, d.coins);
            Assert.IsFalse(c.TryBuyJet(d)); Assert.AreEqual(1, d.jets); Assert.AreEqual(c.jetPrice - 1, d.coins);
            d.coins = 100000; d.jets = c.maxJets; Assert.IsFalse(c.TryBuyJet(d)); Assert.AreEqual(100000, d.coins);
            Object.DestroyImmediate(c);
        }

        [Test] public void OlderProgressGetsItsJetpacksOnce()
        {
            const string slot = "neondash.test";
            try
            {
                PlayerPrefs.SetString(slot, "{\"coins\":40,\"upgrades\":[1,0,0,0,2],\"owned\":1}");
                Save.UseSlot(slot); Assert.AreEqual(2, Save.Data.jets); Assert.AreEqual(2, Save.Data.upgrades[4]); Assert.AreEqual(40, Save.Data.coins);
                Save.Data.jets--; Save.Keep(); Save.UseSlot(slot); Assert.AreEqual(1, Save.Data.jets);
            }
            finally { PlayerPrefs.DeleteKey(slot); Save.UseSlot(null); }
        }
    }
}
