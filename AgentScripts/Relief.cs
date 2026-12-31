// Agent helper (play mode): cost of the street's relief. Same run, relief on and off in turn, median frame time.
using System.Linq; using System.Threading.Tasks; using System.Collections.Generic; using UnityEngine; using NeonDash;
public static class Relief
{
    static async Task Wait(float s) { float t = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t < s) await Task.Yield(); }
    public static async Task<string> Go()
    {
        QualitySettings.vSyncCount = 0; Object.FindAnyObjectByType<ObstacleField>().Invulnerable = true; Object.FindAnyObjectByType<GameFlow>().Restart(); await Wait(2f); string r = "";
        var all = new[] { new List<float>(), new List<float>() };
        for (int i = 0; i < 8; i++)
        {
            bool off = i % 2 == 1; if (off) Shader.EnableKeyword("ND_FLAT"); else Shader.DisableKeyword("ND_FLAT"); await Wait(0.7f);
            float t = Time.realtimeSinceStartup; int last = Time.frameCount; while (Time.realtimeSinceStartup - t < 3f) { await Task.Yield(); if (Time.frameCount != last) { last = Time.frameCount; all[i % 2].Add(Time.unscaledDeltaTime * 1000f); } }
            if (i == 1) { ScreenCapture.CaptureScreenshot("Screenshots/k_flat.png"); await Wait(0.5f); }
        }
        Shader.DisableKeyword("ND_FLAT");
        foreach (var l in all) { l.Sort(); r += $"{(l == all[0] ? "relief" : "flat")}: median {l[l.Count / 2]:F1} ms, p95 {l[(int)(l.Count * 0.95f)]:F1} ms, {l.Count} frames; "; }
        return r;
    }
}
