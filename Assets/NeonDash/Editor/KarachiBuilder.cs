using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using static NeonDash.EditorTools.NeonCityBuilder;

namespace NeonDash.EditorTools
{
    /// <summary>Builds the Karachi level from the Blender kit, the hero and the animation library: materials, people, street chunks,
    /// obstacles, HUD and the Karachi scene. Safe to run again; hand-tuned values in Data/ survive.</summary>
    public static class KarachiBuilder
    {
        const string Root = "Assets/NeonDash/", Art = Root + "Art/Karachi/", Tex = Art + "Textures/", Mats = Art + "Materials/", Hero = Root + "Art/Characters/Hero/",
            Anims = Root + "Art/Characters/Animations/", Out = Root + "Prefabs/Karachi/", Data = Root + "Data/";
        public const string ScenePath = Root + "Scenes/Karachi.unity";
        const float ChunkLength = 40f;

        static readonly Color Haze = Hex(0xD9CDB8), SkyBlue = Hex(0x6FA8D6), Sun = Hex(0xFFE7C2);
        static Color Hex(int v) => new Color32((byte)(v >> 16), (byte)(v >> 8), (byte)v, 255);

        [MenuItem("Neon Dash/Build Karachi")]
        public static string BuildAll()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return "cancelled";
            // Opened first: a scene change unloads unused assets, which would turn references held here into null.
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            foreach (var d in new[] { Mats, Out, Data, Root + "Scenes" }) Directory.CreateDirectory(d);
            var mats = Materials();
            var clips = Clips();
            var hero = BuildHero(clips);
            var people = new People(clips, mats["K_Paint"]);
            var city = LoadKit(Art + "ND_KarachiCity.fbx");
            var walkers = people.Walkers();
            var chunks = Layouts.Select((l, i) => BuildChunk(i, l, city, mats, people, walkers)).ToArray();
            var obstacles = BuildObstacles(LoadKit(Art + "ND_KarachiTraffic.fbx"), mats, people);
            people.Dispose();
            BuildScene(scene, chunks, hero, obstacles);
            AssetDatabase.SaveAssets();
            return $"built {chunks.Length} chunks, {obstacles.types.Length} obstacle types, {ScenePath}";
        }

