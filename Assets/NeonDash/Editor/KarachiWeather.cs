using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static NeonDash.EditorTools.NeonCityBuilder;

namespace NeonDash.EditorTools
{
    /// <summary>Third part of the Karachi builder: the coats, the weather and the police naka.</summary>
    public static partial class KarachiBuilder
    {
        static readonly string[] CoatParts = { "Coat_Rain", "Coat_Warm" }, CoatIcons = { "raincoat", "jacket" }, WeatherIcons = { "sun", "hot", "rain", "cold" };

        // ------------------------------------------------------------ clothes
        static Material CoatMaterial(string name, int color, float smooth)
        {
            var m = Asset(Hero + name + ".mat", () => new Material(Shader.Find("Universal Render Pipeline/Lit"))); m.SetColor("_BaseColor", Hex(color)); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", name == "Coat_Metal" ? 0.8f : 0f); m.SetFloat("_Cull", 0f); EditorUtility.SetDirty(m); return m;
        }

        /// <summary>Hangs both coats on the hero's own bones. Their model has a copy of his skeleton, so the bones are matched by name.</summary>
        static void Coats(GameObject hero)
        {
            string path = Hero + "ND_Coats.fbx"; AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport); var imp = (ModelImporter)AssetImporter.GetAtPath(path);
            if (imp.animationType != ModelImporterAnimationType.Generic || !imp.bakeAxisConversion)
            {
                imp.animationType = ModelImporterAnimationType.Generic; imp.avatarSetup = ModelImporterAvatarSetup.NoAvatar; imp.bakeAxisConversion = true; imp.importAnimation = imp.importCameras = imp.importLights = imp.importBlendShapes = false; imp.SaveAndReimport();
            }
            var mats = new[] { CoatMaterial("Coat_Rain", 0xF0AE12, 0.78f), CoatMaterial("Coat_RainTrim", 0x1B2F57, 0.6f), CoatMaterial("Coat_Warm", 0xB5411B, 0.38f), CoatMaterial("Coat_WarmTrim", 0x26211F, 0.2f), CoatMaterial("Coat_Metal", 0xC9CBD0, 0.7f) }.ToDictionary(m => m.name);
            var bones = hero.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
            var from = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentsInChildren<SkinnedMeshRenderer>(true).ToDictionary(r => r.name); var body = hero.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name.Contains("Clothes"));
            var made = CoatParts.Select(n =>
            {
                var src = from[n]; var go = new GameObject(n); go.transform.SetParent(body.transform.parent, false); go.transform.SetLocalPositionAndRotation(body.transform.localPosition, body.transform.localRotation); var r = go.AddComponent<SkinnedMeshRenderer>();
                r.sharedMesh = src.sharedMesh; r.bones = src.bones.Select(b => bones.TryGetValue(b.name, out var x) ? x : throw new Exception($"the hero has no bone '{b.name}'")).ToArray(); r.rootBone = body.rootBone;
                r.sharedMaterials = src.sharedMaterials.Select(m => mats[m.name]).ToArray(); r.localBounds = body.localBounds; r.updateWhenOffscreen = false; go.SetActive(false); return go;
            }).ToArray();
            WireAll(hero.GetComponent<OutfitView>(), "coats", made); Under(hero);
        }

        /// <summary>Only the clothes under the coats again, for the finished hero prefab.</summary>
        public static string RefreshUnder()
        {
            var go = PrefabUtility.LoadPrefabContents(Out + "Hero.prefab");
            string r; try { r = Under(go); PrefabUtility.SaveAsPrefabAsset(go, Out + "Hero.prefab"); AssetDatabase.SaveAssets(); } finally { PrefabUtility.UnloadPrefabContents(go); }
            // The prefab in memory and the open scene would keep pointing at the meshes that were just replaced.
            AssetDatabase.ImportAsset(Out + "Hero.prefab", ImportAssetOptions.ForceUpdate);
            var open = UnityEngine.SceneManagement.SceneManager.GetActiveScene(); if (!open.isDirty && open.path != "") UnityEditor.SceneManagement.EditorSceneManager.OpenScene(open.path); return r;
        }

        /// <summary>For each coat a copy of the clothes without what the coat hides, so that no kameez comes through the coat when he bends.
        /// A strip along collar, cuffs and hem stays, and the shalwar stays from the hips down (under a long coat from lower).
        /// No mesh LODs: Unity 6000.7.1f1 crashes in GenerateMeshLods when a submesh becomes empty, and he is always close to the camera.</summary>
        static string Under(GameObject hero)
        {
            const float Reach = 0.12f, Strip = 0.03f;
            var skins = hero.GetComponentsInChildren<SkinnedMeshRenderer>(true); var body = skins.First(r => r.name.Contains("Clothes")); var full = body.sharedMesh; string report = "";
            var pose = new Mesh(); body.BakeMesh(pose, true); var to = body.transform.localToWorldMatrix; var at = pose.vertices.Select(v => to.MultiplyPoint3x4(v)).ToArray(); var normal = pose.normals.Select(n => to.MultiplyVector(n).normalized).ToArray();
            float hips = hero.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Hips).position.y; var skirt = body.bones.Select(b => b.name.StartsWith("Skirt")).ToArray(); var w = full.boneWeights;
            float Panel(BoneWeight b) => (skirt[b.boneIndex0] ? b.weight0 : 0f) + (skirt[b.boneIndex1] ? b.weight1 : 0f) + (skirt[b.boneIndex2] ? b.weight2 : 0f) + (skirt[b.boneIndex3] ? b.weight3 : 0f);
            var made = new List<Mesh>(); bool back = Physics.queriesHitBackfaces; Physics.queriesHitBackfaces = true;
            try
            {
                foreach (var part in CoatParts)
                {
                    var r = skins.First(x => x.name == part); var shell = new Mesh { indexFormat = IndexFormat.UInt32 }; r.BakeMesh(shell, true); var probe = new GameObject("Probe"); probe.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation); probe.transform.localScale = r.transform.lossyScale;
                    var hit = probe.AddComponent<MeshCollider>(); hit.sharedMesh = shell;
                    float down = Mathf.Min(hips, hit.bounds.min.y + 0.3f);     // the shalwar starts well inside a long coat
                    var hidden = at.Select((p, i) => (p.y > down || Panel(w[i]) > 0.3f) && (hit.Raycast(new Ray(p, normal[i]), out _, Reach) || hit.Raycast(new Ray(p, -normal[i]), out _, Reach))).ToArray();     // the kameez has a lining that faces inwards
                    UnityEngine.Object.DestroyImmediate(probe); UnityEngine.Object.DestroyImmediate(shell);
                    var open = at.Where((_, i) => !hidden[i]).ToArray(); var gone = at.Select((p, i) => hidden[i] && !open.Any(o => (o - p).sqrMagnitude < Strip * Strip)).ToArray();
                    var m = new Mesh { indexFormat = full.indexFormat, vertices = full.vertices, normals = full.normals, tangents = full.tangents, uv = full.uv, colors = full.colors, boneWeights = w, bindposes = full.bindposes, subMeshCount = full.subMeshCount };
                    int before = 0, after = 0;
                    for (int s = 0; s < full.subMeshCount; s++)
                    {
                        var t = full.GetTriangles(s); var keep = new List<int>(); for (int k = 0; k < t.Length; k += 3) if (!(gone[t[k]] && gone[t[k + 1]] && gone[t[k + 2]])) { keep.Add(t[k]); keep.Add(t[k + 1]); keep.Add(t[k + 2]); }
                        m.SetTriangles(keep, s); before += t.Length / 3; after += keep.Count / 3;
                    }
                    m.RecalculateBounds(); made.Add(Store(m, "Hero_Under_" + part)); report += $"{part}: {after} of {before} triangles left; ";
                }
            }
            finally { Physics.queriesHitBackfaces = back; UnityEngine.Object.DestroyImmediate(pose); }
            Wire(hero.GetComponent<OutfitView>(), ("clothes", body)); WireAll(hero.GetComponent<OutfitView>(), "under", made); return report;
        }

        static void CoatOffers(ShopCatalog c)
        {
            if (c.coats == null || c.coats.Length != CoatParts.Length) c.coats = new[] { new CoatInfo { name = "Raincoat", use = "Firm steps on wet roads", price = 600 }, new CoatInfo { name = "Winter Jacket", use = "Full jumps on cold days", price = 900 } };
            for (int i = 0; i < c.coats.Length; i++) c.coats[i].icon = Sprite("icon_" + CoatIcons[i]);
        }

        // ------------------------------------------------------------ police naka
        /// <summary>The chasing officer's model as a still figure: one hand up, STOP. Looks along -Z, towards the runner.</summary>
        static GameObject StopOfficer()
        {
            var go = UnityEngine.Object.Instantiate(ImportHuman(Police + "ND_Police.fbx")); go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); var p = new Poser { anim = go.GetComponent<Animator>() };
            p.right = Vector3.ProjectOnPlane(p.B(HumanBodyBones.RightUpperLeg).position - p.B(HumanBodyBones.LeftUpperLeg).position, Vector3.up).normalized; p.fwd = Vector3.Cross(p.right, Vector3.up);
            p.Leg(true, V(0.14f, -1f, 0.02f), V(0.04f, -1f, -0.04f), V(0.3f, -0.45f, 1f)); p.Leg(false, V(-0.14f, -1f, 0f), V(-0.04f, -1f, -0.04f), V(-0.3f, -0.45f, 1f));
            p.Arm(true, V(0.42f, 0.25f, 0.70f), V(0.05f, 0.95f, 0.35f)); p.Arm(false, V(-0.30f, -1f, 0.02f), V(-0.08f, -0.95f, 0.28f));
            p.Aim(HumanBodyBones.RightHand, HumanBodyBones.RightMiddleProximal, 0f, 1f, 0.05f);
            float foot = Mathf.Min(p.B(HumanBodyBones.LeftToes).position.y, p.B(HumanBodyBones.RightToes).position.y); var turn = Matrix4x4.Translate(new Vector3(0f, 0f, -0.85f)) * Matrix4x4.Rotate(Quaternion.FromToRotation(p.fwd, Vector3.back)) * Matrix4x4.Translate(Vector3.down * (foot - 0.03f));
            var mats = new List<Material>(); var parts = new List<CombineInstance>();
            foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var mesh = new Mesh(); r.BakeMesh(mesh, true);
                for (int s = 0; s < mesh.subMeshCount; s++) { mats.Add(AssetDatabase.LoadAssetAtPath<Material>(Police + r.sharedMaterials[s].name + ".mat")); parts.Add(new CombineInstance { mesh = mesh, subMeshIndex = s, transform = turn * r.transform.localToWorldMatrix }); }
            }
            var all = new Mesh { indexFormat = IndexFormat.UInt32 }; all.CombineMeshes(parts.ToArray(), false, true); all.RecalculateBounds(); MeshLodUtility.GenerateMeshLods(all); UnityEngine.Object.DestroyImmediate(go);      // full detail only close up
            var still = new GameObject("Officer", typeof(MeshFilter), typeof(MeshRenderer)); still.GetComponent<MeshFilter>().sharedMesh = Store(all, "Naka_Officer"); var mr = still.GetComponent<MeshRenderer>(); mr.sharedMaterials = mats.ToArray(); mr.lightProbeUsage = LightProbeUsage.Off; return still;
        }

        /// <summary>One shut lane of a naka, with or without the officer.</summary>
        static GameObject NakaLane(string name, Dictionary<string, MeshRenderer> kit, Dictionary<string, Material> mats, bool manned)
        {
            var mesh = Merge(kit, mats, new List<(string, float)> { (kit.Keys.First(), 0f) }, out var used); var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); go.GetComponent<MeshFilter>().sharedMesh = Store(mesh, "Obstacle_" + name);
            var mr = go.GetComponent<MeshRenderer>(); mr.sharedMaterials = used; mr.lightProbeUsage = LightProbeUsage.Off; mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            if (manned)
            {
                StopOfficer().transform.SetParent(go.transform, false);
            }
            var p = Fresh(go, "Obstacle_" + name); UnityEngine.Object.DestroyImmediate(go); return p;
        }

        // ------------------------------------------------------------ weather
        static Material Drops()
        {
            var m = Asset(Mats + "Rain.mat", () => new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")));
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Ui + "glow.png")); m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3000; m.SetOverrideTag("RenderType", "Transparent"); EditorUtility.SetDirty(m); return m;
        }

        static WeatherView BuildWeather(GameObject systems, RunnerMotor motor, GameFlow flow, Light sun, GameObject hero, out WeatherDirector director)
        {
            director = systems.AddComponent<WeatherDirector>(); Wire(director, ("motor", motor), ("flow", flow));
            var rain = Particles("Rain", motor.transform, new Vector3(0f, 9f, 5f), 0.62f, 19f, 0.022f, 0.038f, 1300f, new Color(0.84f, 0.89f, 0.95f, 0.6f), false, 900);
            rain.transform.localRotation = Quaternion.Euler(110f, 0f, 0f); var s = rain.shape; s.enabled = true; s.shapeType = ParticleSystemShapeType.Box; s.scale = new Vector3(15f, 20f, 0.5f);
            var rr = rain.GetComponent<ParticleSystemRenderer>(); rr.sharedMaterial = Drops(); rr.renderMode = ParticleSystemRenderMode.Stretch; rr.lengthScale = 1f; rr.velocityScale = 0.045f; rr.sortingOrder = 1;
            var ring = Particles("Splashes", motor.transform, new Vector3(0f, 0.03f, 9f), 0.28f, 0f, 0.10f, 0.24f, 260f, new Color(0.86f, 0.91f, 0.96f, 0.55f), false, 120); var m = ring.main; m.simulationSpace = ParticleSystemSimulationSpace.World;
            s = ring.shape; s.enabled = true; s.shapeType = ParticleSystemShapeType.Box; s.scale = new Vector3(8.6f, 0.01f, 24f); var grow = ring.sizeOverLifetime; grow.enabled = true; grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.35f, 1f, 1f)); rr = ring.GetComponent<ParticleSystemRenderer>(); rr.sharedMaterial = Drops(); rr.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            var head = hero.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Head); var breath = Particles("Breath", head, Vector3.zero, 0.75f, 0.42f, 0.05f, 0.15f, 5f, new Color(1f, 1f, 1f, 0.17f), false, 12); breath.GetComponent<ParticleSystemRenderer>().sharedMaterial = Drops();
            Vector3 right = Vector3.ProjectOnPlane(hero.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.RightUpperLeg).position - hero.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.LeftUpperLeg).position, Vector3.up).normalized, fwd = Vector3.Cross(right, Vector3.up);
            breath.transform.SetPositionAndRotation(head.position + fwd * 0.17f + Vector3.up * 0.005f, Quaternion.LookRotation(fwd - Vector3.up * 0.45f)); breath.transform.localScale = Vector3.one; m = breath.main; m.scalingMode = ParticleSystemScalingMode.Shape;

            var view = systems.AddComponent<WeatherView>(); Wire(view, ("director", director), ("flow", flow), ("motor", motor), ("sun", sun), ("rain", rain), ("splashes", ring), ("breath", breath));
            var looks = new[]
            {
                new WeatherView.Look { haze = Haze, reach = new Vector2(45f, 205f), sunColor = Sun, sun = 1.55f, shadow = 0.75f, ambient = Color.white },
                new WeatherView.Look { haze = Hex(0xE6CFA0), reach = new Vector2(30f, 170f), sunColor = Hex(0xFFDFA8), sun = 1.95f, shadow = 0.85f, ambient = new Color(1.08f, 1.03f, 0.92f) },
                new WeatherView.Look { haze = Hex(0x8B969E), reach = new Vector2(24f, 150f), sunColor = Hex(0xC9D6E2), sun = 0.42f, shadow = 0.35f, ambient = new Color(0.80f, 0.88f, 0.98f), overcast = 0.92f, wet = 1f },
                new WeatherView.Look { haze = Hex(0xCBD6DF), reach = new Vector2(12f, 118f), sunColor = Hex(0xE9EEF5), sun = 0.95f, shadow = 0.5f, ambient = new Color(0.90f, 0.98f, 1.10f), overcast = 0.75f },
            };
            var so = new SerializedObject(view); var list = so.FindProperty("looks"); list.arraySize = looks.Length;
            for (int i = 0; i < looks.Length; i++)
            {
                var e = list.GetArrayElementAtIndex(i); var l = looks[i]; e.FindPropertyRelative("haze").colorValue = l.haze; e.FindPropertyRelative("reach").vector2Value = l.reach; e.FindPropertyRelative("sunColor").colorValue = l.sunColor; e.FindPropertyRelative("sun").floatValue = l.sun;
                e.FindPropertyRelative("shadow").floatValue = l.shadow; e.FindPropertyRelative("ambient").colorValue = l.ambient; e.FindPropertyRelative("overcast").floatValue = l.overcast; e.FindPropertyRelative("wet").floatValue = l.wet;
            }
            so.ApplyModifiedPropertiesWithoutUndo(); return view;
        }
    }
}
