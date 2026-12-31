// Agent helper (play mode): pictures of every street event, of the nakas from far and near, and close-ups of people at the roadside. Screenshots/h_*.png
using System.Linq; using System.Collections.Generic; using System.IO; using System.Threading.Tasks; using UnityEngine; using NeonDash;
public static class Happen
{
    static T F<T>() where T : Object => Object.FindAnyObjectByType<T>();
    static async Task Wait(float s) { float t = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t < s) await Task.Yield(); }
    static void Shot(string f) => ScreenCapture.CaptureScreenshot("Screenshots/h_" + f + ".png");
    static async Task Begin(Weather w) { UnityEditor.PlayModeWindow.SetCustomRenderingResolution(1600, 900, "probe"); await Wait(0.4f); var g = F<GameFlow>(); F<ObstacleField>().Invulnerable = true; F<WeatherDirector>().Force(w); if (g.State != GameState.Menu) g.GoToMenu(); await Task.Yield(); F<WeatherDirector>().Force(w); g.Play(); while (g.State != GameState.Running) await Task.Yield(); }
    /// Close picture of one thing with a camera of its own.
    public static void Close(string f, Vector3 look, Vector3 from, float fov = 34f)
    {
        var c = new GameObject("cam").AddComponent<Camera>(); c.fieldOfView = fov; c.nearClipPlane = 0.05f; c.transform.position = from; c.transform.LookAt(look); var rt = new RenderTexture(800, 800, 24) { antiAliasing = 4 }; c.targetTexture = rt; c.Render(); RenderTexture.active = rt;
        var t = new Texture2D(800, 800, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 800, 800), 0, 0); File.WriteAllBytes("Screenshots/h_" + f + ".png", t.EncodeToPNG()); RenderTexture.active = null; c.targetTexture = null; Object.Destroy(c.gameObject); Object.Destroy(rt); Object.Destroy(t);
    }

    public static async Task<string> Events()
    {
        await Begin(Weather.Clear); var o = F<ObstacleField>(); var m = F<RunnerMotor>(); string said = ""; var far = new HashSet<string>(); var near = new HashSet<string>(); StreetEvent last = 0; System.Action<StreetEvent, Transform> h = (e, t) => { last = e; said += $"{m.Distance:F0}m {e}; "; }; o.Happens += h; float t0 = Time.realtimeSinceStartup; Time.timeScale = 2.5f;
        while (near.Count < 5 && Time.realtimeSinceStartup - t0 < 70f)
        {
            var e = o.EventAhead; if (e != null) { string n = e.name.Replace("(Clone)", "").Replace("Obstacle_", "").TrimEnd('0', '1', '2'); Time.timeScale = near.Contains(n) || o.EventGap > 60f ? 2.5f : 1f; if (o.EventGap < 34f && far.Add(n)) { Shot(n + "_far"); said += $"[{n} sign {GameObject.Find("Sign") != null}] "; } if (o.EventGap < 10f && near.Add(n)) Shot(n + "_near"); }
            await Task.Yield();
        }
        Time.timeScale = 1f; o.Happens -= h; await Wait(0.3f); return said + $"kinds {near.Count}";
    }

    public static async Task<string> Nakas()
    {
        await Begin(Weather.Clear); var o = F<ObstacleField>(); var m = F<RunnerMotor>(); var i = F<RunnerInput>(); string r = ""; float t0 = Time.realtimeSinceStartup; int n = 0;
        while (n < 3 && Time.realtimeSinceStartup - t0 < 75f)
        {
            Time.timeScale = 3f; while (!(o.NakaAhead(out _, out float g0) && g0 < 85f)) { await Task.Yield(); if (Time.realtimeSinceStartup - t0 > 75f) { Time.timeScale = 1f; return r + "too slow"; } }
            Time.timeScale = 1f; o.NakaAhead(out int open, out _); Shot($"naka{n}_far"); while (m.Lanes.Lane != open) { i.Send(m.Lanes.Lane < open ? RunnerCommand.Right : RunnerCommand.Left); await Task.Yield(); }
            foreach (float d in new[] { 38f, 11f }) { float g1; while (o.NakaAhead(out _, out g1) && g1 > d) await Task.Yield(); Shot($"naka{n}_{d:F0}"); }
            if (n == 0) { var c = Object.FindObjectsByType<Animator>(FindObjectsInactive.Exclude).Where(a => a.name.Contains("Officer")).OrderBy(a => Mathf.Abs(a.transform.position.z - m.transform.position.z)).Take(2).ToArray(); for (int k = 0; k < c.Length; k++) Close("officer" + k, c[k].transform.position + Vector3.up, c[k].transform.position + new Vector3(0.6f, 1.5f, -3.4f)); }
            r += $"open {open}, things: {string.Join(",", F<NakaView>().GetComponentsInChildren<Renderer>().Select(x => x.name).Distinct().Take(20))}; "; await Wait(1.2f); n++;
        }
        Time.timeScale = 1f; return r;
    }

    /// The hero's face and gestures, and what the weather does, seen close.
    public static Task<string> Hero() => Hero(Weather.Rain, Weather.Hot, Weather.Cold); public static Task<string> Wet() => Hero(Weather.Rain);
    static async Task<string> Hero(params Weather[] only)
    {
        string r = ""; var cam = Camera.main; var body = F<HeroAnimator>().transform; var talk = F<TalkDirector>();
        foreach (var w in only)
        {
            await Begin(w); float t0 = Time.time; bool spoke = false; int k = 0; while (Time.time - t0 < 13f) { if (!spoke && talk.Line != null && talk.Line.who == Speaker.Hero) { await Wait(0.3f); spoke = true; var p = body.position; Close($"{w}_speaks", p + Vector3.up * 1.55f, p + new Vector3(0.35f, 1.62f, 1.7f), 24f); r += w + " says " + talk.Line?.text + "; "; } if (Time.time - t0 > 3f + k * 2.5f && k < 4) { var p = body.position; Close($"{w}_front{k}", p + Vector3.up, p + new Vector3(1f, 1.5f, 4.2f)); Shot($"{w}_{k}"); k++; } await Task.Yield(); }
        }
        return r;
    }

    /// Everybody who moves at the roadside, once.
    public static async Task<string> People()
    {
        await Begin(Weather.Clear); var done = new HashSet<string>(); float t0 = Time.realtimeSinceStartup; Transform me = F<RunnerMotor>().transform; int most = 0;
        while (done.Count < 14 && Time.realtimeSinceStartup - t0 < 60f)
        {
            var all = Object.FindObjectsByType<Lively>(FindObjectsInactive.Exclude); most = Mathf.Max(most, all.Count(a => a.GetComponent<Animator>().enabled));
            foreach (var a in all) { string n = a.name.Replace("(Clone)", "").Replace("Actor_", ""); float dz = a.transform.position.z - me.position.z; if (dz < 1f || dz > 9f) continue; int c = done.Contains(n) ? 1 : 0; if (!done.Add(n + c) || c == 0 && !done.Add(n)) continue; var p = a.transform.position; Close(n + "_" + c, p + Vector3.up * 0.95f, p + a.transform.forward * 3.1f + a.transform.right * (c == 0 ? 1.2f : -1.4f) + Vector3.up * 1.6f); if (c == 0) Shot(n); }
            await Task.Yield();
        }
        return string.Join(",", done) + $"; most moving at once {most}";
    }
}
