// Agent helper (play mode): writes down everything that is said, when, by whom, and checks that voices never overlap.
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using NeonDash;
public static class Talk
{
    static T F<T>() where T : Object => Object.FindAnyObjectByType<T>();
    static async Task Wait(float s) { float t = Time.time; while (Time.time - t < s) await Task.Yield(); }
    static async Task Size(int w, int h, string n) { UnityEditor.PlayModeWindow.SetCustomRenderingResolution((uint)w, (uint)h, n); await Wait(0.5f); }
    static List<string> log = new List<string>(); static int shots; static float t0;
    static async void Shoot(string f) { await Wait(0.35f); ScreenCapture.CaptureScreenshot("Screenshots/t_" + f + ".png"); }
    static HashSet<Speaker> seen = new HashSet<Speaker>(); static string tag = "";
    static void Note(TalkLine l) { if (l == null) { log.Add($"{Time.time - t0:F1} -"); return; } log.Add($"{Time.time - t0:F1} {l.who}: {l.text}{(l.clip == null ? " (no voice)" : "")}"); if (seen.Add(l.who)) Shoot(tag + l.who); }
    static string Report() => string.Join("\n", log.Where(x => !x.EndsWith(" -"))) + $"\nlines {log.Count(x => !x.EndsWith(" -"))}, different {log.Where(x => !x.EndsWith(" -")).Select(x => x.Substring(x.IndexOf(' '))).Distinct().Count()}";
    static void Start(string name) { tag = name; log.Clear(); seen.Clear(); t0 = Time.time; F<TalkDirector>().Said -= Note; F<TalkDirector>().Said += Note; }
    // A whole run with the steering bot of the other probes is not needed: he is invulnerable and changes lanes now and then.
    static async Task Run(float seconds, Weather w, bool wide = true)
    {
        var g = F<GameFlow>(); var o = F<ObstacleField>(); var i = F<RunnerInput>(); var m = F<RunnerMotor>(); o.Invulnerable = true; F<WeatherDirector>().Force(w); g.Restart(); F<WeatherDirector>().Force(w); float turn = Time.time + 3f;
        for (float t = Time.time; Time.time - t < seconds;)
        {
            if (Time.time > turn && g.State == GameState.Running)
            {
                turn = Time.time + 0.12f; if (o.Next(m.Distance, m.Lanes.X, 0.2f, out var type, out float gap) && gap < m.Speed * 0.38f)
                    i.Send(type.pass == PassBy.Jump ? RunnerCommand.Jump : type.pass == PassBy.Slide ? RunnerCommand.Slide : m.Lanes.Lane > 0 ? RunnerCommand.Left : m.Lanes.Lane < 0 ? RunnerCommand.Right : Random.value < 0.5f ? RunnerCommand.Left : RunnerCommand.Right);
            }
            await Task.Yield();
        }
    }
    public static async Task<string> Rain() { Start("rain_"); await Run(55f, Weather.Rain); return Report(); }
    public static async Task<string> Tall() { await Size(720, 1560, "tall"); Start("tall_"); await Run(22f, Weather.Hot); string r = Report(); await Size(1600, 900, "wide"); return r; }
    // The end: caught. Then the menu: he puts on a coat.
    public static async Task<string> Ends()
    {
        Start("end_"); var g = F<GameFlow>(); F<ObstacleField>().Invulnerable = false; F<WeatherDirector>().Force(Weather.Clear); g.Restart(); float t = Time.time; while (g.State != GameState.GameOver && Time.time - t < 45f) await Task.Yield(); await Wait(7f); log.Add("-- menu --"); g.GoToMenu(); await Wait(1f);
        Save.Data.coats = 7; foreach (int c in new[] { 1, 2, 0 }) { Save.Data.coat = c; Save.Write(); seen.Clear(); tag = "coat" + c + "_"; await Wait(3.5f); } return Report();
    }
}
