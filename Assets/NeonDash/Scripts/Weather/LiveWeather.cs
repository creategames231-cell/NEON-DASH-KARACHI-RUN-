using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

namespace NeonDash
{
    /// <summary>Karachi's weather right now, from Open-Meteo (free for non-commercial games, no key). Only the city's fixed position is sent. Without internet the game simply does without.</summary>
    public static class LiveWeather
    {
        const string Url = "https://api.open-meteo.com/v1/forecast?latitude=24.86&longitude=67.01&current=temperature_2m,weather_code", Key = "neondash.weather";
        const double FreshMinutes = 45;

        [Serializable] sealed class Now { public float temperature_2m = float.NaN; public int weather_code = -1; }
        [Serializable] sealed class Answer { public Now current; }
        [Serializable] sealed class Stored { public float celsius; public int code; public long at; }

        static Stored known; static bool asking;
        public static event Action Arrived;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { known = null; asking = false; Arrived = null; }

        public static bool Known => known != null;
        public static float Celsius => known.celsius;
        public static Weather Kind => WeatherRules.FromLive(known.code, known.celsius);

        /// <summary>Reads the service's answer. False when it is not what was expected.</summary>
        public static bool Read(string json, out float celsius, out int code)
        {
            celsius = 0f; code = 0; Answer a = null;
            try { a = JsonUtility.FromJson<Answer>(json); } catch (ArgumentException) { }
            if (a?.current == null || float.IsNaN(a.current.temperature_2m) || a.current.weather_code < 0) return false;
            celsius = a.current.temperature_2m; code = a.current.weather_code; return true;
        }

        /// <summary>Asks at most once every 45 minutes.</summary>
        public static IEnumerator Ask()
        {
            if (asking) yield break;
            if (known == null) { try { known = JsonUtility.FromJson<Stored>(PlayerPrefs.GetString(Key, "")); } catch (ArgumentException) { } }
            if (known != null)
            {
                double old = (DateTime.UtcNow - new DateTime(known.at, DateTimeKind.Utc)).TotalMinutes;
                if (old >= 0 && old < FreshMinutes) { Arrived?.Invoke(); yield break; }
                known = null;                               // old weather is not live weather
            }
            asking = true;
            using (var web = UnityWebRequest.Get(Url))
            {
                web.timeout = 8; yield return web.SendWebRequest();
                if (web.result == UnityWebRequest.Result.Success && Read(web.downloadHandler.text, out float c, out int code))
                {
                    known = new Stored { celsius = c, code = code, at = DateTime.UtcNow.Ticks };
                    PlayerPrefs.SetString(Key, JsonUtility.ToJson(known)); Arrived?.Invoke();
                }
            }
            asking = false;
        }
    }
}
