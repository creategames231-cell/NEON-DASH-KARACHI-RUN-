// Agent helper (edit mode): eye-level pictures of the shops from the road, on street pieces 1 to 4. Writes Screenshots/<tag>_shop<n>.png
using UnityEngine; using UnityEditor; using System.IO;
public static class ShopLook
{
    public static string Go()
    {
        string tag = File.ReadAllText("AgentScripts/shop_tag.txt").Trim(); int n = 0;
        foreach (var (chunk, x, z, tx, tz) in new[] { ("01", 1f, 6f, 8.6f, 12f), ("02", -1f, 6f, -8.6f, 12f), ("03", 1.5f, 20f, 8.6f, 25f), ("04", -1.5f, 20f, -8.6f, 25f) })
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/NeonDash/Prefabs/Karachi/Karachi_" + chunk + ".prefab")); go.transform.position = new Vector3(0, 0, 4000);
            var c = new GameObject("cam").AddComponent<Camera>(); c.fieldOfView = 48; c.nearClipPlane = 0.1f; c.transform.position = new Vector3(x, 2.1f, 4000 + z); c.transform.LookAt(new Vector3(tx, 2.0f, 4000 + tz)); bool fog = RenderSettings.fog; RenderSettings.fog = false;
            var rt = new RenderTexture(1280, 800, 24) { antiAliasing = 4 }; c.targetTexture = rt; c.Render(); RenderTexture.active = rt;
            var t = new Texture2D(1280, 800, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0); File.WriteAllBytes("Screenshots/" + tag + "_shop" + ++n + ".png", t.EncodeToPNG());
            RenderTexture.active = null; c.targetTexture = null; RenderSettings.fog = fog; Object.DestroyImmediate(c.gameObject); Object.DestroyImmediate(go); Object.DestroyImmediate(rt); Object.DestroyImmediate(t);
        }
        return "ok";
    }
}
