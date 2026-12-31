using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using static NeonDash.EditorTools.NeonCityBuilder;

namespace NeonDash.EditorTools
{
    /// <summary>Fifth part of the Karachi builder: the hero's gestures and his face.</summary>
    public static partial class KarachiBuilder
    {
        static AvatarMask ArmsMask() { var mask = Asset(Out + "Arms.mask", () => new AvatarMask()); foreach (AvatarMaskBodyPart part in Enum.GetValues(typeof(AvatarMaskBodyPart))) if (part != AvatarMaskBodyPart.LastBodyPart) mask.SetHumanoidBodyPartActive(part, part == AvatarMaskBodyPart.LeftArm || part == AvatarMaskBodyPart.RightArm); EditorUtility.SetDirty(mask); return mask; }

        /// <summary>A second layer for the arms only, so his legs run on. The clips are made once and shared.</summary>
        static void Gestures(AnimatorController c)
        {
            var mask = ArmsMask();
            var sm = new AnimatorStateMachine { name = "Gesture", hideFlags = HideFlags.HideInHierarchy }; AssetDatabase.AddObjectToAsset(sm, c);
            sm.defaultState = State(sm, "Cheer", PoseClip("Hero_Cheer", 0.42f, (p, s) => { p.Arm(true, V(0.42f, 0.55f + 0.35f * s, 0.30f), V(0.05f, 0.95f, 0.10f)); p.Arm(false, V(-0.42f, 0.55f + 0.35f * s, 0.30f), V(-0.05f, 0.95f, 0.10f)); }));
            State(sm, "Wipe", PoseClip("Hero_Wipe", 0.7f, (p, s) => { p.Arm(true, V(0.72f, 0.12f, 0.62f), V(-0.62f + 0.5f * s, 0.72f, 0.05f)); p.Arm(false, V(-0.25f, -0.95f, -0.10f), V(-0.10f, -0.35f, 0.92f)); }));
            State(sm, "Shiver", PoseClip("Hero_Shiver", 0.16f, (p, s) => { p.Arm(true, V(0.16f, -0.86f, 0.42f + 0.05f * s), V(-0.86f, 0.32f, 0.36f)); p.Arm(false, V(-0.16f, -0.86f, 0.46f - 0.05f * s), V(0.86f, 0.42f, 0.30f)); }));
            State(sm, "Wave", PoseClip("Hero_Wave", 0.38f, (p, s) => { p.Arm(true, V(0.80f, 0.42f, 0.10f), V(0.45f - 0.8f * s, 0.90f, 0.05f)); p.Arm(false, V(-0.25f, -0.95f, -0.10f), V(-0.10f, -0.35f, 0.92f)); }));
            c.AddLayer(new AnimatorControllerLayer { name = "Gesture", stateMachine = sm, avatarMask = mask, defaultWeight = 0f });
        }

