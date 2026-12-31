using System.Collections.Generic;

namespace NeonDash
{
    /// <summary>Decides who speaks next. One at a time, nothing stale, and no line comes back before all others of its topic were heard. Plain class, so it can be tested without a scene.</summary>
    public sealed class TalkPlanner
    {
        struct Wish { public TalkTopic topic; public float until, side; }

        readonly TalkBank bank; readonly System.Random random;
        readonly Dictionary<TalkTopic, TalkManner> manners = new Dictionary<TalkTopic, TalkManner>();
        readonly Dictionary<TalkTopic, List<Talk>> all = new Dictionary<TalkTopic, List<Talk>>(), deck = new Dictionary<TalkTopic, List<Talk>>();
        readonly Dictionary<TalkTopic, float> restUntil = new Dictionary<TalkTopic, float>();
        readonly Dictionary<TalkTopic, Talk> last = new Dictionary<TalkTopic, Talk>();
        readonly List<Wish> wishes = new List<Wish>();
        float quietUntil;

        /// <summary>What is being said now. Null: silence.</summary>
        public Talk Speaking { get; private set; }

        public TalkPlanner(TalkBank bank, int seed)
        {
            this.bank = bank; random = new System.Random(seed);
            foreach (var m in bank.manners) manners[m.topic] = m;
            foreach (var t in bank.talks) { if (!all.TryGetValue(t.topic, out var l)) all[t.topic] = l = new List<Talk>(); l.Add(t); }
        }

        /// <summary>Something happened that somebody could say something about. side: -1 left of the road, 1 right.</summary>
        public bool Raise(TalkTopic topic, float now, float side = 0f)
        {
            if (!all.ContainsKey(topic) || !manners.TryGetValue(topic, out var m)) return false;
            if (restUntil.TryGetValue(topic, out float rest) && now < rest) return false;
            for (int i = 0; i < wishes.Count; i++) if (wishes[i].topic == topic) return false;
            if (random.NextDouble() >= m.chance) { restUntil[topic] = now + m.rest * 0.35f; return false; }      // he keeps quiet this time
            wishes.Add(new Wish { topic = topic, until = now + m.fresh, side = side }); return true;
        }

        /// <summary>No longer true, so nobody says it any more.</summary>
        public void Forget(TalkTopic topic) => wishes.RemoveAll(w => w.topic == topic);

        /// <summary>What to say now, if anything. The caller starts it at once, also when something else is still being said.</summary>
        public Talk Take(float now, out float side)
        {
            side = 0f; int best = -1, weight = int.MinValue;
            for (int i = wishes.Count - 1; i >= 0; i--) if (now > wishes[i].until) wishes.RemoveAt(i);
            for (int i = 0; i < wishes.Count; i++) { int w = manners[wishes[i].topic].weight; if (w > weight) { weight = w; best = i; } }
            if (best < 0) return null;
            if (Speaking != null ? weight < manners[Speaking.topic].weight + bank.cuts : now < quietUntil && weight < bank.urgent) return null;
            var wish = wishes[best]; wishes.RemoveAt(best); side = wish.side; restUntil[wish.topic] = now + manners[wish.topic].rest;
            return Speaking = Draw(wish.topic);
        }

        /// <summary>The last word was spoken.</summary>
        public void Finished(float now) { Speaking = null; quietUntil = now + bank.pause; }

        /// <summary>A new run. What was heard stays remembered, so the next run brings other lines.</summary>
        public void Clear() { wishes.Clear(); Speaking = null; quietUntil = 0f; restUntil.Clear(); }

        Talk Draw(TalkTopic topic)
        {
            if (!deck.TryGetValue(topic, out var cards)) deck[topic] = cards = new List<Talk>();
            bool fresh = cards.Count == 0; if (fresh) cards.AddRange(all[topic]);
            int pick = random.Next(cards.Count);
            if (fresh && cards.Count > 1 && last.TryGetValue(topic, out var heard) && cards[pick] == heard) pick = (pick + 1) % cards.Count;      // not twice in a row across two rounds
            var t = cards[pick]; cards.RemoveAt(pick); last[topic] = t; return t;
        }
    }
}
