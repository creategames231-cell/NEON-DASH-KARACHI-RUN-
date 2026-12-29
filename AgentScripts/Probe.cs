// Agent helper (play mode): drives the runner through real input events and reports state.
using System.Threading.Tasks;
using UnityEngine;
using NeonDash;
public static class Probe
{
    static async Task Wait(float s) { float t = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t < s) await Task.Yield(); }
    static void Shot(string f) => ScreenCapture.CaptureScreenshot("Screenshots/" + f);
    public static async Task<string> Lanes()
    {
        var m = Object.FindAnyObjectByType<RunnerMotor>(); var i = Object.FindAnyObjectByType<RunnerInput>();
        await Wait(2.5f); string r = $"start x={m.transform.position.x:F2} speed={m.Speed:F1}; ";
        Shot("p1_centre.png"); await Wait(0.4f);
        i.Send(RunnerCommand.Left); await Wait(0.09f); Shot("p1_leaning.png"); await Wait(0.6f); r += $"left x={m.transform.position.x:F2}; ";
        i.Send(RunnerCommand.Left); await Wait(0.4f); r += $"edge x={m.transform.position.x:F2}; ";
        i.Send(RunnerCommand.Right); i.Send(RunnerCommand.Right); await Wait(0.6f); r += $"double right x={m.transform.position.x:F2}; ";
        Shot("p1_right.png"); await Wait(0.3f);
        return r;
    }
    public static async Task<string> Fps()
    {
        int f = Time.frameCount; float t = Time.realtimeSinceStartup, worst = 0f; int last = f;
        while (Time.realtimeSinceStartup - t < 6f) { await Task.Yield(); if (Time.frameCount != last) { worst = Mathf.Max(worst, Time.unscaledDeltaTime); last = Time.frameCount; } }
        return $"{(Time.frameCount - f) / (Time.realtimeSinceStartup - t):F1} fps, worst frame {worst * 1000f:F0} ms, {Screen.width}x{Screen.height}, {SystemInfo.graphicsDeviceName}";
    }
    // Fast-forward: 10x time for about 10 km, checking the track never has a hole under or ahead of the player.
    public static async Task<string> LongRun()
    {
        var m = Object.FindAnyObjectByType<RunnerMotor>(); var s = Object.FindAnyObjectByType<TrackStreamer>();
        var field = F<ObstacleField>(); if (field != null) field.Invulnerable = true; F<GameFlow>().Restart(); await Wait(1.5f); int created = s.Created; float minAhead = 1e9f, d0 = m.Distance, maxZ = 0; Time.timeScale = 10f; float t = Time.realtimeSinceStartup;
        while (Time.realtimeSinceStartup - t < 30f) { await Task.Yield(); minAhead = Mathf.Min(minAhead, s.FrontZ - m.transform.position.z); maxZ = Mathf.Max(maxZ, m.transform.position.z); }
        Time.timeScale = 1f; Shot("p1_far.png"); await Wait(0.5f);
        return $"ran {m.Distance - d0:F0} m, speed {m.Speed:F1}, live {s.LiveCount}, created {created}->{s.Created}, shifts {s.OriginShifts}, min ahead {minAhead:F0} m, max z {maxZ:F0}, obstacles made {(field != null ? field.Created : 0)} live {(field != null ? field.LiveCount : 0)}";
    }
    public static async Task<string> Pause()
    {
        var m = Object.FindAnyObjectByType<RunnerMotor>(); var g = Object.FindAnyObjectByType<GameFlow>();
        g.TogglePause(); float d = m.Distance; await Wait(0.5f); bool held = Mathf.Approximately(d, m.Distance); g.TogglePause(); await Wait(0.5f);
        return $"paused held={held}, resumed moved={m.Distance > d}";
    }
    // --- Karachi level ---
    static T F<T>() where T : Object => Object.FindAnyObjectByType<T>();
    public static async Task<string> Look()
    {
        var m = F<RunnerMotor>(); var i = F<RunnerInput>(); var o = F<ObstacleField>(); o.Invulnerable = true;
        F<GameFlow>().Restart(); await Wait(0.6f); Shot("k_ready.png"); await Wait(2.2f); Shot("k_run1.png"); await Wait(0.3f);
        i.Send(RunnerCommand.Jump); await Wait(0.3f); Shot("k_jump.png"); string r = $"jump y={m.Vertical.Y:F2}; "; await Wait(1f);
        i.Send(RunnerCommand.Slide); await Wait(0.3f); Shot("k_slide.png"); r += $"slide top={m.Top:F2}; "; await Wait(0.9f);
        i.Send(RunnerCommand.Left); await Wait(0.12f); Shot("k_lean.png"); await Wait(1.5f); Shot("k_run2.png"); await Wait(4f); Shot("k_run3.png"); await Wait(5f); Shot("k_run4.png"); await Wait(0.4f);
        return r + $"d={m.Distance:F0} live={o.LiveCount}";
    }
    public static async Task<string> Hit()
    {
        var m = F<RunnerMotor>(); var o = F<ObstacleField>(); var g = F<GameFlow>(); o.Invulnerable = false; g.Restart();
        float t = Time.realtimeSinceStartup; while (g.State != GameState.GameOver && Time.realtimeSinceStartup - t < 25f) await Task.Yield();
        await Wait(1.4f); Shot("k_over.png"); await Wait(0.4f); string r = $"{g.State} by {o.HitBy} at {m.Distance:F0} m; ";
        g.Restart(); await Wait(0.3f); r += $"restart {g.State} d={m.Distance:F1}; "; await Wait(1.6f); return r + $"then {g.State} speed={m.Speed:F1}";
    }
    // Close-up of the hero from a side camera, for judging pose and cloth.
    public static async Task<string> Pose()
    {
        var m = F<RunnerMotor>(); var i = F<RunnerInput>(); var o = F<ObstacleField>(); o.Invulnerable = true; F<GameFlow>().Restart();
        var chase = F<RunnerCamera>(); var cam = chase.GetComponent<Camera>(); chase.enabled = false; cam.fieldOfView = 38f;
        async Task Cap(string n, Vector3 from) { float t = 0; while (t < 0.05f) { t += Time.unscaledDeltaTime; Place(cam, m, from); await Task.Yield(); } Place(cam, m, from); Shot("p_" + n + ".png"); await Task.Yield(); }
        Vector3 back = new Vector3(0.9f, 1.7f, -4f), side = new Vector3(4.2f, 1.2f, 0.2f), front = new Vector3(-1.2f, 1.5f, 3.6f);
        await Wait(0.5f); await Cap("idle", front); await Wait(2f); await Cap("runback", back); await Wait(0.1f); await Cap("runside", side); await Wait(0.15f); await Cap("runfront", front);
        i.Send(RunnerCommand.Jump); await Wait(0.12f); await Cap("jumpA", side); await Wait(0.12f); await Cap("jumpB", back); await Wait(0.9f);
        foreach (float d in new[] { 0.05f, 0.3f, 0.7f }) { i.Send(RunnerCommand.Slide); await Wait(d); await Cap("slide" + Mathf.RoundToInt(d * 100), side); await Wait(1f); }
        i.Send(RunnerCommand.Slide); await Wait(0.3f); await Cap("slideback", back); await Wait(1f);
        o.Invulnerable = false; F<GameFlow>().Crash(); await Wait(1.2f); await Cap("crash", back + Vector3.up); chase.enabled = true; return "ok";
    }
    static void Place(Camera c, RunnerMotor m, Vector3 from) { Vector3 p = m.transform.position; c.transform.position = p + from; c.transform.LookAt(p + Vector3.up * 0.9f); }
    // A bot that plays through the real input commands. Proves the level can be played, and by which obstacle it is ended.
    public static async Task<string> Bot()
    {
        var m = F<RunnerMotor>(); var i = F<RunnerInput>(); var o = F<ObstacleField>(); var g = F<GameFlow>(); o.Invulnerable = false;
        var liveF = typeof(ObstacleField).GetField("live", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        string r = ""; float t0 = Time.realtimeSinceStartup; int runs = 0, shots = 0; var seen = new System.Collections.Generic.HashSet<string>(); 
        while (Time.realtimeSinceStartup - t0 < 55f)
        {
            runs++; g.Restart(); await Wait(0.05f); Time.timeScale = 2f; float moved = -1f, next = 60f; int jumps = 0, slides = 0, lanes = 0;
            while (g.State != GameState.GameOver && Time.realtimeSinceStartup - t0 < 55f)
            {
                await Task.Yield(); if (g.State != GameState.Running) continue;
                float d = m.Distance, v = Mathf.Max(m.Speed, 5f);
                var need = new PassBy?[3]; var at = new[] { 1e9f, 1e9f, 1e9f };
                foreach (var l in (System.Collections.IEnumerable)liveF.GetValue(o))
                {
                    var s = (ObstacleSpawn)l.GetType().GetField("spawn").GetValue(l); var type = o.Set.types[s.type]; float gap = s.at - d; seen.Add(type.name + (s.motion == Motions.Parked ? "" : "/" + s.motion));
                    if (gap < -type.halfLength * (1f + s.drift) - 0.5f || gap > v * 1.05f) continue;
                    int k = Mathf.Clamp(Mathf.RoundToInt(s.LaneAt(s.at)) + 1, 0, 2);
                    if (gap < at[k]) { at[k] = gap - type.halfLength * (1f + Mathf.Abs(s.drift)); need[k] = type.pass; }
                }
                int here = Mathf.RoundToInt(m.Lanes.X / m.Config.laneWidth) + 1; if (Time.time < moved + 0.26f) continue;
                if (need[here] == null) continue;
                if (need[here] == PassBy.Jump) { if (at[here] < v * 0.22f && m.Vertical.Phase != VerticalPhase.Air) { i.Send(RunnerCommand.Jump); jumps++; moved = Time.time; } continue; }
                if (need[here] == PassBy.Slide) { if (at[here] < v * 0.18f && m.Vertical.Phase == VerticalPhase.Ground) { i.Send(RunnerCommand.Slide); slides++; moved = Time.time; } continue; }
                int to = -1; foreach (int k in new[] { here - 1, here + 1 }) if (k >= 0 && k < 3 && need[k] == null) { to = k; break; }
                if (to < 0) foreach (int k in new[] { here - 1, here + 1 }) if (k >= 0 && k < 3 && (need[k] != PassBy.Dodge || k == 1)) { to = k; break; }
                if (to >= 0) { i.Send(to < here ? RunnerCommand.Left : RunnerCommand.Right); lanes++; moved = Time.time; }
            }
            Time.timeScale = 1f; r += $"[{m.Distance:F0} m, {F<RunScore>().Coins} coins, {(g.State == GameState.GameOver ? "hit " + o.HitBy : "still running")}, speed {m.Speed:F0}, {lanes} lane {jumps} jump {slides} slide] ";
        }
        return r + $" seen: {string.Join(", ", seen)}; pool {o.Created}; coins banked {Save.Data.coins}, best {Save.Data.bestScore}, runs {Save.Data.runs}";
    }
    // What a frame costs, and what switching each part off saves.
    public static async Task<string> Cost()
    {
        F<ObstacleField>().Invulnerable = true; F<GameFlow>().Restart(); await Wait(2f);
        async Task<string> Ms() { await Wait(0.4f); int f = Time.frameCount; float t = Time.realtimeSinceStartup; await Wait(2.2f); return $"{(Time.realtimeSinceStartup - t) * 1000f / (Time.frameCount - f):F1} ms"; }
        string r = $"{Screen.width}x{Screen.height} q={QualitySettings.names[QualitySettings.GetQualityLevel()]} vsync={QualitySettings.vSyncCount}; all {await Ms()}";
        r += $" (tris {UnityEditor.UnityStats.triangles / 1000}k verts {UnityEditor.UnityStats.vertices / 1000}k batches {UnityEditor.UnityStats.drawCalls} setpass {UnityEditor.UnityStats.setPassCalls})";
        var cam = Camera.main; var extra = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
        extra.renderPostProcessing = false; r += $"; no post {await Ms()}"; extra.renderPostProcessing = true;
        extra.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.None; r += $"; no fxaa {await Ms()}"; extra.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.FastApproximateAntialiasing;
        var sun = F<Light>(); sun.shadows = LightShadows.None; r += $"; no shadow {await Ms()}"; sun.shadows = LightShadows.Soft;
        foreach (var w in Object.FindObjectsByType<Walker>(FindObjectsInactive.Include)) w.gameObject.SetActive(false); r += $"; no walkers {await Ms()}";
        int mask = cam.cullingMask; cam.cullingMask = 0; r += $"; draw nothing {await Ms()}"; cam.cullingMask = mask; return r;
    }
}
