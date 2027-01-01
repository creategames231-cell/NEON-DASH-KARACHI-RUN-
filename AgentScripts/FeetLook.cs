// Agent helper (edit mode): the hero's shoes close up in the clips where he stands: Screenshots/hero_feet.png, with the height of each sole at heel and toe.
using UnityEngine; using UnityEditor; using System.IO; using System.Linq; using NeonDash;
public static class FeetLook
{
    public static string Go()
    {
        const int W = 480, H = 400; var clips = new[] { "Hero_Stand", "Hero_Paint" }; var o = new Vector3(500, 0, 0); string r = ""; var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/NeonDash/Prefabs/Karachi/Hero.prefab")); var a = go.GetComponent<Animator>();
        var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); floor.transform.position = o; var skins = go.GetComponentsInChildren<SkinnedMeshRenderer>(); foreach (var s in skins) s.enabled = false; var panels = go.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("Skirt")).Select(t => (t, t.localRotation)).ToArray();
        var sheet = new Texture2D(W * 4, H * 4, TextureFormat.RGB24, false); AnimationMode.StartAnimationMode();
        for (int i = 0; i < 4; i++)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/NeonDash/Prefabs/Karachi/" + clips[i / 2] + ".anim"); float t = i % 2 * 0.5f; AnimationMode.BeginSampling(); AnimationMode.SampleAnimationClip(go, clip, t * clip.length); AnimationMode.EndSampling(); go.transform.position = o; foreach (var (b, q) in panels) b.localRotation = q; go.GetComponent<Kameez>().Snap();
            var copies = skins.Select(s => { var m = new Mesh(); s.BakeMesh(m, true); var g = new GameObject("copy", typeof(MeshFilter), typeof(MeshRenderer)); g.transform.SetPositionAndRotation(s.transform.position, s.transform.rotation); g.transform.localScale = s.transform.lossyScale; g.GetComponent<MeshFilter>().sharedMesh = m; g.GetComponent<MeshRenderer>().sharedMaterials = s.sharedMaterials; return g; }).ToArray();
            var shoe = copies[System.Array.FindIndex(skins, s => s.name == "Hero_Shoes")]; var at = shoe.GetComponent<MeshFilter>().sharedMesh.vertices.Select(v => shoe.transform.TransformPoint(v)).ToArray();
            foreach (bool right in new[] { false, true })
            {
                Vector3 foot = a.GetBoneTransform(right ? HumanBodyBones.RightFoot : HumanBodyBones.LeftFoot).position, toe = a.GetBoneTransform(right ? HumanBodyBones.RightToes : HumanBodyBones.LeftToes).position, d = Vector3.ProjectOnPlane(toe - foot, Vector3.up).normalized; var other = a.GetBoneTransform(right ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot).position;
                var mine = at.Where(v => (v - foot).sqrMagnitude < (v - other).sqrMagnitude).ToArray(); r += $"{clip.name} {t} {(right ? "R" : "L")}: heel {mine.Where(v => Vector3.Dot(v - foot, d) < -0.02f).Min(v => v.y):F3} toe {mine.Where(v => Vector3.Dot(v - foot, d) > 0.13f).Min(v => v.y):F3}; ";
            }
            var views = new[] { new Vector3(1.3f, 0.35f, 0.2f), new Vector3(-1.3f, 0.35f, 0.2f), new Vector3(0.1f, 0.4f, 1.4f), new Vector3(0.1f, 0.4f, -1.4f) };
            for (int k = 0; k < 4; k++)
            {
                var c = new GameObject("cam").AddComponent<Camera>(); c.fieldOfView = 28f; c.nearClipPlane = 0.05f; c.transform.position = o + views[k]; c.transform.LookAt(o + Vector3.up * 0.14f); var rt = new RenderTexture(W, H, 24) { antiAliasing = 4 }; c.targetTexture = rt; c.Render(); RenderTexture.active = rt; sheet.ReadPixels(new Rect(0, 0, W, H), k * W, (3 - i) * H); RenderTexture.active = null; c.targetTexture = null; Object.DestroyImmediate(c.gameObject); Object.DestroyImmediate(rt);
            }
            foreach (var g in copies) { Object.DestroyImmediate(g.GetComponent<MeshFilter>().sharedMesh); Object.DestroyImmediate(g); }
        }
        AnimationMode.StopAnimationMode(); sheet.Apply(); File.WriteAllBytes("Screenshots/hero_feet.png", sheet.EncodeToPNG()); Object.DestroyImmediate(sheet); Object.DestroyImmediate(go); Object.DestroyImmediate(floor); return r;
    }
}
