using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace NeonDash.Tests
{
    public class TalkTests
    {
        static TalkBank Bank(params (TalkTopic topic, int talks, int weight, float chance, float rest, float fresh)[] topics)
        {
            var b = ScriptableObject.CreateInstance<TalkBank>(); var talks = new List<Talk>();
            foreach (var t in topics) for (int i = 0; i < t.talks; i++) talks.Add(new Talk { topic = t.topic, lines = new[] { new TalkLine { id = $"{t.topic}{i}", text = "Oye!" } } });
            b.talks = talks.ToArray(); b.manners = topics.Select(t => new TalkManner { topic = t.topic, weight = t.weight, chance = t.chance, rest = t.rest, fresh = t.fresh }).ToArray(); return b;
        }

        [Test] public void Nothing_repeats_before_every_line_of_the_topic_was_heard()
        {
            var p = new TalkPlanner(Bank((TalkTopic.Street, 5, 10, 1f, 0f, 1f)), 3); float now = 0f; string before = "";
            for (int round = 0; round < 20; round++)
            {
                var heard = new HashSet<string>();
                for (int i = 0; i < 5; i++) { now += 10f; Assert.IsTrue(p.Raise(TalkTopic.Street, now)); var t = p.Take(now, out _); Assert.AreNotEqual(before, t.lines[0].id, "twice in a row"); before = t.lines[0].id; Assert.IsTrue(heard.Add(before)); p.Finished(now + 1f); }
            }
        }

        [Test] public void One_speaks_at_a_time_and_only_something_urgent_cuts_in()
        {
            var p = new TalkPlanner(Bank((TalkTopic.Street, 2, 10, 1f, 0f, 9f), (TalkTopic.ChaiStall, 2, 28, 1f, 0f, 9f), (TalkTopic.NakaAhead, 2, 72, 1f, 0f, 9f)), 1);
            p.Raise(TalkTopic.Street, 0f); Assert.AreEqual(TalkTopic.Street, p.Take(0f, out _).topic);
            p.Raise(TalkTopic.ChaiStall, 0.1f); Assert.IsNull(p.Take(0.1f, out _), "a stall does not cut anybody short");
            p.Raise(TalkTopic.NakaAhead, 0.2f); Assert.AreEqual(TalkTopic.NakaAhead, p.Take(0.2f, out _).topic);
            p.Finished(2f); Assert.IsNull(p.Take(2.5f, out _), "a pause after somebody spoke"); Assert.AreEqual(TalkTopic.ChaiStall, p.Take(5f, out _).topic);
        }

        [Test] public void Old_news_is_not_told_and_a_topic_rests()
        {
            var p = new TalkPlanner(Bank((TalkTopic.NearMiss, 3, 40, 1f, 11f, 0.6f)), 1);
            p.Raise(TalkTopic.NearMiss, 0f); Assert.IsNull(p.Take(1f, out _));
            Assert.IsTrue(p.Raise(TalkTopic.NearMiss, 2f, -1f)); Assert.IsNotNull(p.Take(2f, out float side)); Assert.AreEqual(-1f, side); p.Finished(3f);
            Assert.IsFalse(p.Raise(TalkTopic.NearMiss, 8f)); Assert.IsTrue(p.Raise(TalkTopic.NearMiss, 13.1f));
        }

        [Test] public void Sometimes_nobody_says_anything()
        {
            var p = new TalkPlanner(Bank((TalkTopic.GoodJump, 3, 20, 0.25f, 0f, 1f)), 5); int said = 0;
            for (int i = 0; i < 1000; i++) if (p.Raise(TalkTopic.GoodJump, i * 10f)) { said++; p.Take(i * 10f, out _); p.Finished(i * 10f + 1f); }
            Assert.That(said, Is.InRange(180, 320));
        }

        [Test] public void The_real_lines_are_complete_short_and_readable()
        {
            var b = AssetDatabase.LoadAssetAtPath<TalkBank>("Assets/NeonDash/Data/Talk_Karachi.asset"); Assert.IsNotNull(b); var ids = new HashSet<string>();
            foreach (TalkTopic t in Enum.GetValues(typeof(TalkTopic))) { Assert.IsTrue(b.talks.Any(x => x.topic == t), $"nobody ever talks about {t}"); Assert.AreEqual(1, b.manners.Count(x => x.topic == t), $"{t} has no manner"); }
            Assert.AreEqual(Enum.GetValues(typeof(Speaker)).Length, b.voices.Length);
            foreach (var l in b.talks.SelectMany(t => t.lines)) { Assert.IsTrue(ids.Add(l.id), l.id); Assert.That(l.text.Length, Is.InRange(5, 48), l.text); Assert.That(l.Seconds, Is.InRange(0.8f, 4.5f), $"{l.id} takes {l.Seconds} s"); }
            foreach (var t in b.talks) Assert.That(t.lines.Length, Is.InRange(1, 2));
        }
    }
}
