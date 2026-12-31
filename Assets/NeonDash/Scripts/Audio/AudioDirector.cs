using UnityEngine;

namespace NeonDash
{
    /// <summary>Music, street ambience and every effect. Listens to the game; nothing else needs to know about sound.</summary>
    [DefaultExecutionOrder(40)]
    public sealed class AudioDirector : MonoBehaviour
    {
        [SerializeField] GameFlow flow;
        [SerializeField] RunnerMotor motor;
        [SerializeField] ObstacleField obstacles;
        [SerializeField] PickupField pickups;
        [SerializeField] RunnerPowers powers;
        [SerializeField, Tooltip("Optional: rain, and the thunder after a flash.")] WeatherDirector weather;
        [SerializeField] WeatherView sky;
        [SerializeField, Tooltip("Optional: the siren of a police naka.")] NakaView naka;
        [SerializeField, Tooltip("Optional: the music steps back while somebody speaks.")] TalkDirector talk;
        [Header("Music")]
        [SerializeField] AudioClip menuMusic;
        [SerializeField] AudioClip runMusic;
        [Header("Loops")]
        [SerializeField] AudioClip street;
        [SerializeField] AudioClip engine, jet, rain, siren, tea;
        [Header("Effects")]
        [SerializeField] AudioClip coin;
        [SerializeField] AudioClip jump, slide, land, stepA, stepB, crash, power, powerEnd, shieldBreak, boost, horn, click, buy, whistle, thunder, splash, busHorn, airBrake, cartBell;

        AudioSource menuSource, runSource, streetSource, engineSource, jetSource, rainSource, sirenSource, teaSource;
        readonly AudioSource[] voices = new AudioSource[10];
        int voice, streak; float lastCoin, stepIn; bool left;
        VerticalPhase phase; Transform honked; float thunderIn;

        void Awake()
        {
            menuSource = Loop(menuMusic); runSource = Loop(runMusic); streetSource = Loop(street); engineSource = Loop(engine); jetSource = Loop(jet); rainSource = Loop(rain); sirenSource = Loop(siren); teaSource = Loop(tea);
            for (int i = 0; i < voices.Length; i++) { voices[i] = gameObject.AddComponent<AudioSource>(); voices[i].playOnAwake = false; voices[i].spatialBlend = 0f; }
        }

        AudioSource Loop(AudioClip c)
        {
            var s = gameObject.AddComponent<AudioSource>(); s.clip = c; s.loop = true; s.volume = 0f; s.spatialBlend = 0f; s.playOnAwake = false; s.Play(); return s;
        }

        void OnEnable()
        {
            flow.StateChanged += OnState; pickups.CoinTaken += OnCoin; powers.Timers.Started += OnPower; powers.Timers.Ended += OnPowerEnd; powers.ShieldBroke += OnShield; obstacles.Knocked += OnKnock; obstacles.Happens += OnHappens; sky.Flashed += OnFlash; sky.Splashed += OnSplash;
        }

        void OnDisable()
        {
            flow.StateChanged -= OnState; pickups.CoinTaken -= OnCoin; powers.Timers.Started -= OnPower; powers.Timers.Ended -= OnPowerEnd; powers.ShieldBroke -= OnShield; obstacles.Knocked -= OnKnock; obstacles.Happens -= OnHappens; sky.Flashed -= OnFlash; sky.Splashed -= OnSplash;
        }

        void Play(AudioClip c, float volume = 1f, float pitch = 1f, float pan = 0f)
        {
            var s = voices[voice = (voice + 1) % voices.Length];
            s.clip = c; s.volume = volume * Save.Data.sound; s.pitch = pitch; s.panStereo = pan; s.Play();
        }

        // Called by the buttons.
        public void Click() => Play(click, 0.7f);
        public void Buy() => Play(buy, 0.9f);

        /// <summary>The officer at the naka has seen him.</summary>
        public void Whistle(float volume = 0.7f) => Play(whistle, volume, Random.Range(0.95f, 1.06f));
        void OnHappens(StreetEvent e, Transform at)
        {
            float pan = Mathf.Clamp(at.position.x * 0.12f, -0.6f, 0.6f);
            if (e == StreetEvent.FastBike) { Play(horn, 0.6f, 1.45f, pan); again = 0.55f; } else if (e == StreetEvent.BusStop) { Play(busHorn, 0.55f, 1f, pan); brakeIn = 1.15f; } else if (e == StreetEvent.Cart) Play(cartBell, 0.55f, 1f, pan); else if (e == StreetEvent.LaneRickshaw) Play(horn, 0.5f, 1f, pan);
        }
        float again, brakeIn;
        void OnSplash() => Play(splash, 0.38f, Random.Range(0.88f, 1.15f));
        void OnFlash() => thunderIn = Random.Range(0.5f, 1.4f);

