using System;
using UnityEngine;

namespace NeonDash
{
    /// <summary>What power-ups do to the runner: protection, speed, flight, and what he visibly wears.</summary>
    [DefaultExecutionOrder(-15)]
    public sealed class RunnerPowers : MonoBehaviour
    {
        [SerializeField] RunnerMotor motor;
        [SerializeField] GameFlow flow;
        [SerializeField] ObstacleField obstacles;
        [SerializeField] PickupField pickups;
        [SerializeField] ShopCatalog catalog;
        [Header("Shown while running")]
        [SerializeField] GameObject shield;
        [SerializeField] GameObject jetpack, magnet;
        [SerializeField] ParticleSystem flames, wind;
        [Header("Tuning")]
        [SerializeField] float boostSpeed = 1.55f, flyHeight = 3.35f, grace = 1.3f;

        public PowerTimers Timers { get; } = new PowerTimers();
        public ShopCatalog Catalog => catalog;
        /// <summary>The shield took a hit instead of the runner.</summary>
        public event Action ShieldBroke;
        /// <summary>Something was knocked out of the way.</summary>
        public event Action Smashed;
        float safe;

        void Awake() { Timers.Started += OnStarted; Timers.Ended += OnEnded; Show(); }
        void OnEnable() { flow.Restarted += Reset; obstacles.Absorb = Absorb; }
        void OnDisable() { flow.Restarted -= Reset; obstacles.Absorb = null; }

        void Reset() { Timers.Clear(); safe = 0f; motor.SpeedFactor = 1f; motor.Vertical.Land(); }

        public void Take(PowerUp kind) => Timers.Start(kind, catalog.Seconds(kind, Save.Data));

        /// <summary>A bought jetpack can be used now.</summary>
        public bool CanFly => flow.State == GameState.Running && Save.Data.jets > 0 && !Timers.Has(PowerUp.Jetpack);

        /// <summary>Uses up one bought jetpack.</summary>
        public bool UseJet()
        {
            if (!CanFly) return false;
            Save.Data.jets--; Save.Keep(); Take(PowerUp.Jetpack); return true;
        }

        void Update()
        {
            if (flow.State != GameState.Running) return;
            safe -= Time.deltaTime;
            Timers.Tick(Time.deltaTime);
        }

        /// <summary>True when the runner survives touching an obstacle.</summary>
        bool Absorb()
        {
            if (Timers.Has(PowerUp.SpeedBoost) || Timers.Has(PowerUp.Jetpack) || safe > 0f) { Smashed?.Invoke(); return true; }
            if (!Timers.Has(PowerUp.Shield)) return false;
            safe = grace; Timers.End(PowerUp.Shield); ShieldBroke?.Invoke(); return true;
        }

        void OnStarted(PowerUp k)
        {
            if (k == PowerUp.SpeedBoost) motor.SpeedFactor = boostSpeed;
            if (k == PowerUp.Jetpack)
            {
                motor.Vertical.Fly(flyHeight);
                float speed = motor.Speed, seconds = Timers.Left(k);
                pickups.AddSkyCoins(motor.Distance + speed * 0.9f, motor.Distance + speed * (seconds - 0.4f), flyHeight + 0.9f);
            }
            Show();
        }

        void OnEnded(PowerUp k)
        {
            if (k == PowerUp.SpeedBoost) { motor.SpeedFactor = 1f; safe = Mathf.Max(safe, grace); }
            if (k == PowerUp.Jetpack) { motor.Vertical.Drop(); safe = Mathf.Max(safe, grace + 0.6f); }
            Show();
        }

        void Show()
        {
            shield.SetActive(Timers.Has(PowerUp.Shield)); jetpack.SetActive(Timers.Has(PowerUp.Jetpack)); magnet.SetActive(Timers.Has(PowerUp.Magnet));
            Toggle(flames, Timers.Has(PowerUp.Jetpack)); Toggle(wind, Timers.Has(PowerUp.SpeedBoost));
        }

        static void Toggle(ParticleSystem p, bool on) { if (on) p.Play(true); else p.Stop(true, ParticleSystemStopBehavior.StopEmitting); }
    }
}
