using UnityEngine;
using UnityEngine.UI;

namespace NeonDash
{
    /// <summary>Tells what weather the next run has, and offers the right clothes for it in one press.</summary>
    public sealed class WeatherPanel : MonoBehaviour
    {
        [SerializeField] WeatherDirector weather;
        [SerializeField] ShopCatalog catalog;
        [SerializeField] AudioDirector sound;
        [SerializeField] Image icon, face, coin;
        [SerializeField] Text title, line, live, action;
        [SerializeField] GameObject button;
        [SerializeField, Tooltip("In the order of the Weather enum.")] Sprite[] icons;
        [SerializeField] Sprite buyable, tooDear, chosen;

        void OnEnable() { weather.Changed += Refresh; Refresh(); }
        void OnDisable() => weather.Changed -= Refresh;

        void Refresh()
        {
            var w = weather.Next; var d = Save.Data; Coat need = WeatherRules.Needs(w), worn = weather.Wearing;
            icon.sprite = icons[(int)w];
            title.text = "NEXT RUN: " + WeatherRules.Name(w);
            live.text = !LiveWeather.Known ? "" : (weather.IsLive(w) ? "LIVE from Karachi  " : "Karachi now  ") + Mathf.RoundToInt(LiveWeather.Celsius) + "°";
            bool ready = WeatherRules.Protected(w, worn), bad = WeatherRules.Hinders(w, worn);
            line.text = ready ? catalog.Info(need).name + " on: +25% coins" : bad ? (w == Weather.Rain ? "Slippery without a raincoat" : w == Weather.Cold ? "Weak jumps without a jacket" : "Too hot for a " + catalog.Info(worn).name.ToLowerInvariant()) : "Good day for a run";
            line.color = bad ? new Color32(0xA3, 0x34, 0x1C, 255) : new Color32(0x0F, 0x6B, 0x3F, 255);
            button.SetActive(bad || ready);
            if (!bad && !ready) return;
            bool buy = need != Coat.None && !d.Owns(need);
            action.text = ready ? "READY" : need == Coat.None ? "TAKE OFF" : buy ? catalog.Info(need).price.ToString("N0") : "WEAR";
            action.rectTransform.anchoredPosition = new Vector2(buy ? 22f : 0f, 6f);
            coin.enabled = buy; face.sprite = ready ? chosen : catalog.CanHave(need, d) ? buyable : tooDear;
        }

        /// <summary>Button target.</summary>
        public void Press()
        {
            var need = WeatherRules.Needs(weather.Next); if (weather.Wearing == need) { sound.Click(); return; }
            bool had = Save.Data.Owns(need);
            if (!catalog.TryCoat(need, Save.Data)) { sound.Click(); return; }
            if (had) sound.Click(); else sound.Buy();
            Save.Write();
        }
    }
}
