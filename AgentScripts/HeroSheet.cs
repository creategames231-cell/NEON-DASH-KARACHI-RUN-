// Agent helper (edit mode): the hero prefab in his clips and coats, on one sheet: Screenshots/hero_sheet.png, and his face: hero_face.png
using UnityEngine; using UnityEditor; using System.IO; using System.Linq; using NeonDash;
public static class HeroSheet
{
    const string Out = "Assets/NeonDash/Prefabs/Karachi/"; const int W = 400, H = 480;
    static GameObject hero;
    /// The renderers keep one pose for a whole frame, so each picture is taken of a baked copy.
    static void Shot(Texture2D sheet, int at, int columns, Vector3 from, Vector3 to, float fov)
    {
        var copies = new System.Collections.Generic.List<GameObject>(); var skins = hero.GetComponentsInChildren<SkinnedMeshRenderer>();
        foreach (var s in skins) { var m = new Mesh(); s.BakeMesh(m, true); var g = new GameObject("copy", typeof(MeshFilter), typeof(MeshRenderer)); g.transform.SetPositionAndRotation(s.transform.position, s.transform.rotation); g.transform.localScale = s.transform.lossyScale; g.GetComponent<MeshFilter>().sharedMesh = m; g.GetComponent<MeshRenderer>().sharedMaterials = s.sharedMaterials; copies.Add(g); s.enabled = false; }
        Take(sheet, at, columns, from, to, fov); foreach (var s in skins) s.enabled = true; foreach (var g in copies) { Object.DestroyImmediate(g.GetComponent<MeshFilter>().sharedMesh); Object.DestroyImmediate(g); }
    }
    static void Take(Texture2D sheet, int at, int columns, Vector3 from, Vector3 to, float fov)
    {
        var c = new GameObject("cam").AddComponent<Camera>(); c.fieldOfView = fov; c.nearClipPlane = 0.05f; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(0.45f, 0.5f, 0.55f); c.transform.position = from; c.transform.LookAt(to);
        var rt = new RenderTexture(W, H, 24) { antiAliasing = 4 }; c.targetTexture = rt; c.Render(); RenderTexture.active = rt; int rows = sheet.height / H;
        sheet.ReadPixels(new Rect(0, 0, W, H), at % columns * W, (rows - 1 - at / columns) * H); RenderTexture.active = null; c.targetTexture = null; Object.DestroyImmediate(c.gameObject); Object.DestroyImmediate(rt);
    }
    public static string Go()
    {
        var o = new Vector3(500, 0, 0); var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Out + "Hero.prefab")); go.transform.position = o; hero = go; var k = go.GetComponent<Kameez>(); var panels = go.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("Skirt")).Select(t => (t, t.localRotation)).ToArray(); string r = "";
        // clip, time 0-1, camera side (x, z), coat
        var all = new (string c, float t, float x, float z, string coat)[] { ("Hero_Stand", 0, 0.6f, 3, null), ("Hero_Stand", 0, -1, -3, null), ("Hero_Run", 0.1f, 3, -0.6f, null), ("Hero_Run", 0.35f, 0.8f, -3, null), ("Hero_Run", 0.6f, 1.2f, 3, null), ("Hero_Run", 0.85f, 3, 0.8f, null),
            ("Hero_Jump", 0.5f, 3, -1, null), ("Hero_Slide", 0.45f, 3, -1.2f, null), ("Hero_Slide", 0.45f, 1, -3, null), ("Hero_Fly", 0, 2.5f, -2, null), ("Hero_Paint", 0.5f, 2, 2.4f, null), ("Hero_Hang", 0, 3, 0.5f, null),
            ("Hero_Stand", 0, 0.8f, 3, "Coat_Rain"), ("Hero_Run", 0.35f, 0.8f, -3, "Coat_Rain"), ("Hero_Run", 0.1f, 3, 0.8f, "Coat_Rain"), ("Hero_Stand", 0, 0.8f, 3, "Coat_Warm"), ("Hero_Run", 0.35f, 0.8f, -3, "Coat_Warm"), ("Hero_Run", 0.1f, 3, 0.8f, "Coat_Warm") };
        var sheet = new Texture2D(W * 6, H * 3, TextureFormat.RGB24, false); AnimationMode.StartAnimationMode();
        var skins = go.GetComponentsInChildren<SkinnedMeshRenderer>(true); var cloth = skins.First(s => s.name == "Hero_Clothes"); var full = cloth.sharedMesh; var can = go.GetComponentsInChildren<Transform>(true).First(t => t.name == "SprayCan").gameObject;
        for (int i = 0; i < all.Length; i++)
        {
            var (n, t, x, z, coat) = all[i]; var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Out + n + ".anim");
            foreach (var s in skins) if (s.name.StartsWith("Coat_")) s.gameObject.SetActive(s.name == coat);
            cloth.sharedMesh = coat == null ? full : AssetDatabase.LoadAssetAtPath<Mesh>(Out + "Hero_Under_" + coat + "_Mesh.asset"); can.SetActive(n == "Hero_Paint");
            AnimationMode.BeginSampling(); AnimationMode.SampleAnimationClip(go, clip, t * clip.length); AnimationMode.EndSampling(); go.transform.position = o; foreach (var (b, q) in panels) b.localRotation = q; k.Snap(); Shot(sheet, i, 6, o + new Vector3(x, 1.2f, z), o + Vector3.up * 0.95f, 39);
        }
        sheet.Apply(); File.WriteAllBytes("Screenshots/hero_sheet.png", sheet.EncodeToPNG());
        // face: still, and with each of his shapes and the jaw and lids moved
        foreach (var s in skins) if (s.name.StartsWith("Coat_")) s.gameObject.SetActive(false); cloth.sharedMesh = full;
        var stand = AssetDatabase.LoadAssetAtPath<AnimationClip>(Out + "Hero_Stand.anim"); AnimationMode.BeginSampling(); AnimationMode.SampleAnimationClip(go, stand, 0f); AnimationMode.EndSampling(); go.transform.position = o; foreach (var (b, q) in panels) b.localRotation = q; k.Snap();
        var head = go.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Head); var look = head.position + Vector3.up * 0.09f; var body = skins.First(s => s.name == "Hero_Body"); var bones = head.GetComponentsInChildren<Transform>();
        var face = new Texture2D(W * 6, H, TextureFormat.RGB24, false); void F(int i, float x = 0.15f, float z = 1f) => Shot(face, i, 6, look + new Vector3(x, 0.02f, z), look, 20);
        F(0); F(1, 0.9f, 0.3f); F(2, 0.4f, -0.9f);
        var jaw = bones.First(b => b.name.EndsWith("Jaw")); var j0 = jaw.rotation; jaw.rotation = Quaternion.AngleAxis(9f, Vector3.right) * j0; for (int b = 0; b < body.sharedMesh.blendShapeCount; b++) r += body.sharedMesh.GetBlendShapeName(b) + " "; body.SetBlendShapeWeight(0, 100f); F(3); jaw.rotation = j0; body.SetBlendShapeWeight(0, 0f);
        foreach (var b in bones) if (b.name.EndsWith("OrbicularisTop")) b.rotation = Quaternion.AngleAxis(26f, Vector3.right) * b.rotation; F(4); foreach (var b in bones) if (b.name.EndsWith("OrbicularisTop")) b.rotation = Quaternion.AngleAxis(-26f, Vector3.right) * b.rotation;
        body.SetBlendShapeWeight(3, 100f); F(5); body.SetBlendShapeWeight(3, 0f);
        // the beard close up
        var near = new Texture2D(W * 2, H, TextureFormat.RGB24, false); var lip = bones.First(b => b.name == "MarkMouth").position; for (int i = 0; i < 2; i++) Shot(near, i, 2, lip + new Vector3(i * 0.3f, 0.01f, 0.5f), lip, 14); near.Apply(); File.WriteAllBytes("Screenshots/hero_beard.png", near.EncodeToPNG());
        face.Apply(); File.WriteAllBytes("Screenshots/hero_face.png", face.EncodeToPNG()); AnimationMode.StopAnimationMode();
        r += string.Join("; ", skins.Select(s => s.name + " " + s.sharedMesh.triangles.Length / 3)); var a = go.GetComponent<Animator>(); r += $" human {a.isHuman} valid {a.avatar.isValid}"; Object.DestroyImmediate(go); Object.DestroyImmediate(sheet); Object.DestroyImmediate(face); return r;
    }
}
