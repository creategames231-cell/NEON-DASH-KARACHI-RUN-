// Agent helper (play mode): coins, power-ups, menus, saving and sound. Uses its own save slot.
using System.Linq; using System.Threading.Tasks; using System.Collections.Generic;
using UnityEngine; using UnityEngine.UI; using UnityEngine.EventSystems; using NeonDash;
public static class Features
{
    const string Slot = "neondash.test";
    static T F<T>() where T : Object => Object.FindAnyObjectByType<T>();
    static async Task Wait(float s) { float t = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t < s) await Task.Yield(); }
    // Runs before every other probe: own save slot, and no stray key presses.
    public static async Task<string> Begin() { Save.UseSlot(Slot); if (UnityEngine.InputSystem.Keyboard.current != null) UnityEngine.InputSystem.InputSystem.DisableDevice(UnityEngine.InputSystem.Keyboard.current); await Task.Yield(); return "state " + F<GameFlow>().State; }
    static string Tag => Screen.width >= Screen.height ? "w_" : "t_";
    static async Task Shot(string f) { ScreenCapture.CaptureScreenshot("Screenshots/" + Tag + f + ".png"); await Wait(0.25f); }
    static async Task Size(int w, int h) { UnityEditor.PlayModeWindow.SetCustomRenderingResolution((uint)w, (uint)h, "probe"); await Wait(0.6f); }
    static void Fresh(int coins) { PlayerPrefs.DeleteKey(Slot); Save.UseSlot(Slot); Save.Data.coins = coins; Save.Write(); }
    // A real click: whatever the pointer would hit at the middle of the button gets it.
    static string Click(string name)
    {
        var b = Object.FindObjectsByType<Button>(FindObjectsInactive.Exclude).FirstOrDefault(x => x.name == name || x.transform.parent.name + "/" + x.name == name); if (b == null) return $"NO BUTTON {name}; ";
        var r = (RectTransform)b.transform; var e = new PointerEventData(EventSystem.current) { position = RectTransformUtility.WorldToScreenPoint(null, r.TransformPoint(r.rect.center)), button = PointerEventData.InputButton.Left };
        var hits = new List<RaycastResult>(); EventSystem.current.RaycastAll(e, hits); if (hits.Count == 0) return $"{name} NOT HIT at {e.position}; ";
        var got = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject); if (got != b.gameObject) return $"{name} COVERED by {hits[0].gameObject.name}; ";
        ExecuteEvents.Execute(got, e, ExecuteEvents.pointerClickHandler); return "";
    }
    static string Buttons() => string.Join(",", Object.FindObjectsByType<Button>(FindObjectsInactive.Exclude).Select(b => b.name));
    static async Task<string> Menus()
    {
        var g = F<GameFlow>(); Fresh(1000); g.GoToMenu(); await Wait(0.8f); string r = $"[{Screen.width}x{Screen.height}] home: {Buttons()}; "; await Shot("home");
        r += Click("Shop"); await Wait(0.3f); await Shot("shop"); 
        r += Click("Row_Magnet/Buy"); r += Click("Row_Jetpack/Buy"); r += $"after 2 upgrades coins {Save.Data.coins} (want 700) levels {string.Join("", Save.Data.upgrades)}; "; await Wait(0.1f);
        r += Click("Row_Magnet/Buy"); r += Click("Row_Shield/Buy"); r += Click("Row_Shield/Buy"); r += $"then coins {Save.Data.coins} (want 200) levels {string.Join("", Save.Data.upgrades)}; "; await Shot("shop");
        Save.Data.coins = 900; Save.Write(); r += Click("Tab Outfits"); await Wait(0.2f); r += Click("Outfit_3/Wear"); r += $"green bought: coins {Save.Data.coins} (want 100) wearing {Save.Data.outfit}; "; await Shot("outfits");
        r += Click("Outfit_5/Wear"); r += $"maroon preview: wearing {Save.Data.outfit} (want 3) coins {Save.Data.coins}; "; await Shot("maroon"); r += Click("Back"); await Wait(0.3f);
        r += Click("Settings"); await Wait(0.2f); F<Slider>().value = 0.3f; await Shot("settings"); r += Click("Back"); await Wait(0.1f);
        var d = JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(Slot)); r += $"stored: coins {d.coins} outfit {d.outfit} music {d.music:F1} sound {d.sound:F1}; ";
        r += Click("Play"); await Wait(0.2f); r += $"after Play {g.State}; "; g.GoToMenu(); PlayerPrefs.DeleteKey(Slot); return r;
    }
    public static async Task<string> MenusWide() { await Size(1600, 900); return await Menus(); }
    public static async Task<string> MenusTall() { await Size(720, 1560); return await Menus(); }

    // Buys a jetpack in the shop, flies with it by the button in a run, and checks that it is used up and stored.
    static async Task<string> Jet()
    {
        var g = F<GameFlow>(); var m = F<RunnerMotor>(); var p = F<RunnerPowers>(); var s = F<RunScore>(); Fresh(450); F<ObstacleField>().Invulnerable = true; g.GoToMenu(); await Wait(0.5f); string r = $"[{Screen.width}x{Screen.height}] " + Click("Shop"); await Wait(0.2f);
        r += Click("Row_OwnJet/Buy") + Click("Row_OwnJet/Buy") + Click("Row_OwnJet/Buy"); await Wait(0.1f); r += $"bought {Save.Data.jets} (want 2), coins {Save.Data.coins} (want 50); "; await Shot("jet_shop"); r += Click("Back"); await Wait(0.1f);
        g.Play(); await Wait(0.4f); r += $"in {g.State} button {(Buttons().Contains("Fly") ? "THERE" : "away")}; "; while (g.State != GameState.Running) await Task.Yield(); await Wait(1f); await Shot("jet_button"); int c0 = s.Coins;
        r += Click("Fly"); await Wait(1.5f); r += $"flying y {m.Vertical.Y:F2} left {p.Timers.Left(PowerUp.Jetpack):F1}, jets {Save.Data.jets} (want 1), again {p.UseJet()} (want False), button {(Buttons().Contains("Fly") ? "THERE" : "away")}; "; await Shot("jet_fly");
        while (p.Timers.Has(PowerUp.Jetpack)) await Task.Yield(); await Wait(1f); r += $"down y {m.Vertical.Y:F2}, +{s.Coins - c0} coins, button {(Buttons().Contains("Fly") ? "back" : "MISSING")}; "; await Shot("jet_down"); r += Click("Fly"); await Wait(0.3f); r += $"jets {Save.Data.jets} (want 0), in the air {p.Timers.Has(PowerUp.Jetpack)}; ";
        g.GoToMenu(); await Wait(0.2f); r += $"stored {JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(Slot)).jets}; "; PlayerPrefs.DeleteKey(Slot); return r;
    }
    public static async Task<string> JetWide() { await Size(1600, 900); return await Jet(); }
    public static async Task<string> JetTall() { await Size(720, 1560); string r = await Jet(); await Size(1600, 900); return r; }

    // --- the run
    static async Task Go() { F<GameFlow>().Restart(); while (F<GameFlow>().State != GameState.Running) await Task.Yield(); await Wait(0.9f); }
    static async Task<string> Powers()
    {
        var g = F<GameFlow>(); var m = F<RunnerMotor>(); var o = F<ObstacleField>(); var p = F<RunnerPowers>(); var s = F<RunScore>(); var f = F<PickupField>(); Fresh(0); o.Invulnerable = true;
        g.Restart(); await Wait(0.5f); await Shot("ready"); await Go(); await Shot("coins1"); await Wait(1.5f); await Shot("coins2"); string r = $"[{Screen.width}x{Screen.height}] live coins {f.LiveCoins}; ";
        foreach (PowerUp k in System.Enum.GetValues(typeof(PowerUp)))
        {
            await Go(); int c0 = s.Coins; float d0 = m.Distance; p.Take(k); await Wait(0.45f); await Shot("pow_" + k + "_a"); await Wait(k == PowerUp.Jetpack ? 1.5f : 0.7f); await Shot("pow_" + k);
            r += $"{k}: +{s.Coins - c0} coins in {m.Distance - d0:F0} m, speed {m.Speed:F1}, y {m.Vertical.Y:F2}, left {p.Timers.Left(k):F1}; ";
        }
        while (p.Timers.Has(PowerUp.Jetpack)) await Task.Yield(); await Shot("landing"); await Wait(0.8f); r += $"after flight y {m.Vertical.Y:F2} {m.Vertical.Phase}, coins {s.Coins}; ";
        g.TogglePause(); await Shot("paused"); r += Click("Resume"); r += g.State + "; "; int before = Save.Data.coins, got = s.Coins; r += Click("Pause"); await Wait(0.1f); r += Click("Home"); await Wait(0.2f); r += $"home {g.State}, banked {Save.Data.coins - before} of {got}; "; PlayerPrefs.DeleteKey(Slot); return r;
    }
    public static async Task<string> PowersWide() { await Size(1600, 900); return await Powers(); }
    public static async Task<string> PowersTall() { await Size(720, 1560); return await Powers(); }
    // Runs straight ahead: how often it is saved by a shield, how it ends, and whether everything is banked once.
    public static async Task<string> Crash()
    {
        var g = F<GameFlow>(); var m = F<RunnerMotor>(); var o = F<ObstacleField>(); var p = F<RunnerPowers>(); var s = F<RunScore>(); Fresh(0); o.Invulnerable = false; string r = ""; int broke = 0, smashed = 0; System.Action b = () => broke++, q = () => smashed++; p.ShieldBroke += b; p.Smashed += q;
        g.Restart(); while (g.State != GameState.Running) await Task.Yield(); p.Take(PowerUp.Shield); float t = Time.realtimeSinceStartup; bool shot = false;
        while (g.State != GameState.GameOver && Time.realtimeSinceStartup - t < 25f) { await Task.Yield(); if (broke > 0 && !shot) { shot = true; r += $"shield broke at {m.Distance:F0}; "; await Wait(0.08f); await Shot("saved"); } }
        await Wait(1.3f); await Shot("over"); r += $"{g.State} at {m.Distance:F0} by {o.HitBy}, score {s.Score}, coins {s.Coins}, saved coins {Save.Data.coins}, best {Save.Data.bestScore}, runs {Save.Data.runs}; ";
        r += Click("Restart"); while (g.State != GameState.Running) await Task.Yield(); p.Take(PowerUp.SpeedBoost); float d = m.Distance; await Wait(2.2f); await Shot("boost"); while (p.Timers.Has(PowerUp.SpeedBoost) && g.State == GameState.Running) await Task.Yield();
        r += $"boost {g.State} after {m.Distance - d:F0} m, smashed {smashed}, saved coins still {Save.Data.coins}; "; p.ShieldBroke -= b; p.Smashed -= q; g.GoToMenu(); PlayerPrefs.DeleteKey(Slot); return r;
    }

    static async Task<string> Level(string what, float seconds)
    {
        var a = new float[1024]; float sum = 0f, peak = 0f; int n = 0; float t = Time.realtimeSinceStartup;
        while (Time.realtimeSinceStartup - t < seconds) { await Task.Yield(); for (int c = 0; c < 2; c++) { AudioListener.GetOutputData(a, c); foreach (var v in a) { sum += v * v; peak = Mathf.Max(peak, Mathf.Abs(v)); n++; } } }
        return $"{what} rms {Mathf.Sqrt(sum / n):F3} peak {peak:F2}; ";
    }
    // Loudness only: it shows that each sound reaches the output and nothing clips. It says nothing about how it sounds.
    public static async Task<string> Sound()
    {
        var g = F<GameFlow>(); var p = F<RunnerPowers>(); var o = F<ObstacleField>(); Fresh(0); o.Invulnerable = true; g.GoToMenu(); await Wait(1.5f); string r = $"muted in editor {UnityEditor.EditorUtility.audioMasterMute}, listeners {Object.FindObjectsByType<AudioListener>().Length}; " + await Level("menu", 3f);
        await Go(); r += await Level("run", 5f); p.Take(PowerUp.Jetpack); r += await Level("jetpack", 3f); g.TogglePause(); await Wait(1f); r += await Level("paused", 1.5f); g.TogglePause();
        Save.Data.music = 0f; await Wait(1f); r += await Level("music off", 3f); Save.Data.sound = 0f; Save.Data.voice = 0f; await Wait(1f); r += await Level("all off", 1.5f); PlayerPrefs.DeleteKey(Slot); return r;
    }
    // The camera swing from the menu into the run, frame by frame.
    public static async Task<string> Swing()
    {
        await Size(720, 1560); var g = F<GameFlow>(); Fresh(0); g.GoToMenu(); await Wait(1.5f); g.Play(); var cam = Camera.main; string r = "hero on screen: ";
        for (int i = 0; i < 12; i++) { var v = cam.WorldToViewportPoint(F<RunnerMotor>().transform.position + Vector3.up); r += $"({v.x:F2},{v.y:F2}) "; await Wait(0.1f); } return r;
    }

    // Frame times over a real stretch of running, with what happened on the slow frames.
    public static async Task<string> Spikes()
    {
        await Size(1280, 720); var o = F<ObstacleField>(); var st = F<TrackStreamer>(); o.Invulnerable = true; await Go(); await Wait(1f); var t = new List<float>(); string slow = ""; int last = Time.frameCount, gc = System.GC.CollectionCount(0), obst = o.LiveCount, live = st.LiveCount, sh = st.OriginShifts; float t0 = Time.realtimeSinceStartup;
        while (Time.realtimeSinceStartup - t0 < 25f)
        {
            await Task.Yield(); if (Time.frameCount == last) continue; last = Time.frameCount; float ms = Time.unscaledDeltaTime * 1000f; t.Add(ms);
            int g = System.GC.CollectionCount(0), a = o.LiveCount, l = st.LiveCount, z = st.OriginShifts; if (ms > 40f && slow.Length < 500) slow += $"{ms:F0}ms gc{g - gc} obst{a - obst} chunk{l - live} shift{z - sh}; "; gc = g; obst = a; live = l; sh = z;
        }
        t.Sort(); return $"{t.Count} frames, median {t[t.Count / 2]:F1} ms, p95 {t[(int)(t.Count * 0.95f)]:F1}, p99 {t[(int)(t.Count * 0.99f)]:F1}, worst {t[^1]:F0}; slow: {slow}; tris {UnityEditor.UnityStats.triangles / 1000}k batches {UnityEditor.UnityStats.drawCalls} setpass {UnityEditor.UnityStats.setPassCalls}";
    }

    public static async Task<string> Detail()
    {
        await Size(1600, 900); var o = F<ObstacleField>(); o.Invulnerable = true; await Go(); await Wait(2f); var a = Object.FindObjectsByType<MeshRenderer>().Where(x => x.name.StartsWith("Karachi_")).OrderBy(x => x.transform.position.z).ToArray(); string r = string.Join(" ", a.Select(x => $"{x.transform.position.z - F<RunnerMotor>().transform.position.z:F0}m:L{x.forceMeshLod}"));
        F<GameFlow>().TogglePause(); GameObject.Find("Card Screen").SetActive(false); await Wait(0.3f); r += $"; hero LODs {string.Join("", F<HeroAnimator>().GetComponentsInChildren<SkinnedMeshRenderer>().Select(x => x.sharedMesh.lodCount + "@" + x.forceMeshLod + " "))}; tris {UnityEditor.UnityStats.triangles / 1000}k"; await Shot("lod_on"); F<TrackStreamer>().enabled = false; foreach (var x in a) x.forceMeshLod = 0; await Wait(0.3f); r += $", without {UnityEditor.UnityStats.triangles / 1000}k"; await Shot("lod_off"); F<TrackStreamer>().enabled = true; F<GameFlow>().TogglePause(); return r;
    }

    // Which component makes garbage: switch each type off for a moment and see what changes.
    public static async Task<string> Garbage()
    {
        var o = F<ObstacleField>(); o.Invulnerable = true; await Go(); await Wait(2f);
        using var rec = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame", 60);
        async Task<double> Avg() { int f0 = Time.frameCount; while (Time.frameCount < f0 + 62) await Task.Yield(); var v = new List<long>(); for (int i = 0; i < rec.Count; i++) v.Add(rec.GetSample(i).Value); v.Sort(); return v[v.Count / 2]; }
        string r = $"all {await Avg()}; ";
        foreach (var g in Object.FindObjectsByType<Behaviour>().Where(b => !(b is Camera) && !(b is Light) && !(b is AudioListener)).GroupBy(b => b.GetType()).ToArray())
        { var on = g.Where(b => b.enabled).ToArray(); if (on.Length == 0) continue; foreach (var b in on) b.enabled = false; r += $"-{g.Key.Name}({on.Length}) {await Avg()}; "; foreach (var b in on) if (b != null) b.enabled = true; if (F<GameFlow>().State != GameState.Running) await Go(); }
        return r;
    }
}
