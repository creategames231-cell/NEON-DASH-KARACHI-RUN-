using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.UI;
using static NeonDash.EditorTools.NeonCityBuilder;

namespace NeonDash.EditorTools
{
    /// <summary>Second half of the Karachi builder: coins, power-ups, shop data, sounds and all screens.</summary>
    public static partial class KarachiBuilder
    {
        const string Ui = Root + "Art/UI/", Snd = Root + "Audio/";
        /// <summary>Coin first, then the order of the PowerUp enum.</summary>
        static readonly string[] PowerUps = { "Coin", "Magnet", "Shield", "DoubleCoins", "SpeedBoost", "Jetpack" };
        static readonly string[] Icons = { "coin", "magnet", "shield", "double", "boost", "jetpack" };

        static void SetBool(UnityEngine.Object o, string field, bool v) { var so = new SerializedObject(o); so.FindProperty(field).boolValue = v; so.ApplyModifiedPropertiesWithoutUndo(); }

        static void WireAll(UnityEngine.Object target, string field, IEnumerable<UnityEngine.Object> values)
        {
            var so = new SerializedObject(target); var p = so.FindProperty(field) ?? throw new Exception($"{target.GetType().Name}.{field} missing"); var list = values.ToArray();
            p.arraySize = list.Length; for (int i = 0; i < list.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = list[i] != null ? list[i] : throw new Exception($"{field}[{i}] would be empty");
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ------------------------------------------------------------ patterns
        static ObstaclePattern[] Patterns()
        {
            ObstaclePattern P(string name, float gap, float from, float weight, params string[] rows) => new ObstaclePattern { name = name, gap = gap, from = from, weight = weight, rows = rows };
            return new[]
            {
                P("Zigzag", 1.15f, 100f, 1.2f, "D.D", ".DD", "D.D", "DD."),
                P("Hurdles", 1.2f, 150f, 1f, "DJD", "DJD", "DJD"),
                P("Jump then slide", 1.25f, 250f, 1.2f, "DJD", "DSD", "DJD"),
                P("Rickshaw rush", 1.1f, 200f, 1.3f, "MM.", ".MM", "M.M"),
                P("Bus stand", 1.35f, 400f, 0.8f, "P.P", "PJP", "P.P"),
                P("Low bridge", 1.1f, 300f, 0.9f, "SSS", "J.J"),
                P("Market crowd", 1.05f, 600f, 1f, "JDJ", "D.D", "SDS", ".D."),
            };
        }

        // ------------------------------------------------------------ shop data
        static ShopCatalog Catalog()
        {
            string path = Data + "ShopCatalog.asset"; bool fresh = !File.Exists(path);
            var c = Asset(path, ScriptableObject.CreateInstance<ShopCatalog>);
            if (fresh)
            {
                PowerInfo I(string n, float s, float more, int col) => new PowerInfo { name = n, seconds = s, extraPerLevel = more, color = Hex(col) };
                c.powers = new[] { I("Magnet", 8f, 2f, 0xFF6B5E), I("Shield", 15f, 3f, 0x5BE08F), I("Double Coins", 10f, 2f, 0xFFD23A), I("Speed Chai", 4.5f, 0.8f, 0xFFB057), I("Jetpack", 6f, 1f, 0x7CC8FF) };
                Outfit F(string n, int cloth, int trim, int price) => new Outfit { name = n, cloth = Hex(cloth), trim = Hex(trim), price = price };
                c.outfits = new[] { F("Classic White", 0xF7F7F4, 0xF0F0ED, 0), F("Sky Blue", 0x9CC4E4, 0xE9F2F8, 300), F("Desert Sand", 0xCDB083, 0x6E5230, 500), F("Bottle Green", 0x1E5B42, 0xE3C15A, 800), F("Midnight Black", 0x25262B, 0x9A9CA3, 1200), F("Royal Maroon", 0x6E1626, 0xE3C15A, 1800) };
            }
            CoatOffers(c);
            for (int i = 0; i < c.powers.Length; i++) c.powers[i].icon = Sprite("icon_" + Icons[i + 1]);
            EditorUtility.SetDirty(c); return c;
        }

        // ------------------------------------------------------------ pickups and what the hero wears
        static GameObject Thing(string piece, Dictionary<string, MeshRenderer> kit, Dictionary<string, Material> mats)
        {
            var mesh = Merge(kit, mats, new List<(string, float)> { (piece, 0f) }, out var used);
            var go = new GameObject("Pickup_" + piece, typeof(MeshFilter), typeof(MeshRenderer)); go.GetComponent<MeshFilter>().sharedMesh = Store(mesh, go.name);
            var mr = go.GetComponent<MeshRenderer>(); mr.sharedMaterials = used; mr.shadowCastingMode = ShadowCastingMode.Off; mr.lightProbeUsage = LightProbeUsage.Off; mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            if (piece != "Coin")
            {
                var glow = Particles("Glow", go.transform, Vector3.zero, 0.7f, 0f, 0.2f, 1.5f, 3f, Hex(0xFFE9A0), true, 6); var m = glow.main; m.startColor = new Color(1f, 0.88f, 0.5f, 0.35f);
            }
            var p = Fresh(go, go.name); UnityEngine.Object.DestroyImmediate(go); return p;
        }

        static Material Glow()
        {
            var m = Asset(Mats + "Glow.mat", () => new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")));
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Ui + "glow.png")); m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 2f); m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.One); m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3000; m.SetOverrideTag("RenderType", "Transparent"); EditorUtility.SetDirty(m); return m;
        }

