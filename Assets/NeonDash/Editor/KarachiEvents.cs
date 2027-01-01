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
    /// <summary>Sixth part of the Karachi builder: what stands round a naka, the announced street events, and the people at the roadside who move.</summary>
    public static partial class KarachiBuilder
    {
        static readonly Color Red = new Color(1f, 0.05f, 0.04f), Blue = new Color(0.05f, 0.2f, 1f), Amber = new Color(1f, 0.42f, 0.03f);

        /// <summary>Only the traffic, the naka and the events, then the scene.</summary>
        public static string BuildTraffic()
        {
            if (!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return "cancelled";
            UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Single);
            var mats = Materials(); var people = new People(Clips(), mats); try { Actors(mats); BuildObstacles(LoadKit(Art + "ND_KarachiTraffic.fbx"), mats, people); } finally { people.Dispose(); }
            return BuildSceneOnly();
        }

        // ------------------------------------------------------------ lamps
        /// <summary>Flashing lamps as one mesh of glowing squares that face the runner; road: their light on the wet or dry asphalt.</summary>
        static GameObject Lamps(string name, Transform parent, params (Vector3 at, float size, Color c, bool road)[] lamps)
        {
            var m = Asset(Mats + "Beacon.mat", () => new Material(Shader.Find("NeonDash/Beacon"))); m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Ui + "glow.png")); EditorUtility.SetDirty(m);
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var c = new List<Color>(); var t = new List<int>();
            foreach (var l in lamps)
            {
                int n = v.Count; float h = l.size * 0.5f; Vector3 up = l.road ? Vector3.forward * h * 1.7f : Vector3.up * h, side = Vector3.right * h;
                foreach (var (x, y) in new[] { (-1, -1), (-1, 1), (1, 1), (1, -1) }) { v.Add(l.at + side * x + up * y); uv.Add(new Vector2(x * 0.5f + 0.5f, y * 0.5f + 0.5f)); c.Add(l.c); }
                t.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
            }
            var mesh = new Mesh(); mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetColors(c); mesh.SetTriangles(t, 0); mesh.RecalculateBounds();
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(parent, false); go.GetComponent<MeshFilter>().sharedMesh = Store(mesh, name); Plainly(go.GetComponent<MeshRenderer>(), m); return go;
        }

        static void Plainly(MeshRenderer r, params Material[] m) { r.sharedMaterials = m; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; }

        /// <summary>One piece of a kit as an object of its own. shift: metres forward.</summary>
        static GameObject Solid(string name, Dictionary<string, MeshRenderer> kit, Dictionary<string, Material> mats, string piece, float shift = 0f, params MeshRenderer[] riders)
        {
            var parts = new Dictionary<string, MeshRenderer>(kit); var place = new List<(string, float)> { (piece, shift) }; for (int i = 0; i < riders.Length; i++) { parts["rider" + i] = riders[i]; place.Add(("rider" + i, shift)); }
            var mesh = Merge(parts, mats, place, out var used); var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); go.GetComponent<MeshFilter>().sharedMesh = Store(mesh, name);
            var r = go.GetComponent<MeshRenderer>(); Plainly(r, used); r.shadowCastingMode = ShadowCastingMode.On; r.receiveShadows = true; return go;
        }

        // ------------------------------------------------------------ people who move
        /// <summary>Straight legs and a quiet back; the arms are given by the clip.</summary>
        static void Easy(Poser p, float s, float lean = 0f)
        {
            p.Hips(p.B(HumanBodyBones.Hips).position.y - 0.012f - 0.004f * s); p.Turn(HumanBodyBones.Spine, lean); p.Turn(HumanBodyBones.Chest, -2f - 2f * s); p.Turn(HumanBodyBones.Neck, 2f + 2f * s);
            p.Leg(true, V(0.09f, -1f, 0.05f), V(0.03f, -1f, -0.06f), V(0.3f, -0.45f, 1f)); p.Leg(false, V(-0.11f, -1f, 0.01f), V(-0.05f, -1f, -0.05f), V(-0.25f, -0.45f, 1f));
        }
        static void Down(Poser p, bool right, float s) { float k = right ? 1f : -1f; p.Arm(right, V(0.22f * k, -1f, -0.04f), V(0.06f * k, -1f, 0.22f + 0.03f * s)); }

        static AnimationClip TalkClip(int kind) => PoseClip("Vendor_Talk" + kind, kind == 0 ? 1.5f : 2.3f, (p, s) =>
        {
            Easy(p, s);
            if (kind == 0) { p.Arm(true, V(0.35f, -0.80f, 0.35f), V(-0.15f + 0.35f * s, 0.05f + 0.45f * s, 0.90f)); Down(p, false, s); }
            else { p.Arm(false, V(-0.30f, -0.85f, 0.30f), V(0.25f - 0.40f * s, 0.10f + 0.20f * s, 0.90f)); p.Arm(true, V(0.65f, -0.80f, -0.25f), V(-0.70f, -0.42f, 0.42f)); p.Turn(HumanBodyBones.Head, 5f * s); }
        });
        static AnimationClip CallClip() => PoseClip("Vendor_Call", 1.2f, (p, s) => { Easy(p, s, -3f * s); for (int k = -1; k <= 1; k += 2) p.Arm(k > 0, V(0.62f * k, -0.38f, 0.62f), V(-0.62f * k, 0.72f, 0.18f + 0.05f * s)); });
        static AnimationClip BeckonClip() => PoseClip("Vendor_Beckon", 0.8f, (p, s) => { Easy(p, s); p.Arm(true, V(0.50f, -0.05f, 0.80f), V(0.05f, 0.85f - 0.95f * s, 0.55f)); Down(p, false, s); });
        static AnimationClip PourClip() => PoseClip("Vendor_Pour", 2.6f, (p, s) => { Easy(p, s, 4f); p.Arm(true, V(0.55f, 0.05f + 0.22f * s, 0.75f), V(-0.45f, 0.42f, 0.70f)); p.Arm(false, V(-0.22f, -0.90f, 0.32f - 0.04f * s), V(0.42f, 0.02f, 0.90f)); p.Turn(HumanBodyBones.Head, 14f); });
        static AnimationClip StirClip() => PoseClip("Vendor_Stir", 0.9f, (p, s) => { Easy(p, s, 8f); p.Arm(true, V(0.40f, -0.62f, 0.62f), V(-0.30f + 0.30f * s, -0.10f, 0.95f)); p.Arm(false, V(-0.22f, -0.90f, 0.32f), V(0.42f, 0.02f, 0.90f)); p.Turn(HumanBodyBones.Head, 12f); });
        static AnimationClip SipClip(bool rest) => PoseClip(rest ? "Vendor_SipRest" : "Vendor_Sip", rest ? 3.6f : 2.4f, (p, s) => { if (rest) s *= 0.06f; p.Arm(true, Vector3.Lerp(V(0.25f, -0.85f, 0.42f), V(0.42f, -0.42f, 0.80f), s), Vector3.Lerp(V(-0.20f, 0.12f, 0.95f), V(-0.55f, 0.80f, -0.08f), s)); });
        static AnimationClip PushClip() => PoseClip("Vendor_Push", 1f, (p, s) => { for (int k = -1; k <= 1; k += 2) p.Arm(k > 0, V(0.22f * k, -0.72f, 0.62f), V(0.05f * k, -0.05f, 1f)); });
        static AnimationClip SignalClip() => PoseClip("Police_Signal", 0.9f, (p, s) =>
        {
            Easy(p, s); p.Arm(true, V(0.42f, 0.25f, 0.70f), V(0.05f, 0.95f, 0.35f)); p.Aim(HumanBodyBones.RightHand, HumanBodyBones.RightMiddleProximal, 0f, 1f, 0.05f); p.Arm(false, V(-0.85f, -0.10f + 0.25f * s, 0.30f), V(-0.55f + 0.75f * s, 0.55f + 0.30f * s, 0.45f));
        });
        static AnimationClip WhistleClip() => PoseClip("Police_Whistle", 0.6f, (p, s) => { Easy(p, s, -2f * s); p.Arm(true, V(0.50f, -0.45f, 0.70f), V(-0.60f, 0.76f, 0.10f)); p.Arm(false, V(-0.75f, 0.05f, 0.65f), V(-0.35f, 0.15f + 0.35f * s, 0.90f)); });

        /// <summary>States that follow each other for ever. base2: a loop for the body while they only move the arms in the mask.</summary>
        static AnimatorController Turns(string path, (AnimationClip clip, float seconds)[] turns, AnimationClip body = null, string mask = null) => Controller(path, c =>
        {
            var sm = c.layers[0].stateMachine;
            if (body != null)
            {
                sm.defaultState = State(sm, "Body", body); sm = new AnimatorStateMachine { name = "Arms", hideFlags = HideFlags.HideInHierarchy }; AssetDatabase.AddObjectToAsset(sm, c);
                c.AddLayer(new AnimatorControllerLayer { name = "Arms", stateMachine = sm, avatarMask = AssetDatabase.LoadAssetAtPath<AvatarMask>(mask) ?? throw new Exception("missing " + mask), defaultWeight = 1f });
            }
            var states = turns.Select((t, i) => State(sm, t.clip.name + "_" + i, t.clip)).ToArray(); sm.defaultState = states[0];
            if (states.Length > 1) for (int i = 0; i < states.Length; i++) { var go = states[i].AddTransition(states[(i + 1) % states.Length]); go.hasExitTime = true; go.exitTime = turns[i].seconds / turns[i].clip.length; go.hasFixedDuration = true; go.duration = 0.3f; }
        });

        /// <summary>A pedestrian's body in another job. Saved over the old prefab, so the street pieces keep finding it.</summary>
        static GameObject Body(string name, int walker, RuntimeAnimatorController moves)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Out + $"Walker_{walker}.prefab") ?? throw new Exception("no walker " + walker)); PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = name; UnityEngine.Object.DestroyImmediate(go.GetComponent<Walker>()); go.GetComponent<Animator>().runtimeAnimatorController = moves; return go;
        }
        static GameObject Keep(GameObject go) { var p = PrefabUtility.SaveAsPrefabAsset(go, Out + "Actor_" + go.name + ".prefab"); UnityEngine.Object.DestroyImmediate(go); return p; }
        static GameObject Actor(string name, Transform parent) => (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Out + "Actor_" + name + ".prefab") ?? throw new Exception("no actor " + name), parent);

        /// <summary>Puts a thing into a hand as the clip holds it. aim: where its +Z points, as seen by the person.</summary>
        static Transform Hold(GameObject who, AnimationClip clip, float time, bool right, GameObject thing, Func<Animator, Vector3, Vector3, Vector3> aim)
        {
            var a = who.GetComponent<Animator>(); AnimationMode.StartAnimationMode(); AnimationMode.BeginSampling(); AnimationMode.SampleAnimationClip(who, clip, time * clip.length); AnimationMode.EndSampling();
            Vector3 r = Vector3.ProjectOnPlane(a.GetBoneTransform(HumanBodyBones.RightUpperLeg).position - a.GetBoneTransform(HumanBodyBones.LeftUpperLeg).position, Vector3.up).normalized, f = Vector3.Cross(r, Vector3.up);
            Transform hand = a.GetBoneTransform(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand), knuckle = a.GetBoneTransform(right ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal);
            Vector3 at = knuckle != null ? Vector3.Lerp(hand.position, knuckle.position, 0.9f) : hand.position + (hand.position - hand.parent.position).normalized * 0.07f;
            thing.transform.SetPositionAndRotation(at, Quaternion.LookRotation(aim(a, r, f))); thing.transform.SetParent(hand, true); AnimationMode.StopAnimationMode(); return thing.transform;
        }

        static void Actors(Dictionary<string, Material> mats)
        {
            var kit = LoadKit(Art + "ND_NakaMore.fbx"); var clips = Clips(); AnimationClip talk = TalkClip(0), talk2 = TalkClip(1), call = CallClip(), beckon = BeckonClip(), pour = PourClip(), stir = StirClip(), sip = SipClip(false), rest = SipClip(true);
            var seller = Turns(Out + "Vendor_Fruit.controller", new[] { (call, 2.6f), (beckon, 2.4f), (talk, 3f) }); var chat = Turns(Out + "Vendor_Chat.controller", new[] { (talk, 3.2f), (talk2, 4.6f) });
            GameObject Item(string piece) { var g = Solid("Item_" + piece, kit, mats, piece); g.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off; return g; }
            void Lively(GameObject go, params GameObject[] near) { var l = go.AddComponent<Lively>(); WireAll(l, "near", near); }

            foreach (int i in new[] { 0, 1 }) { var f = Body("FruitWala" + i, i * 4, seller); Lively(f); Keep(f); var d = Body("Driver" + i, 2 + i * 4, chat); Lively(d); Keep(d); }

            var chai = Body("ChaiWala", 2, Turns(Out + "Vendor_Chai.controller", new[] { (pour, 5.2f), (stir, 3.6f) }));
            Vector3 Across(Animator a, Vector3 r, Vector3 f) => Vector3.ProjectOnPlane(a.GetBoneTransform(HumanBodyBones.LeftHand).position - a.GetBoneTransform(HumanBodyBones.RightHand).position, Vector3.up).normalized + Vector3.down * 0.35f;
            var kettle = Hold(chai, pour, 0.25f, true, Item("Kettle"), Across); var glass = Hold(chai, pour, 0.25f, false, Item("TeaGlass"), (a, r, f) => f);
            var spout = new GameObject("Spout").transform; spout.SetParent(kettle, false); spout.localPosition = new Vector3(0f, -0.115f, 0.24f);
            var stream = GameObject.CreatePrimitive(PrimitiveType.Cylinder); stream.name = "Stream"; UnityEngine.Object.DestroyImmediate(stream.GetComponent<Collider>()); stream.transform.SetParent(chai.transform, false); Plainly(stream.GetComponent<MeshRenderer>(), Plain("Tea", Hex(0xA8662F), 0.6f));
            Wire(chai.AddComponent<TeaStream>(), ("spout", spout), ("glass", glass), ("stream", stream.transform));
            var steam = Particles("Steam", chai.transform, new Vector3(0f, 1.38f, 1.05f), 2.2f, 0f, 0.22f, 0.5f, 7f, new Color(1f, 1f, 1f, 0.10f), true, 20); var sh = steam.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(1.2f, 0.05f, 0.2f); var vel = steam.velocityOverLifetime; vel.enabled = true; vel.x = 0.08f; vel.y = 0.42f; vel.z = 0f;
            Lively(chai, steam.gameObject); Keep(chai);

            var drink = Body("Drinker", 6, Turns(Out + "Vendor_Drink.controller", new[] { (rest, 4f), (sip, 2.4f) }, clips["Sitting_Idle_Loop"], Police + "RightArm.mask")); Hold(drink, rest, 0f, true, Item("TeaGlass"), (a, r, f) => f); Lively(drink); Keep(drink);

            var walk = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Out + "Walker.controller");
            foreach (int i in new[] { 0, 1, 2 }) { var w = Body("Cross" + i, new[] { 4, 3, 0 }[i], walk); w.AddComponent<Crosser>(); Keep(w); }
            ArmsMask(); var push = Body("Pusher", 6, Turns(Out + "Vendor_Push.controller", new[] { (PushClip(), 1f) }, clips["Walk_Loop"], Out + "Arms.mask")); push.AddComponent<Crosser>(); Keep(push);

            // the officers of the naka: one holds him up and waves him down, the other blows the whistle
            var signal = SignalClip(); var whistle = WhistleClip();
            foreach (int i in new[] { 0, 1 })
            {
                var o = (GameObject)PrefabUtility.InstantiatePrefab(ImportHuman(Police + "ND_Police.fbx")); PrefabUtility.UnpackPrefabInstance(o, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction); o.name = "Officer" + i;
                foreach (var r in o.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    r.sharedMaterials = r.sharedMaterials.Select(m => AssetDatabase.LoadAssetAtPath<Material>(Police + m.name + ".mat") ?? throw new Exception("no police material " + m.name)).ToArray(); r.updateWhenOffscreen = false; r.localBounds = new Bounds(r.localBounds.center, Vector3.one * 3f);
                    r.shadowCastingMode = r.name.Contains("Body") ? ShadowCastingMode.On : ShadowCastingMode.Off; if (r.sharedMesh.lodCount > 1) r.forceMeshLod = (short)Mathf.Min(1, r.sharedMesh.lodCount - 1);
                }
                var a = o.GetComponent<Animator>(); a.applyRootMotion = false; a.cullingMode = AnimatorCullingMode.CullCompletely; var turns = new[] { (signal, 3.6f), (whistle, 2.4f) }; if (i == 1) Array.Reverse(turns); a.runtimeAnimatorController = Turns(Out + $"Officer{i}.controller", turns); Keep(o);
            }
        }

        /// <summary>The actor as the part of an obstacle that leaps out of the way when the rest is knocked off.</summary>
        static void Man(GameObject obstacle, string actor, Vector3 at, float yaw)
        {
            var p = new GameObject("Person").transform; p.SetParent(obstacle.transform, false); p.localPosition = at; Actor(actor, p).transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        }

        static GameObject Finished(GameObject go) { var p = Fresh(go, go.name); UnityEngine.Object.DestroyImmediate(go); return p; }

        /// <summary>A police pickup across the lane, its lights flashing: the third way in which a naka shuts a lane.</summary>
        static GameObject MobileLane(Dictionary<string, Material> mats)
        {
            var go = Solid("Obstacle_NakaMobile", LoadKit(Art + "ND_NakaMore.fbx"), mats, "Mobile");
            Lamps("Lamps_Mobile", go.transform, (new Vector3(-0.34f, 1.78f, -0.3f), 1.5f, Red, false), (new Vector3(0.34f, 1.78f, -0.3f), 1.5f, Blue, false), (new Vector3(-0.8f, 0.03f, -4.6f), 4.2f, Red * 0.35f, true), (new Vector3(0.8f, 0.03f, -4.6f), 4.2f, Blue * 0.35f, true)); return Finished(go);
        }

        /// <summary>The announced events. Weight 0: only the planner's own rule brings them.</summary>
        static ObstacleType[] Events(Dictionary<string, MeshRenderer> kit, Dictionary<string, Material> mats, Func<float, MeshRenderer> rider)
        {
            ObstacleType E(string name, StreetEvent what, Motions how, float pace, float halfWidth, float halfLength, float top, float from, params GameObject[] v) => new ObstacleType { name = name, happening = what, motions = how, pace = pace, halfWidth = halfWidth, halfLength = halfLength, top = top, from = from, variants = v, pass = PassBy.Dodge, weight = 0f };
            var walkers = Enumerable.Range(0, 3).Select(i => { var go = new GameObject("Obstacle_Crossing" + i); Man(go, "Cross" + i, Vector3.zero, 0f); return Finished(go); }).ToArray();
            var cart = Solid("Obstacle_PushedCart", kit, mats, "FruitCart", 0.5f); Man(cart, "Pusher", new Vector3(0f, 0f, -1.42f), 0f); cart = Finished(cart);
            var bike = Solid("Obstacle_FastBike", kit, mats, "DeliveryBike", 0f, rider(0.35f)); Lamps("Lamps_Bike", bike.transform, (new Vector3(0f, 0.9f, 0.62f), 0.62f, new Color(0.6f, 0.55f, 0.42f), false), (new Vector3(0f, 0.03f, 3f), 2.4f, new Color(0.35f, 0.32f, 0.26f), true)); bike = Finished(bike);
            var bus = Solid("Obstacle_StoppingBus", kit, mats, "Minibus"); Lamps("Lamps_Bus", bus.transform, (new Vector3(-0.85f, 0.78f, -3.2f), 1.1f, Amber, false), (new Vector3(0.85f, 0.78f, -3.2f), 1.1f, Amber, false), (new Vector3(0f, 0.03f, -4.6f), 2.6f, Amber * 0.35f, true)); bus = Finished(bus);
            var rick = Solid("Obstacle_TurningRickshaw", kit, mats, "RickshawYellow", 0f, rider(0.5f)); Lamps("Lamps_Rickshaw", rick.transform, (new Vector3(-0.42f, 0.8f, 1.1f), 0.9f, Amber, false), (new Vector3(0.42f, 0.8f, 1.1f), 0.9f, Amber, false)); rick = Finished(rick);
            return new[]
            {
                E("Crossing pedestrian", StreetEvent.Pedestrian, Motions.Walking, 1.3f, 0.34f, 0.3f, 1.75f, 0f, walkers), E("Pushed fruit cart", StreetEvent.Cart, Motions.Walking, 1.9f, 1.5f, 0.65f, 2.3f, 300f, cart),
                E("Fast motorbike", StreetEvent.FastBike, Motions.Oncoming, 1.1f, 0.4f, 0.95f, 1.75f, 200f, bike), E("Stopping bus", StreetEvent.BusStop, Motions.Stopping, 0f, 1.08f, 3.1f, 2.6f, 350f, bus), E("Turning rickshaw", StreetEvent.LaneRickshaw, Motions.Crossing, 0f, 0.68f, 1.4f, 1.95f, 0f, rick),
            };
        }

        /// <summary>The painted board of a rickshaw stand, on two posts at the kerb.</summary>
        static void StandBoard(Transform chunk, float side, float z)
        {
            string path = Tex + "RickshawStand.png"; AssetDatabase.ImportAsset(path); var imp = (TextureImporter)AssetImporter.GetAtPath(path); if (imp.anisoLevel != 8) { imp.anisoLevel = 8; imp.wrapMode = TextureWrapMode.Clamp; imp.SaveAndReimport(); }
            var paint = Plain("RickshawStand", Color.white, 0.2f); paint.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(path)); var steel = Plain("StandPost", Hex(0x6B7072), 0.35f);
            var root = new GameObject("StandBoard").transform; root.SetParent(chunk, false); root.localPosition = new Vector3(Across(side * 5.75f), 0.16f, z - 0.35f); root.localRotation = Quaternion.Euler(0f, side * 8f, 0f);
            void Part(PrimitiveType kind, Material m, Vector3 at, Vector3 size) { var g = GameObject.CreatePrimitive(kind); UnityEngine.Object.DestroyImmediate(g.GetComponent<Collider>()); g.transform.SetParent(root, false); g.transform.localPosition = at; g.transform.localScale = size; Plainly(g.GetComponent<MeshRenderer>(), m); }
            Part(PrimitiveType.Quad, paint, new Vector3(0f, 2.45f, -0.03f), new Vector3(1.9f, 0.594f, 1f)); Part(PrimitiveType.Cube, steel, new Vector3(0f, 2.45f, 0f), new Vector3(1.94f, 0.63f, 0.04f));
            foreach (float x in new[] { -0.85f, 0.85f }) Part(PrimitiveType.Cube, steel, new Vector3(x, 1.1f, 0.03f), new Vector3(0.05f, 2.2f, 0.05f));
        }

        // ------------------------------------------------------------ in the scene
        static void BuildHappenings(RunnerMotor motor, GameFlow flow, ObstacleField field, AudioDirector sound, Dictionary<string, Material> mats)
        {
            var root = new GameObject("NakaView"); var things = new GameObject("Things").transform; things.SetParent(root.transform, false); var kit = LoadKit(Art + "ND_NakaMore.fbx");
            GameObject Put(string piece, string name, Vector3 at) { var g = Solid("Naka_" + name, kit, mats, piece); g.transform.SetParent(things, false); g.transform.localPosition = at; return g; }
            GameObject Cop(int i, Vector3 at, float yaw) { var o = Actor("Officer" + i, things); o.transform.localPosition = at; o.transform.localRotation = Quaternion.Euler(0f, yaw, 0f); return o; }
            var gate = Put("NakaGate", "Gate", new Vector3(0f, 0f, 2.6f));
            Lamps("Lamps_Gate", gate.transform, (new Vector3(-3.3f, 5.15f, -0.4f), 2.1f, Red, false), (new Vector3(3.3f, 5.15f, -0.4f), 2.1f, Blue, false), (new Vector3(-4.6f, 5.15f, -0.4f), 2.1f, Blue, false), (new Vector3(4.6f, 5.15f, -0.4f), 2.1f, Red, false), (new Vector3(-2.6f, 0.025f, -5f), 5f, Red * 0.3f, true), (new Vector3(2.6f, 0.025f, -5f), 5f, Blue * 0.3f, true));
            GameObject Board(string name, float x, float z) { var s = Put("NakaSign", name, new Vector3(x, 0.17f, z)); Lamps("Lamps_" + name, s.transform, (new Vector3(0f, 2.22f, -0.1f), 0.9f, Amber, false)); return s; }
            var a = Board("SignFar", 5.02f, -48f); var b = Board("SignNear", -5.02f, -27f); var cop = Cop(1, new Vector3(4.72f, 0.17f, -4f), 180f); var cop2 = Cop(0, new Vector3(-4.72f, 0.17f, -15f), 180f);
            var view = root.AddComponent<NakaView>(); Wire(view, ("obstacles", field), ("motor", motor), ("flow", flow), ("sound", sound), ("things", things.gameObject)); WireAll(view, "sided", new UnityEngine.Object[] { a.transform, b.transform, cop.transform, cop2.transform }); WireAll(view, "sometimes", new UnityEngine.Object[] { b, cop2 }); Wire(sound, ("naka", view));

            var marks = new GameObject("EventMarks");
            GameObject Quad(string name, Material m) { var q = GameObject.CreatePrimitive(PrimitiveType.Quad); q.name = name; UnityEngine.Object.DestroyImmediate(q.GetComponent<Collider>()); q.transform.SetParent(marks.transform, false); Plainly(q.GetComponent<MeshRenderer>(), m); q.SetActive(false); return q; }
            string path = Ui + "warn.png"; AssetDatabase.ImportAsset(path); var imp = (TextureImporter)AssetImporter.GetAtPath(path); if (!imp.alphaIsTransparency || imp.wrapMode != TextureWrapMode.Clamp) { imp.alphaIsTransparency = true; imp.wrapMode = TextureWrapMode.Clamp; imp.SaveAndReimport(); }
            var warn = Asset(Mats + "WarnSign.mat", () => new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"))); warn.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(path)); warn.SetFloat("_Surface", 1f); warn.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); warn.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); warn.SetFloat("_ZWrite", 0f); warn.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); warn.renderQueue = 3020; warn.SetOverrideTag("RenderType", "Transparent"); EditorUtility.SetDirty(warn);
            var sign = Quad("Sign", warn); var lane = Quad("Lane", Asset(Mats + "WarnLane.mat", () => new Material(Shader.Find("NeonDash/Warn")))); lane.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); lane.transform.localScale = new Vector3(2.1f, 8f, 1f);
            Wire(marks.AddComponent<EventMarks>(), ("obstacles", field), ("motor", motor), ("flow", flow), ("sign", sign.transform), ("lane", lane.transform));
        }
    }
}
