using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;
using static NeonDash.EditorTools.NeonCityBuilder;

namespace NeonDash.EditorTools
{
    // The police officer who chases the hero (model and textures: Blender/karachi_police.py) and the scene in which every run begins.
    public static partial class KarachiBuilder
    {
        const string Police = "Assets/NeonDash/Art/Characters/Police/";

        static Material PoliceMaterial(string name, bool bump, float smooth, bool two = false)
        {
            Texture2D T(string n, bool normal, int size)
            {
                string p = Police + "Textures/" + n + ".png"; var imp = AssetImporter.GetAtPath(p) as TextureImporter ?? throw new Exception("missing " + p); var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (imp.textureType != type || imp.maxTextureSize != size || imp.anisoLevel != 4)
                {
                    imp.textureType = type; imp.sRGBTexture = !normal; imp.anisoLevel = 4; imp.maxTextureSize = size; imp.textureCompression = TextureImporterCompression.CompressedHQ; imp.mipmapEnabled = n != "Police_Gear"; imp.filterMode = n == "Police_Gear" ? FilterMode.Point : FilterMode.Trilinear;
                    imp.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = size > 1024, maxTextureSize = 1024, format = TextureImporterFormat.ASTC_6x6 }); imp.SaveAndReimport();
                }
                return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            }
            var m = Asset(Police + name + ".mat", () => new Material(Shader.Find("Universal Render Pipeline/Lit")));
            m.SetTexture("_BaseMap", T(name, false, bump ? 2048 : name == "Police_Gear" ? 128 : 1024)); m.SetColor("_BaseColor", Color.white); m.SetFloat("_Metallic", 0f); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Cull", two ? 0f : 2f);
            m.SetFloat("_SmoothnessTextureChannel", 1f); m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");          // the gloss of cloth, leather and metal is painted in the alpha
            if (bump) { m.SetTexture("_BumpMap", T(name + "_Normal", true, 2048)); m.SetFloat("_BumpScale", 1f); m.EnableKeyword("_NORMALMAP"); }
            if (name == "Police_Skin")      // the same soft-lit skin as the hero's: Blender/hero_cloth.py paints the three pictures
            {
                m.shader = Shader.Find("NeonDash/HeroSkin"); m.renderQueue = -1; m.shaderKeywords = Array.Empty<string>();
                m.SetTexture("_BaseMap", T("Police_Face", false, 2048)); m.SetTexture("_BumpMap", T("Police_Face_Normal", true, 2048)); m.SetFloat("_BumpScale", 1.2f);
                var mask = (TextureImporter)AssetImporter.GetAtPath(Police + "Textures/Police_Face_Mask.png"); if (mask.sRGBTexture) { mask.sRGBTexture = false; mask.maxTextureSize = 1024; mask.SaveAndReimport(); }
                m.SetTexture("_MaskMap", AssetDatabase.LoadAssetAtPath<Texture2D>(mask.assetPath));
            }
            EditorUtility.SetDirty(m); return m;
        }

        /// <summary>Bent over the hero, one hand on him, the baton arm out for balance.</summary>
        static AnimationClip LiftClip() => PoseClip("Police_Lift", 1.6f, (p, s) =>
        {
            p.Hips(0.80f - 0.012f * s);
            p.Turn(HumanBodyBones.Hips, 24f); p.Turn(HumanBodyBones.Spine, 16f + 2f * s); p.Turn(HumanBodyBones.Chest, 14f); p.Turn(HumanBodyBones.Neck, -8f); p.Turn(HumanBodyBones.Head, -6f - 2f * s);
            p.Leg(true, V(0.16f, -0.80f, 0.58f), V(0.06f, -1f, -0.22f), V(0.2f, -0.45f, 1f)); p.Leg(false, V(-0.16f, -0.95f, -0.10f), V(-0.10f, -0.85f, -0.52f), V(-0.2f, -0.55f, 1f));
            p.Arm(true, V(-0.12f, -0.90f, 0.42f), V(-0.12f, -0.80f, 0.60f + 0.04f * s)); p.Arm(false, V(-0.75f, -0.60f, -0.30f), V(-0.35f, -0.70f, 0.55f));
        });

        /// <summary>His own jump, played by how far he is through it: a short heavy hop with the knees pulled up and the arms thrown out.</summary>
        static AnimationClip HopClip() => PoseClip("Police_Hop", 1f, (p, s) =>
        {
            float L(float a, float b) => Mathf.Lerp(a, b, s);
            p.Hips(L(0.90f, 0.97f)); p.Turn(HumanBodyBones.Hips, L(14f, 10f)); p.Turn(HumanBodyBones.Spine, L(8f, 14f)); p.Turn(HumanBodyBones.Neck, -8f);
            p.Leg(true, V(0.12f, L(-0.75f, -0.30f), L(0.60f, 0.90f)), V(0.05f, -1f, L(-0.20f, -0.45f)), V(0.1f, -0.35f, 1f)); p.Leg(false, V(-0.14f, L(-0.95f, -0.55f), L(-0.35f, 0.70f)), V(-0.06f, L(-0.80f, -0.75f), L(-0.65f, -0.70f)), V(-0.1f, -0.6f, 0.8f));
            p.Arm(true, V(0.80f, L(-0.75f, 0.10f), L(-0.25f, 0.15f)), V(0.35f, L(-0.40f, 0.85f), 0.45f)); p.Arm(false, V(-0.80f, L(-0.75f, 0.15f), L(0.25f, 0.10f)), V(-0.30f, L(-0.30f, 0.90f), 0.40f));
        });

        /// <summary>Right arm round the legs of the man on his shoulder. Only the arm is used.</summary>
        static AnimationClip CarryClip() => PoseClip("Police_Carry", 1.4f, (p, s) => p.Arm(true, V(0.30f, -0.62f, 0.72f), V(-0.42f, 0.42f + 0.03f * s, 0.62f)));

        /// <summary>The hero over a shoulder: folded at the hips, his chest hangs down in front of him, legs down behind, arms loose.</summary>
        static AnimationClip HangClip() => PoseClip("Hero_Hang", 1.1f, (p, s) =>
        {
            p.Turn(HumanBodyBones.Hips, 78f); p.Turn(HumanBodyBones.Spine, 30f); p.Turn(HumanBodyBones.Chest, 28f); p.Turn(HumanBodyBones.Neck, 12f); p.Turn(HumanBodyBones.Head, 6f + 4f * s);
            p.Leg(true, V(0.10f, -0.86f, -0.44f), V(0.05f, -1f, -0.10f + 0.05f * s), V(0.1f, -1f, 0.2f)); p.Leg(false, V(-0.10f, -0.88f, -0.42f), V(-0.04f, -1f, -0.02f - 0.05f * s), V(-0.1f, -1f, 0.25f));
            p.Arm(true, V(0.22f, -1f, 0.10f + 0.05f * s), V(0.06f, -1f, 0.12f + 0.06f * s)); p.Arm(false, V(-0.22f, -1f, 0.14f - 0.05f * s), V(-0.06f, -1f, 0.10f - 0.06f * s));
        });

        /// <summary>Spraying on the bus: one arm up and moving, the other hand on the knee side for balance.</summary>
        static AnimationClip PaintClip() => PoseClip("Hero_Paint", 1.3f, (p, s) =>
        {
            p.Hips(p.B(HumanBodyBones.Hips).position.y - 0.03f - 0.015f * s); p.Turn(HumanBodyBones.Spine, 3f + 2f * s); p.Turn(HumanBodyBones.Head, -3f + 6f * s);
            p.Leg(true, V(0.12f, -1f, 0.14f), V(0.04f, -1f, -0.12f), V(0.25f, -0.45f, 1f)); p.Leg(false, V(-0.16f, -1f, -0.06f), V(-0.08f, -1f, -0.12f), V(-0.3f, -0.45f, 1f));
            p.Arm(true, V(0.30f - 0.40f * s, -0.12f - 0.22f * s, 0.85f), V(0.10f - 0.30f * s, 0.30f - 0.25f * s, 0.90f)); p.Arm(false, V(-0.30f, -1f, 0.05f), V(0.02f, -0.75f, 0.62f));
        }, true);

        static Material Plain(string name, Color color, float smooth) { var m = Asset(Mats + name + ".mat", () => new Material(Shader.Find("Universal Render Pipeline/Lit"))); m.SetColor("_BaseColor", color); m.SetFloat("_Smoothness", smooth); EditorUtility.SetDirty(m); return m; }

        static void SprayCan(GameObject hero, Animator a)
        {
            Transform hand = a.GetBoneTransform(HumanBodyBones.RightHand), finger = a.GetBoneTransform(HumanBodyBones.RightMiddleProximal); Vector3 reach = (finger.position - hand.position).normalized;
            var can = new GameObject("SprayCan").transform; can.position = finger.position + Vector3.down * 0.045f; can.rotation = Quaternion.LookRotation(reach, Vector3.Cross(reach, Vector3.Cross(Vector3.up, reach)).normalized);
            void Piece(Vector3 at, float wide, float high, Material m) { var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder); UnityEngine.Object.DestroyImmediate(g.GetComponent<Collider>()); g.transform.SetParent(can, false); g.transform.localPosition = at; g.transform.localScale = new Vector3(wide, high * 0.5f, wide); g.GetComponent<MeshRenderer>().sharedMaterial = m; }
            // held across the palm: the can stands along the thumb's side
            Piece(Vector3.zero, 0.062f, 0.15f, Plain("SprayCan", Hex(0xE5277F), 0.6f)); Piece(new Vector3(0f, 0.083f, 0f), 0.045f, 0.03f, Plain("SprayCap", Hex(0xF2F2EE), 0.4f));
            can.SetParent(hand, true);
            var mist = Particles("SprayMist", can, new Vector3(0f, 0.09f, 0.03f), 0.28f, 1.7f, 0.05f, 0.16f, 45f, new Color(1f, 0.45f, 0.2f, 0.5f), false, 40);
            Wire(hero.GetComponent<HeroAnimator>(), ("can", can.gameObject), ("mist", mist));
        }

        /// <summary>The parked bus that the hero has just painted.</summary>
        static void BuildStart(RunnerMotor motor)
        {
            var root = new GameObject("StartScene"); var things = new GameObject("Things"); things.transform.SetParent(root.transform, false);
            StartThings(things.transform); Wire(root.AddComponent<StartScene>(), ("motor", motor), ("things", things));
        }

        /// <summary>Also called when only the traffic is rebuilt: the scene's bus belongs to the old prefab then, has lost its place and would stand in front of the camera.</summary>
        static void StartThings(Transform things)
        {
            while (things.childCount > 0) UnityEngine.Object.DestroyImmediate(things.GetChild(0).gameObject);
            var bus = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Out + "Obstacle_Minibus.prefab"), things); bus.transform.localPosition = new Vector3(-2.5f, 0f, -2.6f);
            float wall = -2.5f + 1.105f;                   // its side, just outside the beading (the mirrors stand out further)
            string path = Tex + "StreetTag.png"; AssetDatabase.ImportAsset(path); var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            if (!imp.alphaIsTransparency || imp.maxTextureSize != 1024) { imp.alphaIsTransparency = true; imp.maxTextureSize = 1024; imp.wrapMode = TextureWrapMode.Clamp; imp.mipMapsPreserveCoverage = true; imp.alphaTestReferenceValue = 0.4f; imp.SaveAndReimport(); }
            var paint = Plain("StreetTag", Color.white, 0.25f); paint.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(path)); paint.SetFloat("_AlphaClip", 1f); paint.SetFloat("_Cutoff", 0.4f); paint.EnableKeyword("_ALPHATEST_ON"); paint.renderQueue = (int)RenderQueue.AlphaTest;
            var tag = GameObject.CreatePrimitive(PrimitiveType.Quad); tag.name = "Tag"; UnityEngine.Object.DestroyImmediate(tag.GetComponent<Collider>()); tag.transform.SetParent(things, false);
            tag.transform.localPosition = new Vector3(wall + 0.012f, 0.93f, -3.15f); tag.transform.localRotation = Quaternion.Euler(0f, -90f, 0f); tag.transform.localScale = new Vector3(2.05f, 0.82f, 1f); tag.GetComponent<MeshRenderer>().sharedMaterial = paint; tag.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        static GameObject BuildPolice(Dictionary<string, AnimationClip> clips)
        {
            var mats = new[] { PoliceMaterial("Police_Cloth", true, 1f, true), PoliceMaterial("Police_Skin", false, 1f), PoliceMaterial("Police_Gear", false, 1f), PoliceMaterial("Police_Eyes", false, 0.8f) }.ToDictionary(m => m.name);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(ImportHuman(Police + "ND_Police.fbx")); go.name = "Police";
            foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                r.sharedMaterials = r.sharedMaterials.Select(m => mats.TryGetValue(m.name, out var x) ? x : throw new Exception($"no police material '{m.name}'")).ToArray();
                r.updateWhenOffscreen = false; r.localBounds = new Bounds(r.localBounds.center, Vector3.one * 3f); r.shadowCastingMode = r.name.Contains("Eyes") ? ShadowCastingMode.Off : ShadowCastingMode.On;
                if (r.name.Contains("Body") && r.sharedMesh.lodCount > 1) r.forceMeshLod = 1;
            }
            var a = go.GetComponent<Animator>(); a.applyRootMotion = false; a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            a.runtimeAnimatorController = Controller(Police + "Police.controller", c =>
            {
                foreach (var p in new[] { "Rate", "Air" }) c.AddParameter(new AnimatorControllerParameter { name = p, type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
                var sm = c.layers[0].stateMachine;
                var run = State(sm, "Run", clips["Sprint_Loop"]); run.speedParameterActive = true; run.speedParameter = "Rate"; sm.defaultState = run;
                var hop = State(sm, "Hop", HopClip()); hop.timeParameterActive = true; hop.timeParameter = "Air";
                State(sm, "Duck", clips["Crouch_Fwd_Loop"]).speed = 2.4f; State(sm, "Lift", LiftClip()); State(sm, "Hold", clips["Idle_Loop"]); State(sm, "Walk", clips["Walk_Loop"]).speed = 1.15f;
                // while he carries the hero, one arm holds him whatever the rest of the body does
                var mask = Asset(Police + "RightArm.mask", () => new AvatarMask()); foreach (AvatarMaskBodyPart part in Enum.GetValues(typeof(AvatarMaskBodyPart))) if (part != AvatarMaskBodyPart.LastBodyPart) mask.SetHumanoidBodyPartActive(part, part == AvatarMaskBodyPart.RightArm); EditorUtility.SetDirty(mask);
                var arm = new AnimatorStateMachine { name = "Carry", hideFlags = HideFlags.HideInHierarchy }; AssetDatabase.AddObjectToAsset(arm, c); arm.defaultState = State(arm, "Carry", CarryClip());
                c.AddLayer(new AnimatorControllerLayer { name = "Carry", stateMachine = arm, avatarMask = mask, defaultWeight = 0f });
            });
            go.AddComponent<PoliceChaser>();
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, Out + "Police.prefab"); UnityEngine.Object.DestroyImmediate(go); return prefab;
        }
    }
}
