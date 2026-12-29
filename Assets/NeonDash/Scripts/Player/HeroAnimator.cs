using UnityEngine;

namespace NeonDash
{
    /// <summary>Plays the hero's clips from what the motor is doing and leans him into lane changes.</summary>
    [RequireComponent(typeof(Animator)), DefaultExecutionOrder(20)]
    public sealed class HeroAnimator : MonoBehaviour
    {
        static readonly int Pace = Animator.StringToHash("Pace"), Rate = Animator.StringToHash("Rate");
        static readonly int Idle = Animator.StringToHash("Idle"), Run = Animator.StringToHash("Run"), Jump = Animator.StringToHash("Jump"),
            Slide = Animator.StringToHash("Slide"), Crash = Animator.StringToHash("Crash"), Stand = Animator.StringToHash("Stand"), Fly = Animator.StringToHash("Fly");

        [SerializeField] RunnerMotor motor;
        [SerializeField] GameFlow flow;
        [SerializeField] float leanAngle = 13f, turnAngle = 16f;

        Animator animator;
        Kameez kameez;
        int playing;
        float lean;

        void Awake() { animator = GetComponent<Animator>(); kameez = GetComponent<Kameez>(); }
        void OnEnable() => flow.Restarted += ResetPose;
        void OnDisable() => flow.Restarted -= ResetPose;
        void ResetPose() { playing = 0; lean = 0f; }

        void Play(int state, float fade)
        {
            if (playing == state) return;
            playing = state;
            animator.CrossFadeInFixedTime(state, fade, 0, 0f);
        }

        void Update()
        {
            var phase = motor.Vertical.Phase;
            if (flow.State == GameState.GameOver) Play(Crash, 0.08f);
            else if (flow.State == GameState.Menu) Play(Stand, 0.25f);
            else if (phase == VerticalPhase.Fly) Play(Fly, 0.25f);
            else if (motor.Speed < 0.3f) Play(Idle, 0.15f);
            else if (phase == VerticalPhase.Slide) Play(Slide, 0.09f);
            else if (phase == VerticalPhase.Air) Play(Jump, 0.09f);
            else Play(Run, playing == Jump ? 0.1f : 0.14f);

            float pace = Mathf.InverseLerp(motor.Config.startSpeed, motor.Config.maxSpeed, motor.Speed);
            animator.SetFloat(Pace, pace);
            animator.SetFloat(Rate, Mathf.Lerp(1.1f, 1.5f, pace));
            if (kameez != null) kameez.Wind = Mathf.Clamp01(motor.Speed / 20f);

            float side = flow.State == GameState.Running ? motor.Lanes.Velocity / (motor.Config.laneWidth / motor.Config.laneChangeTime) : 0f;
            lean = Mathf.Lerp(lean, side, 1f - Mathf.Exp(-16f * Time.deltaTime));
            transform.localRotation = Quaternion.Euler(0f, lean * turnAngle, -lean * leanAngle);
        }
    }
}
