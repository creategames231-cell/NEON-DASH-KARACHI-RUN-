// Agent helper (play mode): smoke and dust numbers, and where the traffic is heard (left and right loudness measured from the real output).
using System.Threading.Tasks; using System.Linq; using UnityEngine; using NeonDash;
public static class Air
{
    static T F<T>() where T : Object => Object.FindAnyObjectByType<T>();
    static async Task Wait(float s) { float t = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t < s) await Task.Yield(); }
    static float Loud(int ch) { var b = new float[1024]; AudioListener.GetOutputData(b, ch); return Mathf.Sqrt(b.Average(x => x * x)); }
    static async Task Start(Weather w) { var g = F<GameFlow>(); if (g.State != GameState.Menu) g.GoToMenu(); await Task.Yield(); F<WeatherDirector>().Force(w); F<ObstacleField>().Invulnerable = true; g.Play(); while (g.State != GameState.Running) await Task.Yield(); }
    // Follows the traffic for 20 s: a picture when something smokes close by, the most puffs at once, pitch before and after passing.
    public static async Task<string> Traffic()
    {
        UnityEditor.PlayModeWindow.SetCustomRenderingResolution(1280, 720, "probe"); var o = F<ObstacleField>(); var a = F<StreetAir>(); var e = F<StreetEars>(); var m = F<RunnerMotor>(); var i = F<RunnerInput>(); await Start(Weather.Clear); int most = 0, dust = 0, shots = 0, heard = 0; float lo = 9f, hi = 0f, t0 = Time.realtimeSinceStartup, last = 0f; float jump = 0f; int shifts = F<TrackStreamer>().OriginShifts; float low = 0f;
        while (Time.realtimeSinceStartup - t0 < 20f)
        {
            await Task.Yield(); most = Mathf.Max(most, a.Puffs); dust = Mathf.Max(dust, a.Dust); heard = Mathf.Max(heard, e.Heard); foreach (var s in e.GetComponentsInChildren<AudioSource>()) if (s.name == "Engine" && s.isPlaying) { lo = Mathf.Min(lo, s.pitch); hi = Mathf.Max(hi, s.pitch); }
            if (shots < 6 && (Time.time - last > 2.5f && o.Traffic.Any(v => v.gap > -2f && v.gap < 12f) || m.Vertical.Phase == VerticalPhase.Slide && Time.time - last > 1.5f)) { last = Time.time; ScreenCapture.CaptureScreenshot($"Screenshots/air_{shots++}.png"); }
            if (Time.time - jump > 4f) { jump = Time.time; i.Send(((int)jump / 4) % 2 == 0 ? RunnerCommand.Jump : RunnerCommand.Slide); }
        }
        return $"ran {m.Distance:F0} m, origin moved {F<TrackStreamer>().OriginShifts - shifts}x, puffs up to {most}, dust up to {dust}, engines heard at once {heard}, pitch {lo:F2} to {hi:F2}, rushes {e.Rushes}, pictures {shots}";
    }
    // A horn on the left, in front and on the right, with everything else silent.
    public static async Task<string> Ears()
    {
        var g = F<GameFlow>(); if (g.State != GameState.Menu) g.GoToMenu(); await Wait(0.2f); var e = F<StreetEars>(); var d = F<AudioDirector>(); d.enabled = false; foreach (var s in d.GetComponentsInChildren<AudioSource>()) s.volume = 0f; await Wait(0.3f);
        var clip = (AudioClip)typeof(AudioDirector).GetField("busHorn", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(d); var cam = F<RunnerCamera>().transform; var at = new GameObject("at").transform; string r = $"[{AudioSettings.speakerMode}, volume {AudioListener.volume}] ";
        foreach (var (n, x, z) in new[] { ("left", -4f, 3f), ("front", 0f, 8f), ("right", 4f, 3f) }) { at.position = cam.position + cam.right * x + cam.forward * z; e.Say(clip, at, 1f); float l = 0f, q = 0f; for (int k = 0; k < 12; k++) { await Wait(0.04f); l += Loud(0); q += Loud(1); } r += $"{n}: L {l / 12f:F3} R {q / 12f:F3}; "; await Wait(0.9f); }
        Object.Destroy(at.gameObject); d.enabled = true; return r;
    }
    // Time stands still: three puffs of known size and full strength in front of the hero, then the real ones one by one.
    public static async Task<string> Puff()
    {
        UnityEditor.PlayModeWindow.SetCustomRenderingResolution(1280, 720, "probe"); await Start(Weather.Clear); await Wait(1.2f); var a = F<StreetAir>(); var m = F<RunnerMotor>(); var p = a.transform.Find("Smoke").GetComponent<ParticleSystem>(); string r = "";
        Time.timeScale = 0.05f; for (int k = 0; k < 3; k++) p.Emit(new ParticleSystem.EmitParams { position = new Vector3(k * 2.2f - 2.2f, 1.2f, m.Distance + 3f), startLifetime = 1f, startSize = 2f, startColor = k == 0 ? new Color(0.9f, 0.9f, 0.96f, 0.62f) : k == 1 ? new Color(0.96f, 0.86f, 0.7f, 0.5f) : new Color(0.2f, 0.2f, 0.2f, 0.85f) }, 1);
        await Wait(3f); var b = new ParticleSystem.Particle[200]; int n = p.GetParticles(b); for (int k = 0; k < n; k++) r += $"[{b[k].position:F1} size {b[k].GetCurrentSize(p):F2} colour {b[k].GetCurrentColor(p)} life {b[k].remainingLifetime:F2}] "; ScreenCapture.CaptureScreenshot("Screenshots/puff.png"); await Wait(0.3f); Time.timeScale = 1f;
        var d = a.transform.Find("Dust").GetComponent<ParticleSystem>(); n = d.GetParticles(b); for (int k = 0; k < Mathf.Min(n, 4); k++) r += $"dust {b[k].position - new Vector3(0, 0, m.Distance):F1} size {b[k].GetCurrentSize(d):F2} {b[k].GetCurrentColor(d)}; "; var q = p.GetComponent<ParticleSystemRenderer>(); return r + q.sharedMaterial.shader.name + " " + q.sharedMaterial.renderQueue + " " + q.sharedMaterial.GetVector("_Near") + " " + q.sharedMaterial.mainTexture;
    }
    // Runs fast until the world's origin has moved twice: does the smoke stay with the traffic, and the cloud shadow where it was?
    public static async Task<string> Shift()
    {
        await Start(Weather.Clear); var m = F<RunnerMotor>(); var t = F<TrackStreamer>(); var a = F<StreetAir>(); var p = a.transform.Find("Smoke").GetComponent<ParticleSystem>(); var b = new ParticleSystem.Particle[200]; int s0 = t.OriginShifts, seen = t.OriginShifts; float far = 0f, slip = 0f, t0 = Time.realtimeSinceStartup; Time.timeScale = 5f; await Awaitable.EndOfFrameAsync();
        float last = Shader.GetGlobalFloat("_NDTravel") + m.transform.position.z, lastD = m.Distance;
        while (t.OriginShifts - s0 < 2 && Time.realtimeSinceStartup - t0 < 45f)
        {
            await Awaitable.EndOfFrameAsync(); if (m.Distance == lastD) continue; float now = Shader.GetGlobalFloat("_NDTravel") + m.transform.position.z; float moved = Mathf.Repeat(now - last - (m.Distance - lastD) + 130f, 260f) - 130f; last = now; lastD = m.Distance; if (t.OriginShifts != seen) { seen = t.OriginShifts; slip = Mathf.Max(slip, Mathf.Abs(moved)); }
            int n = p.GetParticles(b); for (int k = 0; k < n; k++) far = Mathf.Max(far, Mathf.Abs(a.transform.position.z + b[k].position.z - m.transform.position.z));
        }
        Time.timeScale = 1f; return $"ran {m.Distance:F0} m, origin moved {t.OriginShifts - s0}x, smoke at most {far:F0} m from him (reach 55), cloud shadow slipped {slip:F2} m";
    }
}
