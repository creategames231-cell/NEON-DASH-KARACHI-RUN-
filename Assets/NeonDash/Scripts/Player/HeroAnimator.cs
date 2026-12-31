using UnityEngine;

namespace NeonDash
{
    /// <summary>Plays the hero's clips from what the motor is doing and leans him into lane changes.</summary>
    [RequireComponent(typeof(Animator)), DefaultExecutionOrder(20)]
    public sealed class HeroAnimator : MonoBehaviour
    {
        static readonly int Pace = Animator.StringToHash("Pace"), Rate = Animator.StringToHash("Rate"), Air = Animator.StringToHash("Air"), Low = Animator.StringToHash("Low");
        static readonly int Idle = Animator.StringToHash("Idle"), Run = Animator.StringToHash("Run"), Jump = Animator.StringToHash("Jump"),
            Slide = Animator.StringToHash("Slide"), Crash = Animator.StringToHash("Crash"), Stand = Animator.StringToHash("Stand"), Fly = Animator.StringToHash("Fly"), Land = Animator.StringToHash("Land"), Paint = Animator.StringToHash("Paint"), Hang = Animator.StringToHash("Hang");

        [SerializeField] RunnerMotor motor;
        [SerializeField] GameFlow flow;
        [SerializeField] float leanAngle = 13f, turnAngle = 16f;
        [Tooltip("Seconds he takes a landing in his knees before he is running again."), SerializeField] float landTime = 0.2f;
        [Tooltip("When he stumbles: how far he pitches forward, and for how many seconds."), SerializeField] Vector2 trip = new Vector2(24f, 0.55f);
        [Tooltip("The jump itself starts at once. His body stays down for this long to push off, then catches up."), SerializeField] Vector2 pushOff = new Vector2(0.04f, 0.2f);
        [Tooltip("Where in the run cycle he comes out of a landing (0 to 1), so the feet carry on in step."), SerializeField] float runStart = 0.92f;
        [Tooltip("The same after a slide."), SerializeField] float runStartLow = 0.79f;
        [Tooltip("Seconds he needs to get up from a slide, and how far into it he is right down."), SerializeField] float riseTime = 0.2f, downTime = 0.12f;

        [Header("Where a run begins")]
        [Tooltip("He paints the parked bus here, beside and behind the first metre."), SerializeField] Vector3 home = new Vector3(-0.78f, 0f, -2f);
        [Tooltip("Which way he looks: at the bus, at the camera."), SerializeField] float atBus = -90f, atCamera = 145f;
        [Tooltip("Seconds until he sees the officer and runs."), SerializeField] float notice = 0.5f;
        [Tooltip("His hips in the clip Hero_Hang, seen from himself (measured on the clip)."), SerializeField] Quaternion folded = new Quaternion(0.483f, 0f, 0f, 0.875f);
        [SerializeField] GameObject can;
        [SerializeField] ParticleSystem mist;

        /// <summary>The shop is open: he faces the camera, so the clothes can be seen.</summary>
        public bool Watched { get; set; }
        /// <summary>On the officer's shoulder.</summary>
        public bool Carried { get => carried; set { carried = value; hung = -1f; } }

        /// <summary>Once round himself, for joy. Only in the menu.</summary>
        public void Twirl() => twirl = 1.1f;
        float twirl;

        bool carried; float hung = -1f, yaw = -90f, idle; Vector3 hipsFrom; Quaternion turnFrom;
        Animator animator;
        SkinnedMeshRenderer[] skins; short detail = -1;
        Kameez kameez;
        Transform hips, toeL, toeR;
        int playing;
        float lean, air, airClock = 9f, landLeft, height, low = 9f;
        VerticalPhase before;

        void Awake()
        {
            animator = GetComponent<Animator>(); hips = animator.GetBoneTransform(HumanBodyBones.Hips); toeL = animator.GetBoneTransform(HumanBodyBones.LeftToes); toeR = animator.GetBoneTransform(HumanBodyBones.RightToes);
            kameez = GetComponent<Kameez>(); skins = GetComponentsInChildren<SkinnedMeshRenderer>(true); height = transform.localPosition.y;
        }
        void OnEnable() => flow.Restarted += ResetPose;
        void OnDisable() => flow.Restarted -= ResetPose;
        void ResetPose() { playing = 0; Carried = false; yaw = atCamera; idle = 0f; transform.localPosition = new Vector3(home.x, height, home.z); lean = landLeft = 0f; low = 9f; airClock = 9f; before = VerticalPhase.Ground; }

