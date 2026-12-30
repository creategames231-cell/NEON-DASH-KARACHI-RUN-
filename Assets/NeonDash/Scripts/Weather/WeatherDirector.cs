using System;
using UnityEngine;

namespace NeonDash
{
    /// <summary>Decides the weather of each run beforehand, so the player can dress for it, and tells the runner how it makes him move.</summary>
    [DefaultExecutionOrder(-80)]     // after the score was banked, before the screens are drawn
    public sealed class WeatherDirector : MonoBehaviour
    {
        [SerializeField] RunnerMotor motor;
        [SerializeField] GameFlow flow;

        /// <summary>The weather outside now.</summary>
        public Weather Current { get; private set; }
        /// <summary>The weather of the run that starts next. While a run goes on, its own.</summary>
        public Weather Next { get; private set; }
        /// <summary>The same as in the real Karachi at this moment.</summary>
        public bool IsLive(Weather w) => LiveWeather.Known && LiveWeather.Kind == w;
        public Coat Wearing => (Coat)Save.Data.coat;
        /// <summary>Dressed right for bad weather in this run.</summary>
        public bool Bonus { get; private set; }
        /// <summary>The weather slows him down in this run.</summary>
        public bool Hindered { get; private set; }
        public event Action Changed;

        readonly System.Random random = new System.Random();
        bool chosen;

        void OnEnable() { flow.StateChanged += OnState; Save.Changed += Told; LiveWeather.Arrived += OnLive; }
        void OnDisable() { flow.StateChanged -= OnState; Save.Changed -= Told; LiveWeather.Arrived -= OnLive; }
        void Start() { Choose(Weather.Clear); Current = Next; StartCoroutine(LiveWeather.Ask()); Apply(); }

        void Choose(Weather last) => Next = WeatherRules.Pick(Save.Data.runs, LiveWeather.Known ? LiveWeather.Kind : (Weather?)null, last, random);
        void Told() => Changed?.Invoke();

        /// <summary>The first answer comes while the menu is open: choose again with it, unless the player already sees a promise.</summary>
        void OnLive() { if (flow.State == GameState.Menu && !chosen) { chosen = true; Choose(Weather.Clear); Current = Next; } Changed?.Invoke(); }

        void OnState(GameState s)
        {
            if (s == GameState.GameOver) { Choose(Current); chosen = true; StartCoroutine(LiveWeather.Ask()); Changed?.Invoke(); }
            else if (s == GameState.Menu) { Current = Next; Changed?.Invoke(); }
            else if (s == GameState.Ready) { Current = Next; chosen = true; Apply(); }
        }

        /// <summary>For tests and for trying things out: this weather, from now on, until the run is over.</summary>
        public void Force(Weather w) { Current = Next = w; chosen = true; Apply(); }

        void Apply()
        {
            Bonus = WeatherRules.Protected(Current, Wearing); Hindered = WeatherRules.Hinders(Current, Wearing);
            if (motor.Distance <= 0f) motor.Handle(WeatherRules.For(Current, Wearing));
            Changed?.Invoke();
        }
    }
}
