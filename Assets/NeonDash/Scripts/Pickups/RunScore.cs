using UnityEngine;

namespace NeonDash
{
    /// <summary>Coins and points of the current run, banked when it ends.</summary>
    [DefaultExecutionOrder(-90)]     // hears a restart before the motor sets the distance to zero
    public sealed class RunScore : MonoBehaviour
    {
        public const int CoinPoints = 5, SmashPoints = 25;
        [SerializeField] RunnerMotor motor;
        [SerializeField] GameFlow flow;
        [SerializeField] PickupField pickups;
        [SerializeField] RunnerPowers powers;
        [SerializeField, Tooltip("Optional: the right clothes in bad weather earn more.")] WeatherDirector weather;

        int smashed, taken; bool banked;
        public int Coins { get; private set; }
        public int Distance => Mathf.FloorToInt(motor.Distance);
        public int Score => Points(Distance, taken, smashed);
        public bool NewBestScore { get; private set; }
        public bool NewBestDistance { get; private set; }

        /// <summary>One point a metre, five a coin, 25 for everything knocked aside.</summary>
        public static int Points(int metres, int coins, int smashed) => metres + coins * CoinPoints + smashed * SmashPoints;

        void OnEnable() { flow.Restarted += Clear; flow.StateChanged += OnState; pickups.CoinTaken += OnCoin; powers.Smashed += OnSmash; }
        void OnDisable() { flow.Restarted -= Clear; flow.StateChanged -= OnState; pickups.CoinTaken -= OnCoin; powers.Smashed -= OnSmash; }

        void OnCoin(Vector3 _) { taken++; int worth = powers.Timers.Has(PowerUp.DoubleCoins) ? 2 : 1; if (weather != null && weather.Bonus && taken % WeatherRules.BonusEvery == 0) worth *= 2; Coins += worth; }
        void OnSmash() => smashed++;
        void OnState(GameState s) { if (s == GameState.GameOver) Bank(); }

        /// <summary>Leaving a run half way still keeps its coins.</summary>
        void Clear() { Bank(); Coins = taken = smashed = 0; banked = NewBestScore = NewBestDistance = false; }

        void Bank()
        {
            if (banked || Distance == 0) return;
            banked = true;
            var d = Save.Data; int score = Score;
            NewBestScore = score > d.bestScore; NewBestDistance = Distance > d.bestDistance;
            d.bestScore = Mathf.Max(d.bestScore, score); d.bestDistance = Mathf.Max(d.bestDistance, Distance);
            d.coins += Coins; d.runs++;
            Save.Write();
        }

        void OnApplicationQuit() => Bank();
    }
}
