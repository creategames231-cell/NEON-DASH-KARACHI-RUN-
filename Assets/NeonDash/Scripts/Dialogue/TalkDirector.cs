using System;
using UnityEngine;

namespace NeonDash
{
    /// <summary>Listens to the run and lets the street talk: turns what happens into topics, plays the chosen lines one after another and tells the subtitles and the faces about them.</summary>
    [DefaultExecutionOrder(45)]
    public sealed class TalkDirector : MonoBehaviour
    {
        [SerializeField] TalkBank bank;
        [SerializeField] GameFlow flow;
        [SerializeField] RunnerMotor motor;
        [SerializeField] ObstacleField obstacles;
        [SerializeField] PickupField pickups;
        [SerializeField] RunnerPowers powers;
        [SerializeField] PoliceChaser police;
        [SerializeField] WeatherDirector weather;
        [Tooltip("Seconds into the opening scene at which the officer shouts."), SerializeField] float shout = 0.45f;
        [Tooltip("Seconds of running after which somebody mentions the weather."), SerializeField] float weatherAfter = 7f;
        [Tooltip("Coins in one run between two remarks about money."), SerializeField] int coinsEach = 60;
        [Tooltip("Seconds of nothing going on after which somebody in the street says something."), SerializeField] Vector2 street = new Vector2(13f, 24f);

        public TalkBank Bank => bank;
        /// <summary>The line heard now. Null: silence.</summary>
        public TalkLine Line { get; private set; }
        public bool Speaking => Line != null;
        /// <summary>What that line is about.</summary>
        public TalkTopic Topic => talk != null ? talk.topic : default;
        /// <summary>A line starts, or null when it is quiet again.</summary>
        public event Action<TalkLine> Said;
        /// <summary>How loud the voice is at this moment, for moving lips. 0 to 1.</summary>
        public float Loudness { get; private set; }

        TalkPlanner planner; AudioSource voice; Talk talk; int part; float clock, left, side, runFor, nextStreet, afterNaka; int coins; bool shouted, weatherSaid, chased, nakaSeen, paused; Coat worn;
        readonly float[] wave = new float[128];

        void Awake()
        {
            planner = new TalkPlanner(bank, Environment.TickCount);
            voice = gameObject.AddComponent<AudioSource>(); voice.playOnAwake = false; voice.spatialBlend = 0f; voice.priority = 10;
        }

        void OnEnable()
        {
            flow.StateChanged += OnState; pickups.CoinTaken += OnCoin; powers.Timers.Started += OnPower; powers.ShieldBroke += OnSaved; police.Stumbled += OnStumble; obstacles.Passed += OnPassed; obstacles.Happens += OnHappens; weather.Changed += OnDress; worn = weather.Wearing; OnState(flow.State);
        }
        void OnDisable()
        {
            flow.StateChanged -= OnState; pickups.CoinTaken -= OnCoin; powers.Timers.Started -= OnPower; powers.ShieldBroke -= OnSaved; police.Stumbled -= OnStumble; obstacles.Passed -= OnPassed; obstacles.Happens -= OnHappens; weather.Changed -= OnDress; Hush();
        }

        /// <summary>Something happened that somebody could say something about.</summary>
        public void Raise(TalkTopic topic, float from = 0f) => planner.Raise(topic, clock, from);

        void OnState(GameState s)
        {
            if (s == GameState.Ready) { Hush(); planner.Clear(); shouted = weatherSaid = nakaSeen = false; chased = true; coins = 0; runFor = 0f; nextStreet = UnityEngine.Random.Range(street.x, street.y); }
            else if (s == GameState.Menu) { Hush(); planner.Clear(); }
            else if (s == GameState.GameOver) { planner.Forget(TalkTopic.LastChance); Raise(TalkTopic.Caught); }
        }

        void OnCoin(Vector3 at) { if (++coins % coinsEach == 0) Raise(TalkTopic.ManyCoins); }
        void OnSaved() => Raise(TalkTopic.Saved);
        void OnPower(PowerUp k) { if (flow.State != GameState.Running) return; if (k == PowerUp.Jetpack) Raise(TalkTopic.Jetpack); else if (k == PowerUp.SpeedBoost) Raise(TalkTopic.SpeedChai); }
        void OnStumble(int hitsLeft) { chased = true; Raise(hitsLeft > 1 ? TalkTopic.PoliceClose : TalkTopic.LastChance); }
        void OnPassed(PassKind how, ObstacleType what) { if (how == PassKind.Barely) Raise(TalkTopic.NearMiss); else if (how == PassKind.Over) Raise(TalkTopic.GoodJump); }

        void OnHappens(StreetEvent e, Transform at) => Raise(e == StreetEvent.Pedestrian ? TalkTopic.PedestrianCrossing : e == StreetEvent.Cart ? TalkTopic.CartCrossing : e == StreetEvent.FastBike ? TalkTopic.FastBike : e == StreetEvent.BusStop ? TalkTopic.BusStopping : TalkTopic.LaneRickshaw, Mathf.Clamp(at.position.x * 0.4f, -1f, 1f));

