// Agent helper (edit mode): renders a prefab from a chosen side. one line per picture in AgentScripts/look.txt: prefab;out;px,py,pz;tx,ty,tz;fov
using UnityEngine; using UnityEditor; using System.IO; using System.Linq;
public static class Look
{
    static Vector3 V(string s) { var a = s.Split(',').Select(float.Parse).ToArray(); return new Vector3(a[0], a[1], a[2]); }
    public static string Go()
    {
        foreach (var one in File.ReadAllLines("AgentScripts/look.txt"))
        {
            var a = one.Split(';'); var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/NeonDash/Prefabs/Karachi/" + a[0] + ".prefab"));
            go.transform.position = new Vector3(500, 0, 0); var c = new GameObject("cam").AddComponent<Camera>(); c.fieldOfView = float.Parse(a[4]);
            c.transform.position = go.transform.position + V(a[2]); c.transform.LookAt(go.transform.position + V(a[3]));
            var rt = new RenderTexture(960, 640, 24) { antiAliasing = 4 }; c.targetTexture = rt; c.Render(); RenderTexture.active = rt;
            var t = new Texture2D(960, 640, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 960, 640), 0, 0); File.WriteAllBytes("Screenshots/" + a[1] + ".png", t.EncodeToPNG());
            RenderTexture.active = null; c.targetTexture = null; Object.DestroyImmediate(c.gameObject); Object.DestroyImmediate(go); Object.DestroyImmediate(rt); Object.DestroyImmediate(t);
        }
        return "ok";
    }
}
