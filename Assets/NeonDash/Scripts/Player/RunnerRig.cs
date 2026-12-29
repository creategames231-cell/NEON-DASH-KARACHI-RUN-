using UnityEngine;

namespace NeonDash
{
    /// <summary>Procedural run and idle for the stand-in runner. Replaced by a skinned character and clips in the character phase.</summary>
    public sealed class RunnerRig : MonoBehaviour
    {
        [SerializeField] RunnerMotor motor;
        public Transform hips, spine, head;
        public Transform armL, armR, foreL, foreR, thighL, thighR, shinL, shinR, footL, footR;

        float phase, hipsHeight, lean, blend;

        void Awake() => hipsHeight = hips.localPosition.y;

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            float pace = Mathf.InverseLerp(motor.Config.startSpeed, motor.Config.maxSpeed, motor.Speed);
            blend = Mathf.MoveTowards(blend, motor.Speed > 0.5f ? 1f : 0f, dt * 4f);
            phase = Mathf.Repeat(phase + dt * Mathf.Lerp(1.55f, 2.1f, pace) * 2f * Mathf.PI, 2f * Mathf.PI);

            Leg(thighL, shinL, footL, phase, pace);
            Leg(thighR, shinR, footR, phase + Mathf.PI, pace);
            Arm(armL, foreL, phase + Mathf.PI, -1f);
            Arm(armR, foreR, phase, 1f);

            float breathe = Mathf.Sin(Time.time * 2.2f) * 0.006f;
            float bob = Mathf.Lerp(breathe, -0.035f + 0.05f * Mathf.Cos(2f * phase - 0.6f), blend);
            hips.localPosition = new Vector3(0f, hipsHeight + bob, 0f);

            float side = motor.Lanes.Velocity / (motor.Config.laneWidth / motor.Config.laneChangeTime);
            lean = Mathf.Lerp(lean, side, 1f - Mathf.Exp(-18f * dt));
            float twist = Mathf.Sin(phase) * blend;
            hips.localRotation = Quaternion.Euler(4f * blend, lean * 16f + twist * 5f, -lean * 13f);
            spine.localRotation = Quaternion.Euler(Mathf.Lerp(2f, 11f + 5f * pace, blend), -twist * 13f, -lean * 5f);
            head.localRotation = Quaternion.Euler(-10f * blend, twist * 7f - lean * 8f, lean * 10f);
        }

        void Leg(Transform thigh, Transform shin, Transform foot, float p, float pace)
        {
            // Forward swing at cos = 1; the knee folds while the leg travels forward again.
            float reach = Mathf.Cos(p) * Mathf.Lerp(40f, 48f, pace);
            float fold = Mathf.Max(0f, -Mathf.Sin(p + 0.35f));
            float knee = 14f + fold * Mathf.Lerp(88f, 104f, pace);
            thigh.localRotation = Quaternion.Euler(Mathf.Lerp(0f, -16f - reach, blend), 0f, 0f);
            shin.localRotation = Quaternion.Euler(Mathf.Lerp(3f, knee, blend), 0f, 0f);
            foot.localRotation = Quaternion.Euler(Mathf.Lerp(-3f, -4f + 26f * Mathf.Max(0f, -Mathf.Cos(p)), blend), 0f, 0f);
        }

        void Arm(Transform arm, Transform fore, float p, float side)
        {
            float swing = Mathf.Cos(p);
            arm.localRotation = Quaternion.Euler(Mathf.Lerp(4f, 12f - swing * 46f, blend), 0f, side * Mathf.Lerp(7f, 11f, blend));
            fore.localRotation = Quaternion.Euler(Mathf.Lerp(-12f, -88f - swing * 14f, blend), side * -14f * blend, 0f);
        }
    }
}
