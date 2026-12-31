// Agent helper (play mode): pictures of walking passers-by, Screenshots/walk_<name>.png
using UnityEngine; using System.Linq; using System.Threading.Tasks; using System.IO; using NeonDash;
public static class Walk
{
    static async Task Wait(float s) { float t = Time.realtimeSinceStartup; while (Time.realtimeSinceStartup - t < s) await Task.Yield(); }
    public static async Task<string> Go()
    {
        Object.FindAnyObjectByType<ObstacleField>().Invulnerable = true; Object.FindAnyObjectByType<GameFlow>().Play(); await Wait(5f);
        string said = ""; var done = new System.Collections.Generic.HashSet<string>(); float t0 = Time.realtimeSinceStartup;
        while (done.Count < 8 && Time.realtimeSinceStartup - t0 < 45f)
        {
            foreach (var a in Object.FindObjectsByType<Animator>(FindObjectsInactive.Exclude).Where(x => x.name.StartsWith("Walker_") && !done.Contains(x.name)))
            {
                float dz = a.transform.position.z - Camera.main.transform.position.z; if (dz < 4f || dz > 25f || !a.GetComponentInChildren<Renderer>().isVisible) continue;
                done.Add(a.name); var p = a.transform.position; var c = new GameObject("cam").AddComponent<Camera>(); c.fieldOfView = 34; c.transform.position = p + a.transform.forward * 3f + a.transform.right * 1.1f + Vector3.up * 1.4f; c.transform.LookAt(p + Vector3.up * 0.9f);
                var rt = new RenderTexture(800, 800, 24) { antiAliasing = 4 }; c.targetTexture = rt; c.Render(); RenderTexture.active = rt; var t = new Texture2D(800, 800, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 800, 800), 0, 0);
                File.WriteAllBytes("Screenshots/walk_" + a.name.Replace("(Clone)", "") + ".png", t.EncodeToPNG()); RenderTexture.active = null; c.targetTexture = null; Object.Destroy(c.gameObject); Object.Destroy(rt); Object.Destroy(t); said += a.name + " ";
            }
            await Task.Yield();
        }
        return said;
    }
}