        void Play(int state, float fade)
        {
            if (playing == state) return;
            playing = state;
            animator.CrossFadeInFixedTime(state, fade, 0, 0f);
        }

        void Update()
        {
            // Full detail for the close view in the menu, less when seen from behind on the run. The clothes stay whole: simplified cloth lets the body through.
            short want = (short)(flow.State == GameState.Menu ? 0 : 1);
            if (want != detail) { detail = want; foreach (var s in skins) if (s.sharedMesh.lodCount > 1) s.forceMeshLod = s.name.Contains("Clothes") ? (short)0 : want; }
            var phase = motor.Vertical.Phase;
            Jumping(phase);
            if (Opening()) return;
            if (carried) { Play(Hang, 0.4f); return; }
            if (flow.State == GameState.GameOver) Play(Crash, 0.08f);
            else if (phase == VerticalPhase.Fly) Play(Fly, 0.25f);
            else if (motor.Speed < 0.3f && flow.State != GameState.Running) Play(Idle, 0.15f);
            else if (phase == VerticalPhase.Slide || motor.Vertical.Diving) Play(Slide, 0.09f);      // already sitting back when he touches the road
            else if (phase == VerticalPhase.Air) Play(Jump, 0.06f);
            else if (low < motor.Config.slideTime + riseTime) Play(Slide, 0.09f);         // getting up
            else if (landLeft > 0f) Play(Land, 0.04f);
            else if (playing == Land || playing == Slide) { bool land = playing == Land; playing = Run; animator.CrossFade(Run, 0.14f / (land ? 0.22f : motor.Config.slideTime + riseTime), 0, land ? runStart : runStartLow); }
            else Play(Run, 0.14f);

            float pace = Mathf.InverseLerp(motor.Config.startSpeed, motor.Config.maxSpeed, motor.Speed);
            animator.SetFloat(Pace, pace);
            animator.SetFloat(Rate, Mathf.Lerp(1.15f, 1.55f, pace));
            if (kameez != null) kameez.Wind = Mathf.Clamp01(motor.Speed / 20f);

            float side = flow.State == GameState.Running ? motor.Lanes.Velocity / (motor.Config.laneWidth / motor.Config.laneChangeTime) : 0f;
            lean = Mathf.Lerp(lean, side, 1f - Mathf.Exp(-16f * Time.deltaTime));
            float fall = flow.State == GameState.Running ? Mathf.Clamp01(motor.SinceStumble / trip.y) : 1f, tip = Mathf.Sin(Mathf.PI * Mathf.Sqrt(fall));       // down quickly, up slowly
            transform.localRotation = Quaternion.Euler(tip * trip.x, lean * turnAngle, -lean * leanAngle + tip * Mathf.Sin(fall * 9f) * 7f);
        }

