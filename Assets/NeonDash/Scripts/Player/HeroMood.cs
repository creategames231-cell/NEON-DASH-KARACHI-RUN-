using UnityEngine;

namespace NeonDash
{
    /// <summary>What the hero shows of what he feels: short gestures of the arms while his legs run on, his face, a glance over the shoulder, and joy about a new coat.</summary>
    [DefaultExecutionOrder(46)]
    public sealed class HeroMood : MonoBehaviour
    {
        static readonly int Cheer = Animator.StringToHash("Cheer"), Wipe = Animator.StringToHash("Wipe"), Shiver = Animator.StringToHash("Shiver"), Wave = Animator.StringToHash("Wave");
        [SerializeField] GameFlow flow;
        [SerializeField] RunnerMotor motor;
        [SerializeField] TalkDirector talk;
        [SerializeField] PoliceChaser police;
        [SerializeField] WeatherDirector weather;
        [SerializeField] HeroAnimator body;
        [SerializeField] HeroFace face;
        [SerializeField] ParticleSystem joy;
        [Tooltip("Seconds between two complaints of his body about heat or cold."), SerializeField] Vector2 bother = new Vector2(9f, 15f);
        Animator animator; int layer; float left, weight, nextBother = 6f; Coat worn;

        /// <summary>For tests: a gesture is being shown.</summary>
        public bool Busy => left > 0f;

        void Awake() { animator = body.GetComponent<Animator>(); layer = animator.GetLayerIndex("Gesture"); }
        void OnEnable() { talk.Said += OnSaid; police.Stumbled += OnStumble; flow.StateChanged += OnState; weather.Changed += OnDress; worn = weather.Wearing; }
        void OnDisable() { talk.Said -= OnSaid; police.Stumbled -= OnStumble; flow.StateChanged -= OnState; weather.Changed -= OnDress; }

        void OnState(GameState s) { left = 0f; if (s == GameState.Ready || s == GameState.Menu) { face.Rest(); nextBother = 5f; } if (s == GameState.GameOver) face.Feel(Mood.Scared, 2.5f); }

        void OnStumble(int hits) { face.Feel(Mood.Scared, 2.2f); Glance(1.0f); }
        /// <summary>To the side where the officer runs.</summary>
        void Glance(float seconds) => face.LookBack(police.transform.position.x - motor.transform.position.x, seconds);

        void OnSaid(TalkLine l)
        {
            if (l == null) { face.Talk = 0f; return; }
            if (l.who != Speaker.Hero) return;
            switch (talk.Topic)
            {
                case TalkTopic.ManyCoins: case TalkTopic.GoodJump: case TalkTopic.SpeedChai: case TalkTopic.RainReady: case TalkTopic.ColdReady: Show(Cheer, 1.0f); face.Feel(Mood.Happy, l.Seconds); break;
                case TalkTopic.NearMiss: case TalkTopic.PoliceGone: case TalkTopic.Saved: Show(Wipe, 0.95f); face.Feel(Mood.Scared, 0.6f); break;
                case TalkTopic.PoliceClose: case TalkTopic.LastChance: face.Feel(Mood.Scared, l.Seconds); Glance(0.9f); break;
                case TalkTopic.NakaEscaped: case TalkTopic.Jetpack: case TalkTopic.ChaiStall: Show(Wave, 1.1f); face.Feel(Mood.Happy, l.Seconds); break;
                case TalkTopic.ColdStart: Show(Shiver, 1.3f); face.Feel(Mood.Strained, l.Seconds); break;
                case TalkTopic.HotStart: case TalkTopic.HotCoat: Show(Wipe, 1.1f); face.Feel(Mood.Strained, l.Seconds); break;
                case TalkTopic.WearRaincoat: case TalkTopic.WearJacket: face.Feel(Mood.Happy, l.Seconds + 0.6f); break;
            }
        }

        /// <summary>A coat put on in the menu, in the shop or after a run: he turns once and throws his arms up.</summary>
        void OnDress()
        {
            var now = weather.Wearing; if (now == worn) return; worn = now;
            if (now == Coat.None || flow.State != GameState.Menu) return;
            body.Twirl(); left = 1.5f; animator.CrossFadeInFixedTime(Cheer, 0.1f, layer, 0f); face.Feel(Mood.Happy, 2.4f); joy.Play();
        }

        void Show(int gesture, float seconds) { if (flow.State != GameState.Running || !Free) return; left = seconds; animator.CrossFadeInFixedTime(gesture, 0.08f, layer, 0f); }
        /// <summary>His arms are not needed for anything else.</summary>
        bool Free => motor.Vertical.Phase == VerticalPhase.Ground && motor.SinceStumble > 0.6f || motor.Vertical.Phase == VerticalPhase.Fly;

        void Update()
        {
            float dt = Time.deltaTime; if (dt <= 0f) return;
            face.Talk = talk.Speaking && talk.Line.who == Speaker.Hero ? talk.Loudness : 0f;
            if (flow.State == GameState.Running)
            {
                if (!Free) left = 0f;
                bool hot = weather.Current == Weather.Hot, cold = weather.Current == Weather.Cold && weather.Hindered;
                if ((hot || cold) && (nextBother -= dt) <= 0f) { nextBother = Random.Range(bother.x, bother.y) * (weather.Hindered ? 0.7f : 1f); if (left <= 0f) { Show(hot ? Wipe : Shiver, 1.1f); face.Feel(Mood.Strained, 1.4f); } }
            }
            left -= dt; weight = Mathf.MoveTowards(weight, left > 0f ? 1f : 0f, dt * (left > 0f ? 9f : 7f)); animator.SetLayerWeight(layer, Mathf.SmoothStep(0f, 1f, weight));
        }
    }
}
