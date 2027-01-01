using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static NeonDash.EditorTools.NeonCityBuilder;

namespace NeonDash.EditorTools
{
    /// <summary>Builds the Karachi level from the Blender kit, the hero and the animation library: materials, people, street chunks,
    /// obstacles, HUD and the Karachi scene. Safe to run again; hand-tuned values in Data/ survive.</summary>
    public static partial class KarachiBuilder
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
            var catalog = Catalog();
            var pickupKit = LoadKit(Art + "ND_Pickups.fbx");
            var clean = new Dictionary<string, Material>(mats) { ["K_Gloss"] = mats["K_Coin"], ["K_Paint"] = mats["K_Cloth"] }; var things = PowerUps.ToDictionary(n => n, n => Thing(n, pickupKit, clean));
            var hero = BuildHero(clips, things, catalog); var police = BuildPolice(clips);
            var people = new People(clips, mats);
            var city = LoadKit(Art + "ND_KarachiCity.fbx");
            var walkers = people.Walkers(); Actors(mats);
            var chunks = Layouts.Select((l, i) => BuildChunk(i, l, city, mats, people, walkers)).ToArray();
            var obstacles = BuildObstacles(LoadKit(Art + "ND_KarachiTraffic.fbx"), mats, people);
            people.Dispose();
            BuildScene(scene, chunks, hero, police, obstacles, things, catalog, mats);
            AssetDatabase.SaveAssets();
            return $"built {chunks.Length} chunks, {obstacles.types.Length} obstacle types, {ScenePath}";
        }

        /// <summary>Only the hero, then the scene.</summary>
        public static string BuildHeroOnly() { RebuildHero(); return BuildSceneOnly(); }
        public static string RebuildHero() { Materials(); BuildHero(Clips(), PowerUps.ToDictionary(n => n, n => AssetDatabase.LoadAssetAtPath<GameObject>(Out + "Pickup_" + n + ".prefab")), Catalog()); AssetDatabase.SaveAssets(); return "hero built"; }

        /// <summary>Only the scene, from the prefabs that are there: for work on screens, weather, sound and dialogue.</summary>
        [MenuItem("Neon Dash/Build Karachi Scene Only")]
        public static string BuildSceneOnly()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return "cancelled";
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); GameObject P(string n) => AssetDatabase.LoadAssetAtPath<GameObject>(Out + n + ".prefab") ?? throw new Exception(n + " is missing: build everything once");
            var mats = Materials(); var catalog = Catalog();
            BuildScene(scene, Layouts.Select((_, i) => P($"Karachi_{i + 1:00}")).ToArray(), P("Hero"), P("Police"), AssetDatabase.LoadAssetAtPath<ObstacleSet>(Data + "Obstacles_Karachi.asset"), PowerUps.ToDictionary(n => n, n => P("Pickup_" + n)), catalog, mats);
            AssetDatabase.SaveAssets(); return "built " + ScenePath;
        }

        /// <summary>Only the street pieces, for work on the shops and buildings: much faster than the whole level.</summary>
        [MenuItem("Neon Dash/Build Karachi Street and Traffic Only")]
        public static string BuildStreet()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return "cancelled";
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var mats = Materials(); var people = new People(Clips(), mats); var city = LoadKit(Art + "ND_KarachiCity.fbx"); var walkers = people.Walkers(); Actors(mats);
            var chunks = Layouts.Select((l, i) => BuildChunk(i, l, city, mats, people, walkers)).ToArray();
            BuildObstacles(LoadKit(Art + "ND_KarachiTraffic.fbx"), mats, people); people.Dispose();
            var track = AssetDatabase.LoadAssetAtPath<TrackSettings>(Data + "Track_Karachi.asset"); track.chunks = chunks; EditorUtility.SetDirty(track); AssetDatabase.SaveAssets();
            var scene = EditorSceneManager.OpenScene(ScenePath);
            StartThings(UnityEngine.Object.FindAnyObjectByType<StartScene>().transform.Find("Things")); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            return $"built {chunks.Length} chunks";
        }

        // ------------------------------------------------------------ materials
        static Dictionary<string, Material> Materials()
        {
            foreach (var n in new[] { "Road.jpg", "Paver.jpg", "Wall.jpg", "Stone.jpg", "KarachiAtlas.png", "Naka.png" })
            {
                var imp = (TextureImporter)AssetImporter.GetAtPath(Tex + n); bool atlas = n[0] == 'K';
                if (imp.anisoLevel == 8 && imp.maxTextureSize == (atlas ? 2048 : 1024)) continue;
                imp.anisoLevel = 8; imp.maxTextureSize = atlas ? 2048 : 1024; imp.mipmapEnabled = true; imp.wrapMode = TextureWrapMode.Repeat;
                imp.textureCompression = atlas ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Compressed;
                imp.SaveAndReimport();
            }
            foreach (var n in new[] { "Road", "Paver", "Wall", "Stone" })
            {
                var imp = (TextureImporter)AssetImporter.GetAtPath(Tex + n + "_Detail.png");
                if (!imp.sRGBTexture && imp.anisoLevel == 4) continue;
                imp.sRGBTexture = false; imp.anisoLevel = 4; imp.maxTextureSize = 1024; imp.mipmapEnabled = true; imp.wrapMode = TextureWrapMode.Repeat; imp.textureCompression = TextureImporterCompression.CompressedHQ;
                imp.SaveAndReimport();
            }
            {
                var imp = (TextureImporter)AssetImporter.GetAtPath(Tex + "KarachiShops.jpg");      // shop interiors: half size on phones
                if (imp.maxTextureSize != 4096)
                {
                    imp.maxTextureSize = 4096; imp.anisoLevel = 8; imp.mipmapEnabled = true; imp.wrapMode = TextureWrapMode.Repeat; imp.textureCompression = TextureImporterCompression.Compressed;
                    var phone = imp.GetPlatformTextureSettings("Android"); phone.overridden = true; phone.maxTextureSize = 2048; phone.format = TextureImporterFormat.ASTC_6x6; imp.SetPlatformTextureSettings(phone);
                    imp.SaveAndReimport();
                }
            }
            foreach (var n in new[] { "People.jpg", "Women.jpg" })
            {
                var imp = (TextureImporter)AssetImporter.GetAtPath(Tex + n);            // faces and clothes of the passers-by
                if (!imp.GetPlatformTextureSettings("Android").overridden)
                {
                    imp.maxTextureSize = 2048; imp.anisoLevel = 4; imp.mipmapEnabled = true; imp.wrapMode = TextureWrapMode.Clamp; imp.textureCompression = TextureImporterCompression.CompressedHQ;
                    var phone = imp.GetPlatformTextureSettings("Android"); phone.overridden = true; phone.maxTextureSize = 1024; phone.format = TextureImporterFormat.ASTC_6x6; imp.SetPlatformTextureSettings(phone);
                    imp.SaveAndReimport();
                }
            }
            var d = new Dictionary<string, Material>();
            void Relief(string n, string detail, float bump, float stains, float grime, Color? tint = null)     // see Street.shader
            {
                var m = d[n]; m.SetTexture("_DetailMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + detail + "_Detail.png") ?? throw new Exception("missing " + detail));
                m.EnableKeyword("_RELIEF"); m.SetFloat("_Bump", bump); m.SetFloat("_Stains", stains); m.SetFloat("_Grime", grime); m.SetColor("_BaseColor", tint ?? Color.white);
            }
            void M(string n, string map, float metresPerTile, float gain, float amount, float gloss = 0f, float glow = 0f)
            {
                var m = Asset(Mats + n + ".mat", () => new Material(Shader.Find("NeonDash/Street")));
                m.shader = Shader.Find("NeonDash/Street");
                if (map != null) m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + map) ?? throw new Exception("missing " + map));
                m.SetTextureScale("_BaseMap", Vector2.one / metresPerTile);
                m.SetFloat("_TexGain", gain); m.SetFloat("_TexAmount", amount); m.SetFloat("_Gloss", gloss); m.SetFloat("_Glow", glow);
                m.enableInstancing = true; EditorUtility.SetDirty(m); d[n] = m;
            }
            M("K_Road", "Road.jpg", 5f, 1.75f, 1f); M("K_Paver", "Paver.jpg", 3f, 1.9f, 1f); M("K_Wall", "Wall.jpg", 4f, 3.9f, 1f); M("K_Stone", "Stone.jpg", 3f, 2.9f, 1f);
            M("K_Paint", "Wall.jpg", 1.7f, 4.85f, 0.7f); M("K_Cloth", null, 1f, 1f, 0f); M("K_Gloss", "Wall.jpg", 1.3f, 4.85f, 0.35f, 0.5f); M("K_Coin", null, 1f, 1f, 0f, 0.55f); M("K_Fruit", "Wall.jpg", 0.35f, 4.85f, 0.35f, 0.16f); M("K_Glass", null, 1f, 1f, 0f, 1f); M("K_Glow", null, 1f, 1f, 0f, 0f, 1.4f);
            M("K_Atlas", "KarachiAtlas.png", 1f, 1f, 1f, 0.12f); M("K_Naka", "Naka.png", 1f, 1f, 1f, 0.12f); M("K_Shops", "KarachiShops.jpg", 1f, 1.1f, 1f, 0.08f); M("K_People", "People.jpg", 1f, 1.15f, 1f, 0.05f); M("K_Women", "Women.jpg", 1f, 1.15f, 1f, 0.05f); d["K_People"].SetFloat("_Cull", 0f); d["K_Women"].SetFloat("_Cull", 0f);
            Relief("K_Road", "Road", 1f, 9.1f, 0f); Relief("K_Paver", "Paver", 1f, 5.3f, 0f, new Color(0.93f, 0.95f, 1f));
            Relief("K_Wall", "Wall", 1.3f, 4.85f, 0.75f); Relief("K_Stone", "Stone", 1f, 2.9f, 0.6f, new Color(0.8f, 0.92f, 1.15f)); Relief("K_Paint", "Wall", 0.7f, 4.85f, 0.5f);
            foreach (var (n, grime) in new[] { ("K_Gloss", 0.7f), ("K_Atlas", 0.45f), ("K_Shops", 0.3f) }) d[n].SetFloat("_Grime", grime);     // splashed by the street; pickups use the clean K_Coin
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
        static readonly string[] Looping = { "Idle_Loop", "Idle_Talking_Loop", "Jog_Fwd_Loop", "Sprint_Loop", "Walk_Loop", "Sitting_Idle_Loop", "Sitting_Talking_Loop", "Driving_Loop", "Jump_Loop", "Crouch_Fwd_Loop" };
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
        /// <summary>The user's own character (Blender/real_hero.py). The first hero is still there: ND_Hero.fbx with ND_Coats.fbx.</summary>
        const string HeroModel = Hero + "ND_Hero_Real.fbx", CoatModel = Hero + "ND_Coats_Real.fbx";

        static GameObject ImportHuman(string path)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var imp = (ModelImporter)AssetImporter.GetAtPath(path);
            bool detail = path.EndsWith("ND_Hero.fbx") || path.EndsWith("ND_Police.fbx");      // only they are ever seen close up and drawn on their own
            if (imp.animationType != ModelImporterAnimationType.Human || !imp.isReadable || imp.generateMeshLods != detail)
            {
                imp.generateMeshLods = detail; imp.maximumMeshLod = detail ? 2 : -1; imp.bakeAxisConversion = true; imp.isReadable = true; imp.importAnimation = false; imp.importCameras = imp.importLights = imp.importBlendShapes = false;
                imp.animationType = ModelImporterAnimationType.Human; imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        static Dictionary<string, Material> HeroMaterials()
        {
            Texture2D T(string n, bool normal = false, bool cut = false, int size = 1024, bool data = false)
            {
                string p = Hero + "Textures/" + n + ".png"; var imp = (TextureImporter)AssetImporter.GetAtPath(p);
                var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (imp.textureType != type || imp.alphaIsTransparency != cut || imp.anisoLevel != 4 || imp.maxTextureSize != size || imp.sRGBTexture == (data || normal))
                {
                    imp.textureType = type; imp.alphaIsTransparency = cut; imp.mipMapsPreserveCoverage = cut; imp.alphaTestReferenceValue = 0.4f; imp.anisoLevel = 4; imp.maxTextureSize = size; imp.sRGBTexture = !data && !normal;
                    imp.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = size > 1024, maxTextureSize = 1024, format = TextureImporterFormat.ASTC_6x6 });
                    imp.textureCompression = TextureImporterCompression.CompressedHQ; imp.SaveAndReimport();
                }
                return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            }
            var d = new Dictionary<string, Material>();
            void L(string n, string map, float smooth, string bump = null, float bumpScale = 1f, float cut = 0f, Color? tint = null, float tile = 1f, bool two = false, int size = 1024)
            {
                var m = Asset(Hero + n + ".mat", () => new Material(Shader.Find("Universal Render Pipeline/Lit")));
                if (map != null) m.SetTexture("_BaseMap", T(map, false, cut > 0f, size));
                m.SetTextureScale("_BaseMap", Vector2.one * tile);
                m.SetColor("_BaseColor", tint ?? Color.white); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f);
                if (bump != null) { m.SetTexture("_BumpMap", T(bump, true, size: size)); m.SetFloat("_BumpScale", bumpScale); m.EnableKeyword("_NORMALMAP"); }
                if (cut > 0f) { m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", cut); m.EnableKeyword("_ALPHATEST_ON"); m.renderQueue = (int)RenderQueue.AlphaTest; }
                m.SetFloat("_Cull", cut > 0f || two ? 0f : 2f);
                EditorUtility.SetDirty(m); d[n] = m;
            }
            L("Hero_Shoes", "Hero_Shoes", 0.3f); L("Hero_Button", null, 0.6f, tint: new Color(0.85f, 0.84f, 0.8f));
            // folds painted for this very cut: Blender/hero_cloth.py
            L("Hero_Cloth", "Hero_Folds", 0.08f, "Hero_Folds_Normal", 1f, tint: new Color(0.93f, 0.93f, 0.92f), two: true, size: 2048); L("Hero_Trim", "Hero_Folds", 0.12f, "Hero_Folds_Normal", 0.3f, tint: new Color(0.88f, 0.88f, 0.87f), two: true, size: 2048);

            // his own shaders: skin that scatters light, strands with a highlight along them, eyes with depth
            Material Own(string n, string shader, Texture2D map)
            {
                var m = Asset(Hero + n + ".mat", () => new Material(Shader.Find(shader)));
                m.shader = Shader.Find(shader); m.renderQueue = -1; m.shaderKeywords = Array.Empty<string>(); m.SetTexture("_BaseMap", map); m.SetColor("_BaseColor", Color.white);
                EditorUtility.SetDirty(m); return d[n] = m;
            }
            var skin = Own("Hero_Skin", "NeonDash/HeroSkin", T("Hero_Skin", size: 2048)); skin.SetTexture("_BumpMap", T("Hero_Skin_Normal", true, size: 2048)); skin.SetTexture("_MaskMap", T("Hero_Skin_Mask", data: true)); skin.SetFloat("_BumpScale", 1.6f);
            Own("Hero_Eyes", "NeonDash/HeroEye", T("Hero_Eyes"));
            foreach (var n in new[] { "Hero_Hair", "Hero_Brows", "Hero_Lashes" }) Own(n, "NeonDash/HeroHair", T(n, cut: true)).SetColor("_BaseColor", new Color(0.21f, 0.175f, 0.155f));
            d["Hero_Brows"].SetFloat("_Shine", 0.3f); d["Hero_Brows"].SetFloat("_Cutoff", 0.8f); d["Hero_Lashes"].SetFloat("_Shine", 0.1f); d["Hero_Lashes"].SetFloat("_Cutoff", 0.9f);

            // the user's character, with his own textures
            L("Hero_ClothReal", "Real_Body", 0.08f, "Real_Body_Normal", 1f, two: true, size: 2048); L("Hero_ShoesReal", "Real_Shoes", 0.35f, "Real_Shoes_Normal", two: true); L("Hero_EyesReal", "Real_Head", 0.6f, size: 2048);
            void Flesh(string n, string map, string mask, float relief) { var m = Own(n, "NeonDash/HeroSkin", T(map, size: 2048)); m.SetTexture("_BumpMap", T(map + "_Normal", true, size: 2048)); m.SetTexture("_MaskMap", T(mask, data: true)); m.SetFloat("_BumpScale", relief); m.SetColor("_BaseColor", new Color(0.90f, 0.81f, 0.74f)); }      // warm wheat brown: the sky of the street makes skin pale and pink
            // the hairs of the beard stay sharp from the game's distance
            var sharp = (TextureImporter)AssetImporter.GetAtPath(Hero + "Textures/Real_Head.png"); if (sharp.mipMapBias != -1f) { sharp.mipMapBias = -1f; sharp.SaveAndReimport(); }
            Flesh("Hero_HeadReal", "Real_Head", "Real_Head_Mask", 1.3f); Flesh("Hero_HandsReal", "Real_Body", "Real_Hands_Mask", 1f);
            Own("Hero_HairReal", "NeonDash/HeroHair", T("Real_Hair", cut: true)).SetColor("_BaseColor", new Color(0.09f, 0.075f, 0.065f)); d["Hero_HairReal"].SetFloat("_Shine", 0.35f); d["Hero_HairReal"].SetFloat("_Cutoff", 0.4f);
            return d;
        }

        /// <summary>Only the hero's materials and model, for quick looks while working on him.</summary>
        public static string RefreshHero() { ImportHuman(HeroModel); HeroMaterials(); AssetDatabase.SaveAssets(); return "hero refreshed"; }

        static GameObject BuildHero(Dictionary<string, AnimationClip> clips, Dictionary<string, GameObject> things, ShopCatalog catalog)
        {
            var mats = HeroMaterials();
            var go = (GameObject)PrefabUtility.InstantiatePrefab(ImportHuman(HeroModel));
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
                foreach (var p in new[] { "Pace", "Rate", "Air", "Low" }) c.AddParameter(new AnimatorControllerParameter { name = p, type = AnimatorControllerParameterType.Float, defaultFloat = p == "Pace" ? 0f : 1f });
                var sm = c.layers[0].stateMachine;
                sm.defaultState = State(sm, "Idle", clips["Idle_Loop"]);
                var run = State(sm, "Run", RunClip());
                run.speedParameterActive = true; run.speedParameter = "Rate";
                var jump = State(sm, "Jump", JumpAir()); jump.timeParameterActive = true; jump.timeParameter = "Air";
                State(sm, "Land", JumpLand());
                var slide = State(sm, "Slide", SlideClip()); slide.timeParameterActive = true; slide.timeParameter = "Low"; State(sm, "Stand", StandClip()); State(sm, "Fly", FlyClip());
                State(sm, "Crash", clips["Death01"]).speed = 1.6f; State(sm, "Paint", PaintClip()); State(sm, "Hang", HangClip()); Gestures(c);
            });
            go.AddComponent<Kameez>(); go.AddComponent<HeroAnimator>(); Wire(go.AddComponent<OutfitView>(), ("catalog", catalog)); Coats(go); Gear(go, a, things); SprayCan(go, a); Face(go);
            var prefab = Fresh(go, "Hero");
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        /// <summary>Bends the hero's skeleton for the clips the library does not have. Directions are his own right, up and forward.</summary>
        sealed class Poser
        {
            public Animator anim; public Vector3 right, fwd; float tilt;
            /// <summary>The poses give the line from ankle to toes of the first hero, which fell by 27 degrees with the sole flat. Call at rest: how much steeper this one's is.</summary>
            public void Feet() { Vector3 d = B(HumanBodyBones.LeftToes).position - B(HumanBodyBones.LeftFoot).position; tilt = Mathf.Atan2(-d.y, new Vector2(d.x, d.z).magnitude) - 26.9f * Mathf.Deg2Rad; }
            public Transform B(HumanBodyBones b) => anim.GetBoneTransform(b);
            Vector3 D(float r, float u, float f) => (right * r + Vector3.up * u + fwd * f).normalized;
            public void Aim(HumanBodyBones bone, HumanBodyBones child, float r, float u, float f) { var t = B(bone); t.rotation = Quaternion.FromToRotation(B(child).position - t.position, D(r, u, f)) * t.rotation; }
            /// <summary>Positive tips forward.</summary>
            public void Turn(HumanBodyBones bone, float degrees) { var t = B(bone); t.rotation = Quaternion.AngleAxis(degrees, right) * t.rotation; }
            public void Hips(float height) { var h = B(HumanBodyBones.Hips); h.position = new Vector3(h.position.x, height, h.position.z); }
            public void Leg(bool r, Vector3 thigh, Vector3 shin, Vector3 foot)
            {
                HumanBodyBones a = r ? HumanBodyBones.RightUpperLeg : HumanBodyBones.LeftUpperLeg, b = r ? HumanBodyBones.RightLowerLeg : HumanBodyBones.LeftLowerLeg, c = r ? HumanBodyBones.RightFoot : HumanBodyBones.LeftFoot, d = r ? HumanBodyBones.RightToes : HumanBodyBones.LeftToes;
                Aim(a, b, thigh.x, thigh.y, thigh.z); Aim(b, c, shin.x, shin.y, shin.z); float flat = new Vector2(foot.x, foot.z).magnitude, down = Mathf.Min(Mathf.Atan2(-foot.y, flat) + tilt, 1.5f); Aim(c, d, foot.x / flat * Mathf.Cos(down), -Mathf.Sin(down), foot.z / flat * Mathf.Cos(down));
            }
            public void Arm(bool r, Vector3 upper, Vector3 lower)
            {
                HumanBodyBones a = r ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm, b = r ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm, c = r ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand;
                Aim(a, b, upper.x, upper.y, upper.z); Aim(b, c, lower.x, lower.y, lower.z);
            }
        }

        /// <summary>A looping clip between two poses: pose(p, 0) at both ends, pose(p, 1) in the middle. stands: his soles are put on the ground.</summary>
        static AnimationClip PoseClip(string name, float seconds, Action<Poser, float> pose, bool stands = false)
        {
            var go = UnityEngine.Object.Instantiate(ImportHuman(HeroModel)); go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var p = new Poser { anim = go.GetComponent<Animator>() };
            using var handler = new HumanPoseHandler(p.anim.avatar, go.transform); var human = new HumanPose(); handler.GetHumanPose(ref human);
            var face = Quaternion.Inverse(Quaternion.Euler(0f, human.bodyRotation.eulerAngles.y, 0f));
            p.right = Vector3.ProjectOnPlane(p.B(HumanBodyBones.RightUpperLeg).position - p.B(HumanBodyBones.LeftUpperLeg).position, Vector3.up).normalized; p.fwd = Vector3.Cross(p.right, Vector3.up);

            var clip = Asset(Out + name + ".anim", () => new AnimationClip()); clip.ClearCurves(); clip.frameRate = 30f;
            var tracks = new Dictionary<string, List<Keyframe>>(); void Key(string track, float time, float value) { if (!tracks.TryGetValue(track, out var l)) tracks[track] = l = new List<Keyframe>(); l.Add(new Keyframe(time, value)); }
            var rest = go.GetComponentsInChildren<Transform>().Select(t => (t, t.localPosition, t.localRotation)).ToArray();
            p.Feet(); var soles = new[] { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.LeftToes, HumanBodyBones.RightToes }.Select(b => (t: p.B(b), p.B(b).position.y)).ToArray();
            for (int i = 0; i <= 2; i++)
            {
                foreach (var (t, lp, lr) in rest) { t.localPosition = lp; t.localRotation = lr; }
                pose(p, i == 1 ? 1f : 0f); if (stands) p.B(HumanBodyBones.Hips).position -= Vector3.up * soles.Min(s => s.t.position.y - s.y);
                handler.GetHumanPose(ref human);
                float time = i * seconds * 0.5f; Vector3 at = face * human.bodyPosition; var q = face * human.bodyRotation;
                Key("RootT.x", time, 0f); Key("RootT.y", time, at.y); Key("RootT.z", time, 0f);
                Key("RootQ.x", time, q.x); Key("RootQ.y", time, q.y); Key("RootQ.z", time, q.z); Key("RootQ.w", time, q.w);
                for (int m = 0; m < HumanTrait.MuscleCount; m++) { string n = HumanTrait.MuscleName[m]; if (!n.Contains("Thumb") && !n.Contains("Index") && !n.Contains("Middle") && !n.Contains("Ring") && !n.Contains("Little")) Key(n, time, human.muscles[m]); }
            }
            foreach (var kv in tracks) AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), kv.Key), new AnimationCurve(kv.Value.ToArray()));
            var set = AnimationUtility.GetAnimationClipSettings(clip); set.loopTime = true; set.loopBlendOrientation = set.loopBlendPositionY = set.loopBlendPositionXZ = true; set.keepOriginalOrientation = set.keepOriginalPositionY = set.keepOriginalPositionXZ = true;
            AnimationUtility.SetAnimationClipSettings(clip, set); EditorUtility.SetDirty(clip); UnityEngine.Object.DestroyImmediate(go);
            return clip;
        }

        /// <summary>
        /// Part of a Mixamo clip, on the spot: frame(t) gives the 60 fps frame of the original for each second of the new clip.
        /// flight: the frames where he leaves and touches the ground; the arc between is taken out, because the motor lifts him.
        /// The original FBX may not be shared on its own, so it is not in git: without it the clips made earlier are kept.
        /// </summary>
        static AnimationClip MoveClip(string name, string original, float seconds, Func<float, float> frame, Vector2? flight = null, bool loop = false)
        {
            float Off = flight?.x ?? 0f, Down = flight?.y ?? 1f; string path = Anims + "Mixamo/" + original + ".fbx", made = Out + name + ".anim";
            if (!File.Exists(path)) return AssetDatabase.LoadAssetAtPath<AnimationClip>(made) ?? throw new Exception(path + " is missing: download it from Mixamo (X Bot, with skin, 60 fps)");
            AssetDatabase.ImportAsset(path); var imp = (ModelImporter)AssetImporter.GetAtPath(path);
            if (imp.animationType != ModelImporterAnimationType.Human)
            {
                imp.animationType = ModelImporterAnimationType.Human; imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel; imp.materialImportMode = ModelImporterMaterialImportMode.None;
                imp.animationCompression = ModelImporterAnimationCompression.Off; imp.SaveAndReimport();
            }
            var source = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().First(c => !c.name.StartsWith("__"));
            var clip = Asset(made, () => new AnimationClip()); clip.ClearCurves(); clip.frameRate = 60f; int n = Mathf.RoundToInt(seconds * 60f);
            foreach (var b in AnimationUtility.GetCurveBindings(source))
            {
                string p = b.propertyName;
                if (b.type != typeof(Animator) || p.Contains("FootT") || p.Contains("FootQ") || p.Contains("HandT") || p.Contains("HandQ")) continue;
                var from = AnimationUtility.GetEditorCurve(source, b); float At(float f) => from.Evaluate((f - 1f) / 60f);
                float arc = 0f; if (p == "RootT.y" && flight != null) for (float f = Off; f <= Down; f++) arc = Mathf.Max(arc, At(f) - Mathf.Lerp(At(Off), At(Down), (f - Off) / (Down - Off)));
                var keys = new Keyframe[n + 1];
                for (int i = 0; i <= n; i++)
                {
                    float t = i * seconds / n, f = frame(t), v = p == "RootT.x" || p == "RootT.z" ? 0f : At(f), u = Mathf.Clamp01((f - Off) / (Down - Off));
                    keys[i] = new Keyframe(t, v - arc * 4f * u * (1f - u));
                }
                var to = new AnimationCurve(keys); for (int i = 0; i <= n; i++) to.SmoothTangents(i, 0f);
                AnimationUtility.SetEditorCurve(clip, b, to);
            }
            var set = AnimationUtility.GetAnimationClipSettings(clip); set.loopTime = loop; set.loopBlendOrientation = set.loopBlendPositionY = set.loopBlendPositionXZ = true; set.keepOriginalOrientation = set.keepOriginalPositionY = set.keepOriginalPositionXZ = true;
            AnimationUtility.SetAnimationClipSettings(clip, set);
            if (flight == null) Ground(clip, null); else Ground(clip, t => { float f = frame(t); return f < 20f ? Mathf.InverseLerp(Off + 6f, Off, f) : Mathf.InverseLerp(Down - 5f, Down, f); });
            EditorUtility.SetDirty(clip); return clip;
        }

        static AnimationClip JumpAir() => MoveClip("Hero_Jump", "Running_Jump", 0.72f, t => t < 0.08f ? Mathf.Lerp(3f, 8f, t / 0.08f) : Mathf.Lerp(8f, 34f, (t - 0.08f) / 0.64f), JumpFlight);
        static AnimationClip JumpLand() => MoveClip("Hero_Land", "Running_Jump", 0.22f, t => Mathf.Lerp(34f, 47f, t / 0.22f), JumpFlight);
        static readonly Vector2 JumpFlight = new Vector2(8f, 34f);
        static AnimationClip RunClip() => MoveClip("Hero_Run", "Running", 38f / 60f, t => 1f + t * 60f, loop: true);
        /// <summary>Down at once, because the low obstacles are already near, along the road on one hand, then up in the last 0.2 seconds, after the motor's 0.75.</summary>
        static AnimationClip SlideClip() => Lie(MoveClip("Hero_Slide", "Running_Slide", 0.95f, t => t < 0.12f ? Mathf.Lerp(5f, 19f, t / 0.12f) : t < 0.55f ? Mathf.Lerp(19f, 43f, (t - 0.12f) / 0.43f) : t < 0.75f ? Mathf.Lerp(43f, 62f, (t - 0.55f) / 0.2f) : Mathf.Lerp(62f, 82f, (t - 0.75f) / 0.2f)),
            0.085f, 0.07f, t => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.03f, 0.12f, t)) * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.56f, 0.74f, t)));

        /// <summary>Only the poses made here, not his gestures.</summary>
        public static string RefreshPoses() { StandClip(); PaintClip(); FlyClip(); HangClip(); AssetDatabase.SaveAssets(); return "poses refreshed"; }

        /// <summary>Only his moves, for quick looks while working on them.</summary>
        public static string RefreshMoves() { JumpAir(); JumpLand(); RunClip(); SlideClip(); AssetDatabase.SaveAssets(); return "moves refreshed"; }

        /// <summary>His legs are not the original's: moves the body so the lower foot stands on the road while it should (weight 1) and leaves the flight alone (0). No weight: one shift for the whole clip, so his lowest step is on the road and the bounce stays.</summary>
        static string Ground(AnimationClip clip, Func<float, float> weight)
        {
            var go = UnityEngine.Object.Instantiate(ImportHuman(HeroModel)); go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); var a = go.GetComponent<Animator>();
            var feet = new[] { HumanBodyBones.LeftToes, HumanBodyBones.RightToes, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot }.Select(b => a.GetBoneTransform(b)).ToArray(); var rest = feet.Select(f => f.position.y).ToArray();
            var bind = EditorCurveBinding.FloatCurve("", typeof(Animator), "RootT.y"); var curve = AnimationUtility.GetEditorCurve(clip, bind); var keys = curve.keys; float lowest = 9f; string log = clip.name + ": ";
            AnimationMode.StartAnimationMode();
            for (int i = 0; i < keys.Length; i++)
            {
                AnimationMode.BeginSampling(); AnimationMode.SampleAnimationClip(go, clip, keys[i].time); AnimationMode.EndSampling();
                float gap = Enumerable.Range(0, 4).Min(k => feet[k].position.y - rest[k]); log += $"{gap:F2} "; lowest = Mathf.Min(lowest, gap); if (weight != null) keys[i].value -= gap * weight(keys[i].time) / a.humanScale;
            }
            AnimationMode.StopAnimationMode(); if (weight == null) for (int i = 0; i < keys.Length; i++) keys[i].value -= lowest / a.humanScale;
            UnityEngine.Object.DestroyImmediate(go);
            curve.keys = keys; for (int i = 0; i < keys.Length; i++) curve.SmoothTangents(i, 0f); AnimationUtility.SetEditorCurve(clip, bind, curve); return log;
        }

        /// <summary>On his build the slide hovers with the front leg in the air. Lowers the body by drop and the left leg until its toes are at toe metres, as far as weight says.</summary>
        static AnimationClip Lie(AnimationClip clip, float drop, float toe, Func<float, float> weight)
        {
            if (!File.Exists(Anims + "Mixamo/Running_Slide.fbx")) return clip;          // the finished clip was kept as it is
            var go = UnityEngine.Object.Instantiate(ImportHuman(HeroModel)); go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); var a = go.GetComponent<Animator>(); var foot = a.GetBoneTransform(HumanBodyBones.LeftToes);
            const string Thigh = "Left Upper Leg Front-Back"; int muscle = Array.IndexOf(HumanTrait.MuscleName, Thigh);
            var high = EditorCurveBinding.FloatCurve("", typeof(Animator), "RootT.y"); var leg = EditorCurveBinding.FloatCurve("", typeof(Animator), Thigh); var y = AnimationUtility.GetEditorCurve(clip, high); var l = AnimationUtility.GetEditorCurve(clip, leg); var ys = y.keys; var ls = l.keys;
            using var handler = new HumanPoseHandler(a.avatar, go.transform); var pose = new HumanPose(); var add = new float[ls.Length];
            AnimationMode.StartAnimationMode();
            for (int i = 0; i < ls.Length; i++)
            {
                float w = weight(ls[i].time); ys[i].value -= drop * w / a.humanScale; if (w <= 0f) continue;
                AnimationMode.BeginSampling(); AnimationMode.SampleAnimationClip(go, clip, ls[i].time); AnimationMode.EndSampling(); handler.GetHumanPose(ref pose); float was = pose.muscles[muscle];
                while (add[i] < 0.9f) { pose.muscles[muscle] = was + add[i]; handler.SetHumanPose(ref pose); if (foot.position.y - drop <= toe) break; add[i] += 0.02f; }
                add[i] *= w;
            }
            AnimationMode.StopAnimationMode(); UnityEngine.Object.DestroyImmediate(go); Debug.Log("slide leg: " + string.Join(" ", add.Select(v => v.ToString("F2"))));
            for (int i = 0; i < ls.Length; i++) ls[i].value += Enumerable.Range(i - 2, 5).Average(k => add[Mathf.Clamp(k, 0, ls.Length - 1)]);
            y.keys = ys; l.keys = ls; for (int i = 0; i < ls.Length; i++) { y.SmoothTangents(i, 0f); l.SmoothTangents(i, 0f); }
            AnimationUtility.SetEditorCurve(clip, high, y); AnimationUtility.SetEditorCurve(clip, leg, l); EditorUtility.SetDirty(clip); return clip;
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        /// <summary>Menu: relaxed, one hand on the hip, breathing.</summary>
        static AnimationClip StandClip() => PoseClip("Hero_Stand", 3.2f, (p, s) =>
        {
            p.Hips(p.B(HumanBodyBones.Hips).position.y - 0.012f - 0.004f * s);
            p.Turn(HumanBodyBones.Chest, -2f - 2f * s); p.Turn(HumanBodyBones.Neck, 2f + 1.5f * s); p.Turn(HumanBodyBones.Head, 1f);
            p.Leg(true, V(0.07f, -1f, 0.06f), V(0.03f, -1f, -0.06f), V(0.3f, -0.45f, 1f)); p.Leg(false, V(-0.10f, -1f, 0.02f), V(-0.06f, -1f, -0.05f), V(-0.25f, -0.45f, 1f));
            p.Arm(false, V(-0.24f, -1f, -0.06f), V(-0.10f, -1f, 0.20f + 0.03f * s)); p.Arm(true, V(0.72f, -0.80f, -0.28f - 0.03f * s), V(-0.72f, -0.42f, 0.42f));
        }, true);

        /// <summary>Jetpack: leaning into the flight, legs trailing, arms steering.</summary>
        static AnimationClip FlyClip() => PoseClip("Hero_Fly", 1.4f, (p, s) =>
        {
            p.Hips(0.98f + 0.03f * s);
            p.Turn(HumanBodyBones.Hips, 32f); p.Turn(HumanBodyBones.Spine, -4f); p.Turn(HumanBodyBones.Neck, -12f); p.Turn(HumanBodyBones.Head, -12f);
            p.Leg(true, V(0.08f, -0.85f, -0.42f + 0.10f * s), V(0.04f, -0.55f, -0.85f), V(0.05f, -0.8f, -0.5f)); p.Leg(false, V(-0.08f, -0.95f, -0.15f - 0.10f * s), V(-0.04f, -0.60f, -0.80f), V(-0.05f, -0.8f, -0.5f));
            p.Arm(false, V(-0.85f, -0.45f + 0.08f * s, 0.05f), V(-0.60f, -0.35f, 0.70f)); p.Arm(true, V(0.85f, -0.45f + 0.08f * s, 0.05f), V(0.60f, -0.35f, 0.70f));
        });

        static AnimatorState State(AnimatorStateMachine sm, string name, Motion clip) { var s = sm.AddState(name); s.motion = clip; return s; }

        // ------------------------------------------------------------ people of the street
        /// <summary>Poses the light pedestrian with library clips: baked into the street when he stands still, animated when he walks.</summary>
        sealed class People : IDisposable
        {
            readonly Dictionary<string, AnimationClip> clips; readonly Material paint, paintW; readonly GameObject[] sources, women; readonly GameObject bin = new GameObject("People (temporary)");
            static readonly int[] Clothes = { 0xF0EEE6, 0x9FB4C7, 0xB9A27C, 0x5C6B73, 0x7C8F6A, 0xE4DCC8, 0x3D4A5C, 0xA98F86, 0x6E8FB0, 0xD8D2C2 };
            /// <summary>Lawn suits: the dye of the suit and of the scarf that goes with it.</summary>
            static readonly (int suit, int scarf)[] Suits = { (0x8E2B45, 0xE8C9A0), (0x1F7F7A, 0xF0E4C8), (0xD29A35, 0x7A2A3C), (0x6E4C93, 0xD9C2E8), (0xE3DCCB, 0xB8475E), (0x2F6B4A, 0xE7D27A), (0x3C5D9A, 0xEDE6DA), (0xC76B7F, 0x5B3042) };
            int next, nextW;

            public People(Dictionary<string, AnimationClip> clips, Dictionary<string, Material> mats)
            {
                this.clips = clips; paint = mats["K_People"]; paintW = mats["K_Women"]; women = Enumerable.Range(1, 4).Select(i => ImportHuman(Hero + $"ND_Woman{i}.fbx")).ToArray();
                sources = Enumerable.Range(1, 4).Select(i => ImportHuman(Hero + $"ND_Npc{i}.fbx")).ToArray();
            }
            public void Dispose() => UnityEngine.Object.DestroyImmediate(bin);

            Color[] Dress(Mesh m)
            {
                Color cloth = Hex(Clothes[next++ % Clothes.Length]).linear;
                return m.colors.Select(c => c.r > 0.9f && c.g > 0.9f ? cloth : c).ToArray();
            }

            Color[] DressW(Mesh m)
            {
                var (suit, scarf) = Suits[nextW++ * 3 % Suits.Length]; Color a = Hex(suit).linear, b = Hex(scarf).linear;
                return m.colors.Select(c => c.r > 0.9f && c.g > 0.9f ? c.b > 0.5f ? a : b : c).ToArray();
            }

            /// <summary>A frozen person as a mesh that can be merged into a chunk or a vehicle.</summary>
            public MeshRenderer Pose(string clip, float time, Vector3 at, float yaw, float scale = 1f, bool woman = false)
            {
                var go = UnityEngine.Object.Instantiate(woman ? women[nextW % women.Length] : sources[next % sources.Length], bin.transform); if (woman) scale *= 0.93f;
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
                mesh.colors = woman ? DressW(skin.sharedMesh) : Dress(skin.sharedMesh); mesh.tangents = null; mesh.RecalculateBounds();
                AnimationMode.StopAnimationMode();
                UnityEngine.Object.DestroyImmediate(go);
                var r = new GameObject("Person", typeof(MeshFilter), typeof(MeshRenderer)); r.transform.SetParent(bin.transform, false);
                r.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f)); r.transform.localScale = Vector3.one * scale;
                r.GetComponent<MeshFilter>().sharedMesh = mesh; r.GetComponent<MeshRenderer>().sharedMaterial = woman ? paintW : paint;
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
                return Enumerable.Range(0, 8).Select(i =>
                {
                    bool woman = i % 2 == 1; var go = (GameObject)PrefabUtility.InstantiatePrefab((woman ? women : sources)[i / 2]); go.name = "Walker_" + i; if (woman) go.transform.localScale *= 0.93f;
                    var skin = go.GetComponentInChildren<SkinnedMeshRenderer>();
                    var mesh = UnityEngine.Object.Instantiate(skin.sharedMesh); mesh.colors = woman ? DressW(mesh) : Dress(mesh);
                    var stored = Store(mesh, go.name);
                    skin.sharedMesh = stored; skin.sharedMaterial = woman ? paintW : paint; skin.shadowCastingMode = ShadowCastingMode.Off; skin.quality = SkinQuality.Bone2;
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
            new[] { "Street_A@0", "Meena_L@0", "B_Block_R@0", "B_Tower_R@20", "Bunting@0", "Stall_R@9", "Bikes_R@27", "Stall_L@31" },
            new[] { "Street_B@0", "B_FlatsA_L@0", "B_FlatsB_L@10", "B_Tower_L@20", "B_FlatsC_R@0", "B_Block_R@20", "Gantry@13", "Stall_L@8", "Bikes_L@16", "Dhaba_R@28", "Rickshaws_R@8.5" },
            new[] { "Street_A@0", "B_Block_L@0", "B_FlatsC_L@20", "B_FlatsA_R@0", "B_FlatsB_R@10", "B_Block_R@20", "Footbridge@30", "Dhaba_L@8", "Stall_R@14", "Bikes_R@7" },
            new[] { "Street_B@0", "B_Tower_L@0", "B_FlatsB_L@20", "B_FlatsA_L@30", "B_FlatsC_R@0", "B_Tower_R@20", "Bunting@0", "Dhaba_R@8", "Bikes_L@12", "Stall_L@28", "Stall_R@29" },
            new[] { "Street_A@0", "B_FlatsC_L@0", "B_Block_L@20", "B_Tower_R@0", "B_FlatsB_R@20", "B_FlatsA_R@30", "Stall_L@9", "Bikes_R@12", "Stall_R@32", "Dhaba_L@29", "Rickshaws_L@14" },
            new[] { "Street_B@0", "B_FlatsB_L@0", "B_FlatsA_L@10", "B_Block_L@20", "B_Block_R@0", "B_FlatsC_R@20", "Bunting@0", "Bikes_L@14", "Stall_R@9", "Dhaba_R@28", "Stall_L@31", "Rickshaws_L@18.5" },
        };
        /// <summary>Behind the start, at the start, then the Meena Bazaar building: FB Area from the first second.</summary>
        static readonly int[] Opening = { 2, 3, 0, 1 };
        /// <summary>The right pavement lies beyond the divider and the other carriageway (SHIFT in karachi_kit.py).</summary>
        const float Shift = 9.9f;
        static float Across(float x) => x > 5f ? x + Shift : x;

        static GameObject BuildChunk(int index, string[] layout, Dictionary<string, MeshRenderer> kit, Dictionary<string, Material> mats, People people, GameObject[] walkers)
        {
            var parts = new Dictionary<string, MeshRenderer>(kit); var place = new List<(string, float)> { ("Poles", 0f) }; int n = 0; var alive = new List<(string, Vector3, float)>(); var spare = new List<GameObject>(); var boards = new List<(float side, float z)>(); Dictionary<string, MeshRenderer> traffic = null;
            void Person(string clip, float x, float z, float yaw, float y = 0.16f, bool woman = false)
            {
                string id = "person" + n++; parts[id] = people.Pose(clip, (n * 0.37f + index * 0.13f) % 1f, new Vector3(Across(x), y, z), yaw, 0.95f + 0.08f * ((n * 7 + index) % 5) / 4f, woman); place.Add((id, 0f));
            }
            foreach (var e in layout)
            {
                var s = e.Split('@'); float z = float.Parse(s[1]); if (!s[0].StartsWith("Rickshaws")) place.Add((s[0], z));
                float side = s[0].EndsWith("_L") ? -1f : 1f, inwards = -side * 90f;
                if (s[0].StartsWith("Stall")) { Alive("FruitWala" + (index + (int)z) % 2, side * 6.75f, z, inwards); Person("Idle_Loop", side * 5.7f, z + 1.75f, 180f - side * 20f, woman: true); }
                if (s[0].StartsWith("Rickshaws")) { Stand(side, z); continue; }
                if (s[0].StartsWith("Dhaba")) { Alive("ChaiWala", side * 7.25f, z + 1f, inwards); Alive("Drinker", side * 6.1f, z + 3.72f, 0f); Person("Sitting_Talking_Loop", side * 6.9f, z + 4.82f, 180f); }
                if (s[0].StartsWith("B_Block") || s[0].StartsWith("B_FlatsC")) { bool pair = (index + (int)z / 10) % 2 == 0; Person("Idle_Talking_Loop", side * 7.5f, z + 4.55f, 20f * side, woman: pair); Person("Idle_Talking_Loop", side * 7.55f, z + 5.45f, 180f + 15f * side, woman: pair); }
                if (s[0].StartsWith("B_Tower")) Person("Idle_Loop", side * 7.6f, z + 11.5f, inwards);
            }
            void Alive(string actor, float x, float z, float yaw) => alive.Add((actor, new Vector3(Across(x), 0.16f, z), yaw));
            void Stand(float side, float z)
            {
                traffic ??= LoadKit(Art + "ND_KarachiTraffic.fbx"); int i = 0;
                foreach (var kind in new[] { "RickshawGreen", "RickshawBlue" }) { var r = UnityEngine.Object.Instantiate(traffic[kind], new Vector3(Across(side * 6.35f), 0.16f, z + 1.5f + 3.4f * i), Quaternion.Euler(0f, side > 0f ? 4f : -5f, 0f)); string id = "stand" + side + i++; r.name = id; parts[id] = r; place.Add((id, 0f)); spare.Add(r.gameObject); }
                Alive("Driver0", side * 5.45f, z + 7.35f, 28f * side); Alive("Driver1", side * 6.05f, z + 8.35f, 180f + 32f * side); boards.Add((side, z));
            }
            var mesh = Merge(parts, mats, place, out var used); foreach (var g in spare) UnityEngine.Object.DestroyImmediate(g); MeshLodUtility.GenerateMeshLods(mesh, 3);
            string name = $"Karachi_{index + 1:00}";
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.GetComponent<MeshFilter>().sharedMesh = Store(mesh, name);
            var mr = go.GetComponent<MeshRenderer>(); mr.sharedMaterials = used; mr.shadowCastingMode = ShadowCastingMode.Off; mr.lightProbeUsage = LightProbeUsage.Off; mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            for (int i = 0; i < 3; i++)
            {
                var w = (GameObject)PrefabUtility.InstantiatePrefab(walkers[(index + i) % walkers.Length], go.transform);
                float side = i % 2 == 0 ? 1f : -1f;
                w.transform.localPosition = new Vector3(Across(side * 8.0f), 0.16f, 6f + i * 13f); w.transform.localRotation = Quaternion.Euler(0f, (index + i) % 2 == 0 ? 180f : 0f, 0f);
            }
            foreach (var (actor, at, yaw) in alive) { var a = Actor(actor, go.transform).transform; a.localPosition = at; a.localRotation = Quaternion.Euler(0f, yaw, 0f); }
            foreach (var (side, z) in boards) StandBoard(go.transform, side, z);
            Spots(go, layout);
            var prefab = Fresh(go, name);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        /// <summary>Vehicles for the carriageway beyond the divider, two lanes of it.</summary>
        static void Crossflow(Transform eye)
        {
            var root = new GameObject("FarTraffic");
            var kinds = new[] { "RickshawYellow", "Motorbike", "Minibus", "RickshawBlue", "DeliveryBike", "RickshawGreen", "Motorbike", "Minibus" };
            for (int i = 0; i < 14; i++)
            {
                var from = AssetDatabase.LoadAssetAtPath<GameObject>(Out + "Obstacle_" + kinds[i % kinds.Length] + ".prefab").GetComponentInChildren<MeshFilter>();
                var go = new GameObject(kinds[i % kinds.Length], typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(root.transform, false);
                go.GetComponent<MeshFilter>().sharedMesh = from.sharedMesh;
                var mr = go.GetComponent<MeshRenderer>(); mr.sharedMaterials = from.GetComponent<MeshRenderer>().sharedMaterials; mr.shadowCastingMode = ShadowCastingMode.Off;
                go.transform.SetPositionAndRotation(new Vector3(i % 2 == 0 ? 8.2f : 13.2f, 0f, i * 11.4f - 8f), from.transform.rotation);
            }
            Wire(root.AddComponent<FarTraffic>(), ("eye", eye));
        }

        /// <summary>Where somebody calls out to the runner.</summary>
        static void Spots(GameObject chunk, string[] layout)
        {
            foreach (var old in chunk.GetComponentsInChildren<TalkSpot>(true)) UnityEngine.Object.DestroyImmediate(old.gameObject);
            foreach (var e in layout)
            {
                var s = e.Split('@'); float side = s[0].EndsWith("_L") ? -1f : 1f, z = float.Parse(s[1]);
                if (s[0].StartsWith("Dhaba")) Spot(TalkTopic.ChaiStall, z + 1f); else if (s[0].StartsWith("Stall")) Spot(TalkTopic.FruitStall, z); else if (s[0].StartsWith("Rickshaws")) Spot(TalkTopic.RickshawStand, z + 7.5f);
                void Spot(TalkTopic what, float at) { var t = new GameObject("Talk_" + what).AddComponent<TalkSpot>(); t.topic = what; t.transform.SetParent(chunk.transform, false); t.transform.localPosition = new Vector3(Across(side * 6.8f), 1.6f, at); }
            }
        }

        /// <summary>Only those places again, in the finished street pieces.</summary>
        public static string RefreshSpots()
        {
            for (int i = 0; i < Layouts.Length; i++) { string path = Out + $"Karachi_{i + 1:00}.prefab"; var go = PrefabUtility.LoadPrefabContents(path); try { Spots(go, Layouts[i]); PrefabUtility.SaveAsPrefabAsset(go, path); } finally { PrefabUtility.UnloadPrefabContents(go); } }
            return "spots set";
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
            var nakaKit = LoadKit(Art + "ND_Naka.fbx");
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
                T("Police naka", new[] { NakaLane("NakaManned", nakaKit, mats, true) }, PassBy.Dodge, Motions.Parked, 1.05f, 1.25f, 0f, 2.6f, 0f, 0f), T("Naka barrier", new[] { NakaLane("NakaBarrier", nakaKit, mats, false) }, PassBy.Dodge, Motions.Parked, 1.05f, 1.25f, 0f, 2.6f, 0f, 0f),
                T("Naka mobile", new[] { MobileLane(mats) }, PassBy.Dodge, Motions.Parked, 0.95f, 2.55f, 0f, 2.6f, 0f, 0f),
            };
            set.types = set.types.Concat(Events(kit, mats, t => Driver(0f, 0.28f, t < 0.4f ? -0.18f : 0.12f, t))).ToArray();
            foreach (var t in set.types) t.arrests = t.name.Contains("aka");
            if (set.patterns.Length == 0) set.patterns = Patterns();     // hand-made changes survive a rebuild
            EditorUtility.SetDirty(set);
            return set;
        }

        // ------------------------------------------------------------ scene
        static void BuildScene(UnityEngine.SceneManagement.Scene scene, GameObject[] chunks, GameObject heroPrefab, GameObject policePrefab, ObstacleSet obstacles, Dictionary<string, GameObject> things, ShopCatalog catalog, Dictionary<string, Material> mats)
        {
            var config = Asset(Data + "RunnerConfig.asset", ScriptableObject.CreateInstance<RunnerConfig>);
            var track = Asset(Data + "Track_Karachi.asset", ScriptableObject.CreateInstance<TrackSettings>);
            track.chunks = chunks; track.chunkLength = ChunkLength; track.chunksAhead = 5; track.detailUntil = new[] { 56f, 94f }; track.opening = Opening; EditorUtility.SetDirty(track);

            var sky = SkyMaterial();
            RenderSettings.skybox = sky; RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex(0xA9C3DC) * 0.95f; RenderSettings.ambientEquatorColor = Hex(0xC9B79C) * 0.8f; RenderSettings.ambientGroundColor = Hex(0x8C7A64) * 0.75f;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = Haze; RenderSettings.fogStartDistance = 45f; RenderSettings.fogEndDistance = 205f;

            var systems = new GameObject("Systems");
            var input = systems.AddComponent<RunnerInput>(); var flow = systems.AddComponent<GameFlow>(); Wire(flow, ("input", input)); SetBool(flow, "menuFirst", true);
            var player = new GameObject("Runner"); var motor = player.AddComponent<RunnerMotor>(); Wire(motor, ("config", config), ("input", input), ("flow", flow));
            var hero = (GameObject)PrefabUtility.InstantiatePrefab(heroPrefab, player.transform); Wire(hero.GetComponent<HeroAnimator>(), ("motor", motor), ("flow", flow));
            Wire(new GameObject("Track").AddComponent<TrackStreamer>(), ("settings", track), ("player", player.transform), ("flow", flow));
            var field = new GameObject("Obstacles").AddComponent<ObstacleField>(); var pickups = new GameObject("Pickups").AddComponent<PickupField>();
            Wire(field, ("set", obstacles), ("runner", motor), ("flow", flow), ("pickups", pickups));
            var chaser = ((GameObject)PrefabUtility.InstantiatePrefab(policePrefab)).GetComponent<PoliceChaser>(); Wire(chaser, ("motor", motor), ("flow", flow), ("obstacles", field), ("hero", hero.GetComponent<HeroAnimator>())); BuildStart(motor);
            var ready = new SerializedObject(flow); ready.FindProperty("readyTime").floatValue = 1.75f; ready.ApplyModifiedPropertiesWithoutUndo();      // the opening scene

            var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.color = Sun; sun.intensity = 1.55f; sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.75f;
            sun.transform.rotation = Quaternion.Euler(44f, 38f, 0f); RenderSettings.sun = sun;

            var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" }.GetComponent<Camera>();
            cam.nearClipPlane = 0.2f; cam.farClipPlane = 260f; cam.allowHDR = true;
            var extra = cam.GetUniversalAdditionalCameraData(); extra.renderPostProcessing = true; extra.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            var chase = cam.gameObject.AddComponent<RunnerCamera>(); Wire(chase, ("target", motor), ("flow", flow));
            var so = new SerializedObject(chase); so.FindProperty("offset").vector3Value = new Vector3(0f, 2.85f, -4.35f); so.ApplyModifiedPropertiesWithoutUndo();     // closer than the neon city: the hero is the star
            cam.transform.SetPositionAndRotation(new Vector3(0f, 3.15f, -5.2f), Quaternion.Euler(8.4f, 0f, 0f));

            Crossflow(cam.transform);

            var volume = new GameObject("Post").AddComponent<Volume>(); volume.isGlobal = true; volume.sharedProfile = Post();
            var powers = player.AddComponent<RunnerPowers>(); var score = systems.AddComponent<RunScore>(); var sound = new GameObject("Audio").AddComponent<AudioDirector>();
            var parts = hero.GetComponentsInChildren<Transform>(true).ToDictionary(t => t, t => t.name);
            GameObject Part(string n) => parts.First(p => p.Value == n).Key.gameObject;
            Wire(powers, ("motor", motor), ("flow", flow), ("obstacles", field), ("pickups", pickups), ("catalog", catalog), ("shield", Part("WornShield")), ("jetpack", Part("WornJetpack")), ("magnet", Part("WornMagnet")), ("flames", Part("Flames").GetComponent<ParticleSystem>()), ("wind", Wind(player.transform)));
            var sky2 = BuildWeather(systems, motor, flow, sun, hero, out var weather); BuildAir(motor, flow, field, weather, sky2);
            Wire(pickups, ("runner", motor), ("flow", flow), ("powers", powers), ("coinMesh", things["Coin"].GetComponent<MeshFilter>().sharedMesh), ("coinMaterial", mats["K_Coin"]), ("sparkle", Sparkle(pickups.transform)));
            WireAll(pickups, "powerPrefabs", PowerUps.Skip(1).Select(n => things[n]));
            Wire(score, ("motor", motor), ("flow", flow), ("pickups", pickups), ("powers", powers), ("weather", weather));
            Wire(systems.AddComponent<GraphicsLevel>(), ("view", cam), ("sun", sun));
            Sounds(sound, ("flow", flow), ("motor", motor), ("obstacles", field), ("pickups", pickups), ("powers", powers), ("weather", weather), ("sky", sky2)); BuildHappenings(motor, flow, field, sound, mats);
            BuildUi(flow, motor, score, powers, sound, catalog, hero.GetComponent<OutfitView>(), weather, field);
            var hud = UnityEngine.Object.FindAnyObjectByType<RunHud>(FindObjectsInactive.Include); Wire(hud, ("police", chaser)); var late = new SerializedObject(hud); late.FindProperty("cardDelay").floatValue = 4.2f; late.ApplyModifiedPropertiesWithoutUndo();     // the catch is seen first
            BuildTalk(systems, flow, motor, field, pickups, powers, chaser, weather, sound); BuildMood(systems, flow, motor, chaser, weather, hero);
            Canvas.ForceUpdateCanvases(); EditorSceneManager.SaveScene(scene, ScenePath);
            // Karachi is the game now; the neon city stays in the build as a second environment.
            EditorBuildSettings.scenes = new[] { ScenePath, NeonCityBuilder.ScenePath }.Where(File.Exists).Select(p => new EditorBuildSettingsScene(p, true)).ToArray();
            Pipeline();
            PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/NeonDash/Art/UI/app_icon.png") }, IconKind.Any);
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
    }
}
