// Agent helper (play mode): the opening scene, the police chase and the arrest. Runs through the real input and the real obstacles.
using System.Threading.Tasks;
using UnityEngine;
using NeonDash;
public static class Chase
{
    static T F<T>() where T : Object => Object.FindAnyObjectByType<T>();
    static async Task Wait(float s) { float t = Time.time; while (Time.time - t < s) await Task.Yield(); }
    static void Shot(string f) => ScreenCapture.CaptureScreenshot("Screenshots/c_" + f + ".png");
    static async Task Film(string name, float seconds, float every) { float t0 = Time.time, next = 0f; int n = 0; while (Time.time - t0 < seconds) { if (Time.time - t0 >= next) { Shot(name + (n++).ToString("00")); next += every; } await Task.Yield(); } }
    static string S(PoliceChaser p, RunnerMotor m) => $"gap {p.Rules.Gap:F2} strikes {p.Rules.Strikes} shown {p.Shown} dx {p.transform.position.x - m.transform.position.x:F2}";
    static async Task Size(int w, int h, string n) { UnityEditor.PlayModeWindow.SetCustomRenderingResolution((uint)w, (uint)h, n); await Wait(0.5f); }
    // Menu, then Play: the opening scene.
    public static async Task<string> Intro()
    {
        var g = F<GameFlow>(); var p = F<PoliceChaser>(); var m = F<RunnerMotor>(); F<ObstacleField>().Invulnerable = true; g.GoToMenu(); await Wait(3f); Shot("a_menu1"); await Wait(5.5f); Shot("a_menu2"); await Wait(0.2f);
        g.Play(); await Film("i", 3f, 0.25f); string r = $"{g.State} " + S(p, m); await Wait(2f); Shot("j1"); r += "\n+2 s " + S(p, m); await Wait(3.5f); Shot("j2"); return r + "\n+5.5 s " + S(p, m);
    }
    public static async Task<string> IntroTall() { await Size(720, 1560, "tall"); string r = await Intro(); await Size(1600, 900, "wide"); return r; }
    // No input: he hits things until he is caught and taken away. Then a new run.
    public static async Task<string> Arrest()
    {
        var m = F<RunnerMotor>(); var o = F<ObstacleField>(); var g = F<GameFlow>(); var p = F<PoliceChaser>(); o.Invulnerable = false; g.Restart(); string r = ""; int n = 0; float t0 = Time.time;
        async void Snap(int left) { int k = ++n; string a = $"\nhit {k} on {o.HitBy} at {m.Distance:F0} m, left {left}, "; await Wait(0.25f); Shot("h" + k + "a"); await Wait(1f); r += a + S(p, m); Shot("h" + k + "b"); }
        p.Stumbled += Snap; while (g.State != GameState.GameOver && Time.time - t0 < 45f) await Task.Yield(); p.Stumbled -= Snap;
        r += $"\n{g.State} by {o.HitBy} at {m.Distance:F0} m; "; await Film("k", 5f, 0.25f); r += S(p, m);
        g.Restart(); await Wait(0.3f); Shot("l1"); r += $"\nrestart {g.State} " + S(p, m); await Wait(2.2f); Shot("l2"); return r + $"; then {g.State} speed {m.Speed:F1} " + S(p, m);
    }
    public static async Task<string> ArrestTall() { await Size(720, 1560, "tall"); string r = await Arrest(); await Size(1600, 900, "wide"); return r; }
    // He must not copy: the runner jumps and slides on a free road and he keeps running. Over real obstacles he has to hop and duck himself.
    public static async Task<string> Own()
    {
        var m = F<RunnerMotor>(); var i = F<RunnerInput>(); var o = F<ObstacleField>(); var p = F<PoliceChaser>(); o.Invulnerable = true; F<GameFlow>().Restart(); await Wait(3f); string r = "";
        i.Send(RunnerCommand.Jump); float a = 0f, b = 0f; for (float t = Time.time; Time.time - t < 0.9f;) { await Task.Yield(); a = Mathf.Max(a, m.Vertical.Y); b = Mathf.Max(b, p.transform.position.y); } r += $"free road: runner {a:F2} m, officer {b:F2} m; ";
        var an = p.GetComponent<Animator>(); int hops = 0, ducks = 0, inside = 0, frames = 0; float worst = 0f, x0 = p.transform.position.x; bool was = false, wd = false, sh = false, sd = false; float t0 = Time.time, turn = 0f, again = 0f; int near = 0;
        Time.timeScale = 2f; while (Time.time - t0 < 80f)
        {
            if (Time.time > again) { p.Rules.Begin(); again = Time.time + 6.5f; }                                   // keep him in the picture for this test
            // the runner heads for the lane with something low or high in it
            if (Time.time > turn) { int go = 9; foreach (var want in new[] { PassBy.Slide, PassBy.Jump }) for (int l = -1; l <= 1 && go == 9; l++) if (o.Next(m.Distance, l * m.Config.laneWidth, 0f, out var next, out float ahead) && ahead > 6f && next.pass == want) go = l; if (go != 9 && go != m.Lanes.Lane) i.Send(go < m.Lanes.Lane ? RunnerCommand.Left : RunnerCommand.Right); turn = Time.time + 0.35f; }
            await Task.Yield(); if (!p.Shown) { x0 = p.transform.position.x; continue; } frames++; if (p.Rules.Gap < 2f) near++; bool hop = p.transform.position.y > 0.05f, duck = an.GetCurrentAnimatorStateInfo(0).IsName("Duck"); if (hop && !was) hops++; if (duck && !wd) ducks++; was = hop; wd = duck;
            if (hop && !sh && p.transform.position.y > 0.45f && p.Rules.Gap < 2f) { Shot("o_hop"); sh = true; } if (duck && !sd && p.Rules.Gap < 2f) { Shot("o_duck"); sd = true; }
            worst = Mathf.Max(worst, Mathf.Abs(p.transform.position.x - x0) / Mathf.Max(Time.deltaTime, 0.001f)); x0 = p.transform.position.x;
            if (o.Next(m.Distance - p.Rules.Gap, m.Lanes.X, 0f, out var th, out float gap) && Mathf.Abs(gap) < th.halfLength && th.pass == PassBy.Jump && p.transform.position.y < th.top - 0.35f && p.Rules.Gap < 2f) inside++;
        }
        Time.timeScale = 1f; return r + $"{frames} frames ({near} close behind), {m.Distance:F0} m: {hops} hops, {ducks} ducks, too low over something in {inside} frames, sideways at most {worst:F1} m/s";
    }
}
