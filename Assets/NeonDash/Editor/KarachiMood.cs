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

        /// <summary>Jaw and lids have bones. Brows and the corners of the mouth do not, so they get shapes, on a copy of the imported mesh. Two marks in his skeleton say where they are.</summary>
        static void Face(GameObject hero)
        {
            var skins = hero.GetComponentsInChildren<SkinnedMeshRenderer>(true); var body = skins.First(r => r.name == "Hero_Body");
            // worked out in the room, where up is up and he looks along +Z, then taken back into each mesh's own directions
            Mesh Shaped(SkinnedMeshRenderer r, params (string name, Func<Vector3, Vector3> move)[] shapes)
            {
                var m = UnityEngine.Object.Instantiate(r.sharedMesh); var to = r.transform.localToWorldMatrix; var back = to.inverse; var at = m.vertices;
                foreach (var (name, move) in shapes) { var d = at.Select(v => back.MultiplyVector(move(to.MultiplyPoint3x4(v)))).ToArray(); if (d.All(v => v.sqrMagnitude < 1e-12f)) throw new Exception($"the shape {name} moves nothing"); m.AddBlendShapeFrame(name, 100f, d, null, null); }
                var b = r.localBounds; r.sharedMesh = Store(m, "Hero_" + r.name.Substring(5) + "_Face"); r.localBounds = b; return m;
            }
            Vector3 Mark(string n) => hero.GetComponentsInChildren<Transform>(true).First(t => t.name == n).position; Vector3 mouth = Mark("MarkMouth"), brow = Mark("MarkBrow"); float cx = brow.x;
            float Side(Vector3 v) => Mathf.Clamp01(Mathf.Abs(v.x - cx) / 0.05f);
            // the skin of the brows, fading out to the lids, the temples and the hair
            float Brow(Vector3 v) { float y = (v.y - brow.y) / (v.y > brow.y ? 0.022f : 0.009f); return Mathf.Exp(-y * y) * Mathf.Clamp01((0.075f - Mathf.Abs(v.x - cx)) / 0.02f) * Mathf.Clamp01(1f - Mathf.Abs(brow.z - v.z) / 0.06f); }
            Shaped(body, ("Up", v => Vector3.up * (0.005f * Brow(v))), ("Worried", v => Vector3.up * ((0.004f - 0.007f * Side(v)) * Brow(v))), ("Strained", v => Vector3.up * ((-0.004f + 0.003f * Side(v)) * Brow(v))), ("Smile", v =>
            {
                var d = v - mouth; float x = Mathf.Abs(d.x), corner = Mathf.Exp(-((x - 0.027f) * (x - 0.027f) + d.y * d.y * 0.7f) / (2f * 0.011f * 0.011f)) * Mathf.Clamp01(1f - Mathf.Abs(d.z) / 0.05f);
                return new Vector3(Mathf.Sign(d.x) * 0.0045f, 0.0062f, -0.0025f) * corner;
            }));
            Wire(hero.AddComponent<HeroFace>(), ("brows", body), ("face", body));
        }

        static void BuildMood(GameObject systems, GameFlow flow, RunnerMotor motor, PoliceChaser police, WeatherDirector weather, GameObject hero)
        {
            var joy = Particles("Joy", hero.transform, new Vector3(0f, 1.1f, 0f), 0.8f, 2.4f, 0.06f, 0.16f, 0f, Hex(0xFFD75A), false, 60); var s = joy.shape; s.enabled = true; s.shapeType = ParticleSystemShapeType.Sphere; s.radius = 0.35f; var m = joy.main; m.loop = false; m.duration = 1f; m.gravityModifier = 0.6f; joy.emission.SetBursts(new[] { new ParticleSystem.Burst(0.1f, 22), new ParticleSystem.Burst(0.6f, 22) });
            Wire(systems.AddComponent<HeroMood>(), ("flow", flow), ("motor", motor), ("talk", systems.GetComponent<TalkDirector>()), ("police", police), ("weather", weather), ("body", hero.GetComponent<HeroAnimator>()), ("face", hero.GetComponent<HeroFace>()), ("joy", joy));
        }
    }
}
