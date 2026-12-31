// Agent helper: the Console window's errors and warnings, each text once.
using System; using System.Linq; using System.Reflection; using System.Collections.Generic; using UnityEditor;
public static class Log
{
    public static string Go()
    {
        var a = typeof(Editor).Assembly; var L = a.GetType("UnityEditor.LogEntries"); var E = a.GetType("UnityEditor.LogEntry"); var f = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic; var inst = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        int n = (int)L.GetMethod("StartGettingEntries", f).Invoke(null, null); var d = new Dictionary<string, int>();
        for (int i = 0; i < n; i++) { var e = Activator.CreateInstance(E); L.GetMethod("GetEntryInternal", f).Invoke(null, new[] { i, e }); var s = (string)E.GetField("message", inst).GetValue(e); s = s.Substring(0, Math.Min(260, s.Length)).Replace("\n", " | "); d.TryGetValue(s, out var c); d[s] = c + 1; }
        L.GetMethod("EndGettingEntries", f).Invoke(null, null); return n + " entries\n" + string.Join("\n", d.OrderByDescending(x => x.Value).Take(25).Select(x => x.Value + "x " + x.Key));
    }
}
