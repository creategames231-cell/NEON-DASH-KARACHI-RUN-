using System.Linq; using UnityEngine; using UnityEditor; using System.Collections.Generic;
public static class Caps { public static string Run() { string r = "";
 foreach (var path in new[]{"Assets/NeonDash/Art/Kit/ND_CityKit.fbx"}) { var g = AssetDatabase.LoadAssetAtPath<GameObject>(path);
  foreach (var n in new[]{"Billboard","Building_B_R"}) { var mr = g.GetComponentsInChildren<MeshRenderer>().First(x=>x.name==n); var m = mr.GetComponent<MeshFilter>().sharedMesh; r += n + " rot=" + mr.transform.eulerAngles + " ";
   for (int s=0;s<m.subMeshCount;s++) { var mat = mr.sharedMaterials[s].name; if (mat!="NeonCyan"&&mat!="NeonYellow"&&mat!="LampWhite") continue; var t=m.GetTriangles(s); var v=m.vertices; var d=new SortedDictionary<string,int>();
    for(int i=0;i<t.Length;i+=3){ var a=v[t[i]]; var nn=Vector3.Cross(v[t[i+1]]-a,v[t[i+2]]-a).normalized; if(Mathf.Abs(nn.z)>.9f){ var k=a.z.ToString("F2")+(nn.z<0?" player":" away"); d.TryGetValue(k,out var c); d[k]=c+1; } }
    r += mat+": "+string.Join(", ", d.Select(k=>k.Key+"="+k.Value))+" | "; } } } return r; } }
