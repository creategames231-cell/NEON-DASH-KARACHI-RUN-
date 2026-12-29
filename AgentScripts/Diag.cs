using System.Linq; using UnityEngine; using UnityEditor; using System.Reflection;
public static class Diag {
  public static string Run() {
    var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/NeonDash/Art/Materials/NeonCyan.mat");
    string r = m.shader.name + " kw=" + string.Join(",", m.shaderKeywords) + " em=" + m.GetColor("_EmissionColor") + " gi=" + m.globalIlluminationFlags + "\n";
    var t = typeof(Editor).Assembly.GetType("UnityEditor.LogEntries"); var e = typeof(Editor).Assembly.GetType("UnityEditor.LogEntry");
    var f = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic; int n = (int)t.GetMethod("StartGettingEntries", f).Invoke(null, null);
    var o = System.Activator.CreateInstance(e); var seen = new System.Collections.Generic.HashSet<string>();
    for (int i = 0; i < n; i++) { t.GetMethod("GetEntryInternal", f).Invoke(null, new object[]{i,o}); var s = (string)e.GetField("message", BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).GetValue(o); if (seen.Add(s.Substring(0, Mathf.Min(120,s.Length))) && seen.Count < 5) r += s.Substring(0, Mathf.Min(700,s.Length)) + "\n--\n"; }
    t.GetMethod("EndGettingEntries", f).Invoke(null, null); return r; }
}
