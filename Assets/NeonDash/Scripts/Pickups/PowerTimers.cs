using System;
using UnityEngine;

namespace NeonDash
{
    public enum PowerUp { Magnet, Shield, DoubleCoins, SpeedBoost, Jetpack }

    /// <summary>Which power-ups are running and for how long. Plain class, so it can be tested without a scene.</summary>
    public sealed class PowerTimers
    {
        public const int Kinds = 5;
        readonly float[] left = new float[Kinds], full = new float[Kinds];

        public event Action<PowerUp> Started, Ended;

        public bool Has(PowerUp k) => left[(int)k] > 0f;
        public float Left(PowerUp k) => left[(int)k];
        /// <summary>1 when just picked up, 0 when over.</summary>
        public float Share(PowerUp k) => full[(int)k] > 0f ? Mathf.Clamp01(left[(int)k] / full[(int)k]) : 0f;

        /// <summary>Picking up the same thing again refills it.</summary>
        public void Start(PowerUp k, float seconds)
        {
            // Flying and boosting change the same movement, so one replaces the other.
            if (k == PowerUp.Jetpack) End(PowerUp.SpeedBoost); else if (k == PowerUp.SpeedBoost) End(PowerUp.Jetpack);
            left[(int)k] = full[(int)k] = seconds;
            Started?.Invoke(k);
        }

        public void End(PowerUp k) { if (!Has(k)) return; left[(int)k] = 0f; Ended?.Invoke(k); }
        public void Clear() { for (int i = 0; i < Kinds; i++) End((PowerUp)i); }

        public void Tick(float dt)
        {
            for (int i = 0; i < Kinds; i++)
                if (left[i] > 0f && (left[i] -= dt) <= 0f) { left[i] = 0f; Ended?.Invoke((PowerUp)i); }
        }
    }
}
