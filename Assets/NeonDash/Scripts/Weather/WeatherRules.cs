using System;
using UnityEngine;

namespace NeonDash
{
    public enum Weather { Clear, Hot, Rain, Cold }
    public enum Coat { None, Raincoat, Jacket }

    /// <summary>How the runner handles: 1 is normal. slip: metres he slides past the lane before he finds his feet.</summary>
    public readonly struct Handling
    {
        public readonly float laneTime, jump, speed, slip;
        public Handling(float laneTime, float jump, float speed, float slip) { this.laneTime = laneTime; this.jump = jump; this.speed = speed; this.slip = slip; }
        public static readonly Handling Normal = new Handling(1f, 1f, 1f, 0f);
    }

    /// <summary>What the weather does to the runner and which clothes help. Plain code, so it can be tested without a scene.</summary>
    public static class WeatherRules
    {
        /// <summary>Dressed right in bad weather, every so manieth coin counts twice.</summary>
        public const int BonusEvery = 4;
        /// <summary>The first runs are always dry, so the game itself is learned first.</summary>
        public const int DryRuns = 2;

        public static Coat Needs(Weather w) => w == Weather.Rain ? Coat.Raincoat : w == Weather.Cold ? Coat.Jacket : Coat.None;
        /// <summary>He wears what this weather asks for.</summary>
        public static bool Protected(Weather w, Coat c) => Needs(w) != Coat.None && Needs(w) == c;

        public static Handling For(Weather w, Coat c)
        {
            if (w == Weather.Rain && c != Coat.Raincoat) return new Handling(1.3f, 1f, 1f, 0.32f);       // wet road
            if (w == Weather.Cold && c != Coat.Jacket) return new Handling(1.2f, 0.86f, 0.94f, 0f);      // stiff legs
            if (w == Weather.Hot && c != Coat.None) return new Handling(1.12f, 0.92f, 0.94f, 0f);        // sweating in a coat
            return Handling.Normal;
        }
        public static bool Hinders(Weather w, Coat c) => For(w, c).laneTime > 1f;

        /// <summary>WMO weather code and degrees Celsius to one of the game's kinds. The limits are Karachi's: 15 degrees is a cold day there.</summary>
        public static Weather FromLive(int code, float celsius)
        {
            if (code >= 51 && code <= 67 || code >= 80 && code <= 82 || code >= 95) return Weather.Rain;
            if (celsius <= 16f) return Weather.Cold;
            return celsius >= 35f ? Weather.Hot : Weather.Clear;
        }

        /// <summary>The weather of the next run: often what Karachi has right now, otherwise a game day. live: null when it is not known.</summary>
        public static Weather Pick(int runs, Weather? live, Weather last, System.Random random)
        {
            if (runs < DryRuns) return Weather.Clear;
            if (live.HasValue && live.Value != Weather.Clear && live.Value != last && random.NextDouble() < 0.6) return live.Value;
            for (int i = 0; ; i++)
            {
                double r = random.NextDouble() * 100; var w = r < 38 ? Weather.Clear : r < 65 ? Weather.Rain : r < 86 ? Weather.Cold : Weather.Hot;
                if (w != last || w == Weather.Clear || i > 8) return w;       // no two bad days of one kind in a row
            }
        }

        /// <summary>The city's busy hours by Karachi's clock (UTC+5).</summary>
        public static bool RushHour(DateTime utc) { var t = utc.AddHours(5); return t.DayOfWeek != DayOfWeek.Sunday && (t.Hour >= 8 && t.Hour < 10 || t.Hour >= 17 && t.Hour < 20); }

        public static string Name(Weather w) => w == Weather.Rain ? "RAIN" : w == Weather.Cold ? "COLD" : w == Weather.Hot ? "HOT" : "CLEAR";
    }
}