        /// <summary>The menu and the first moments of a run: he paints, turns round now and then, sees the officer, and runs to where the run begins.</summary>
        bool Opening()
        {
            bool menu = flow.State == GameState.Menu, ready = flow.State == GameState.Ready; float dt = Time.deltaTime;
            bool paints = false; var at = transform.localPosition;
            if (menu || ready)
            {
                idle += dt; twirl = menu ? twirl - dt : 0f; paints = menu && !Watched && twirl <= 0f && idle % 11f < 7f; bool runs = ready && flow.ReadyFor > notice;
                yaw = Mathf.MoveTowards(yaw, runs ? 0f : paints ? atBus : atCamera, (runs ? 520f : 260f) * dt);
                Play(runs ? Run : paints ? Paint : Stand, runs ? 0.18f : 0.3f); if (runs) playing = Run;
                float way = ready ? Mathf.InverseLerp(notice + 0.1f, flow.ReadyTime, flow.ReadyFor) : 0f, left = 1f - way * way;
                at.x = home.x * left; at.z = home.z * left; animator.SetFloat(Rate, 1.15f); animator.SetFloat(Pace, 0f); if (kameez != null) kameez.Wind = way * 0.5f;
                transform.localRotation = Quaternion.Euler(0f, yaw + (twirl > 0f ? 360f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, 0.15f, twirl)) : 0f), 0f); lean = 0f;
            }
            else { at.x = at.z = 0f; if (!carried) yaw = 0f; }
            if (!carried) transform.localPosition = at;
            bool holdsCan = menu || (ready && flow.ReadyFor < notice);
            if (can != null && can.activeSelf != holdsCan) can.SetActive(holdsCan);
            if (mist != null && mist.isEmitting != (paints && Mathf.Abs(yaw - atBus) < 5f)) { if (mist.isEmitting) mist.Stop(true, ParticleSystemStopBehavior.StopEmitting); else mist.Play(); }
            return menu || ready;
        }

        /// <summary>Lays him over a shoulder, bent at the hips. Called by whoever carries him, after both have been posed.</summary>
        public void HangOver(Vector3 shoulder, Vector3 forward)
        {
            if (hung < 0f) { hung = 0f; hipsFrom = hips.position; turnFrom = hips.rotation; }
            hung += Time.deltaTime; float t = Mathf.SmoothStep(0f, 1f, hung / 0.75f);
            // The hips themselves take the short way: he is rolled over and lifted. Turning the whole man and bending him at the same time would swing his legs overhead.
            transform.rotation = Quaternion.Slerp(turnFrom, Quaternion.LookRotation(-forward) * folded, t) * Quaternion.Inverse(hips.rotation) * transform.rotation;
            transform.position += Vector3.Lerp(hipsFrom, shoulder + Vector3.up * 0.17f + forward * 0.03f, t) - hips.position;
        }

        /// <summary>Half way between two poses a foot can end up under the road: then the whole body is lifted by that much. Runs before the kameez follows the legs.</summary>
        void LateUpdate()
        {
            if (Time.deltaTime <= 0f || carried) return;                                       // paused: the pose is not refreshed, it would add up
            float road = motor.transform.position.y - motor.Vertical.Y, under = road - 0.04f - Mathf.Min(toeL.position.y, toeR.position.y);
            if (under > 0f) hips.position += Vector3.up * under;
        }

        /// <summary>The clip follows the motor's flight instead of a clock, so take-off, top and landing always match the real height.</summary>
        void Jumping(VerticalPhase phase)
        {
            float progress = motor.Vertical.AirProgress; bool again = before == VerticalPhase.Air && progress < air - 0.5f;      // pressed early: he bounces straight into the next one
            airClock += Time.deltaTime; landLeft -= Time.deltaTime;
            if (phase == VerticalPhase.Air)
            {
                if (before != VerticalPhase.Air) air = progress;
                if (again || (before != VerticalPhase.Air && before != VerticalPhase.Fly)) airClock = 0f;
                air = Mathf.MoveTowards(air, progress, 12f * Time.deltaTime);
                animator.SetFloat(Air, air);
            }
            // The slide clip follows the motor's slide, waits near the road while he is still falling into one, and runs on while he gets up.
            if (phase == VerticalPhase.Slide) { float to = motor.Vertical.SlideTime; low = to >= low || low > motor.Config.slideTime + riseTime ? to : Mathf.MoveTowards(low, Mathf.Max(to, downTime), 4f * Time.deltaTime); }
            else if (motor.Vertical.Diving) low = low > 5f ? 0f : Mathf.Min(low + Time.deltaTime, downTime);
            else if (phase == VerticalPhase.Ground) low += Time.deltaTime;
            else low = 9f;
            animator.SetFloat(Low, low / (motor.Config.slideTime + riseTime));
            if (phase != VerticalPhase.Ground) landLeft = 0f;
            else if (before == VerticalPhase.Air) landLeft = landTime;
            before = phase;
            float up = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(pushOff.x, pushOff.y, airClock));
            var at = transform.localPosition; at.y = height - motor.Vertical.Y * (1f - up); transform.localPosition = at;
        }
    }
}
