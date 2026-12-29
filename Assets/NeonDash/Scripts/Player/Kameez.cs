using UnityEngine;

namespace NeonDash
{
    /// <summary>Moves the open-sided kameez with the legs: each half panel sits on the thigh that pushes it and swings with a little delay.
    /// Far cheaper than cloth simulation, and it can never fall through the legs.</summary>
    [RequireComponent(typeof(Animator)), DefaultExecutionOrder(30)]
    public sealed class Kameez : MonoBehaviour
    {
        struct Panel { public Transform upper, lower; public Quaternion upperRest, lowerRest; public float angle, velocity; }

        readonly Panel[] panels = new Panel[4];     // front left, front right, back left, back right
        Transform spine, thighL, thighR, kneeL, kneeR;

        /// <summary>0 still air, 1 running flat out.</summary>
        public float Wind { get; set; }

        void Awake() => Bind();

        void Bind()
        {
            var a = GetComponent<Animator>();
            spine = a.GetBoneTransform(HumanBodyBones.Spine);
            thighL = a.GetBoneTransform(HumanBodyBones.LeftUpperLeg); thighR = a.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            kneeL = a.GetBoneTransform(HumanBodyBones.LeftLowerLeg); kneeR = a.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            var hips = a.GetBoneTransform(HumanBodyBones.Hips);
            string[] names = { "SkirtFL", "SkirtFR", "SkirtBL", "SkirtBR" };
            for (int i = 0; i < 4; i++)
            {
                var u = hips.Find(names[i] + "1"); var l = u.Find(names[i] + "2");
                panels[i] = new Panel { upper = u, lower = l, upperRest = u.localRotation, lowerRest = l.localRotation };
            }
        }

        void LateUpdate() { if (Time.deltaTime > 0f) Step(Time.deltaTime); }

        /// <summary>Settles the cloth on the current pose at once, for poses baked in the Editor.</summary>
        public void Snap() { Bind(); for (int i = 0; i < 60; i++) Step(0.05f); }

        void Step(float dt)
        {
            Vector3 right = (thighR.position - thighL.position).normalized;
            // Pelvis up comes from the spine, so this also holds upside down in a roll.
            Vector3 up = Vector3.ProjectOnPlane(spine.position - (thighL.position + thighR.position) * 0.5f, right).normalized, fwd = Vector3.Cross(right, up);
            float Pitch(Transform thigh, Transform knee) { Vector3 d = knee.position - thigh.position; return Mathf.Atan2(Vector3.Dot(d, fwd), Vector3.Dot(d, -up)) * Mathf.Rad2Deg; }
            float l = Pitch(thighL, kneeL), r = Pitch(thighR, kneeR), flutter = Mathf.Sin(Time.time * 19f) * 3.5f * Wind;
            // Nested: Max and Min with three values allocate an array on every call.
            Swing(0, Mathf.Max(Mathf.Max(l, r * 0.55f), -4f) * 0.93f - 5f * Wind, dt, flutter, right);
            Swing(1, Mathf.Max(Mathf.Max(r, l * 0.55f), -4f) * 0.93f - 5f * Wind, dt, -flutter, right);
            Swing(2, Mathf.Min(Mathf.Min(l, r * 0.55f), 4f) * 1.05f - 13f * Wind, dt, -flutter * 1.6f, right);
            Swing(3, Mathf.Min(Mathf.Min(r, l * 0.55f), 4f) * 1.05f - 13f * Wind, dt, flutter * 1.6f, right);
        }

        void Swing(int i, float target, float dt, float flutter, Vector3 axis)
        {
            ref var p = ref panels[i];
            bool front = i < 2;
            target = front ? Mathf.Clamp(target, -8f, 100f) : Mathf.Clamp(target, -75f, 12f);
            bool pushed = front ? target > p.angle : target < p.angle;      // quick when a leg pushes, soft when falling back
            float before = p.angle;
            p.angle = Mathf.SmoothDamp(p.angle, target, ref p.velocity, pushed ? 0.018f : 0.075f, Mathf.Infinity, dt);
            float trail = Mathf.Clamp(-(p.angle - before) / dt * 0.035f, -22f, 22f), bend = front ? -Mathf.Max(0f, p.angle) * 0.35f - Mathf.Max(0f, p.angle - 35f) * 0.55f : -Mathf.Min(0f, p.angle) * 0.1f;
            p.upper.localRotation = p.upperRest; p.lower.localRotation = p.lowerRest;
            p.upper.rotation = Quaternion.AngleAxis(-p.angle, axis) * p.upper.rotation;
            p.lower.rotation = Quaternion.AngleAxis(-(bend + trail + flutter), axis) * p.lower.rotation;
        }
    }
}
