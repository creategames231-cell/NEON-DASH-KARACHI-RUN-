using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace NeonDash.Tests
{
    public sealed class WeatherTests
    {
        const float Dt = 1f / 60f;
        static ObstacleSet Real => AssetDatabase.LoadAssetAtPath<ObstacleSet>("Assets/NeonDash/Data/Obstacles_Karachi.asset");
        static ShopCatalog Shop => AssetDatabase.LoadAssetAtPath<ShopCatalog>("Assets/NeonDash/Data/ShopCatalog.asset");

        [Test] public void OnlyTheRightCoatHelps()
        {
            Assert.IsTrue(WeatherRules.Hinders(Weather.Rain, Coat.None)); Assert.IsTrue(WeatherRules.Hinders(Weather.Rain, Coat.Jacket)); Assert.IsFalse(WeatherRules.Hinders(Weather.Rain, Coat.Raincoat));
            Assert.IsTrue(WeatherRules.Hinders(Weather.Cold, Coat.None)); Assert.IsTrue(WeatherRules.Hinders(Weather.Cold, Coat.Raincoat)); Assert.IsFalse(WeatherRules.Hinders(Weather.Cold, Coat.Jacket));
            Assert.IsFalse(WeatherRules.Hinders(Weather.Hot, Coat.None)); Assert.IsTrue(WeatherRules.Hinders(Weather.Hot, Coat.Jacket));
            foreach (Coat c in Enum.GetValues(typeof(Coat))) { Assert.IsFalse(WeatherRules.Hinders(Weather.Clear, c)); Assert.IsFalse(WeatherRules.Protected(Weather.Clear, c)); }
        }

        /// <summary>In the worst weather and the wrong clothes he still gets over everything that is meant to be jumped.</summary>
        [Test] public void EveryJumpStaysPossibleInAnyWeather([Values] Weather w, [Values] Coat c)
        {
            var h = WeatherRules.For(w, c); var cfg = ScriptableObject.CreateInstance<RunnerConfig>(); var set = Real;
            foreach (var t in set.types)
            {
                if (t.pass != PassBy.Jump) continue;
                foreach (float at in new[] { t.from, 3000f })
                {
                    float speed = cfg.SpeedAt(at) * h.speed, need = 2f * (t.halfLength + 0.2f) / speed, above = 0f; var v = new VerticalMover(cfg.jumpHeight * h.jump, cfg.jumpTime * Mathf.Sqrt(h.jump), cfg.slideTime, cfg.commandBuffer);
                    v.Jump(); while (v.Phase == VerticalPhase.Air) { v.Tick(0.002f); if (v.Y > t.top - 0.12f) above += 0.002f; }
                    Assert.Greater(above, need + 0.08f, $"{t.name} at {at:F0} m in {w} with {c}");       // at least 0.08 s to spare
                }
            }
        }

        [Test] public void SlippingGoesPastTheLaneAndComesBack()
        {
            var dry = new LaneMover(2.5f, 0.2f); var wet = new LaneMover(2.5f, 0.26f, 0.32f); dry.Shift(1); wet.Shift(1); float most = 0f, dryMost = 0f;
            for (float t = 0; t < 1f; t += Dt) { float x = wet.X; dry.Tick(Dt); wet.Tick(Dt); most = Mathf.Max(most, wet.X); dryMost = Mathf.Max(dryMost, dry.X); Assert.Less(Mathf.Abs(wet.X - x), 0.5f, "no jumps"); }
            Assert.AreEqual(2.5f, dryMost, 0.001f); Assert.AreEqual(2.82f, most, 0.02f); Assert.AreEqual(2.5f, wet.X, 0.001f);
            wet.Shift(-1); wet.Tick(0.3f); wet.Shift(1); for (float t = 0; t < 1f; t += Dt) wet.Tick(Dt); Assert.AreEqual(2.5f, wet.X, 0.001f);
        }

        [Test] public void LiveAnswerIsRead()
        {
            Assert.IsTrue(LiveWeather.Read("{\"latitude\":24.875,\"current_units\":{\"temperature_2m\":\"C\",\"weather_code\":\"wmo code\"},\"current\":{\"time\":\"2026-12-31T10:00\",\"interval\":900,\"temperature_2m\":14.6,\"weather_code\":3}}", out float c, out int code)); Assert.AreEqual(14.6f, c, 0.01f); Assert.AreEqual(3, code);
            foreach (var bad in new[] { "", "{}", "<html>busy</html>", "{\"error\":true}", "{\"current\":{\"temperature_2m\":20}}" }) Assert.IsFalse(LiveWeather.Read(bad, out _, out _), bad);
            Assert.AreEqual(Weather.Cold, WeatherRules.FromLive(3, 14.6f)); Assert.AreEqual(Weather.Rain, WeatherRules.FromLive(63, 27f)); Assert.AreEqual(Weather.Rain, WeatherRules.FromLive(95, 30f)); Assert.AreEqual(Weather.Hot, WeatherRules.FromLive(0, 38f)); Assert.AreEqual(Weather.Clear, WeatherRules.FromLive(1, 28f));
        }

        [Test] public void WeatherIsMixedAndStartsDry()
        {
            var r = new System.Random(4); for (int i = 0; i < 50; i++) Assert.AreEqual(Weather.Clear, WeatherRules.Pick(i % 2, Weather.Rain, Weather.Clear, r));
            var seen = new Dictionary<Weather, int>(); var last = Weather.Clear;
            for (int i = 0; i < 4000; i++) { var w = WeatherRules.Pick(10, null, last, r); if (w != Weather.Clear) Assert.AreNotEqual(last, w); last = w; seen[w] = seen.TryGetValue(w, out int n) ? n + 1 : 1; }
            foreach (Weather w in Enum.GetValues(typeof(Weather))) Assert.Greater(seen[w], 300, w.ToString());
            int live = 0; for (int i = 0; i < 1000; i++) if (WeatherRules.Pick(10, Weather.Cold, Weather.Clear, r) == Weather.Cold) live++; Assert.Greater(live, 550); Assert.Less(live, 800);
        }

        [Test] public void RushHourFollowsKarachisClock()
        {
            Assert.IsTrue(WeatherRules.RushHour(new DateTime(2026, 12, 30, 13, 0, 0, DateTimeKind.Utc)));      // Wednesday 18:00
            Assert.IsFalse(WeatherRules.RushHour(new DateTime(2026, 12, 30, 18, 0, 0, DateTimeKind.Utc))); Assert.IsFalse(WeatherRules.RushHour(new DateTime(2027, 1, 3, 13, 0, 0, DateTimeKind.Utc)));   // night, Sunday
        }

        [Test] public void CoatsAreBoughtOnceAndTakenOff()
        {
            var s = Shop; var d = new SaveData { coins = s.Info(Coat.Raincoat).price - 1 };
            Assert.IsFalse(s.TryCoat(Coat.Raincoat, d)); Assert.AreEqual(0, d.coat); d.coins += 11;
            Assert.IsTrue(s.TryCoat(Coat.Raincoat, d)); Assert.AreEqual(10, d.coins); Assert.AreEqual(1, d.coat); Assert.IsTrue(d.Owns(Coat.Raincoat)); Assert.IsFalse(d.Owns(Coat.Jacket));
            Assert.IsFalse(s.TryCoat(Coat.Jacket, d)); Assert.AreEqual(1, d.coat);
            Assert.IsTrue(s.TryCoat(Coat.None, d)); Assert.AreEqual(0, d.coat); Assert.IsTrue(s.TryCoat(Coat.Raincoat, d)); Assert.AreEqual(10, d.coins, "not paid twice"); Assert.AreEqual(0, d.outfit);
        }

        /// <summary>Progress stored before there were coats is kept.</summary>
        [Test] public void OlderProgressLoads()
        {
            string was = Save.Slot; const string slot = "neondash.unittest";
            try
            {
                PlayerPrefs.SetString(slot, "{\"coins\":2597,\"bestDistance\":900,\"upgrades\":[1,0,0,0,2],\"owned\":5,\"outfit\":2,\"jets\":3,\"jetsGiven\":true}"); Save.UseSlot(slot); var d = Save.Data;
                Assert.AreEqual(2597, d.coins); Assert.AreEqual(2, d.outfit); Assert.AreEqual(3, d.jets); Assert.AreEqual(0, d.coat); Assert.IsFalse(d.Owns(Coat.Raincoat));
                PlayerPrefs.SetString(slot, "{\"coins\":5,\"coats\":1,\"coat\":2,\"jetsGiven\":true}"); Save.UseSlot(slot); Assert.AreEqual(0, Save.Data.coat, "a coat he does not own");
            }
            finally { PlayerPrefs.DeleteKey(slot); Save.UseSlot(was); }
        }

        [Test] public void EachCoatHidesTheKameezUnderIt([Values(Coat.Raincoat, Coat.Jacket)] Coat coat)
        {
            var hero = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/NeonDash/Prefabs/Karachi/Hero.prefab"));
            try
            {
                var so = new UnityEditor.SerializedObject(hero.GetComponent<OutfitView>()); var clothes = (SkinnedMeshRenderer)so.FindProperty("clothes").objectReferenceValue; var under = (Mesh)so.FindProperty("under").GetArrayElementAtIndex((int)coat - 1).objectReferenceValue; var full = clothes.sharedMesh;
                Assert.AreEqual(full.vertexCount, under.vertexCount); Assert.AreEqual(full.subMeshCount, under.subMeshCount, "same materials"); Assert.AreEqual(full.bindposes.Length, under.bindposes.Length, "same bones");
                Assert.Less(under.GetTriangles(0).Length, full.GetTriangles(0).Length * 0.85f, "something is hidden"); Assert.Greater(under.GetTriangles(0).Length, full.GetTriangles(0).Length * 0.2f, "the shalwar stays");
                var view = hero.GetComponent<OutfitView>(); view.Show(Coat.None); Assert.AreSame(full, clothes.sharedMesh, "asked before he is awake"); view.Show(coat); Assert.AreSame(under, clothes.sharedMesh); view.Show(Coat.None); Assert.AreSame(full, clothes.sharedMesh, "coat off again");
            }
            finally { UnityEngine.Object.DestroyImmediate(hero); }
        }

        [Test] public void NakasComeRegularlyWithOneOpenLane([Values(1, 2, 3, 4, 5, 6)] int seed, [Values] bool rush)
        {
            var set = Real; var cfg = ScriptableObject.CreateInstance<RunnerConfig>(); var p = new ObstaclePlanner(set, seed, rush); var row = new List<ObstacleSpawn>(); float last = 0f, end = set.quietStart; int count = 0, before = 0, pairs = 0; bool twice = false; var opened = new HashSet<int>();
            while (p.Cursor < 20000f)
            {
                float speed = cfg.SpeedAt(p.Cursor); end = p.Cursor; p.NextRow(speed, row); int shut = 0, n = 0; foreach (var s in row) if (set.types[s.type].arrests) { n++; shut |= 1 << (s.lane + 1); }
                if (n == 0) continue;
                Assert.AreEqual(2, n); Assert.AreEqual(2, row.Count, "nothing else beside it"); Assert.IsTrue(shut == 3 || shut == 5 || shut == 6); opened.Add(7 - shut);
                Assert.AreNotEqual(row[0].type, row[1].type, "one officer, not twins"); Assert.LessOrEqual(Mathf.Abs(row[0].at - row[1].at), 6.01f); float start = Mathf.Min(row[0].at - set.types[row[0].type].halfLength, row[1].at - set.types[row[1].type].halfLength); Assert.GreaterOrEqual((start - end) / speed, 1.99f, "time to change over");
                if (count == 0) Assert.Less(start, 520f); else if (start - last < set.nakaGap.x) { Assert.Greater(last, set.doubleNaka - 200f, "two in a row only later on"); Assert.AreNotEqual(before, shut, "the second one opens another lane"); Assert.IsFalse(twice, "never three"); twice = true; pairs++; } else { twice = false; Assert.Less(start - last, set.nakaGap.y + 300f); }
                last = start; before = shut; count++;
            }
            Assert.Greater(count, 20); Assert.AreEqual(3, opened.Count); Assert.Greater(pairs, 0);
        }

        /// <summary>Street events: announced, alone in their lane, two lanes free, time to see them coming, and all kinds in turn.</summary>
        [Test] public void StreetEventsAreFair([Values(1, 2, 3, 4, 5, 6)] int seed)
        {
            var set = Real; var cfg = ScriptableObject.CreateInstance<RunnerConfig>(); var p = new ObstaclePlanner(set, seed); var row = new List<ObstacleSpawn>(); var kinds = new HashSet<StreetEvent>(); int count = 0; StreetEvent last = StreetEvent.None; var recent = new List<StreetEvent>();
            while (p.Cursor < 12000f)
            {
                float speed = cfg.SpeedAt(p.Cursor), end = p.Cursor; p.NextRow(speed, row); if (row.Count == 0 || set.types[row[0].type].happening == StreetEvent.None) { foreach (var s in row) Assert.AreEqual(StreetEvent.None, set.types[s.type].happening); continue; }
                Assert.AreEqual(1, row.Count, "nothing beside it"); var o = row[0]; var t = set.types[o.type]; Assert.GreaterOrEqual(o.at - t.halfLength, set.firstEvent); Assert.GreaterOrEqual((o.at - t.halfLength - end) / speed, 1.55f, t.name); Assert.GreaterOrEqual(o.at, t.from);
                Assert.AreEqual(o.lane, o.LaneAt(o.at), 0.01f, "it is met in the lane that is marked"); Assert.AreEqual(o.at, o.TrackAt(o.at), 0.01f);
                // one and a quarter seconds before, whoever stands in a neighbouring lane that he does not come from is out of its way for good
                if (t.happening == StreetEvent.LaneRickshaw) Assert.AreEqual(o.lane, o.LaneAt(o.at - speed * 1.2f), 0.01f, "it has finished turning");
                if (t.motions == Motions.Walking) Assert.LessOrEqual((t.halfWidth + 0.24f) / cfg.laneWidth, 1f - (t.halfLength + 0.3f) / (speed * t.pace), t.name + " leaves the lanes beside it free");
                kinds.Add(t.happening); Assert.AreNotEqual(last, t.happening); last = t.happening; count++;
            }
            Assert.AreEqual(5, kinds.Count); Assert.Greater(count, 25);
        }
    }
}