        /// <summary>He puts something on or takes it off, in the menu or after a run.</summary>
        void OnDress()
        {
            var now = weather.Wearing; if (now == worn) return; worn = now;
            if (flow.State == GameState.Running) return;
            planner.Forget(TalkTopic.WearRaincoat); planner.Forget(TalkTopic.WearJacket); planner.Forget(TalkTopic.CoatOff);
            Raise(now == Coat.Raincoat ? TalkTopic.WearRaincoat : now == Coat.Jacket ? TalkTopic.WearJacket : TalkTopic.CoatOff);
        }

        void Update()
        {
            bool stop = flow.State == GameState.Paused; if (stop != paused) { paused = stop; if (stop) voice.Pause(); else voice.UnPause(); }
            if (stop) return;
            float dt = Time.deltaTime; clock += dt;
            if (flow.State == GameState.Ready && !shouted && flow.ReadyFor > shout) { shouted = true; Raise(TalkTopic.ChaseStart); }
            if (flow.State == GameState.Running) Watch(dt);

            var next = planner.Take(clock, out float from);
            if (next != null) { talk = next; part = 0; side = from; Say(talk.lines[0]); }
            else if (Line != null && (left -= dt) <= 0f) { if (++part < talk.lines.Length) Say(talk.lines[part]); else { planner.Finished(clock); Quiet(); } }
            Listen();
        }

        void Watch(float dt)
        {
            runFor += dt; float speed = Mathf.Max(motor.Speed, 6f);
            if (!weatherSaid && runFor > weatherAfter)
            {
                weatherSaid = true; var w = weather.Current;
                if (w == Weather.Rain) Raise(weather.Bonus ? TalkTopic.RainReady : TalkTopic.RainStart); else if (w == Weather.Cold) Raise(weather.Bonus ? TalkTopic.ColdReady : TalkTopic.ColdStart); else if (w == Weather.Hot) Raise(weather.Hindered ? TalkTopic.HotCoat : TalkTopic.HotStart);
            }

            // he has shaken the officer off
            bool near = police.Shown && police.Rules.Near; if (chased && !near && runFor > 2f) { chased = false; if (!powers.Timers.Has(PowerUp.Jetpack)) Raise(TalkTopic.PoliceGone); }

            // the naka: called out from far away, and once more when he is through
            bool ahead = obstacles.NakaAhead(out _, out float gap);
            if (ahead && !nakaSeen && gap < Mathf.Max(70f, speed * 3.6f)) { nakaSeen = true; planner.Forget(TalkTopic.Street); Raise(TalkTopic.NakaAhead); }
            if (nakaSeen && (!ahead || gap > 150f)) { nakaSeen = false; afterNaka = 0.25f; planner.Forget(TalkTopic.NakaAhead); }
            if (afterNaka > 0f && (afterNaka -= dt) <= 0f) Raise(TalkTopic.NakaEscaped);

            // the people at the roadside, just before he reaches them
            if (motor.Vertical.Phase != VerticalPhase.Fly)
                foreach (var s in TalkSpot.Open)
                {
                    if (s.Called) continue; float to = s.transform.position.z - motor.transform.position.z;
                    if (to > speed * 1.9f) continue; s.Called = true; if (to > speed * 0.4f) Raise(s.topic, Mathf.Sign(s.transform.position.x)); nextStreet = Mathf.Max(nextStreet, 5f);
                }
            if ((nextStreet -= dt) <= 0f) { nextStreet = UnityEngine.Random.Range(street.x, street.y); Raise(TalkTopic.Street, UnityEngine.Random.value < 0.5f ? -1f : 1f); }
        }

        void Say(TalkLine l)
        {
            Line = l; left = l.Seconds; voice.Stop();
            if (l.clip != null)
            {
                bool streetVoice = l.who != Speaker.Hero && l.who != Speaker.Police; voice.clip = l.clip; voice.panStereo = streetVoice ? side * 0.45f : 0f; voice.volume = Save.Data.voice * bank.voices[(int)l.who].volume; voice.Play();
            }
            Said?.Invoke(l);
        }

        void Quiet() { if (Line == null) return; Line = null; voice.Stop(); Said?.Invoke(null); }
        void Hush() { talk = null; left = 0f; Quiet(); }

        void Listen()
        {
            float to = 0f;
            if (Line != null && voice.isPlaying) { voice.GetOutputData(wave, 0); foreach (float v in wave) to += v * v; to = Mathf.Clamp01(Mathf.Sqrt(to / wave.Length) / Mathf.Max(0.02f, voice.volume) * 4.5f); }
            else if (Line != null && Line.clip == null) to = Mathf.Abs(Mathf.Sin(clock * 13f)) * 0.6f;
            Loudness = Mathf.Lerp(Loudness, to, 1f - Mathf.Exp(-22f * Time.deltaTime));
        }
    }
}
