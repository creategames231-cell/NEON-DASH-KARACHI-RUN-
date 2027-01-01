// Agent helper (play mode): the same views of the street before and after the realism work, in each weather. Files: Screenshots/<prefix>_*.png, AgentScripts/real.txt holds the prefix and the weathers, for example: aft Clear Rain
using System.Threading.Tasks; using UnityEngine; using NeonDash;
public static class Real
{
    static T F<T>() where T : Object => Object.FindAnyObjectByType<T>();
    static async Task Wait(float s) { float t = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t < s) await Task.Yield(); }
    public static async Task<string> Views()
    {
        UnityEditor.PlayModeWindow.SetCustomRenderingResolution(1280, 720, "probe"); var want = System.IO.File.ReadAllText("AgentScripts/real.txt").Trim().Split(' '); string pre = want[0]; await Wait(0.5f); var g = F<GameFlow>(); var chase = F<RunnerCamera>(); var cam = chase.GetComponent<Camera>(); string r = "";
        void Shot(string f) => ScreenCapture.CaptureScreenshot($"Screenshots/{pre}_{f}.png");
        foreach (var w in System.Linq.Enumerable.Select(System.Linq.Enumerable.Skip(want, 1), n => System.Enum.Parse<Weather>(n)))
        {
            F<ObstacleField>().Invulnerable = true; if (g.State != GameState.Menu) g.GoToMenu(); await Task.Yield(); F<WeatherDirector>().Force(w); if (w == Weather.Clear) { await Wait(0.6f); Shot("menu"); await Wait(0.3f); }
            g.Play(); while (g.State != GameState.Running) await Task.Yield(); await Wait(2f); Shot(w + "_1"); await Wait(0.4f);
            // the sky over the roofs, and the same towards the sun
            Time.timeScale = 0.02f; chase.enabled = false; cam.transform.rotation = Quaternion.Euler(-16f, 0f, 0f); await Wait(0.15f); Shot(w + "_up"); await Wait(0.3f); cam.transform.rotation = Quaternion.Euler(-14f, 205f, 0f); await Wait(0.15f); Shot(w + "_sun"); await Wait(0.3f); chase.enabled = true; Time.timeScale = 1f;
            await Wait(1.5f); Shot(w + "_2"); await Wait(0.3f); r += $"{w} {F<RunnerMotor>().Distance:F0} m; ";
        }
        g.GoToMenu(); return r;
    }
}