        static ParticleSystem Particles(string name, Transform parent, Vector3 at, float life, float speed, float sizeMin, float sizeMax, float rate, Color color, bool auto, int max)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.localPosition = at; var ps = go.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main; m.startLifetime = life; m.startSpeed = speed; m.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax); m.startColor = color; m.maxParticles = max; m.playOnAwake = auto; m.loop = true; m.simulationSpace = ParticleSystemSimulationSpace.Local;
            var e = ps.emission; e.rateOverTime = rate; var s = ps.shape; s.enabled = false;
            var c = ps.colorOverLifetime; c.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) }); c.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = Glow(); r.shadowCastingMode = ShadowCastingMode.Off; return ps;
        }

        /// <summary>Gold sparks where something was picked up.</summary>
        static ParticleSystem Sparkle(Transform parent)
        {
            var p = Particles("Sparkle", parent, Vector3.zero, 0.45f, 3.2f, 0.10f, 0.26f, 0f, Hex(0xFFD75A), true, 120);
            var s = p.shape; s.enabled = true; s.shapeType = ParticleSystemShapeType.Sphere; s.radius = 0.15f; var m = p.main; m.gravityModifier = 0.8f; return p;
        }

        static ParticleSystem Wind(Transform runner)
        {
            var p = Particles("Wind", runner, new Vector3(0f, 1.9f, 9f), 0.5f, 34f, 0.05f, 0.11f, 70f, new Color(1f, 1f, 1f, 0.55f), false, 60);
            p.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); var s = p.shape; s.enabled = true; s.shapeType = ParticleSystemShapeType.Cone; s.angle = 2f; s.radius = 3f; s.radiusThickness = 0.35f;
            var r = p.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.lengthScale = 14f; r.velocityScale = 0.02f; return p;
        }

        static void Gear(GameObject hero, Animator a, Dictionary<string, GameObject> things)
        {
            Transform chest = a.GetBoneTransform(HumanBodyBones.UpperChest) ?? a.GetBoneTransform(HumanBodyBones.Chest), hand = a.GetBoneTransform(HumanBodyBones.RightHand);
            Vector3 right = Vector3.ProjectOnPlane(a.GetBoneTransform(HumanBodyBones.RightUpperLeg).position - a.GetBoneTransform(HumanBodyBones.LeftUpperLeg).position, Vector3.up).normalized, fwd = Vector3.Cross(right, Vector3.up);
            GameObject Put(string name, string piece, Transform bone, Vector3 at, float scale)
            {
                var g = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); var from = things[piece];
                g.GetComponent<MeshFilter>().sharedMesh = from.GetComponent<MeshFilter>().sharedMesh; g.GetComponent<MeshRenderer>().sharedMaterials = from.GetComponent<MeshRenderer>().sharedMaterials; g.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                g.transform.SetPositionAndRotation(at, Quaternion.LookRotation(fwd)); g.transform.localScale = Vector3.one * scale; g.transform.SetParent(bone, true); return g;
            }
            var pack = Put("WornJetpack", "Jetpack", chest, chest.position - fwd * 0.24f - Vector3.up * 0.02f, 0.85f);
            var flames = Particles("Flames", pack.transform, Vector3.zero, 0.22f, 5f, 0.22f, 0.4f, 90f, new Color(1f, 0.55f, 0.12f, 0.9f), false, 60);
            flames.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); flames.transform.localPosition = new Vector3(0f, -0.45f, 0f); var s = flames.shape; s.enabled = true; s.shapeType = ParticleSystemShapeType.Box; s.scale = new Vector3(0.4f, 0.04f, 0.04f);
            flames.transform.SetParent(chest, true);       // keeps burning out after the pack is hidden
            Put("WornMagnet", "Magnet", hand, hand.position + fwd * 0.02f - Vector3.up * 0.12f, 0.5f);
            var bubble = GameObject.CreatePrimitive(PrimitiveType.Sphere); bubble.name = "WornShield"; UnityEngine.Object.DestroyImmediate(bubble.GetComponent<Collider>());
            var mat = Asset(Mats + "Bubble.mat", () => new Material(Shader.Find("NeonDash/Bubble"))); mat.SetColor("_BaseColor", new Color(0.35f, 1f, 0.62f, 0.85f)); EditorUtility.SetDirty(mat);
            bubble.GetComponent<MeshRenderer>().sharedMaterial = mat; bubble.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            bubble.transform.SetParent(hero.transform, false); bubble.transform.localPosition = new Vector3(0f, 0.95f, 0f); bubble.transform.localScale = new Vector3(1.7f, 2.15f, 1.7f);
            foreach (var g in new[] { bubble, pack }) g.SetActive(false); hero.GetComponentsInChildren<Transform>(true).First(t => t.name == "WornMagnet").gameObject.SetActive(false);
        }

        // ------------------------------------------------------------ sound
        static void Sounds(AudioDirector a, params (string, UnityEngine.Object)[] parts)
        {
            AudioClip C(string n, bool music = false)
            {
                string path = Snd + n + (music ? ".ogg" : ".wav"); var imp = (AudioImporter)AssetImporter.GetAtPath(path) ?? throw new Exception("missing " + path); var s = imp.defaultSampleSettings; bool loop = n.EndsWith("_loop");
                var type = music ? AudioClipLoadType.Streaming : loop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad; var format = music ? AudioCompressionFormat.Vorbis : loop ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
                if (s.loadType != type || s.compressionFormat != format || !s.preloadAudioData) { s.preloadAudioData = true; s.loadType = type; s.compressionFormat = format; s.quality = 0.6f; imp.defaultSampleSettings = s; imp.SaveAndReimport(); }
                return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            }
            Wire(a, parts);
            Wire(a, ("menuMusic", C("music_menu", true)), ("runMusic", C("music_run", true)), ("street", C("street_loop")), ("jet", C("jet_loop")), ("coin", C("coin")), ("jump", C("jump")), ("slide", C("slide")), ("land", C("land")),
                ("stepA", C("step1")), ("stepB", C("step2")), ("crash", C("crash")), ("power", C("power")), ("powerEnd", C("power_end")), ("shieldBreak", C("shield_break")), ("boost", C("boost")), ("horn", C("horn")), ("rain", C("rain_loop")), ("whistle", C("whistle")), ("thunder", C("thunder")), ("splash", C("splash")), ("busHorn", C("bus_horn")), ("airBrake", C("air_brake")), ("cartBell", C("cart_bell")), ("siren", C("siren_loop")), ("tea", C("tea_loop")), ("click", C("click")), ("buy", C("buy")));
            var ears = a.gameObject.AddComponent<StreetEars>(); Wire(a, ("ears", ears)); Wire(ears, parts.Where(p => p.Item1 is "flow" or "motor" or "obstacles").ToArray()); Wire(ears, ("rickshaw", C("rickshaw_loop")), ("bus", C("bus_loop")), ("bike", C("bike_loop")), ("whoosh", C("whoosh")));
        }

        // ------------------------------------------------------------ screens
        static Sprite Sprite(string n)
        {
            string path = Ui + n + ".png"; var imp = (TextureImporter)AssetImporter.GetAtPath(path) ?? throw new Exception("missing " + path);
            Vector4 border = n.StartsWith("btn_") ? new Vector4(40, 44, 40, 40) : n == "panel" ? Vector4.one * 44f : n == "plate" ? Vector4.one * 32f : n == "band" ? new Vector4(44, 4, 44, 44) : Vector4.zero;
            var wrap = n == "strip" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            if (imp.textureType != TextureImporterType.Sprite || imp.spriteImportMode != SpriteImportMode.Single || imp.spriteBorder != border || imp.wrapMode != wrap)
            {
                imp.textureType = TextureImporterType.Sprite; imp.spriteImportMode = SpriteImportMode.Single; imp.spriteBorder = border; imp.mipmapEnabled = n.StartsWith("icon_") || n == "logo"; imp.alphaIsTransparency = true; imp.wrapMode = wrap;
                imp.textureCompression = TextureImporterCompression.CompressedHQ; var s = new TextureImporterSettings(); imp.ReadTextureSettings(s); s.spriteMeshType = SpriteMeshType.FullRect; imp.SetTextureSettings(s); imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static void BuildUi(GameFlow flow, RunnerMotor motor, RunScore score, RunnerPowers powers, AudioDirector sound, ShopCatalog catalog, OutfitView hero, WeatherDirector weather, ObstacleField obstacles)
        {
            var root = new GameObject("UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)); root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var sc = root.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1080, 1080); sc.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            var hud = root.AddComponent<RunHud>(); var menu = root.AddComponent<MenuScreens>();
            var font = AssetDatabase.LoadAssetAtPath<Font>(Ui + "LilitaOne-Regular.ttf") ?? throw new Exception("font missing");
            Color ink = Hex(0x10231A), green = Hex(0x0F6B3F), gold = Hex(0xFFD23A), dark = new Color(0.04f, 0.10f, 0.07f, 0.72f), brown = Hex(0x7A5410);
            Vector2 tl = new Vector2(0, 1), tr = Vector2.one, mid = Vector2.one * 0.5f, low = new Vector2(0.5f, 0f), top = new Vector2(0.5f, 1f), left = new Vector2(0f, 0.5f), rightMid = new Vector2(1f, 0.5f);

            RectTransform Rect(string n, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
            {
                var r = new GameObject(n, typeof(RectTransform)).GetComponent<RectTransform>(); r.SetParent(parent, false); r.anchorMin = r.anchorMax = r.pivot = anchor; r.anchoredPosition = pos; r.sizeDelta = size; return r;
            }
            RectTransform Full(string n, Transform parent) { var r = Rect(n, parent, mid, Vector2.zero, Vector2.zero); r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; return r; }
            Image Pic(string n, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, string sprite, Color? c = null, bool hit = false, float corner = 1f)
            {
                var i = Rect(n, parent, anchor, pos, size).gameObject.AddComponent<Image>(); i.sprite = Sprite(sprite); i.type = i.sprite.border == Vector4.zero ? Image.Type.Simple : Image.Type.Sliced; i.pixelsPerUnitMultiplier = corner; i.color = c ?? Color.white; i.raycastTarget = hit; return i;
            }
            Text Label(string n, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, string text, int px, Color c, TextAnchor align = TextAnchor.MiddleCenter, bool outline = false)
            {
                var t = Rect(n, parent, anchor, pos, size).gameObject.AddComponent<Text>(); t.font = font; t.fontSize = px; t.color = c; t.alignment = align; t.text = text; t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
                if (outline) { var o = t.gameObject.AddComponent<Outline>(); o.effectColor = new Color(0f, 0f, 0f, 0.65f); o.effectDistance = new Vector2(3f, -3f); }
                return t;
            }
            Button Press(string n, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, string sprite, string text, int px, string icon = null)
            {
                var im = Pic(n, parent, anchor, pos, size, sprite, null, true, size.y < 90f ? 1.5f : 1f); var b = im.gameObject.AddComponent<Button>(); b.navigation = new Navigation { mode = Navigation.Mode.None };
                float shift = icon != null && text != "" ? px * 0.62f : 0f; Color ic = sprite == "btn_gold" ? ink : Color.white;
                if (icon != null) Pic("Icon", b.transform, text == "" ? mid : left, text == "" ? new Vector2(0, 5) : new Vector2(px * 0.62f, 5), Vector2.one * (text == "" ? size.y * 0.52f : px * 1.05f), "icon_" + icon, ic);
                if (text != "") Label("Text", b.transform, mid, new Vector2(shift, 6), size, text, px, ic); return b;
            }
            void On(Button b, UnityEngine.Events.UnityAction act) => UnityEventTools.AddPersistentListener(b.onClick, act);
            void Adapt(Component c, Vector2 wideAnchor, Vector2 widePos, float wideScale, Vector2 tallAnchor, Vector2 tallPos, float tallScale)
            {
                var a = c.gameObject.AddComponent<AspectPlace>(); a.wide = new AspectPlace.Place { anchor = wideAnchor, position = widePos, scale = wideScale }; a.tall = new AspectPlace.Place { anchor = tallAnchor, position = tallPos, scale = tallScale };
            }

            // ---- while running
            var play = Full("Playing", root.transform); play.gameObject.AddComponent<SafeArea>();
            var plate = Pic("Score", play, tl, new Vector2(26, -26), new Vector2(300, 132), "plate", dark);
            var points = Label("Points", plate.transform, tl, new Vector2(26, -12), new Vector2(250, 66), "0", 62, Color.white, TextAnchor.MiddleLeft); var metres = Label("Metres", plate.transform, tl, new Vector2(28, -80), new Vector2(250, 36), "0 m", 32, gold, TextAnchor.MiddleLeft);
            var purse = Pic("Coins", play, tl, new Vector2(26, -170), new Vector2(200, 68), "plate", dark); Pic("Icon", purse.transform, left, new Vector2(8, 0), Vector2.one * 54f, "icon_coin"); var coins = Label("Count", purse.transform, left, new Vector2(74, 0), new Vector2(110, 60), "0", 42, Color.white, TextAnchor.MiddleLeft); coins.rectTransform.pivot = new Vector2(0f, 0.5f);
            var list = Rect("Powers", play, tl, new Vector2(26, -252), new Vector2(250, 400)); var stack = list.gameObject.AddComponent<VerticalLayoutGroup>(); stack.spacing = 8f; stack.childControlHeight = stack.childControlWidth = stack.childForceExpandHeight = stack.childForceExpandWidth = false;
            var rows = new List<GameObject>(); var bars = new List<Image>();
            for (int i = 0; i < PowerTimers.Kinds; i++)
            {
                var row = Pic("Power_" + PowerUps[i + 1], list, tl, Vector2.zero, new Vector2(230, 62), "plate", dark); Pic("Icon", row.transform, left, new Vector2(8, 0), Vector2.one * 50f, "icon_" + Icons[i + 1]);
                Pic("Back", row.transform, left, new Vector2(68, 0), new Vector2(144, 18), "plate", new Color(1f, 1f, 1f, 0.22f), false, 4f); var bar = Rect("Bar", row.transform, left, new Vector2(68, 0), new Vector2(144, 18)).gameObject.AddComponent<Image>();
                bar.sprite = Sprite("plate"); bar.type = Image.Type.Filled; bar.fillMethod = Image.FillMethod.Horizontal; bar.color = catalog.powers[i].color; bar.raycastTarget = false; row.gameObject.SetActive(false); rows.Add(row.gameObject); bars.Add(bar);
            }
            On(Press("Pause", play, tr, new Vector2(-26, -26), new Vector2(110, 112), "btn_green", "", 40, "pause"), hud.Pause);
            var toast = Label("Toast", play, new Vector2(0.5f, 0.72f), Vector2.zero, new Vector2(900, 120), "", 92, gold, TextAnchor.MiddleCenter, true); toast.rectTransform.pivot = mid; toast.gameObject.SetActive(false);
            var hint = Pic("Hint", play, low, new Vector2(0, 122), new Vector2(880, 96), "plate", dark); Label("Keys", hint.transform, mid, Vector2.zero, new Vector2(860, 60), "Swipe  or  A / D  lanes    SPACE  jump    S  slide", 34, Color.white);

            var fly = Press("Fly", play, new Vector2(1f, 0f), new Vector2(-30, 70), new Vector2(176, 176), "btn_gold", "", 40, "jetpack"); On(fly, hud.Fly); fly.transform.Find("Icon").GetComponent<Image>().color = Color.white; ((RectTransform)fly.transform.Find("Icon")).sizeDelta = Vector2.one * 128f;
            var flyCount = Label("Count", fly.transform, new Vector2(1f, 0f), new Vector2(-14, 12), new Vector2(80, 50), "x1", 46, Color.white, TextAnchor.MiddleRight, true); var flyKey = Label("Key", fly.transform, tl, new Vector2(16, -8), new Vector2(50, 46), "F", 38, ink, TextAnchor.MiddleLeft); fly.gameObject.SetActive(false);

            // the weather of this run and the coat he wears, green when they fit, red when they do not
            var sign = Pic("Weather", play, tr, new Vector2(-26, -152), new Vector2(82, 82), "plate", dark); var signIcon = Pic("Icon", sign.transform, rightMid, new Vector2(-8, 0), Vector2.one * 66f, "icon_sun"); var signCoat = Pic("Coat", sign.transform, left, new Vector2(8, 0), Vector2.one * 62f, "icon_raincoat");
            // police naka: which lane is open
            var naka = Pic("Naka", play, top, new Vector2(0, -24), new Vector2(430, 176), "plate", new Color(0.05f, 0.11f, 0.25f, 0.88f)); Label("Title", naka.transform, top, new Vector2(0, -8), new Vector2(420, 52), "POLICE NAKA!", 46, gold); var gates = new List<Image>(); var marks = new List<Image>();
            for (int i = 0; i < 3; i++) { var gate = Pic("Lane " + i, naka.transform, mid, new Vector2((i - 1) * 132, -28), new Vector2(118, 98), "plate", Color.red); gates.Add(gate); marks.Add(Pic("Mark", gate.transform, mid, Vector2.zero, Vector2.one * 74f, "icon_cross")); }
            naka.gameObject.SetActive(false);

            // What the next run brings and the right clothes for it, in one press. In the menu and after a run.
            WeatherPanel Forecast(Transform parent, Vector2 anchor, Vector2 pos)
            {
                var p = Pic("Forecast", parent, anchor, pos, new Vector2(640, 138), "plate", Hex(0xF1E6C8)); var icon = Pic("Icon", p.transform, left, new Vector2(16, 0), Vector2.one * 100f, "icon_sun");
                var head = Label("Title", p.transform, tl, new Vector2(130, -10), new Vector2(330, 44), "", 37, ink, TextAnchor.MiddleLeft); var say = Label("Line", p.transform, tl, new Vector2(130, -54), new Vector2(330, 34), "", 25, Hex(0xA3341C), TextAnchor.MiddleLeft); var now = Label("Live", p.transform, tl, new Vector2(130, -90), new Vector2(330, 34), "", 25, green, TextAnchor.MiddleLeft);
                var b = Press("Dress", p.transform, rightMid, new Vector2(-14, 0), new Vector2(172, 88), "btn_gold", "WEAR", 36, "coin"); b.transform.Find("Icon").GetComponent<Image>().color = Color.white; var w = p.gameObject.AddComponent<WeatherPanel>(); On(b, w.Press);
                Wire(w, ("weather", weather), ("catalog", catalog), ("sound", sound), ("icon", icon), ("face", b.GetComponent<Image>()), ("coin", b.transform.Find("Icon").GetComponent<Image>()), ("title", head), ("line", say), ("live", now), ("action", b.transform.Find("Text").GetComponent<Text>()), ("button", b.gameObject), ("buyable", Sprite("btn_gold")), ("tooDear", Sprite("btn_grey")), ("chosen", Sprite("btn_green")));
                WireAll(w, "icons", WeatherIcons.Select(n => Sprite("icon_" + n))); return w;
            }

            // ---- pause and game over
            var panel = Full("Card Screen", root.transform); var shade = panel.gameObject.AddComponent<Image>(); shade.color = new Color(0.02f, 0.06f, 0.04f, 0.55f);
            var card = Pic("Card", panel, mid, Vector2.zero, new Vector2(700, 610), "panel", null, true); Pic("Band", card.transform, top, new Vector2(0, -12), new Vector2(676, 128), "band"); var strip = Strip(card.transform, new Vector2(0, -140), 676);
            var title = Label("Title", card.transform, top, new Vector2(0, -20), new Vector2(660, 112), "GAME OVER", 78, gold); var result = Label("Result", card.transform, top, new Vector2(0, -178), new Vector2(660, 116), "0", 116, ink);
            var line = Label("Line", card.transform, top, new Vector2(0, -298), new Vector2(660, 46), "", 40, green); var best = Label("Best", card.transform, top, new Vector2(0, -350), new Vector2(660, 40), "", 32, brown);
            var resume = Press("Resume", card.transform, low, new Vector2(0, 194), new Vector2(600, 116), "btn_green", "RESUME", 52, "play"); On(resume, hud.Pause);
            On(Press("Restart", card.transform, low, new Vector2(-88, 50), new Vector2(424, 124), "btn_red", "RUN AGAIN", 52), hud.Restart); On(Press("Home", card.transform, low, new Vector2(222, 50), new Vector2(156, 124), "btn_gold", "", 50, "home"), hud.Home);
            RectTransform Strip(Transform parent, Vector2 pos, float width) { var i = Rect("Strip", parent, top, pos, new Vector2(width, 22)).gameObject.AddComponent<Image>(); i.sprite = Sprite("strip"); i.type = Image.Type.Tiled; i.pixelsPerUnitMultiplier = 1.45f; i.raycastTarget = false; return i.rectTransform; }

            var forecast = Forecast(card.transform, low, new Vector2(0, 192));
            Wire(hud, ("obstacles", obstacles), ("weather", weather), ("sound", sound), ("weatherPlate", sign), ("weatherIcon", signIcon), ("coatIcon", signCoat), ("naka", naka.gameObject), ("shutMark", Sprite("icon_cross")), ("openMark", Sprite("icon_up")), ("forecast", forecast.gameObject));
            WireAll(hud, "weatherIcons", WeatherIcons.Select(n => Sprite("icon_" + n))); WireAll(hud, "coatIcons", CoatIcons.Select(n => Sprite("icon_" + n))); WireAll(hud, "nakaLanes", gates); WireAll(hud, "nakaMarks", marks);
            Wire(hud, ("flow", flow), ("runner", motor), ("score", score), ("powers", powers), ("play", play.gameObject), ("hint", hint.gameObject), ("points", points), ("metres", metres), ("coins", coins), ("toast", toast), ("flyButton", fly.gameObject), ("flyKey", flyKey.gameObject), ("flyCount", flyCount), ("panel", panel.gameObject), ("resumeButton", resume.gameObject), ("card", card.rectTransform), ("title", title), ("result", result), ("resultLine", line), ("resultBest", best));
            WireAll(hud, "powerRows", rows); WireAll(hud, "powerBars", bars); panel.gameObject.SetActive(false); play.gameObject.SetActive(false);

            // ---- main menu
            var menuRoot = Full("Menu", root.transform); menuRoot.gameObject.AddComponent<SafeArea>();
            var home = Full("Home", menuRoot);
            var logo = Pic("Logo", home, mid, Vector2.zero, new Vector2(1000, 470), "logo"); Adapt(logo, new Vector2(1f, 1f), new Vector2(-70, -110), 0.86f, top, new Vector2(0, -272), 0.86f);
            Adapt(Forecast(home, tl, Vector2.zero), tl, new Vector2(40, -112), 1f, top, new Vector2(0, -122), 1f);
            var play1 = Press("Play", home, mid, Vector2.zero, new Vector2(560, 180), "btn_red", "PLAY", 104, "play"); On(play1, menu.Play); Adapt(play1, new Vector2(1f, 0f), new Vector2(-220, 330), 1f, low, new Vector2(0, 330), 1.05f);
            var shopB = Press("Shop", home, mid, Vector2.zero, new Vector2(270, 128), "btn_gold", "SHOP", 52, "shop"); On(shopB, menu.Shop); Adapt(shopB, new Vector2(1f, 0f), new Vector2(-510, 170), 1f, low, new Vector2(-155, 150), 1.05f);
            var setB = Press("Settings", home, mid, Vector2.zero, new Vector2(270, 128), "btn_green", "SETUP", 48, "gear"); On(setB, menu.Settings); Adapt(setB, new Vector2(1f, 0f), new Vector2(-220, 170), 1f, low, new Vector2(155, 150), 1.05f);
            var bestM = Label("Best", home, tl, new Vector2(40, -40), new Vector2(600, 56), "", 42, Color.white, TextAnchor.MiddleLeft, true);
            var pocket = Pic("Wallet", menuRoot, tr, new Vector2(-30, -26), new Vector2(270, 78), "plate", dark); Pic("Icon", pocket.transform, left, new Vector2(8, 0), Vector2.one * 62f, "icon_coin"); var wallet = Label("Count", pocket.transform, rightMid, new Vector2(-26, 0), new Vector2(170, 60), "0", 46, gold, TextAnchor.MiddleRight);

            // ---- shop
            RectTransform Sheet(string n, string name, Vector2 size)
            {
                var page = Full(n, menuRoot); var c = Pic("Card", page, mid, Vector2.zero, size, "panel", null, true); Adapt(c, new Vector2(1f, 0.5f), new Vector2(-40, -34), 1f, low, new Vector2(0, 40), 1f);
                Pic("Band", c.transform, top, new Vector2(0, -12), new Vector2(size.x - 24, 104), "band"); Strip(c.transform, new Vector2(0, -116), size.x - 24); Label("Title", c.transform, top, new Vector2(0, -16), new Vector2(500, 96), name, 64, gold);
                On(Press("Back", c.transform, tl, new Vector2(26, -20), new Vector2(98, 88), "btn_red", "", 40, "back"), menu.Home); return page;
            }
            var shop = Sheet("Shop", "SHOP", new Vector2(960, 930)); var sheet = shop.GetChild(0);
            var tabP = Press("Tab Powers", sheet, top, new Vector2(-298, -152), new Vector2(290, 84), "btn_green", "POWER-UPS", 36); On(tabP, menu.Powers); var tabO = Press("Tab Outfits", sheet, top, new Vector2(0, -152), new Vector2(290, 84), "btn_grey", "OUTFITS", 36); On(tabO, menu.Outfits); var tabC = Press("Tab Coats", sheet, top, new Vector2(298, -152), new Vector2(290, 84), "btn_grey", "COATS", 36); On(tabC, menu.Coats);
            var pageP = Rect("Powers", sheet, top, new Vector2(0, -250), new Vector2(900, 650)); var pageO = Rect("Outfits", sheet, top, new Vector2(0, -250), new Vector2(900, 650)); var pageC = Rect("Coats", sheet, top, new Vector2(0, -250), new Vector2(900, 650));
            List<Text> prices = new List<Text>(), infos = new List<Text>(), wearText = new List<Text>(); List<Image> pips = new List<Image>(), buys = new List<Image>(), wears = new List<Image>();
            for (int i = 0; i < PowerTimers.Kinds; i++)
            {
                var row = Pic("Row_" + PowerUps[i + 1], pageP, top, new Vector2(0, -i * 109), new Vector2(884, 102), "plate", Hex(0xF1E6C8)); Pic("Icon", row.transform, left, new Vector2(18, 0), Vector2.one * 82f, "icon_" + Icons[i + 1]);
                Label("Name", row.transform, tl, new Vector2(130, -8), new Vector2(360, 48), catalog.powers[i].name, 42, ink, TextAnchor.MiddleLeft); infos.Add(Label("Time", row.transform, tl, new Vector2(500, -10), new Vector2(110, 44), "8 s", 30, green, TextAnchor.MiddleRight));
                for (int p = 0; p < catalog.MaxLevel; p++) pips.Add(Pic("Level", row.transform, tl, new Vector2(130 + p * 96, -65), new Vector2(86, 20), "plate", null, false, 3f));
                var b = Press("Buy", row.transform, rightMid, new Vector2(-16, 0), new Vector2(218, 86), "btn_gold", "150", 40, "coin"); UnityEventTools.AddIntPersistentListener(b.onClick, menu.Upgrade, i); b.transform.Find("Icon").GetComponent<Image>().color = Color.white; prices.Add(b.transform.Find("Text").GetComponent<Text>()); buys.Add(b.GetComponent<Image>());
            }
            // one jetpack to use at any moment, apart from the ones found on the road
            var jetRow = Pic("Row_OwnJet", pageP, top, new Vector2(0, -5 * 109), new Vector2(884, 102), "plate", Hex(0xBFE3F2)); Pic("Icon", jetRow.transform, left, new Vector2(18, 0), Vector2.one * 82f, "icon_jetpack");
            Label("Name", jetRow.transform, tl, new Vector2(130, -8), new Vector2(360, 48), "Buy a Jetpack", 42, ink, TextAnchor.MiddleLeft); Label("How", jetRow.transform, tl, new Vector2(130, -56), new Vector2(480, 36), "Tap its button in a run to fly", 28, green, TextAnchor.MiddleLeft);
            var jetCount = Label("Count", jetRow.transform, tl, new Vector2(500, -8), new Vector2(110, 48), "x0", 42, green, TextAnchor.MiddleRight);
            var jetBuy = Press("Buy", jetRow.transform, rightMid, new Vector2(-16, 0), new Vector2(218, 86), "btn_gold", "200", 40, "coin"); On(jetBuy, menu.BuyJet); jetBuy.transform.Find("Icon").GetComponent<Image>().color = Color.white;
            for (int i = 0; i < catalog.outfits.Length; i++)
            {
                var tile = Pic("Outfit_" + i, pageO, tl, new Vector2(8 + i % 3 * 298, -(i / 3) * 322), new Vector2(286, 310), "plate", Hex(0xF1E6C8)); var o = catalog.outfits[i];
                Pic("Trim", tile.transform, top, new Vector2(0, -18), new Vector2(132, 132), "plate", o.trim); Pic("Cloth", tile.transform, top, new Vector2(0, -26), new Vector2(116, 116), "plate", o.cloth); Label("Name", tile.transform, top, new Vector2(0, -156), new Vector2(280, 44), o.name, 32, ink);
                var b = Press("Wear", tile.transform, low, new Vector2(0, 14), new Vector2(250, 88), "btn_gold", "WEAR", 38); UnityEventTools.AddIntPersistentListener(b.onClick, menu.Wear, i); wearText.Add(b.transform.Find("Text").GetComponent<Text>()); wears.Add(b.GetComponent<Image>());
            }

            List<Text> coatText = new List<Text>(); List<Image> coatFace = new List<Image>();
            for (int i = 0; i < catalog.coats.Length; i++)
            {
                var tile = Pic("Coat_" + (i + 1), pageC, tl, new Vector2(8 + i * 447, 0), new Vector2(435, 530), "plate", Hex(i == 0 ? 0xCFE4EE : 0xE2E6F2)); var c = catalog.coats[i];
                Pic("Icon", tile.transform, top, new Vector2(0, -20), Vector2.one * 230f, "icon_" + CoatIcons[i]); Pic("For", tile.transform, tl, new Vector2(18, -18), Vector2.one * 84f, "icon_" + WeatherIcons[i + 2]); Label("Name", tile.transform, top, new Vector2(0, -262), new Vector2(420, 54), c.name, 46, ink);
                Label("Use", tile.transform, top, new Vector2(0, -318), new Vector2(420, 40), c.use, 30, green); Label("Extra", tile.transform, top, new Vector2(0, -358), new Vector2(420, 40), "+25% coins in " + (i == 0 ? "the rain" : "the cold"), 30, brown);
                var b = Press("Wear", tile.transform, low, new Vector2(0, 18), new Vector2(330, 96), "btn_gold", "WEAR", 42); UnityEventTools.AddIntPersistentListener(b.onClick, menu.WearCoat, i + 1); coatText.Add(b.transform.Find("Text").GetComponent<Text>()); coatFace.Add(b.GetComponent<Image>());
            }
            Label("Note", pageC, top, new Vector2(0, -556), new Vector2(880, 60), "Worn over any outfit. Take it off on hot days!", 32, ink);

            // ---- settings
            var settings = Sheet("Settings", "SETUP", new Vector2(860, 900)); var desk = settings.GetChild(0); var lv = new List<Image>();
            Slider Volume(string n, string icon, float y)
            {
                Label("Name", desk, tl, new Vector2(150, y), new Vector2(300, 50), n, 42, ink, TextAnchor.MiddleLeft); Pic("Icon", desk, tl, new Vector2(56, y - 14), Vector2.one * 70f, "icon_" + icon, green);
                var r = Rect(n + " Slider", desk, tl, new Vector2(150, y - 60), new Vector2(640, 56)); var hit = r.gameObject.AddComponent<Image>(); hit.color = Color.clear; var s = r.gameObject.AddComponent<Slider>(); s.navigation = new Navigation { mode = Navigation.Mode.None };
                var back = Pic("Back", r, mid, Vector2.zero, new Vector2(640, 24), "plate", Hex(0xD5CBB2), false, 3f); var area = Rect("Fill Area", r, mid, Vector2.zero, new Vector2(640, 24)); var fill = Pic("Fill", area, mid, Vector2.zero, Vector2.zero, "plate", Hex(0x159552), false, 3f);
                var slide = Rect("Handle Area", r, mid, Vector2.zero, new Vector2(600, 56)); var knob = Pic("Handle", slide, mid, Vector2.zero, new Vector2(60, 0), "icon_coin", null, true); s.fillRect = fill.rectTransform; s.handleRect = knob.rectTransform; s.targetGraphic = knob; s.value = 0.7f; return s;
            }
            var music = Volume("Music", "music", -180); UnityEventTools.AddPersistentListener(music.onValueChanged, menu.SetMusic); var effects = Volume("Sound", "sound", -320); UnityEventTools.AddPersistentListener(effects.onValueChanged, menu.SetSound); var speech = Volume("Voices", "sound", -460); UnityEventTools.AddPersistentListener(speech.onValueChanged, menu.SetVoice);
            Label("Graphics", desk, tl, new Vector2(150, -602), new Vector2(300, 50), "Graphics", 42, ink, TextAnchor.MiddleLeft); Pic("Icon", desk, tl, new Vector2(56, -600), Vector2.one * 64f, "icon_gear", green);
            for (int i = 0; i < 3; i++) { var b = Press("Level " + i, desk, tl, new Vector2(52 + i * 256, -680), new Vector2(244, 96), "btn_grey", new[] { "LOW", "MEDIUM", "HIGH" }[i], 40); UnityEventTools.AddIntPersistentListener(b.onClick, menu.SetLevel, i); lv.Add(b.GetComponent<Image>()); }
            Label("Credits", desk, low, new Vector2(0, 34), new Vector2(780, 60), "Animations: Quaternius   Textures: Poly Haven   Body: MakeHuman   Weather: Open-Meteo.com   Voices: Chatterbox, Piper, Kokoro", 20, brown);

            Wire(menu, ("flow", flow), ("sound", sound), ("catalog", catalog), ("hero", hero), ("menu", menuRoot.gameObject), ("home", home.gameObject), ("shop", shop.gameObject), ("settings", settings.gameObject), ("wallet", wallet), ("best", bestM), ("powersPage", pageP.gameObject), ("outfitsPage", pageO.gameObject),
                ("coatsPage", pageC.gameObject), ("coatsTab", tabC.GetComponent<Image>()),
                ("jetPrice", jetBuy.transform.Find("Text").GetComponent<Text>()), ("jetCount", jetCount), ("jetButton", jetBuy.GetComponent<Image>()), ("powersTab", tabP.GetComponent<Image>()), ("outfitsTab", tabO.GetComponent<Image>()), ("buyable", Sprite("btn_gold")), ("tooDear", Sprite("btn_grey")), ("chosen", Sprite("btn_green")), ("music", music), ("effects", effects), ("voices", speech));
            WireAll(menu, "powerPrices", prices); WireAll(menu, "powerInfo", infos); WireAll(menu, "outfitPrices", wearText); WireAll(menu, "powerPips", pips); WireAll(menu, "powerButtons", buys); WireAll(menu, "outfitButtons", wears); WireAll(menu, "coatPrices", coatText); WireAll(menu, "coatButtons", coatFace); WireAll(menu, "levels", lv);
            pocket.transform.SetAsLastSibling(); shop.gameObject.SetActive(false); settings.gameObject.SetActive(false); pageO.gameObject.SetActive(false); pageC.gameObject.SetActive(false);
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }
    }
}
