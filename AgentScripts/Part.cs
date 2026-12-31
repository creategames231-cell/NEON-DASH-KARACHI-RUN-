// Agent helper: runs one private step of the Karachi builder and prints the real error.
using System; using System.Linq; using System.Reflection; using System.Collections.Generic; using UnityEngine; using UnityEditor;
public static class Part
{
    static object Call(string n, params object[] a) { var m = typeof(NeonDash.EditorTools.KarachiBuilder).GetMethods(BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static).First(x => x.Name == n && x.GetParameters().Length == a.Length); return m.Invoke(null, a); }
    public static string Naka()
    {
        AssetDatabase.DesiredWorkerCount = 1;
        try { var mats = Call("Materials"); var kit = Call("LoadKit", "Assets/NeonDash/Art/Karachi/ND_Naka.fbx"); var g = (GameObject)Call("NakaLane", "NakaManned", kit, mats, true); return $"ok {g.name} workers {AssetDatabase.DesiredWorkerCount}: " + string.Join("; ", g.GetComponentsInChildren<MeshFilter>(true).Select(f => f.name + " tris " + f.sharedMesh.triangles.Length / 3 + " " + f.sharedMesh.bounds + " mats " + string.Join(",", f.GetComponent<MeshRenderer>().sharedMaterials.Select(m => m == null ? "NULL" : m.name)))); }
        catch (TargetInvocationException e) { return e.InnerException.ToString(); }
    }
}
// Only the materials, without rebuilding the level.
public static class Mats { public static string Go() { typeof(NeonDash.EditorTools.KarachiBuilder).GetMethods(BindingFlags.NonPublic | BindingFlags.Static).First(x => x.Name == "Materials" && x.GetParameters().Length == 0).Invoke(null, null); AssetDatabase.SaveAssets(); return "ok"; } }
