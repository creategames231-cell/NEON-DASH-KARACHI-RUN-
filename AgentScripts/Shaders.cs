// Agent helper: compile messages of the game's own shaders.
using UnityEditor; using UnityEngine; using System.Linq;
public static class Shaders { public static string Go() => string.Join("\n", AssetDatabase.FindAssets("t:Shader", new[] { "Assets/NeonDash" }).Select(AssetDatabase.GUIDToAssetPath).Select(p => { var s = AssetDatabase.LoadAssetAtPath<Shader>(p); return p.Substring(p.LastIndexOf('/') + 1) + ": " + (ShaderUtil.ShaderHasError(s) ? "ERROR " : "ok ") + string.Join(" | ", ShaderUtil.GetShaderMessages(s).Take(3).Select(m => m.severity + " line " + m.line + " " + m.message)); })); }
