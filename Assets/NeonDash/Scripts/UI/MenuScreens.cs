using UnityEngine;
using UnityEngine.UI;

namespace NeonDash
{
    /// <summary>Main menu, shop and settings, shown over the live street.</summary>
    public sealed class MenuScreens : MonoBehaviour
    {
        [SerializeField] GameFlow flow;
        [SerializeField] AudioDirector sound;
        [SerializeField] ShopCatalog catalog;
        [SerializeField] OutfitView hero;
        [SerializeField] GameObject menu, home, shop, settings;
        [SerializeField] Text wallet, best;
        [Header("Shop")]
        [SerializeField] GameObject powersPage;
        [SerializeField] GameObject outfitsPage;
        [SerializeField] GameObject coatsPage;
        [SerializeField] Image powersTab, outfitsTab, coatsTab;
        [SerializeField] Text[] coatPrices;
        [SerializeField] Image[] coatButtons;
        [SerializeField] Text[] powerPrices, powerInfo, outfitPrices;
        [SerializeField] Image[] powerPips, powerButtons, outfitButtons;
        [SerializeField] Text jetPrice, jetCount;
        [SerializeField] Image jetButton;
        [SerializeField] Sprite buyable, tooDear, chosen;
        [Header("Settings")]
        [SerializeField] Slider music;
        [SerializeField] Slider effects, voices;
        [SerializeField] Image[] levels;

        void OnEnable()
        {
            flow.StateChanged += OnState; Save.Changed += Refresh;
            music.SetValueWithoutNotify(Save.Data.music); effects.SetValueWithoutNotify(Save.Data.sound); voices.SetValueWithoutNotify(Save.Data.voice);
            OnState(flow.State);
        }
        void OnDisable() { flow.StateChanged -= OnState; Save.Changed -= Refresh; }

        void OnState(GameState s) { menu.SetActive(s == GameState.Menu); if (s == GameState.Menu) Open(home); }

        void Open(GameObject page)
        {
            home.SetActive(page == home); shop.SetActive(page == shop); settings.SetActive(page == settings);
            hero.Show(Save.Data.outfit); hero.Show((Coat)Save.Data.coat); if (hero.TryGetComponent(out HeroAnimator pose)) pose.Watched = page != home; Refresh();
        }

        void Update()
        {
            var k = UnityEngine.InputSystem.Keyboard.current;
            if (k == null || flow.State != GameState.Menu || !Application.isFocused) return;
            if (home.activeSelf && (k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame)) Play();
            else if (!home.activeSelf && k.escapeKey.wasPressedThisFrame) Home();
        }

        void Refresh()
        {
            var d = Save.Data;
            wallet.text = d.coins.ToString("N0");
            best.text = d.bestScore > 0 ? "BEST  " + d.bestScore.ToString("N0") : "";
            for (int i = 0; i < PowerTimers.Kinds; i++)
            {
                int cost = catalog.NextCost((PowerUp)i, d);
                powerPrices[i].text = cost < 0 ? "MAX" : cost.ToString("N0");
                powerButtons[i].sprite = cost < 0 ? chosen : d.coins >= cost ? buyable : tooDear;
                powerInfo[i].text = catalog.Seconds((PowerUp)i, d).ToString("0.#") + " s" + (cost < 0 ? "" : "  >  " + (catalog.Seconds((PowerUp)i, d) + catalog.powers[i].extraPerLevel).ToString("0.#") + " s");     // what the money buys: more seconds
                for (int p = 0; p < catalog.MaxLevel; p++) powerPips[i * catalog.MaxLevel + p].color = p < d.upgrades[i] ? new Color32(0x15, 0x95, 0x52, 255) : new Color32(0xD5, 0xCB, 0xB2, 255);
            }
            bool full = d.jets >= catalog.maxJets;
            jetCount.text = "x" + d.jets; jetPrice.text = full ? "FULL" : catalog.jetPrice.ToString("N0"); jetButton.sprite = full ? chosen : d.coins >= catalog.jetPrice ? buyable : tooDear;
            for (int i = 0; i < outfitPrices.Length; i++)
            {
                bool own = d.Owns(i), on = d.outfit == i;
                outfitPrices[i].text = on ? "WEARING" : own ? "WEAR" : catalog.outfits[i].price.ToString("N0");
                outfitButtons[i].sprite = on ? chosen : own || d.coins >= catalog.outfits[i].price ? buyable : tooDear;
            }
            for (int i = 0; i < coatPrices.Length; i++)
            {
                var c = (Coat)(i + 1); bool own = d.Owns(c), on = d.coat == i + 1;
                coatPrices[i].text = on ? "TAKE OFF" : own ? "WEAR" : catalog.Info(c).price.ToString("N0");
                coatButtons[i].sprite = on ? chosen : catalog.CanHave(c, d) ? buyable : tooDear;
            }
            for (int i = 0; i < levels.Length; i++) levels[i].sprite = i == GraphicsLevel.Current ? chosen : tooDear;
        }

        // Button targets
        public void Play() { sound.Click(); flow.Play(); }
        public void Home() { sound.Click(); if (settings.activeSelf) Save.Write(); Open(home); }
        public void Shop() { sound.Click(); Open(shop); Powers(); }
        public void Settings() { sound.Click(); Open(settings); }
        public void Powers() => Page(powersPage);
        public void Outfits() { sound.Click(); Page(outfitsPage); }
        public void Coats() { sound.Click(); Page(coatsPage); }

        void Page(GameObject page)
        {
            powersPage.SetActive(page == powersPage); outfitsPage.SetActive(page == outfitsPage); coatsPage.SetActive(page == coatsPage);
            powersTab.sprite = page == powersPage ? chosen : tooDear; outfitsTab.sprite = page == outfitsPage ? chosen : tooDear; coatsTab.sprite = page == coatsPage ? chosen : tooDear;
        }

        public void Upgrade(int kind) { if (catalog.TryUpgrade((PowerUp)kind, Save.Data)) { sound.Buy(); Save.Write(); } else sound.Click(); }

        public void BuyJet() { if (catalog.TryBuyJet(Save.Data)) { sound.Buy(); Save.Write(); } else sound.Click(); }

        public void Wear(int item)
        {
            bool had = Save.Data.Owns(item);
            if (!catalog.TryWear(item, Save.Data)) { sound.Click(); hero.Show(item); return; }     // cannot afford it yet: still see how it looks
            if (had) sound.Click(); else sound.Buy();
            Save.Write();
        }

        /// <summary>item: 1 raincoat, 2 jacket. The worn one is taken off.</summary>
        public void WearCoat(int item)
        {
            var c = (Coat)item; if (Save.Data.coat == item) c = Coat.None; bool had = Save.Data.Owns(c);
            if (!catalog.TryCoat(c, Save.Data)) { sound.Click(); hero.Show(c); return; }     // cannot afford it yet: still see how it looks
            if (had) sound.Click(); else sound.Buy();
            Save.Write();
        }

        public void SetMusic(float v) => Save.Data.music = v;
        public void SetSound(float v) => Save.Data.sound = v;
        public void SetVoice(float v) => Save.Data.voice = v;
        public void SetLevel(int level) { sound.Click(); Save.Data.graphics = level; Save.Write(); }
    }
}