        void OnState(GameState s)
        {
            if (s == GameState.GameOver) Play(crash);
            if (s == GameState.Ready) { runSource.time = 0f; honked = null; }
        }

        void OnCoin(Vector3 at)
        {
            // A line of coins climbs in pitch, then starts again after a pause.
            streak = Time.time - lastCoin < 0.5f ? Mathf.Min(streak + 1, 12) : 0; lastCoin = Time.time;
            Play(coin, 0.55f, Mathf.Pow(2f, streak / 24f));
        }

        void OnPower(PowerUp k) { if (flow.State != GameState.Running) return; Play(power, 0.9f); if (k == PowerUp.SpeedBoost) Play(boost, 0.9f); }
        void OnPowerEnd(PowerUp k) { if (flow.State == GameState.Running) Play(powerEnd, 0.6f); }
        void OnShield() => Play(shieldBreak);
        void OnKnock(Vector3 at) => Play(crash, 0.45f, 1.35f);

        void Update()
        {
            float dt = Time.unscaledDeltaTime, music = Save.Data.music, sound = Save.Data.sound;
            if (talk != null && talk.Speaking) music *= 0.5f;
            var state = flow.State; bool running = state == GameState.Running;
            Fade(menuSource, state == GameState.Menu ? music : 0f, dt * 1.6f);
            Fade(runSource, state == GameState.Menu ? 0f : music * (running || state == GameState.Ready ? 0.85f : 0.3f), dt * 1.6f);
            Fade(streetSource, sound * (state == GameState.Menu ? 0.35f : 0.28f), dt);
            Fade(rainSource, weather.Current == Weather.Rain ? sound * (state == GameState.Menu ? 0.3f : 0.42f) : 0f, dt);
            Fade(sirenSource, running && naka != null ? sound * 0.3f * naka.Siren * naka.Siren : 0f, dt);
            Tea(sound, dt);
            if (again > 0f && (again -= dt) <= 0f) Play(horn, 0.6f, 1.5f); if (brakeIn > 0f && (brakeIn -= dt) <= 0f) Play(airBrake, 0.6f);
            if (thunderIn > 0f && (thunderIn -= dt) <= 0f) Play(thunder, 0.75f, Random.Range(0.9f, 1.1f));
            Fade(jetSource, running && powers.Timers.Has(PowerUp.Jetpack) ? sound * 0.6f : 0f, dt * 4f);

            float loud = 0f; var near = obstacles.NearestMoving;
            if (running && near != null)
            {
                Vector3 to = near.position - motor.transform.position; float far = Mathf.Abs(to.z);
                loud = sound * 0.55f * Mathf.Clamp01(1f - far / 45f); engineSource.panStereo = Mathf.Clamp(to.x * 0.22f, -0.7f, 0.7f); engineSource.pitch = to.z > 0f ? 1.08f : 0.92f;
                if (to.z > 4f && to.z < 24f && near != honked) { honked = near; if (Random.value < 0.45f) Play(horn, 0.45f, Random.Range(0.94f, 1.08f), engineSource.panStereo); }
            }
            Fade(engineSource, loud, dt * 3f);
            if (running) Feet(Time.deltaTime);
            phase = motor.Vertical.Phase;
        }

        /// <summary>Glasses, spoons and the hiss of the kettle, when he runs past a dhaba.</summary>
        void Tea(float sound, float dt)
        {
            float loud = 0f; Vector3 me = motor.transform.position;
            foreach (var s in TalkSpot.Open) if (s.topic == TalkTopic.ChaiStall) { Vector3 to = s.transform.position - me; float l = Mathf.Clamp01(1f - Mathf.Abs(to.z) / 24f); if (l > loud) { loud = l; teaSource.panStereo = Mathf.Clamp(to.x * 0.09f, -0.6f, 0.6f); } }
            Fade(teaSource, sound * 0.5f * loud * loud, dt * 2f);
        }

        void Feet(float dt)
        {
            var now = motor.Vertical.Phase;
            if (now != phase)
            {
                if (now == VerticalPhase.Air && phase != VerticalPhase.Fly) Play(jump, 0.7f, Random.Range(0.95f, 1.05f));
                else if (now == VerticalPhase.Slide) Play(slide, 0.8f);
                else if (now == VerticalPhase.Ground && phase == VerticalPhase.Air) { Play(land, 0.7f); stepIn = 0.2f; }
            }
            if (now != VerticalPhase.Ground || motor.Speed < 2f || (stepIn -= dt) > 0f) return;
            stepIn = Mathf.Lerp(0.33f, 0.235f, Mathf.InverseLerp(motor.Config.startSpeed, motor.Config.maxSpeed, motor.Speed));
            left = !left; Play(left ? stepA : stepB, 0.35f, Random.Range(0.93f, 1.07f));
        }

        static void Fade(AudioSource s, float to, float step) => s.volume = Mathf.MoveTowards(s.volume, to, step);
    }
}
