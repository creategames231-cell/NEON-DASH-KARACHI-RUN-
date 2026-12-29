using System.Threading.Tasks; using System.Linq; using UnityEngine; using NeonDash; using System.Reflection;
public static class Dbg { public static async Task<string> K() {
  var g = Object.FindObjectsByType<GameFlow>(FindObjectsInactive.Include); string r = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path + " flows " + g.Length + " " + string.Join(",", g.Select(x => x.State + " first=" + typeof(GameFlow).GetField("menuFirst", BindingFlags.NonPublic|BindingFlags.Instance).GetValue(x))) + "; d=" + Object.FindAnyObjectByType<RunnerMotor>().Distance + "; ";
  foreach (var k in Object.FindObjectsByType<Kameez>(FindObjectsInactive.Include)) { var t = k.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.LeftUpperLeg); r += $"{k.transform.root.name}/{k.name} at {k.transform.position}: {string.Join(",", t.Cast<Transform>().Select(c => c.name))}; "; }
  await Task.Yield(); return r; } }