        // ------------------------------------------------------------ materials
        static Dictionary<string, Material> Materials()
        {
            foreach (var n in new[] { "Road.jpg", "Paver.jpg", "Wall.jpg", "Stone.jpg", "KarachiAtlas.png" })
            {
                var imp = (TextureImporter)AssetImporter.GetAtPath(Tex + n); bool atlas = n[0] == 'K';
                if (imp.anisoLevel == 8 && imp.maxTextureSize == (atlas ? 2048 : 1024)) continue;
                imp.anisoLevel = 8; imp.maxTextureSize = atlas ? 2048 : 1024; imp.mipmapEnabled = true; imp.wrapMode = TextureWrapMode.Repeat;
                imp.textureCompression = atlas ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Compressed;
                imp.SaveAndReimport();
            }
            var d = new Dictionary<string, Material>();
            void M(string n, string map, float metresPerTile, float gain, float amount, float gloss = 0f, float glow = 0f)
            {
                var m = Asset(Mats + n + ".mat", () => new Material(Shader.Find("NeonDash/Street")));
                m.shader = Shader.Find("NeonDash/Street");
                if (map != null) m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + map) ?? throw new Exception("missing " + map));
                m.SetTextureScale("_BaseMap", Vector2.one / metresPerTile);
                m.SetFloat("_TexGain", gain); m.SetFloat("_TexAmount", amount); m.SetFloat("_Gloss", gloss); m.SetFloat("_Glow", glow);
                m.enableInstancing = true; EditorUtility.SetDirty(m); d[n] = m;
            }
            M("K_Road", "Road.jpg", 5f, 1.75f, 1f); M("K_Paver", "Paver.jpg", 3.4f, 2.1f, 0.9f); M("K_Wall", "Wall.jpg", 5f, 2.45f, 0.95f); M("K_Stone", "Stone.jpg", 2.4f, 2.9f, 1f);
            M("K_Paint", null, 1f, 1f, 0f); M("K_Gloss", null, 1f, 1f, 0f, 0.55f); M("K_Glass", null, 1f, 1f, 0f, 1f); M("K_Glow", null, 1f, 1f, 0f, 0f, 1.4f);
            M("K_Atlas", "KarachiAtlas.png", 1f, 1f, 1f, 0.12f);
            return d;
        }

        static Dictionary<string, MeshRenderer> LoadKit(string path)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var imp = (ModelImporter)AssetImporter.GetAtPath(path);
            if (!imp.isReadable || imp.importAnimation || imp.animationType != ModelImporterAnimationType.None)
            {
                imp.isReadable = true; imp.importAnimation = false; imp.animationType = ModelImporterAnimationType.None; imp.importCameras = imp.importLights = false;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentsInChildren<MeshRenderer>().ToDictionary(r => r.name);
        }

        // ------------------------------------------------------------ animation library (Quaternius UAL1, CC0)
        static readonly string[] Looping = { "Idle_Loop", "Idle_Talking_Loop", "Jog_Fwd_Loop", "Sprint_Loop", "Walk_Loop", "Sitting_Idle_Loop", "Sitting_Talking_Loop", "Driving_Loop", "Jump_Loop" };
        static readonly string[] Once = { "Death01" };

        static Dictionary<string, AnimationClip> Clips()
        {
            string path = Anims + "UAL1_Standard.fbx";
            var imp = (ModelImporter)AssetImporter.GetAtPath(path);
            if (imp.animationType != ModelImporterAnimationType.Human || imp.clipAnimations.Length != Looping.Length + Once.Length || imp.clipAnimations[0].rotationOffset != 180f)
            {
                imp.animationType = ModelImporterAnimationType.Human; imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                imp.materialImportMode = ModelImporterMaterialImportMode.None; imp.importAnimation = true;
                imp.SaveAndReimport();
                imp.clipAnimations = imp.defaultClipAnimations.Select(c => { c.name = c.takeName.Split('|').Last(); return c; }).Where(c => Looping.Contains(c.name) || Once.Contains(c.name)).Select(c =>
                {
                    c.loopTime = Looping.Contains(c.name);
                    // The motor moves the runner: every clip stays on the spot.
                    c.lockRootRotation = c.lockRootHeightY = c.lockRootPositionXZ = true;
                    c.keepOriginalOrientation = c.keepOriginalPositionY = c.keepOriginalPositionXZ = true;
                    c.rotationOffset = 180f;       // the library faces -Z
                    return c;
                }).ToArray();
                imp.SaveAndReimport();
            }
            var d = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__")).ToDictionary(c => c.name);
            foreach (var n in Looping.Concat(Once)) if (!d.ContainsKey(n)) throw new Exception("clip missing: " + n + " in " + string.Join(",", d.Keys));
            return d;
        }

        static AnimatorController Controller(string path, Action<AnimatorController> fill)
        {
            AssetDatabase.DeleteAsset(path);
            var c = AnimatorController.CreateAnimatorControllerAtPath(path);
            fill(c); EditorUtility.SetDirty(c); return c;
        }

        // ------------------------------------------------------------ hero
        static GameObject ImportHuman(string path)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var imp = (ModelImporter)AssetImporter.GetAtPath(path);
            if (imp.animationType != ModelImporterAnimationType.Human || !imp.isReadable)
            {
                imp.bakeAxisConversion = true; imp.isReadable = true; imp.importAnimation = false; imp.importCameras = imp.importLights = imp.importBlendShapes = false;
                imp.animationType = ModelImporterAnimationType.Human; imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        static Dictionary<string, Material> HeroMaterials()
        {
            Texture2D T(string n, bool normal = false, bool cut = false)
            {
                string p = Hero + "Textures/" + n + ".png"; var imp = (TextureImporter)AssetImporter.GetAtPath(p);
                var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (imp.textureType != type || imp.alphaIsTransparency != cut || imp.anisoLevel != 4)
                {
                    imp.textureType = type; imp.alphaIsTransparency = cut; imp.mipMapsPreserveCoverage = cut; imp.alphaTestReferenceValue = 0.4f; imp.anisoLevel = 4; imp.maxTextureSize = 1024;
                    imp.textureCompression = TextureImporterCompression.CompressedHQ; imp.SaveAndReimport();
                }
                return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            }
            var d = new Dictionary<string, Material>();
            void L(string n, string map, float smooth, string bump = null, float bumpScale = 1f, float cut = 0f, Color? tint = null, float tile = 1f, bool two = false)
            {
                var m = Asset(Hero + n + ".mat", () => new Material(Shader.Find("Universal Render Pipeline/Lit")));
                if (map != null) m.SetTexture("_BaseMap", T(map, false, cut > 0f));
                m.SetTextureScale("_BaseMap", Vector2.one * tile);
                m.SetColor("_BaseColor", tint ?? Color.white); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f);
                if (bump != null) { m.SetTexture("_BumpMap", T(bump, true)); m.SetFloat("_BumpScale", bumpScale); m.EnableKeyword("_NORMALMAP"); }
                if (cut > 0f) { m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", cut); m.EnableKeyword("_ALPHATEST_ON"); m.renderQueue = (int)RenderQueue.AlphaTest; }
                m.SetFloat("_Cull", cut > 0f || two ? 0f : 2f);
                EditorUtility.SetDirty(m); d[n] = m;
            }
            L("Hero_Skin", "Hero_Skin", 0.36f); L("Hero_Eyes", "Hero_Eyes", 0.85f); L("Hero_Shoes", "Hero_Shoes", 0.3f); L("Hero_Button", null, 0.6f, tint: new Color(0.85f, 0.84f, 0.8f));
            L("Hero_Brows", "Hero_Brows", 0.1f, cut: 0.35f); L("Hero_Lashes", "Hero_Lashes", 0.1f, cut: 0.35f); L("Hero_Hair", "Hero_Hair", 0.34f, "Hero_Hair_Normal", 1f, 0.4f);
            L("Hero_Cloth", "Cloth", 0.08f, "Cloth_Normal", 0.7f, tile: 2f, tint: new Color(0.93f, 0.93f, 0.92f), two: true); L("Hero_Trim", "Cloth", 0.12f, "Cloth_Normal", 0.35f, tile: 2f, tint: new Color(0.88f, 0.88f, 0.87f), two: true);
            return d;
        }

        static GameObject BuildHero(Dictionary<string, AnimationClip> clips)
        {
            var mats = HeroMaterials();
            var go = (GameObject)PrefabUtility.InstantiatePrefab(ImportHuman(Hero + "ND_Hero.fbx"));
            go.name = "Hero";
            foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                r.sharedMaterials = r.sharedMaterials.Select(m => mats.TryGetValue(m.name, out var x) ? x : throw new Exception($"no hero material '{m.name}'")).ToArray();
                r.updateWhenOffscreen = false; r.localBounds = new Bounds(r.localBounds.center, Vector3.one * 3f);
                bool small = r.name.Contains("Brows") || r.name.Contains("Lashes") || r.name.Contains("Eyes");
                r.shadowCastingMode = small ? ShadowCastingMode.Off : ShadowCastingMode.On;
            }
            var a = go.GetComponent<Animator>(); a.applyRootMotion = false; a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            a.runtimeAnimatorController = Controller(Hero + "Hero.controller", c =>
            {
                foreach (var p in new[] { "Pace", "Rate" }) c.AddParameter(new AnimatorControllerParameter { name = p, type = AnimatorControllerParameterType.Float, defaultFloat = p == "Pace" ? 0f : 1f });
                var sm = c.layers[0].stateMachine;
                sm.defaultState = State(sm, "Idle", clips["Idle_Loop"]);
                var run = c.CreateBlendTreeInController("Run", out var tree); tree.blendParameter = "Pace";
                tree.AddChild(clips["Jog_Fwd_Loop"], -0.6f); tree.AddChild(clips["Sprint_Loop"], 0.25f);
                run.speedParameterActive = true; run.speedParameter = "Rate";
                State(sm, "Jump", clips["Jump_Loop"]);
                State(sm, "Slide", SlideClip());
                State(sm, "Crash", clips["Death01"]).speed = 1.6f;
            });
            go.AddComponent<Kameez>(); go.AddComponent<HeroAnimator>();
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, Out + "Hero.prefab");
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        /// <summary>Own clip: he sits back into a street slide, right leg out in front, left leg folded, left hand trailing by the road. The library has only a dive roll.</summary>
        static AnimationClip SlideClip()
        {
            var go = UnityEngine.Object.Instantiate(ImportHuman(Hero + "ND_Hero.fbx")); go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var a = go.GetComponent<Animator>(); Transform B(HumanBodyBones b) => a.GetBoneTransform(b);
            using var handler = new HumanPoseHandler(a.avatar, go.transform); var pose = new HumanPose(); handler.GetHumanPose(ref pose);
            var face = Quaternion.Inverse(Quaternion.Euler(0f, pose.bodyRotation.eulerAngles.y, 0f));
            Vector3 right = Vector3.ProjectOnPlane(B(HumanBodyBones.RightUpperLeg).position - B(HumanBodyBones.LeftUpperLeg).position, Vector3.up).normalized, fwd = Vector3.Cross(right, Vector3.up);
            Vector3 D(float r, float u, float f) => (right * r + Vector3.up * u + fwd * f).normalized;
            void Aim(HumanBodyBones bone, HumanBodyBones child, Vector3 dir) { var t = B(bone); t.rotation = Quaternion.FromToRotation(B(child).position - t.position, dir) * t.rotation; }
            void Turn(HumanBodyBones bone, float degrees) { var t = B(bone); t.rotation = Quaternion.AngleAxis(degrees, right) * t.rotation; }     // + tips forward

            var clip = Asset(Out + "Hero_Slide.anim", () => new AnimationClip()); clip.ClearCurves(); clip.frameRate = 30f;
            var tracks = new Dictionary<string, List<Keyframe>>(); void Key(string name, float time, float value) { if (!tracks.TryGetValue(name, out var l)) tracks[name] = l = new List<Keyframe>(); l.Add(new Keyframe(time, value)); }
            var hips = B(HumanBodyBones.Hips); var rest = go.GetComponentsInChildren<Transform>().Select(t => (t, t.localPosition, t.localRotation)).ToArray();
            for (int i = 0; i <= 2; i++)
            {
                foreach (var (t, p, r) in rest) { t.localPosition = p; t.localRotation = r; }
                float s = i == 1 ? 1f : 0f;     // sinks a little in the middle, then back
                hips.position = new Vector3(hips.position.x, 0.25f - 0.02f * s, hips.position.z);
                Turn(HumanBodyBones.Hips, -38f - 4f * s); Turn(HumanBodyBones.Spine, 6f); Turn(HumanBodyBones.Chest, 8f); Turn(HumanBodyBones.Neck, 12f); Turn(HumanBodyBones.Head, 12f);
                Aim(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, D(0.10f, 0.10f, 1f)); Aim(HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, D(0.02f, -0.36f, 1f)); Aim(HumanBodyBones.RightFoot, HumanBodyBones.RightToes, D(0.1f, 0.75f, 0.7f));
                Aim(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, D(-0.42f, 0.42f, 0.8f)); Aim(HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, D(0.30f, -0.95f, -0.25f)); Aim(HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes, D(-0.1f, -0.25f, 1f));
                Aim(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, D(-0.62f, -0.55f, -0.55f)); Aim(HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, D(-0.35f, -0.85f, -0.10f));
                Aim(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, D(0.75f, -0.25f + 0.1f * s, 0.45f)); Aim(HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, D(0.15f, 0.45f, 0.9f));
                handler.GetHumanPose(ref pose);
                float time = i * 0.4f; Vector3 at = face * pose.bodyPosition; var q = face * pose.bodyRotation;
                Key("RootT.x", time, 0f); Key("RootT.y", time, at.y); Key("RootT.z", time, 0f);
                Key("RootQ.x", time, q.x); Key("RootQ.y", time, q.y); Key("RootQ.z", time, q.z); Key("RootQ.w", time, q.w);
                for (int m = 0; m < HumanTrait.MuscleCount; m++) { string n = HumanTrait.MuscleName[m]; if (!n.Contains("Thumb") && !n.Contains("Index") && !n.Contains("Middle") && !n.Contains("Ring") && !n.Contains("Little")) Key(n, time, pose.muscles[m]); }
            }
            foreach (var kv in tracks) AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), kv.Key), new AnimationCurve(kv.Value.ToArray()));
            var set = AnimationUtility.GetAnimationClipSettings(clip); set.loopTime = true; set.loopBlendOrientation = set.loopBlendPositionY = set.loopBlendPositionXZ = true; set.keepOriginalOrientation = set.keepOriginalPositionY = set.keepOriginalPositionXZ = true;
            AnimationUtility.SetAnimationClipSettings(clip, set); EditorUtility.SetDirty(clip); UnityEngine.Object.DestroyImmediate(go);
            return clip;
        }

        static AnimatorState State(AnimatorStateMachine sm, string name, Motion clip) { var s = sm.AddState(name); s.motion = clip; return s; }

        // ------------------------------------------------------------ people of the street
        /// <summary>Poses the light pedestrian with library clips: baked into the street when he stands still, animated when he walks.</summary>
        sealed class People : IDisposable
        {
            readonly Dictionary<string, AnimationClip> clips; readonly Material paint; readonly GameObject source; readonly GameObject bin = new GameObject("People (temporary)");
            static readonly int[] Clothes = { 0xF0EEE6, 0x9FB4C7, 0xB9A27C, 0x5C6B73, 0x7C8F6A, 0xE4DCC8, 0x3D4A5C, 0xA98F86, 0x6E8FB0, 0xD8D2C2 };
            int next;

            public People(Dictionary<string, AnimationClip> clips, Material paint) { this.clips = clips; this.paint = paint; source = ImportHuman(Hero + "ND_Npc.fbx"); }
            public void Dispose() => UnityEngine.Object.DestroyImmediate(bin);

            Color[] Dress(Mesh m)
            {
                Color cloth = Hex(Clothes[next++ % Clothes.Length]).linear;
                return m.colors.Select(c => c.r > 0.9f && c.g > 0.9f ? cloth : c).ToArray();
            }

            /// <summary>A frozen person as a mesh that can be merged into a chunk or a vehicle.</summary>
            public MeshRenderer Pose(string clip, float time, Vector3 at, float yaw, float scale = 1f)
            {
                var go = UnityEngine.Object.Instantiate(source, bin.transform);
                var anim = go.GetComponent<Animator>(); anim.applyRootMotion = false;
                AnimationMode.StartAnimationMode(); AnimationMode.BeginSampling();
                AnimationMode.SampleAnimationClip(go, clips[clip], time * clips[clip].length);
                AnimationMode.EndSampling();
                if (clip.StartsWith("Idle")) StandEasy(go, anim, next % 2 == 0 ? 0.1f : -0.08f);
                go.AddComponent<Kameez>().Snap();
                var skin = go.GetComponentInChildren<SkinnedMeshRenderer>();
                var mesh = new Mesh(); skin.BakeMesh(mesh, true);
                var toRoot = go.transform.worldToLocalMatrix * skin.transform.localToWorldMatrix;
                // Edit-mode sampling does not treat the root like the running Animator does, so the facing is measured on the baked mesh: everyone ends up looking along +Z.
                int rightLeg = Array.IndexOf(skin.bones, anim.GetBoneTransform(HumanBodyBones.RightUpperLeg)), leftLeg = Array.IndexOf(skin.bones, anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg));
                var baked = mesh.vertices; var weights = skin.sharedMesh.boneWeights;
                float Side(int bone) => Enumerable.Range(0, baked.Length).Where(k => weights[k].boneIndex0 == bone).Average(k => toRoot.MultiplyPoint3x4(baked[k]).x);
                float across = Side(rightLeg) - Side(leftLeg);
                if (across < 0f) toRoot = Matrix4x4.Rotate(Quaternion.Euler(0f, 180f, 0f)) * toRoot;
                mesh.vertices = mesh.vertices.Select(v => toRoot.MultiplyPoint3x4(v)).ToArray(); mesh.normals = mesh.normals.Select(n => toRoot.MultiplyVector(n).normalized).ToArray();
                mesh.colors = Dress(skin.sharedMesh); mesh.tangents = null; mesh.RecalculateBounds();
                AnimationMode.StopAnimationMode();
                UnityEngine.Object.DestroyImmediate(go);
                var r = new GameObject("Person", typeof(MeshFilter), typeof(MeshRenderer)); r.transform.SetParent(bin.transform, false);
                r.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f)); r.transform.localScale = Vector3.one * scale;
                r.GetComponent<MeshFilter>().sharedMesh = mesh; r.GetComponent<MeshRenderer>().sharedMaterial = paint;
                return r.GetComponent<MeshRenderer>();
            }

            /// <summary>The library's idle is a fighter's crouch. Shopkeepers stand on straight legs, feet together, arms kept from the clip.</summary>
            static void StandEasy(GameObject go, Animator anim, float shift)
            {
                using var h = new HumanPoseHandler(anim.avatar, go.transform); var p = new HumanPose(); h.GetHumanPose(ref p);
                for (int i = 0; i < p.muscles.Length; i++)
                {
                    string m = HumanTrait.MuscleName[i];
                    if (m.Contains("Upper Leg Front-Back")) p.muscles[i] = 0.58f + (m[0] == 'L' ? shift : -shift) * 0.5f;
                    else if (m.Contains("Upper Leg In-Out")) p.muscles[i] = -0.02f;
                    else if (m.Contains("Lower Leg Stretch")) p.muscles[i] = 0.95f;
                    else if (m.Contains("Leg Twist") || m.Contains("Foot")) p.muscles[i] = 0f;
                    else if (m.Contains("Spine") || m.Contains("Chest")) p.muscles[i] *= 0.3f;
                }
                p.bodyRotation = Quaternion.Euler(0f, p.bodyRotation.eulerAngles.y, 0f);
                h.SetHumanPose(ref p);
                float foot = Mathf.Min(anim.GetBoneTransform(HumanBodyBones.LeftFoot).position.y, anim.GetBoneTransform(HumanBodyBones.RightFoot).position.y);
                anim.GetBoneTransform(HumanBodyBones.Hips).position += Vector3.up * (0.09f - foot);
            }

            public GameObject[] Walkers()
            {
                var walk = Controller(Out + "Walker.controller", c => c.layers[0].stateMachine.defaultState = State(c.layers[0].stateMachine, "Walk", clips["Walk_Loop"]));
                return Enumerable.Range(0, 4).Select(i =>
                {
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(source); go.name = "Walker_" + i;
                    var skin = go.GetComponentInChildren<SkinnedMeshRenderer>();
                    var mesh = UnityEngine.Object.Instantiate(skin.sharedMesh); mesh.colors = Dress(mesh);
                    var stored = Store(mesh, go.name);
                    skin.sharedMesh = stored; skin.sharedMaterial = paint; skin.shadowCastingMode = ShadowCastingMode.Off; skin.quality = SkinQuality.Bone2;
                    var a = go.GetComponent<Animator>(); a.applyRootMotion = false; a.runtimeAnimatorController = walk; a.cullingMode = AnimatorCullingMode.CullCompletely;
                    go.AddComponent<Kameez>(); go.AddComponent<Walker>();
                    var p = Fresh(go, go.name); UnityEngine.Object.DestroyImmediate(go); return p;
                }).ToArray();
            }
        }

        // ------------------------------------------------------------ street
        /// <summary>One 40 m stretch. "Piece@z" entries come from the kit.</summary>
        static readonly string[][] Layouts =
        {
            new[] { "Street_A@0", "Empress_L@0", "B_Colonial_R@0", "B_Plaza_R@20", "Bunting@0", "Stall_R@9", "Bikes_R@27", "Stall_L@31" },
            new[] { "Street_B@0", "B_FlatsA_L@0", "B_FlatsB_L@10", "B_Plaza_L@20", "B_FlatsC_R@0", "B_Colonial_R@20", "Gantry@13", "Stall_L@8", "Bikes_L@16", "Dhaba_R@28" },
            new[] { "Street_A@0", "B_Colonial_L@0", "B_FlatsC_L@20", "B_FlatsA_R@0", "B_FlatsB_R@10", "B_Colonial_R@20", "Footbridge@30", "Dhaba_L@8", "Stall_R@14", "Bikes_R@7" },
            new[] { "Street_B@0", "B_Plaza_L@0", "B_FlatsB_L@20", "B_FlatsA_L@30", "B_FlatsC_R@0", "B_Plaza_R@20", "Bunting@0", "Dhaba_R@8", "Bikes_L@12", "Stall_L@28", "Stall_R@29" },
            new[] { "Street_A@0", "B_FlatsC_L@0", "B_Colonial_L@20", "B_Plaza_R@0", "B_FlatsB_R@20", "B_FlatsA_R@30", "Stall_L@9", "Bikes_R@12", "Stall_R@32", "Dhaba_L@29" },
            new[] { "Street_B@0", "B_FlatsB_L@0", "B_FlatsA_L@10", "B_Colonial_L@20", "B_Colonial_R@0", "B_FlatsC_R@20", "Bunting@0", "Bikes_L@14", "Stall_R@9", "Dhaba_R@28", "Stall_L@31" },
        };
        /// <summary>Behind the start, at the start, then Empress Market straight ahead: Saddar from the first second.</summary>
        static readonly int[] Opening = { 2, 3, 0, 1 };

        static GameObject BuildChunk(int index, string[] layout, Dictionary<string, MeshRenderer> kit, Dictionary<string, Material> mats, People people, GameObject[] walkers)
        {
            var parts = new Dictionary<string, MeshRenderer>(kit); var place = new List<(string, float)> { ("Poles", 0f) }; int n = 0;
            void Person(string clip, float x, float z, float yaw, float y = 0.16f)
            {
                string id = "person" + n++; parts[id] = people.Pose(clip, (n * 0.37f + index * 0.13f) % 1f, new Vector3(x, y, z), yaw, 0.95f + 0.08f * ((n * 7 + index) % 5) / 4f); place.Add((id, 0f));
            }
            foreach (var e in layout)
            {
                var s = e.Split('@'); float z = float.Parse(s[1]); place.Add((s[0], z));
                float side = s[0].EndsWith("_L") ? -1f : 1f, inwards = -side * 90f;
                if (s[0].StartsWith("Stall")) { Person("Idle_Talking_Loop", side * 6.75f, z, inwards); Person("Idle_Loop", side * 5.7f, z + 1.75f, 180f - side * 20f); }
                if (s[0].StartsWith("Dhaba")) { Person("Idle_Talking_Loop", side * 7.25f, z + 1f, inwards); Person("Sitting_Idle_Loop", side * 6.1f, z + 3.72f, 0f); Person("Sitting_Talking_Loop", side * 6.9f, z + 4.82f, 180f); }
                if (s[0].StartsWith("B_Colonial") || s[0].StartsWith("B_FlatsC")) { Person("Idle_Talking_Loop", side * 7.5f, z + 3.4f, 20f * side); Person("Idle_Talking_Loop", side * 7.55f, z + 4.3f, 180f + 15f * side); }
                if (s[0].StartsWith("B_Plaza")) Person("Idle_Loop", side * 7.6f, z + 11.5f, inwards);
            }
            var mesh = Merge(parts, mats, place, out var used);
            string name = $"Karachi_{index + 1:00}";
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.GetComponent<MeshFilter>().sharedMesh = Store(mesh, name);
            var mr = go.GetComponent<MeshRenderer>(); mr.sharedMaterials = used; mr.shadowCastingMode = ShadowCastingMode.Off; mr.lightProbeUsage = LightProbeUsage.Off; mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            for (int i = 0; i < 3; i++)
            {
                var w = (GameObject)PrefabUtility.InstantiatePrefab(walkers[(index + i) % walkers.Length], go.transform);
                float side = i % 2 == 0 ? 1f : -1f;
                w.transform.localPosition = new Vector3(side * 8.0f, 0.16f, 6f + i * 13f); w.transform.localRotation = Quaternion.Euler(0f, (index + i) % 2 == 0 ? 180f : 0f, 0f);
            }
            var prefab = Fresh(go, name);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        /// <summary>Same reason as in Store: a prefab already in memory would keep pointing at the mesh that was just replaced.</summary>
        static GameObject Fresh(GameObject go, string name) { string path = Out + name + ".prefab"; AssetDatabase.DeleteAsset(path); return PrefabUtility.SaveAsPrefabAsset(go, path); }

        static Mesh Store(Mesh mesh, string name)
        {
            // Replaced, not copied into: writing another vertex layout over a loaded mesh leaves its GPU buffers wrong.
            string path = Out + name + "_Mesh.asset"; AssetDatabase.DeleteAsset(path);
            mesh.name = name + "_Mesh"; AssetDatabase.CreateAsset(mesh, path); return mesh;
        }

        // ------------------------------------------------------------ obstacles
        static ObstacleSet BuildObstacles(Dictionary<string, MeshRenderer> kit, Dictionary<string, Material> mats, People people)
        {
            GameObject Make(string piece, params MeshRenderer[] riders)
            {
                var parts = new Dictionary<string, MeshRenderer>(kit); var place = new List<(string, float)> { (piece, 0f) };
                for (int i = 0; i < riders.Length; i++) { parts["rider" + i] = riders[i]; place.Add(("rider" + i, 0f)); }
                var mesh = Merge(parts, mats, place, out var used);
                var go = new GameObject(piece, typeof(MeshFilter), typeof(MeshRenderer));
                go.GetComponent<MeshFilter>().sharedMesh = Store(mesh, "Obstacle_" + piece);
                var mr = go.GetComponent<MeshRenderer>(); mr.sharedMaterials = used; mr.lightProbeUsage = LightProbeUsage.Off; mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                var p = Fresh(go, "Obstacle_" + piece); UnityEngine.Object.DestroyImmediate(go); return p;
            }
            MeshRenderer Driver(float x, float y, float z, float t = 0.2f) => people.Pose("Driving_Loop", t, new Vector3(x, y, z), 0f, 0.92f);
            var set = Asset(Data + "Obstacles_Karachi.asset", ScriptableObject.CreateInstance<ObstacleSet>);
            var rick = new[] { "RickshawBlue", "RickshawGreen", "RickshawYellow" }.Select((n, i) => Make(n, Driver(0f, 0.28f, 0.12f, 0.1f + 0.2f * i))).ToArray();
            ObstacleType T(string name, GameObject[] v, PassBy pass, Motions m, float halfWidth, float halfLength, float bottom, float top, float weight, float from) =>
                new ObstacleType { name = name, variants = v, pass = pass, motions = m, halfWidth = halfWidth, halfLength = halfLength, bottom = bottom, top = top, weight = weight, from = from };
            set.types = new[]
            {
                T("Rickshaw", rick, PassBy.Dodge, Motions.Oncoming | Motions.SameWay | Motions.Crossing, 0.68f, 1.4f, 0f, 1.95f, 4.5f, 0f),
                T("Minibus", new[] { Make("Minibus") }, PassBy.Dodge, Motions.Parked | Motions.Oncoming | Motions.SameWay, 1.08f, 3.1f, 0f, 2.6f, 1.2f, 250f),
                T("Parked motorbike", new[] { Make("Motorbike") }, PassBy.Jump, Motions.Parked, 0.38f, 0.9f, 0f, 1.05f, 1.2f, 60f),
                T("Delivery bike", new[] { Make("DeliveryBike", Driver(0f, 0.28f, -0.18f, 0.6f)) }, PassBy.Dodge, Motions.Oncoming | Motions.SameWay, 0.4f, 0.95f, 0f, 1.75f, 1.4f, 150f),
                T("Fruit cart", new[] { Make("FruitCart") }, PassBy.Dodge, Motions.Parked, 0.68f, 1.1f, 0f, 2.3f, 1.2f, 0f),
                T("Road work barrier", new[] { Make("Barrier") }, PassBy.Jump, Motions.Parked, 1.0f, 0.25f, 0f, 1.0f, 1.6f, 0f),
                T("Low scaffold", new[] { Make("Scaffold") }, PassBy.Slide, Motions.Parked, 1.1f, 0.35f, 1.1f, 2.7f, 1.8f, 90f),
                T("Water cans", new[] { Make("WaterCans") }, PassBy.Jump, Motions.Parked, 1.0f, 0.25f, 0f, 0.8f, 1.1f, 0f),
                T("Fruit crates", new[] { Make("Crates") }, PassBy.Jump, Motions.Parked, 1.05f, 0.32f, 0f, 0.65f, 1.1f, 120f),
            };
            EditorUtility.SetDirty(set);
            return set;
        }

        // ------------------------------------------------------------ scene
        static void BuildScene(UnityEngine.SceneManagement.Scene scene, GameObject[] chunks, GameObject heroPrefab, ObstacleSet obstacles)
        {
            var config = Asset(Data + "RunnerConfig.asset", ScriptableObject.CreateInstance<RunnerConfig>);
            var track = Asset(Data + "Track_Karachi.asset", ScriptableObject.CreateInstance<TrackSettings>);
            track.chunks = chunks; track.chunkLength = ChunkLength; track.chunksAhead = 5; track.opening = Opening; EditorUtility.SetDirty(track);

            PaintSky();
            var sky = Asset(Mats + "KarachiSky.mat", () => new Material(Shader.Find("Skybox/Panoramic"))); sky.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + "KarachiSky.png")); EditorUtility.SetDirty(sky);
            RenderSettings.skybox = sky; RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex(0xA9C3DC) * 0.95f; RenderSettings.ambientEquatorColor = Hex(0xC9B79C) * 0.8f; RenderSettings.ambientGroundColor = Hex(0x8C7A64) * 0.75f;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = Haze; RenderSettings.fogStartDistance = 45f; RenderSettings.fogEndDistance = 205f;

            var systems = new GameObject("Systems");
            var input = systems.AddComponent<RunnerInput>(); var flow = systems.AddComponent<GameFlow>(); Wire(flow, ("input", input));
            var player = new GameObject("Runner"); var motor = player.AddComponent<RunnerMotor>(); Wire(motor, ("config", config), ("input", input), ("flow", flow));
            var hero = (GameObject)PrefabUtility.InstantiatePrefab(heroPrefab, player.transform); Wire(hero.GetComponent<HeroAnimator>(), ("motor", motor), ("flow", flow));
            Wire(new GameObject("Track").AddComponent<TrackStreamer>(), ("settings", track), ("player", player.transform), ("flow", flow));
            Wire(new GameObject("Obstacles").AddComponent<ObstacleField>(), ("set", obstacles), ("runner", motor), ("flow", flow));

            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.color = Sun; sun.intensity = 1.55f; sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.75f;
            sun.transform.rotation = Quaternion.Euler(44f, 38f, 0f); RenderSettings.sun = sun;

            var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" }.GetComponent<Camera>();
            cam.nearClipPlane = 0.2f; cam.farClipPlane = 260f; cam.allowHDR = true;
            var extra = cam.GetUniversalAdditionalCameraData(); extra.renderPostProcessing = true; extra.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            var chase = cam.gameObject.AddComponent<RunnerCamera>(); Wire(chase, ("target", motor));
            var so = new SerializedObject(chase); so.FindProperty("offset").vector3Value = new Vector3(0f, 2.85f, -4.35f); so.ApplyModifiedPropertiesWithoutUndo();     // closer than the neon city: the hero is the star
            cam.transform.SetPositionAndRotation(new Vector3(0f, 3.15f, -5.2f), Quaternion.Euler(8.4f, 0f, 0f));

            var volume = new GameObject("Post").AddComponent<Volume>(); volume.isGlobal = true; volume.sharedProfile = Post();
            BuildHud(flow, motor);
            EditorSceneManager.SaveScene(scene, ScenePath);
            // Karachi is the game now; the neon city stays in the build as a second environment.
            EditorBuildSettings.scenes = new[] { ScenePath, NeonCityBuilder.ScenePath }.Where(File.Exists).Select(p => new EditorBuildSettingsScene(p, true)).ToArray();
            Pipeline();
            foreach (var path in new[] { "Assets/Settings/PC_RPAsset.asset", "Assets/Settings/Mobile_RPAsset.asset" })
            {
                var a = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path); a.shadowDistance = 42f; a.supportsCameraDepthTexture = a.supportsCameraOpaqueTexture = false;     // nothing here reads them
                var s = new SerializedObject(a); s.FindProperty("m_SoftShadowQuality").intValue = path.Contains("Mobile") ? 1 : 2; s.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(a);
            }
        }

        static VolumeProfile Post()
        {
            var p = Asset(Data + "Post_Karachi.asset", ScriptableObject.CreateInstance<VolumeProfile>);
            T Get<T>() where T : VolumeComponent { if (p.TryGet(out T c)) return c; c = p.Add<T>(true); c.name = typeof(T).Name; AssetDatabase.AddObjectToAsset(c, p); return c; }
            Get<Tonemapping>().mode.Override(TonemappingMode.Neutral);
            var b = Get<Bloom>(); b.intensity.Override(0.25f); b.threshold.Override(1.1f); b.scatter.Override(0.55f); b.downscale.Override(BloomDownscaleMode.Quarter); b.maxIterations.Override(4);
            Get<Vignette>().intensity.Override(0.16f);
            var g = Get<ColorAdjustments>(); g.saturation.Override(12f); g.contrast.Override(10f); g.postExposure.Override(0.1f);
            Get<WhiteBalance>().temperature.Override(8f);
            EditorUtility.SetDirty(p); return p;
        }

        /// <summary>Hazy Karachi afternoon: pale blue over warm dust, thin cloud, and a far line of flats and minarets.</summary>
        static void PaintSky()
        {
            const int W = 2048, H = 1024; string path = Tex + "KarachiSky.png";
            if (!File.Exists(path))
            {
                var px = new Color[W * H];
                for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
                {
                    float e = (y / (float)H - 0.5f) * 180f;
                    Color c = e <= 0f ? Haze : Color.Lerp(Haze, Color.Lerp(Hex(0xA9CBE3), SkyBlue, Mathf.Clamp01((e - 22f) / 50f)), Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((e - 2f) / 24f)));
                    float cloud = Tiled(x, y * 3 % W, W, 8) * 0.5f + Tiled(x, y * 3 % W, W, 24) * 0.3f + Tiled(x, y * 3 % W, W, 64) * 0.2f;
                    c = Color.Lerp(c, Hex(0xF7F3EA), Mathf.Clamp01((cloud - 0.52f) * 3.2f) * Mathf.Clamp01((e - 8f) / 14f) * 0.75f);
                    int id = x / 26; float top = 3f + 6.5f * Mathf.Pow(Hash(id, 0, 91), 1.6f);
                    if (id % 23 == 7) top = Mathf.Abs(x % 26 - 13) < 3 ? 14f : 3f;         // minaret
                    if (e > 0f && e < top && x % 26 > 1) { c = Color.Lerp(Haze, Hex(0x9C98A0), 0.34f); if (x % 6 < 2 && y % 5 < 2) c = Color.Lerp(c, Hex(0x77747F), 0.3f); }
                    c.a = 1f; px[y * W + x] = c;
                }
                var t = new Texture2D(W, H, TextureFormat.RGB24, false); t.SetPixels(px); File.WriteAllBytes(path, t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(path);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path); imp.mipmapEnabled = false; imp.wrapMode = TextureWrapMode.Repeat; imp.wrapModeV = TextureWrapMode.Clamp; imp.textureCompression = TextureImporterCompression.CompressedHQ; imp.SaveAndReimport();
            }
        }

        // ------------------------------------------------------------ HUD
        static void BuildHud(GameFlow flow, RunnerMotor motor)
        {
            var root = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var sc = root.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1080, 1080); sc.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var hud = root.AddComponent<RunHud>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); var round = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            Color ink = Hex(0x10231A), green = Hex(0x0F6B3F), gold = Hex(0xFFD23A);

            RectTransform Rect(string n, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
            {
                var r = new GameObject(n, typeof(RectTransform)).GetComponent<RectTransform>(); r.SetParent(parent, false);
                r.anchorMin = r.anchorMax = r.pivot = anchor; r.anchoredPosition = pos; r.sizeDelta = size; return r;
            }
            Image Box(string n, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color c, float corner = 0.35f)
            {
                var i = Rect(n, parent, anchor, pos, size).gameObject.AddComponent<Image>(); i.sprite = round; i.type = Image.Type.Sliced; i.pixelsPerUnitMultiplier = corner; i.color = c; return i;
            }
            Text Label(string n, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, string text, int px, Color c, TextAnchor align = TextAnchor.MiddleCenter)
            {
                var t = Rect(n, parent, anchor, pos, size).gameObject.AddComponent<Text>(); t.font = font; t.fontStyle = FontStyle.Bold; t.fontSize = px; t.color = c; t.alignment = align; t.text = text; t.raycastTarget = false;
                t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; return t;
            }
            Button Press(string n, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, string text, int px, Color back, Color fore, UnityEngine.Events.UnityAction act)
            {
                var b = Box(n, parent, anchor, pos, size, back).gameObject.AddComponent<Button>(); b.navigation = new Navigation { mode = Navigation.Mode.None };
                Label("Text", b.transform, Vector2.one * 0.5f, Vector2.zero, size, text, px, fore); UnityEventTools.AddPersistentListener(b.onClick, act); return b;
            }
            Vector2 tl = new Vector2(0, 1), tr = Vector2.one, mid = Vector2.one * 0.5f, low = new Vector2(0.5f, 0f);
            var plate = Box("Distance", root.transform, tl, new Vector2(28, -28), new Vector2(290, 116), new Color(ink.r, ink.g, ink.b, 0.78f));
            var distance = Label("Metres", plate.transform, new Vector2(0.5f, 1f), new Vector2(0, -8), new Vector2(270, 66), "0 m", 54, Color.white);
            var best = Label("Best", plate.transform, low, new Vector2(0, 10), new Vector2(270, 32), "BEST  0 m", 24, gold);
            var pause = Press("Pause", root.transform, tr, new Vector2(-28, -28), new Vector2(96, 96), "", 40, new Color(ink.r, ink.g, ink.b, 0.78f), Color.white, hud.Pause);
            for (int i = -1; i <= 1; i += 2) { var bar = Rect("Bar", pause.transform, mid, new Vector2(i * 13, 0), new Vector2(13, 42)).gameObject.AddComponent<Image>(); bar.raycastTarget = false; }

            var hint = Box("Hint", root.transform, low, new Vector2(0, 60), new Vector2(860, 150), new Color(ink.r, ink.g, ink.b, 0.78f));
            Label("Title", hint.transform, new Vector2(0.5f, 1f), new Vector2(0, -12), new Vector2(840, 60), "NEON DASH: KARACHI RUN", 46, gold);
            Label("Keys", hint.transform, low, new Vector2(0, 18), new Vector2(840, 44), "Swipe, or  A / D  lanes    SPACE  jump    S  slide", 28, Color.white);

            var panel = Rect("Panel", root.transform, mid, Vector2.zero, Vector2.zero); panel.anchorMin = Vector2.zero; panel.anchorMax = Vector2.one;
            panel.gameObject.AddComponent<Image>().color = new Color(0.03f, 0.08f, 0.06f, 0.55f);
            var card = Box("Card", panel, mid, Vector2.zero, new Vector2(640, 620), Hex(0xFBF6E9), 0.25f);
            var band = Box("Band", card.transform, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(640, 130), green, 0.25f);
            var title = Label("Title", band.transform, mid, Vector2.zero, new Vector2(600, 100), "GAME OVER", 62, Color.white);
            var result = Label("Result", card.transform, new Vector2(0.5f, 1f), new Vector2(0, -160), new Vector2(600, 110), "0 m", 96, ink);
            var resultBest = Label("Best", card.transform, new Vector2(0.5f, 1f), new Vector2(0, -275), new Vector2(600, 44), "BEST  0 m", 34, Hex(0x8A5A00));
            Press("Restart", card.transform, low, new Vector2(0, 60), new Vector2(480, 110), "RUN AGAIN", 46, Hex(0xE23A2E), Color.white, hud.Restart);
            var resume = Press("Resume", card.transform, low, new Vector2(0, 190), new Vector2(480, 100), "RESUME", 42, green, Color.white, hud.Pause);
            Wire(hud, ("flow", flow), ("runner", motor), ("distance", distance), ("best", best), ("title", title), ("result", result), ("resultBest", resultBest), ("panel", panel.gameObject), ("card", card.rectTransform), ("resumeButton", resume.gameObject), ("hint", hint.gameObject));
            panel.gameObject.SetActive(false);
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }
    }
}
