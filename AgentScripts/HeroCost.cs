// Agent helper (play mode): what the hero costs per frame, with and without his skinned meshes.
using System.Threading.Tasks; using UnityEngine; using NeonDash;
public static class HeroCost
{
    static async Task<float> Ms() { await W(0.3f); int f = Time.frameCount; float t = Time.realtimeSinceStartup; await W(1.8f); return (Time.realtimeSinceStartup - t) * 1000f / (Time.frameCount - f); }
    static async Task W(float s) { float t = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t < s) await Task.Yield(); }
    public static async Task<string> Go()
    {
        Object.FindAnyObjectByType<ObstacleField>().Invulnerable = true; Object.FindAnyObjectByType<GameFlow>().Restart(); await W(2f);
        var rs = Object.FindAnyObjectByType<HeroAnimator>().GetComponentsInChildren<SkinnedMeshRenderer>(); string r = "";
        foreach (var x in rs) { r += x.name + ":" + x.sharedMaterial.shader.name + " lods " + x.sharedMesh.lodCount + " tris " + x.sharedMesh.GetIndexCount(0) / 3 + "; "; }
        for (int k = 0; k < 3; k++) { float a = await Ms(); foreach (var x in rs) x.enabled = false; float b = await Ms(); foreach (var x in rs) x.enabled = true; r += $"with {a:F2} ms, without {b:F2} ms; "; }
        return r;
    }
}