        /// <summary>Jaw and lids have bones. Brows and the corners of the mouth do not, so they get shapes, on copies of the imported meshes.</summary>
        static void Face(GameObject hero)
        {
            var skins = hero.GetComponentsInChildren<SkinnedMeshRenderer>(true); var brows = skins.First(r => r.name == "Hero_Brows"); var body = skins.First(r => r.name == "Hero_Body");
            // worked out in the room, where up is up and he looks along +Z, then taken back into each mesh's own directions
            Mesh Shaped(SkinnedMeshRenderer r, params (string name, Func<Vector3, Vector3> move)[] shapes)
            {
                var m = UnityEngine.Object.Instantiate(r.sharedMesh); var to = r.transform.localToWorldMatrix; var back = to.inverse; var at = m.vertices;
                foreach (var (name, move) in shapes) { var d = at.Select(v => back.MultiplyVector(move(to.MultiplyPoint3x4(v)))).ToArray(); if (d.All(v => v.sqrMagnitude < 1e-12f)) throw new Exception($"the shape {name} moves nothing"); m.AddBlendShapeFrame(name, 100f, d, null, null); }
                var b = r.localBounds; r.sharedMesh = Store(m, "Hero_" + r.name.Substring(5) + "_Face"); r.localBounds = b; return m;
            }
            float cx = brows.transform.TransformPoint(brows.sharedMesh.bounds.center).x; float Side(Vector3 v) => Mathf.Clamp((v.x - cx) / 0.045f, -1f, 1f);
            Shaped(brows, ("Up", v => Vector3.up * 0.006f), ("Worried", v => Vector3.up * (0.004f - 0.007f * Mathf.Abs(Side(v)))), ("Strained", v => Vector3.up * (-0.005f + 0.004f * Mathf.Abs(Side(v)))));
            var jaw = hero.GetComponentsInChildren<Transform>(true).First(t => t.name.EndsWith("Jaw")); Vector3 mouth = Mouth(body, cx, out string log); Debug.Log("mouth " + log);
            Shaped(body, ("Smile", v =>
            {
                var d = v - mouth; float x = Mathf.Abs(d.x), corner = Mathf.Exp(-((x - 0.024f) * (x - 0.024f) + d.y * d.y * 0.7f) / (2f * 0.011f * 0.011f)) * Mathf.Clamp01(1f - Mathf.Abs(d.z) / 0.05f);
                return new Vector3(Mathf.Sign(d.x) * 0.0045f, 0.0062f, -0.0025f) * corner;
            }));
            Wire(hero.AddComponent<HeroFace>(), ("brows", brows), ("face", body));
        }

        /// <summary>Where his lips meet: on the front of the face, the deepest dent between nose and chin.</summary>
        static Vector3 Mouth(SkinnedMeshRenderer body, float cx, out string log)
        {
            var to = body.transform.localToWorldMatrix; var all = body.sharedMesh.vertices.Select(v => to.MultiplyPoint3x4(v)).ToArray(); float top = all.Max(v => v.y);
            var mid = all.Where(v => Mathf.Abs(v.x - cx) < 0.006f && v.y > top - 0.26f).ToArray(); float front = mid.Max(v => v.z); var nose = mid.First(v => v.z == front);
            // straight down from the nose: outermost point per 2 mm
            var line = Enumerable.Range(5, 40).Select(i => { float y = nose.y - i * 0.002f; var near = mid.Where(v => Mathf.Abs(v.y - y) < 0.003f).ToArray(); return new Vector3(cx, y, near.Length > 0 ? near.Max(v => v.z) : -9f); }).Where(v => v.z > -8f).ToArray();
            int best = 1; float dent = float.MinValue; for (int i = 2; i < line.Length - 2; i++) if (line[i].y < nose.y - 0.022f && line[i].y > nose.y - 0.055f) { float d = Mathf.Max(line[i - 2].z, line[i - 1].z) + Mathf.Max(line[i + 2].z, line[i + 1].z) - 2f * line[i].z; if (d > dent) { dent = d; best = i; } }
            log = $"nose {nose:F3} mouth {line[best]:F3} dent {dent:F4}"; return line[best];
        }

        static void BuildMood(GameObject systems, GameFlow flow, RunnerMotor motor, PoliceChaser police, WeatherDirector weather, GameObject hero)
        {
            var joy = Particles("Joy", hero.transform, new Vector3(0f, 1.1f, 0f), 0.8f, 2.4f, 0.06f, 0.16f, 0f, Hex(0xFFD75A), false, 60); var s = joy.shape; s.enabled = true; s.shapeType = ParticleSystemShapeType.Sphere; s.radius = 0.35f; var m = joy.main; m.loop = false; m.duration = 1f; m.gravityModifier = 0.6f; joy.emission.SetBursts(new[] { new ParticleSystem.Burst(0.1f, 22), new ParticleSystem.Burst(0.6f, 22) });
            Wire(systems.AddComponent<HeroMood>(), ("flow", flow), ("motor", motor), ("talk", systems.GetComponent<TalkDirector>()), ("police", police), ("weather", weather), ("body", hero.GetComponent<HeroAnimator>()), ("face", hero.GetComponent<HeroFace>()), ("joy", joy));
        }
    }
}
