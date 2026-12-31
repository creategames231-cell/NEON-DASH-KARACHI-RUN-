using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NeonDash.EditorTools
{
    /// <summary>Rebuilds textures, materials, chunk prefabs, runner prefab and the Run scene from the Blender kit.
    /// Safe to run again: assets are updated in place, so references and hand-tuned config values survive.</summary>
    public static class NeonCityBuilder
    {
        const string Root = "Assets/NeonDash/";
        const string Tex = Root + "Art/Textures/", Mats = Root + "Art/Materials/", Kit = Root + "Art/Kit/", Prefabs = Root + "Prefabs/", Data = Root + "Data/";
        public const string ScenePath = Root + "Scenes/Run.unity";
        const float ChunkLength = 40f;

        /// <summary>The game as players get it.</summary>
        [MenuItem("Neon Dash/Build Windows Player")]
        public static string BuildWindows() => Windows("Builds/Windows/NeonDash.exe", BuildOptions.None);

        /// <summary>For AgentScripts/perf.sh: only a development build can log its frame times.</summary>
        [MenuItem("Neon Dash/Build Windows Player (Measuring)")]
        public static string BuildWindowsMeasuring() => Windows("Builds/WindowsDev/NeonDash.exe", BuildOptions.Development);

        static string Windows(string to, BuildOptions options)
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(x => x.enabled).Select(x => x.path).ToArray(), locationPathName = to,
                target = BuildTarget.StandaloneWindows64, options = options
            });
            return $"{report.summary.result}, {report.summary.totalErrors} errors, {report.summary.totalSize / 1048576} MB, {report.summary.totalTime.TotalSeconds:F0} s";
        }

        /// <summary>APK for installing straight on a phone. Signed with the debug key; a store release needs its own key.</summary>
        [MenuItem("Neon Dash/Build Android APK")]
        public static string BuildAndroid()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android)) return "Android Build Support is not installed. Add it in Unity Hub: Installs > 6000.7.1f1 > Add modules > Android.";
            var android = UnityEditor.Build.NamedBuildTarget.Android;
            PlayerSettings.SetApplicationIdentifier(android, "com.neondash.karachirun");
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP); PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            EditorUserBuildSettings.buildAppBundle = false;
            Directory.CreateDirectory("Builds/Android");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(x => x.enabled).Select(x => x.path).ToArray(), locationPathName = "Builds/Android/NeonDash.apk",
                target = BuildTarget.Android, targetGroup = BuildTargetGroup.Android, options = BuildOptions.None
            });
            return $"{report.summary.result}, {report.summary.totalErrors} errors, {report.summary.totalSize / 1048576} MB, {report.summary.totalTime.TotalSeconds:F0} s";
        }

        [MenuItem("Neon Dash/Build Everything")]
        public static string BuildAll()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return "cancelled";
            // Opened first: a scene change unloads unused assets, which would turn references held here into null.
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            BuildTextures();
            var mats = BuildMaterials();
            var chunks = BuildChunks(mats);
            var runner = BuildRunner(mats);
            BuildScene(scene, chunks, runner);
            AssetDatabase.SaveAssets();
            return $"built {mats.Count} materials, {chunks.Length} chunks, scene {ScenePath}";
        }

        // ------------------------------------------------------------ textures
        static void BuildTextures()
        {
            Facade("FacadeBlue", Palette.FacadeBlue, 11, 0.42f, 0.3f);
            Facade("FacadeViolet", Palette.FacadeViolet, 23, 0.36f, 0.5f);
            Facade("FacadeWarm", Palette.FacadeWarm, 37, 0.5f, 0.8f);
            Paint("Grain", 256, 256, (x, y) => { float n = Tiled(x, y, 256, 8) * 0.5f + Tiled(x, y, 256, 32) * 0.3f + Tiled(x, y, 256, 128) * 0.2f; float v = Mathf.Lerp(0.62f, 1f, n); return new Color(v, v, v); });
            Paint("Paving", 256, 256, (x, y) =>
            {
                bool gap = x % 64 < 2 || (y + (x / 64 % 2) * 64) % 128 < 2;
                float v = gap ? 0.45f : Mathf.Lerp(0.78f, 1f, Tiled(x, y, 256, 32)) * (0.9f + 0.1f * Hash(x / 64, (y + (x / 64 % 2) * 64) / 128 % 2, 5));
                return new Color(v, v, v);
            });
            Paint("Hazard", 64, 64, (x, y) => (x + y) % 64 < 32 ? Palette.Yellow : Palette.DarkMetal);
            Paint("Shop", 512, 256, (x, y) =>
            {
                int bay = x / 128; float u = x % 128 / 128f, v = y / 256f;
                Color c = Color.Lerp(Palette.WindowWarm, bay % 2 == 0 ? Palette.Magenta : Palette.Cyan, 0.25f + 0.35f * Hash(bay, 1, 3)) * Mathf.Lerp(0.35f, 0.95f, v);
                if (v < 0.62f && v > 0.08f && (y % 40 < 5 || Hash(x / 9, y / 40, 9) < 0.45f && y % 40 < 8 + 24 * Hash(x / 9, y / 40, 4))) c *= 0.35f;   // shelves with goods
                if (u < 0.03f || u > 0.97f || Mathf.Abs(v - 0.8f) < 0.012f) c = Palette.DarkMetal;
                c.a = 1f; return c;
            });
            Paint("Sky", 2048, 1024, Sky, false);
            AssetDatabase.Refresh();
            foreach (var f in Directory.GetFiles(Tex, "*.png"))
            {
                var imp = (TextureImporter)AssetImporter.GetAtPath(f.Replace('\\', '/'));
                bool sky = f.EndsWith("Sky.png");
                if (imp.mipmapEnabled == !sky && imp.maxTextureSize == 2048 && imp.anisoLevel == (sky ? 1 : 6)) continue;
                imp.mipmapEnabled = !sky; imp.maxTextureSize = 2048; imp.anisoLevel = sky ? 1 : 6;
                imp.wrapMode = TextureWrapMode.Repeat; imp.wrapModeV = sky ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                imp.textureCompression = sky ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Compressed;
                imp.SaveAndReimport();
            }
        }

        static void Facade(string name, Color wall, int seed, float litShare, float warmShare)
        {
            // 8 bays by 8 floors; one tile covers 24 x 28 m.
            Color Pixel(int x, int y, bool emission)
            {
                int cx = x / 64, cy = y / 64, px = x % 64, py = y % 64;
                bool window = px >= 9 && px < 55 && py >= 14 && py < 54, mullion = px is 31 or 32 || py == 40;
                if (!window || mullion) return emission ? Color.black : wall * (py < 5 ? 0.7f : Mathf.Lerp(0.88f, 1.05f, Tiled(x, y, 512, 64)));
                float r = Hash(cx, cy, seed);
                bool lit = r < litShare;
                Color glow = Hash(cx, cy, seed + 1) < warmShare ? Palette.WindowWarm : Palette.WindowCool;
                if (Hash(cx, cy, seed + 2) < 0.07f) glow = Palette.Magenta;
                float level = lit ? Mathf.Lerp(0.35f, 1f, Hash(cx, cy, seed + 3)) * Mathf.Lerp(0.6f, 1f, (py - 14) / 40f) : 0.03f;
                if (lit && Hash(cx, cy, seed + 4) < 0.4f && px < 9 + 46 * Hash(cx, cy, seed + 5) * 0.6f) level *= 0.35f;    // curtain
                return emission ? glow * level : Palette.Visor * 1.4f;
            }
            Paint(name, 512, 512, (x, y) => Pixel(x, y, false));
            Paint(name + "_Glow", 512, 512, (x, y) => Pixel(x, y, true));
        }

        static Color Sky(int x, int y)
        {
            float u = x / 2048f, elev = (y / 1024f - 0.5f) * 180f;
            Color c = elev <= 0f ? Palette.Haze
                : elev < 14f ? Color.Lerp(Palette.Haze, Color.Lerp(Palette.Horizon, Palette.SkyMid, 0.45f), elev / 14f)
                : Color.Lerp(Color.Lerp(Palette.Horizon, Palette.SkyMid, 0.45f), Palette.SkyTop, Mathf.Pow(Mathf.Clamp01((elev - 14f) / 45f), 0.6f));
            if (elev > 12f && Hash(x, y, 77) > 0.9988f) c += Palette.WindowCool * (0.2f + 0.7f * Hash(x, y, 78)) * Mathf.Clamp01((elev - 12f) / 20f);
            // Moon straight ahead (+z is u = 0.25 in the panoramic shader).
            float dx = (u - 0.25f) * 360f * Mathf.Cos(elev * Mathf.Deg2Rad), dy = elev - 21f, d = Mathf.Sqrt(dx * dx + dy * dy);
            c += Palette.Magenta * 0.35f * Mathf.Exp(-d / 7f);
            float crater = Tiled(x, y, 2048, 64) * 0.6f + Tiled(x, y, 2048, 160) * 0.4f;
            c = Color.Lerp(c, Color.Lerp(Palette.Lamp, Palette.Horizon, 0.15f + 0.35f * crater), Mathf.Clamp01((5.2f - d) * 5f));
            // Two layers of far skyline.
            for (int layer = 0; layer < 2; layer++)
            {
                int w = layer == 0 ? 22 : 34, id = x / w;
                float top = (layer == 0 ? 6f : 2.5f) + Mathf.Pow(Hash(id, layer, 91), 2f) * (layer == 0 ? 11f : 8f);
                if (elev < 0f || elev > top || x % w < 2) continue;
                c = Color.Lerp(Palette.Haze, Palette.SkyMid, layer == 0 ? 0.35f : 0.12f);
                if (x % 4 < 2 && y % 5 < 2 && Hash(x / 4, y / 5, 13 + layer) < 0.3f) c += Color.Lerp(Palette.WindowWarm, Palette.Cyan, Hash(x / 4, y / 5, 5)) * 0.35f * Mathf.Clamp01(elev / 4f);
            }
            c.a = 1f; return c;
        }

        internal static float Hash(int x, int y, int s)
        {
            unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + s * 1274126177); h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xFFFFFF) / (float)0x1000000; }
        }

        internal static float Tiled(int x, int y, int size, int cells)
        {
            float fx = x * cells / (float)size, fy = y * cells / (float)size; int ix = (int)fx, iy = (int)fy;
            float tx = Mathf.SmoothStep(0, 1, fx - ix), ty = Mathf.SmoothStep(0, 1, fy - iy);
            float H(int a, int b) => Hash(a % cells, b % cells, cells);
            return Mathf.Lerp(Mathf.Lerp(H(ix, iy), H(ix + 1, iy), tx), Mathf.Lerp(H(ix, iy + 1), H(ix + 1, iy + 1), tx), ty);
        }

        static void Paint(string name, int w, int h, Func<int, int, Color> f, bool srgbOpaque = true)
        {
            Directory.CreateDirectory(Tex);
            var t = new Texture2D(w, h, TextureFormat.RGB24, false);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * w + x] = f(x, y);
            t.SetPixels(px);
            File.WriteAllBytes(Tex + name + ".png", t.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(t);
        }

        // ------------------------------------------------------------ materials
        static Dictionary<string, Material> BuildMaterials()
        {
            Directory.CreateDirectory(Mats);
            var d = new Dictionary<string, Material>();
            Material Lit(string n, Color c, float smooth, float metal = 0f, string map = null, Vector2? tile = null)
            {
                var m = Asset(Mats + n + ".mat", () => new Material(Shader.Find("Universal Render Pipeline/Lit")));
                m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
                if (map != null) { m.SetTexture("_BaseMap", Load(map)); m.SetTextureScale("_BaseMap", tile ?? Vector2.one); }
                d[n] = m; return m;
            }
            void Glow(Material m, Color c, float power, string map = null)
            {
                m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission;   // 6.7+: this flag drives _EMISSION
                m.SetColor("_EmissionColor", c.linear * power);
                if (map != null) m.SetTexture("_EmissionMap", Load(map));
            }
            var white = Vector4.one;
            Lit("Ballast", Palette.Asphalt * 1.25f, 0.62f, 0f, "Grain", Vector2.one * 0.35f);
            Lit("Concrete", Palette.Concrete, 0.28f, 0f, "Grain", Vector2.one * 0.3f);
            Lit("Paving", Palette.Concrete * 0.85f, 0.5f, 0f, "Paving", Vector2.one * 0.5f);
            Lit("DarkMetal", Palette.DarkMetal * 1.3f, 0.55f, 0.4f);
            Lit("Rail", Palette.Rail, 0.78f, 0.75f);
            Lit("SignBack", Palette.DarkMetal * 0.7f, 0.4f);
            Lit("Foliage", Palette.Foliage, 0.15f, 0f, "Grain", Vector2.one * 1.5f);
            Lit("Hazard", white, 0.3f, 0f, "Hazard", Vector2.one * 1.2f);
            foreach (var f in new[] { "FacadeBlue", "FacadeViolet", "FacadeWarm" })
                Glow(Lit(f, white, 0.45f, 0f, f, new Vector2(1f / 24f, 1f / 28f)), white, 1.35f, f + "_Glow");
            Glow(Lit("ShopGlass", white * 0.2f, 0.85f, 0f, "Shop", new Vector2(1f / 10f, 1f / 5f)), white, 1.15f, "Shop");
            void Neon(string n, Color c, float p) => Glow(Lit(n, c * 0.4f, 0.3f), c, p);
            Neon("NeonCyan", Palette.Cyan, 2.4f); Neon("NeonMagenta", Palette.Magenta, 2.8f); Neon("NeonYellow", Palette.Yellow, 2.2f);
            Neon("NeonViolet", Palette.Violet, 2.8f); Neon("LampWhite", Palette.Lamp, 2.2f);
            Lit("RunnerJacket", Palette.Jacket, 0.35f); Lit("RunnerPants", Palette.Pants, 0.3f); Lit("RunnerShoe", Palette.Shoe, 0.45f);
            Lit("RunnerShell", Palette.Shell, 0.62f); Lit("RunnerVisor", Palette.Visor, 0.95f, 0.5f);
            Neon("RunnerGlow", Palette.Cyan, 2.6f);
            foreach (var m in d.Values) EditorUtility.SetDirty(m);
            return d;
        }

        static Texture2D Load(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + n + ".png") ?? throw new Exception("missing texture " + n);

        internal static T Asset<T>(string path, Func<T> make) where T : UnityEngine.Object
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a != null) return a;
            a = make(); AssetDatabase.CreateAsset(a, path); return a;
        }

        // ------------------------------------------------------------ kit
        static Dictionary<string, MeshRenderer> LoadKit(string file)
        {
            AssetDatabase.ImportAsset(Kit + file, ImportAssetOptions.ForceSynchronousImport);    // pick up a fresh Blender export
            var imp = (ModelImporter)AssetImporter.GetAtPath(Kit + file);
            if (!imp.isReadable || imp.importAnimation || imp.animationType != ModelImporterAnimationType.None)
            {
                imp.isReadable = true; imp.importAnimation = false; imp.animationType = ModelImporterAnimationType.None;
                imp.importCameras = imp.importLights = false; imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<GameObject>(Kit + file).GetComponentsInChildren<MeshRenderer>().ToDictionary(r => r.name);
        }

        static Material[] Remap(MeshRenderer r, Dictionary<string, Material> mats) =>
            r.sharedMaterials.Select(m => mats.TryGetValue(m.name, out var x) ? x : throw new Exception($"no material for '{m.name}' on {r.name}")).ToArray();

        // left (near, far), right (near, far), overhead piece, overhead z
        static readonly (string l, string r, string over, float z)[] Layouts =
        {
            ("AB", "DF", "Gantry", 20f), ("CF", "BE", null, 0f), ("ED", "FC", "Bridge", 20f),
            ("BA", "CD", "Billboard", 21f), ("DC", "AB", null, 0f), ("FE", "EA", "Gantry", 21f),
        };

        static GameObject[] BuildChunks(Dictionary<string, Material> mats)
        {
            Directory.CreateDirectory(Prefabs);
            var kit = LoadKit("ND_CityKit.fbx");
            var result = new GameObject[Layouts.Length];
            for (int i = 0; i < Layouts.Length; i++)
            {
                var (l, r, over, z) = Layouts[i];
                var place = new List<(string, float)> { ("Track", 0f) };
                for (int k = 0; k < 2; k++) { place.Add(($"Building_{l[k]}_L", k * 20f)); place.Add(($"Building_{r[k]}_R", k * 20f)); }
                if (over != null) place.Add((over, z));
                var mesh = Merge(kit, mats, place, out var used);
                string name = $"Chunk_{i + 1:00}", meshPath = Prefabs + name + "_Mesh.asset";
                var stored = Asset(meshPath, () => new Mesh());
                EditorUtility.CopySerialized(mesh, stored); stored.name = name + "_Mesh"; UnityEngine.Object.DestroyImmediate(mesh);
                var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                go.GetComponent<MeshFilter>().sharedMesh = stored;
                var mr = go.GetComponent<MeshRenderer>();
                mr.sharedMaterials = used; mr.shadowCastingMode = ShadowCastingMode.Off; mr.lightProbeUsage = LightProbeUsage.Off;
                result[i] = PrefabUtility.SaveAsPrefabAsset(go, Prefabs + name + ".prefab");
                UnityEngine.Object.DestroyImmediate(go);
            }
            return result;
        }

        /// <summary>One mesh per chunk with one submesh per material: about 15 draw calls instead of about 50.</summary>
        internal static Mesh Merge(Dictionary<string, MeshRenderer> kit, Dictionary<string, Material> mats, List<(string, float)> place, out Material[] used)
        {
            var by = new Dictionary<Material, List<CombineInstance>>();
            foreach (var (name, z) in place)
            {
                var r = kit[name]; var ms = Remap(r, mats); var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                for (int s = 0; s < ms.Length; s++)
                {
                    if (!by.TryGetValue(ms[s], out var list)) by[ms[s]] = list = new List<CombineInstance>();
                    list.Add(new CombineInstance { mesh = mesh, subMeshIndex = s, transform = Matrix4x4.Translate(Vector3.forward * z) * r.transform.localToWorldMatrix });
                }
            }
            var parts = by.Values.Select(l => { var m = new Mesh { indexFormat = IndexFormat.UInt32 }; m.CombineMeshes(l.ToArray(), true, true); return m; }).ToArray();
            var final = new Mesh();
            if (parts.Sum(p => p.vertexCount) > 65000) final.indexFormat = IndexFormat.UInt32;
            final.CombineMeshes(parts.Select(p => new CombineInstance { mesh = p }).ToArray(), false, false);
            final.RecalculateBounds();
            foreach (var p in parts) UnityEngine.Object.DestroyImmediate(p);
            used = by.Keys.ToArray();
            return final;
        }

        // ------------------------------------------------------------ runner
        static GameObject BuildRunner(Dictionary<string, Material> mats)
        {
            var kit = LoadKit("ND_Runner.fbx");
            var root = new GameObject("RunnerModel");
            var rig = root.AddComponent<RunnerRig>();
            Transform Joint(string n, Transform parent, Vector3 at, string part)
            {
                var j = new GameObject(n).transform; j.SetParent(parent, false); j.localPosition = at;
                var src = kit["R_" + part];
                var g = new GameObject(part, typeof(MeshFilter), typeof(MeshRenderer)); g.transform.SetParent(j, false);
                g.transform.SetLocalPositionAndRotation(src.transform.position, src.transform.rotation); g.transform.localScale = src.transform.lossyScale;
                g.GetComponent<MeshFilter>().sharedMesh = src.GetComponent<MeshFilter>().sharedMesh;
                g.GetComponent<MeshRenderer>().sharedMaterials = Remap(src, mats);
                return j;
            }
            rig.hips = Joint("Hips", root.transform, new Vector3(0, 0.95f, 0), "Pelvis");
            rig.spine = Joint("Spine", rig.hips, new Vector3(0, 0.10f, 0), "Torso");
            rig.head = Joint("Head", rig.spine, new Vector3(0, 0.51f, 0), "Head");
            for (int s = -1; s <= 1; s += 2)
            {
                string side = s < 0 ? "L" : "R";
                var arm = Joint("Arm" + side, rig.spine, new Vector3(s * 0.235f, 0.385f, 0), "UpperArm");
                var fore = Joint("Forearm" + side, arm, new Vector3(0, -0.275f, 0), "Forearm");
                var thigh = Joint("Thigh" + side, rig.hips, new Vector3(s * 0.092f, -0.02f, 0), "Thigh");
                var shin = Joint("Shin" + side, thigh, new Vector3(0, -0.42f, 0), "Shin");
                var foot = Joint("Foot" + side, shin, new Vector3(0, -0.42f, 0), "Foot");
                if (s < 0) (rig.armL, rig.foreL, rig.thighL, rig.shinL, rig.footL) = (arm, fore, thigh, shin, foot);
                else (rig.armR, rig.foreR, rig.thighR, rig.shinR, rig.footR) = (arm, fore, thigh, shin, foot);
            }
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, Prefabs + "RunnerModel.prefab");
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }

        // ------------------------------------------------------------ scene
        static void BuildScene(UnityEngine.SceneManagement.Scene scene, GameObject[] chunks, GameObject runnerPrefab)
        {
            Directory.CreateDirectory(Data); Directory.CreateDirectory(Root + "Scenes");
            var config = Asset(Data + "RunnerConfig.asset", ScriptableObject.CreateInstance<RunnerConfig>);
            var track = Asset(Data + "Track_NeonCity.asset", ScriptableObject.CreateInstance<TrackSettings>);
            track.chunks = chunks; track.chunkLength = ChunkLength; EditorUtility.SetDirty(track);

            var sky = Asset(Mats + "Sky.mat", () => new Material(Shader.Find("Skybox/Panoramic")));
            sky.SetTexture("_MainTex", Load("Sky"));
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Color.Lerp(Palette.Violet, Palette.KeyLight, 0.4f) * 0.75f;
            RenderSettings.ambientEquatorColor = Color.Lerp(Palette.Haze, Palette.Horizon, 0.35f) * 1.1f;
            RenderSettings.ambientGroundColor = Palette.Haze * 0.7f;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = Palette.Haze;
            RenderSettings.fogStartDistance = 45f; RenderSettings.fogEndDistance = 215f;

            var systems = new GameObject("Systems");
            var input = systems.AddComponent<RunnerInput>();
            var flow = systems.AddComponent<GameFlow>(); Wire(flow, ("input", input));

            var player = new GameObject("Runner");
            var motor = player.AddComponent<RunnerMotor>(); Wire(motor, ("config", config), ("input", input), ("flow", flow));
            var model = (GameObject)PrefabUtility.InstantiatePrefab(runnerPrefab, player.transform);
            Wire(model.GetComponent<RunnerRig>(), ("motor", motor));

            var streamer = new GameObject("Track").AddComponent<TrackStreamer>(); Wire(streamer, ("settings", track), ("player", player.transform));

            var sun = new GameObject("Key Light").AddComponent<Light>();
            sun.type = LightType.Directional; sun.color = Palette.KeyLight; sun.intensity = 1.15f; sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.8f;
            sun.transform.rotation = Quaternion.Euler(52f, 28f, 0f); RenderSettings.sun = sun;

            var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" }.GetComponent<Camera>();
            cam.nearClipPlane = 0.2f; cam.farClipPlane = 300f; cam.allowHDR = true;
            var extra = cam.GetUniversalAdditionalCameraData(); extra.renderPostProcessing = true; extra.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            Wire(cam.gameObject.AddComponent<RunnerCamera>(), ("target", motor));
            cam.transform.SetPositionAndRotation(new Vector3(0, 3.15f, -5.2f), Quaternion.Euler(8.4f, 0, 0));

            var volume = new GameObject("Post").AddComponent<Volume>(); volume.isGlobal = true; volume.sharedProfile = Post();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { ScenePath, KarachiBuilder.ScenePath }.Where(File.Exists).OrderBy(p => p == ScenePath).Select(p => new EditorBuildSettingsScene(p, true)).ToArray();
            Pipeline();
            PlayerSettings.productName = "Neon Dash"; PlayerSettings.runInBackground = true;
        }

        static VolumeProfile Post()
        {
            var p = Asset(Data + "Post_NeonCity.asset", ScriptableObject.CreateInstance<VolumeProfile>);
            T Get<T>() where T : VolumeComponent
            {
                if (p.TryGet(out T c)) return c;
                c = p.Add<T>(true); c.name = typeof(T).Name; AssetDatabase.AddObjectToAsset(c, p); return c;
            }
            Get<Tonemapping>().mode.Override(TonemappingMode.Neutral);
            var b = Get<Bloom>(); b.intensity.Override(0.75f); b.threshold.Override(0.95f); b.scatter.Override(0.62f); b.downscale.Override(BloomDownscaleMode.Quarter); b.maxIterations.Override(5);
            Get<Vignette>().intensity.Override(0.2f);
            var g = Get<ColorAdjustments>(); g.saturation.Override(10f); g.contrast.Override(8f); g.postExposure.Override(0.15f);
            EditorUtility.SetDirty(p);
            return p;
        }

        /// <summary>Budget settings for integrated graphics: one short shadow cascade, no extra lights, no SSAO.</summary>
        internal static void Pipeline()
        {
            foreach (var path in new[] { "Assets/Settings/PC_RPAsset.asset", "Assets/Settings/Mobile_RPAsset.asset" })
            {
                var a = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
                a.shadowDistance = 24f; a.shadowCascadeCount = 1; a.supportsHDR = true; a.msaaSampleCount = 1;
                var so = new SerializedObject(a);
                so.FindProperty("m_AdditionalLightsRenderingMode").intValue = 0;
                so.FindProperty("m_MainLightShadowmapResolution").intValue = 1024;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(a);
            }
            foreach (var r in new[] { "Assets/Settings/PC_Renderer.asset", "Assets/Settings/Mobile_Renderer.asset" })
                foreach (var f in AssetDatabase.LoadAllAssetsAtPath(r).OfType<ScriptableRendererFeature>())
                    if (f.GetType().Name.Contains("AmbientOcclusion")) { f.SetActive(false); EditorUtility.SetDirty(f); }
        }

        internal static void Wire(UnityEngine.Object target, params (string field, UnityEngine.Object value)[] refs)
        {
            var so = new SerializedObject(target);
            foreach (var (field, value) in refs)
            {
                if (value == null) throw new Exception($"{target.GetType().Name}.{field} would be empty");
                (so.FindProperty(field) ?? throw new Exception($"{target.GetType().Name}.{field} missing")).objectReferenceValue = value;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
