// Agent helper (play mode): weather, coats and the police naka. Uses the test save slot (Features.Begin runs first).
using System.Linq; using System.Threading.Tasks; using System.Collections.Generic;
using UnityEngine; using UnityEngine.UI; using UnityEngine.EventSystems; using NeonDash;
public static class Sky
{
    const string Slot = "neondash.test";
    static T F<T>() where T : Object => Object.FindAnyObjectByType<T>();
    static async Task Wait(float s) { float t = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t < s) await Task.Yield(); }
    static string Tag => Screen.width >= Screen.height ? "sw_" : "st_";
    static async Task Shot(string f) { ScreenCapture.CaptureScreenshot("Screenshots/" + Tag + f + ".png"); await Wait(0.25f); }
    static async Task Size(int w, int h) { UnityEditor.PlayModeWindow.SetCustomRenderingResolution((uint)w, (uint)h, "probe"); await Wait(0.6f); }
    static void Fresh(int coins, int runs = 5) { PlayerPrefs.DeleteKey(Slot); Save.UseSlot(Slot); Save.Data.coins = coins; Save.Data.runs = runs; Save.Write(); }
    static string Click(string name)
    {
        var b = Object.FindObjectsByType<Button>(FindObjectsInactive.Exclude).FirstOrDefault(x => x.name == name || x.transform.parent.name + "/" + x.name == name); if (b == null) return $"NO BUTTON {name}; ";
        var r = (RectTransform)b.transform; var e = new PointerEventData(EventSystem.current) { position = RectTransformUtility.WorldToScreenPoint(null, r.TransformPoint(r.rect.center)), button = PointerEventData.InputButton.Left };
        var hits = new List<RaycastResult>(); EventSystem.current.RaycastAll(e, hits); if (hits.Count == 0) return $"{name} NOT HIT; "; var got = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
        if (got != b.gameObject) return $"{name} COVERED by {hits[0].gameObject.name}; "; ExecuteEvents.Execute(got, e, ExecuteEvents.pointerClickHandler); return "";
    }
    static async Task Run(Weather w, Coat c) { var g = F<GameFlow>(); if (g.State != GameState.Menu) g.GoToMenu(); await Task.Yield(); Save.Data.coats = 7; Save.Data.coat = (int)c; Save.Write(); F<WeatherDirector>().Force(w); g.Play(); while (g.State != GameState.Running) await Task.Yield(); }

    // Every weather: how it looks and what it does to a jump and a lane change.
    static async Task<string> Looks()
    {
        Fresh(0); var o = F<ObstacleField>(); var m = F<RunnerMotor>(); var i = F<RunnerInput>(); string r = $"[{Screen.width}x{Screen.height}] ";
        foreach (var (w, c) in new[] { (Weather.Clear, Coat.None), (Weather.Rain, Coat.None), (Weather.Rain, Coat.Raincoat), (Weather.Cold, Coat.None), (Weather.Cold, Coat.Jacket), (Weather.Hot, Coat.Jacket) })
        {
            o.Invulnerable = true; await Run(w, c); await Wait(0.9f); await Shot($"{w}_{c}_a"); i.Send(RunnerCommand.Jump); float top = 0f, far = 0f, t0 = Time.time; while (Time.time - t0 < 0.8f) { await Task.Yield(); top = Mathf.Max(top, m.Vertical.Y); }
            i.Send(RunnerCommand.Right); t0 = Time.time; float there = 0f; while (Time.time - t0 < 0.9f) { await Task.Yield(); far = Mathf.Max(far, m.Lanes.X); if (there == 0f && m.Lanes.X >= 2.49f) there = Time.time - t0; }
            await Wait(0.8f); await Shot($"{w}_{c}_b"); var d = F<WeatherDirector>(); r += $"{w}/{c}: jump {top:F2} m, lane in {there:F2} s up to {far:F2}, speed {m.Speed:F1}, bonus {d.Bonus} hindered {d.Hindered}; ";
        }
        F<GameFlow>().GoToMenu(); return r;
    }
    public static async Task<string> LooksWide() { await Size(1600, 900); return await Looks(); }
    public static async Task<string> LooksTall() { await Size(720, 1560); string r = await Looks(); await Size(1600, 900); return r; }

    // The menu's forecast, buying in the coats page, and what is stored.
    static async Task<string> Shop()
    {
        var g = F<GameFlow>(); g.GoToMenu(); Fresh(1000); var d = F<WeatherDirector>(); d.Force(Weather.Rain); await Wait(1.8f); string r = $"[{Screen.width}x{Screen.height}] live known {LiveWeather.Known} {(LiveWeather.Known ? LiveWeather.Celsius + " " + LiveWeather.Kind : "")}; "; await Shot("home_rain");
        r += Click("Dress"); await Wait(0.3f); r += $"raincoat for 600: coins {Save.Data.coins} (want 400) worn {Save.Data.coat} (want 1); "; await Shot("home_dressed"); d.Force(Weather.Cold); await Wait(1.6f); r += Click("Dress"); r += $"jacket too dear: coins {Save.Data.coins} worn {Save.Data.coat}; "; await Shot("home_cold");
        r += Click("Shop"); await Wait(0.2f); r += Click("Tab Coats"); await Wait(0.3f); await Shot("coats"); r += Click("Coat_2/Wear"); await Wait(0.3f); await Shot("coats_try"); r += $"tried on only: worn {Save.Data.coat} (want 1); "; Save.Data.coins = 950; Save.Write(); r += Click("Coat_2/Wear"); r += $"bought: coins {Save.Data.coins} (want 50) worn {Save.Data.coat} (want 2); "; r += Click("Coat_2/Wear"); r += $"off {Save.Data.coat} (want 0); "; r += Click("Coat_1/Wear"); r += $"on {Save.Data.coat} (want 1) coins {Save.Data.coins}; ";
        r += Click("Tab Outfits"); await Wait(0.2f); await Shot("outfits"); r += Click("Tab Powers"); r += Click("Back"); await Wait(0.2f); var s = JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(Slot)); r += $"stored coats {s.coats} (want 7) coat {s.coat}; "; PlayerPrefs.DeleteKey(Slot); return r;
    }
    public static async Task<string> ShopWide() { await Size(1600, 900); return await Shop(); }
    public static async Task<string> ShopTall() { await Size(720, 1560); string r = await Shop(); await Size(1600, 900); return r; }

    static async Task ToNaka(float before) { var o = F<ObstacleField>(); var m = F<RunnerMotor>(); Time.timeScale = 3f; o.Invulnerable = true; float t = Time.realtimeSinceStartup; while (!(o.NakaAhead(out _, out float gap) && gap < before) && Time.realtimeSinceStartup - t < 40f) await Task.Yield(); Time.timeScale = 1f; }
    // Into a closed lane: arrested at once, card, next run's weather. Then the same with a shield, and once through the open lane.
    static async Task<string> Naka()
    {
        Fresh(700); var g = F<GameFlow>(); var o = F<ObstacleField>(); var m = F<RunnerMotor>(); var i = F<RunnerInput>(); var p = F<RunnerPowers>(); string r = $"[{Screen.width}x{Screen.height}] ";
        async Task Steer(bool intoIt) { o.NakaAhead(out int open, out _); int want = intoIt ? (open == 0 ? 1 : 0) : open; while (m.Lanes.Lane != want) { i.Send(m.Lanes.Lane < want ? RunnerCommand.Right : RunnerCommand.Left); await Task.Yield(); } }
        await Run(Weather.Clear, Coat.None); await ToNaka(55f); await Shot("naka_far"); await Steer(false); while (o.NakaAhead(out _, out float gap) && gap > 9f) await Task.Yield(); o.Invulnerable = false; await Shot("naka_near"); float at = m.Distance; await Wait(1f); r += $"open lane at {at:F0} m: {g.State}; ";
        await Run(Weather.Clear, Coat.None); await ToNaka(40f); p.Take(PowerUp.Shield); int broke = 0; System.Action b = () => broke++; p.ShieldBroke += b; await Steer(true); while (o.NakaAhead(out _, out float gap) && gap > 14f) await Task.Yield(); o.Invulnerable = false; while (broke == 0 && g.State == GameState.Running && m.Distance < 1200f) await Task.Yield(); await Wait(0.25f); await Shot("naka_shield"); p.ShieldBroke -= b; r += $"shield broke {broke}, {g.State}; ";
        await Run(Weather.Rain, Coat.Raincoat); await ToNaka(40f); await Steer(true); while (o.NakaAhead(out _, out float gap) && gap > 14f) await Task.Yield(); o.Invulnerable = false; var c = F<PoliceChaser>(); while (g.State == GameState.Running && m.Distance < 1200f) await Task.Yield(); r += $"closed lane: {g.State} by {o.HitBy} arrested {o.Arrested}, strikes were {c.Rules.Strikes}; "; await Wait(0.3f); await Shot("naka_hit"); await Wait(2.2f); await Shot("naka_carry"); await Wait(2.6f); await Shot("naka_card");
        r += $"next {F<WeatherDirector>().Next}, card '{Object.FindObjectsByType<Text>(FindObjectsInactive.Exclude).FirstOrDefault(x => x.name == "Title" && x.transform.parent.name == "Card")?.text}'; "; r += Click("Restart"); await Wait(0.4f); r += $"{g.State} in {F<WeatherDirector>().Current}, arrested {o.Arrested}; "; g.GoToMenu(); PlayerPrefs.DeleteKey(Slot); return r;
    }
    public static async Task<string> NakaWide() { await Size(1600, 900); return await Naka(); }
    public static async Task<string> NakaTall() { await Size(720, 1560); string r = await Naka(); await Size(1600, 900); return r; }

    // The raincoat's extra coins, counted by the game itself.
    public static async Task<string> Bonus()
    {
        var s = F<RunScore>(); var f = F<PickupField>(); string r = ""; F<ObstacleField>().Invulnerable = true; Fresh(0);
        foreach (var c in new[] { Coat.None, Coat.Raincoat }) { int n = 0; System.Action<Vector3> t = _ => n++; f.CoinTaken += t; await Run(Weather.Rain, c); F<RunnerPowers>().Take(PowerUp.Magnet); Time.timeScale = 3f; float t0 = Time.realtimeSinceStartup; while (n < 40 && Time.realtimeSinceStartup - t0 < 20f) await Task.Yield(); Time.timeScale = 1f; r += $"{c}: {n} taken, {s.Coins} counted (want {(c == Coat.None ? n : n + n / 4)}); "; f.CoinTaken -= t; }
        F<GameFlow>().GoToMenu(); PlayerPrefs.DeleteKey(Slot); return r;
    }

    // Both coats through a jump, a slide and a flight: does the kameez or the pack come through?
    public static async System.Threading.Tasks.Task<string> Coats()
    {
        async Task Wait(float s) { float t = Time.time; while (Time.time - t < s) await Task.Yield(); }
        void Shot(string f) => ScreenCapture.CaptureScreenshot("Screenshots/m_" + f + ".png");
        await Size(1600, 900); var g = F<GameFlow>(); var i = F<RunnerInput>(); F<ObstacleField>().Invulnerable = true;
        foreach (var (w, c) in new[] { (Weather.Clear, Coat.None), (Weather.Rain, Coat.Raincoat), (Weather.Cold, Coat.Jacket) })
        {
            g.GoToMenu(); Save.Data.coats = 7; Save.Data.coat = (int)c; Save.Write(); F<WeatherDirector>().Force(w); g.Play(); while (g.State != GameState.Running) await Task.Yield(); await Wait(1f);
            i.Send(RunnerCommand.Jump); await Wait(0.3f); Shot(c + "_1jump"); await Wait(0.8f); i.Send(RunnerCommand.Slide); await Wait(0.3f); Shot(c + "_2slide"); await Wait(1f); Shot(c + "_3run"); F<RunnerPowers>().Take(PowerUp.Jetpack); await Wait(1.6f); Shot(c + "_4fly"); await Wait(0.2f);
        }
        g.GoToMenu(); return "done";
    }
}
