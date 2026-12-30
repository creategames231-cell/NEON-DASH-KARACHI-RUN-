using UnityEngine;

namespace NeonDash
{
    /// <summary>The police officer. He surprises the runner at the start, drops out of sight after a while, is back after every hit, and carries him off after the last one.
    /// He does not copy the runner: he runs in his own way, hops over what lies in his own path and ducks under what hangs in it.</summary>
    [RequireComponent(typeof(Animator)), DefaultExecutionOrder(22)]
    public sealed class PoliceChaser : MonoBehaviour
    {
        static readonly int Rate = Animator.StringToHash("Rate"), Air = Animator.StringToHash("Air");
        static readonly int Run = Animator.StringToHash("Run"), Hop = Animator.StringToHash("Hop"), Duck = Animator.StringToHash("Duck"), Lift = Animator.StringToHash("Lift"), Hold = Animator.StringToHash("Hold"), Walk = Animator.StringToHash("Walk");

        [SerializeField] RunnerMotor motor;
        [SerializeField] GameFlow flow;
        [SerializeField] ObstacleField obstacles;
        [SerializeField] HeroAnimator hero;
        [SerializeField] ChaseRules rules = new ChaseRules();
        [Tooltip("Metres to the side of the runner, so both can be seen."), SerializeField] float beside = 0.68f;
        [Tooltip("Seconds he is behind the runner's moves across the road."), SerializeField] float lag = 0.09f;
        [Tooltip("After a hit nothing else counts for this many seconds."), SerializeField] float grace = 1.3f;
        [Tooltip("Share of his speed the runner keeps in a hit."), SerializeField] float stumble = 0.45f;
        [SerializeField] float hopTime = 0.62f, leanAngle = 9f, turnAngle = 12f;
        [Header("The end")]
        [Tooltip("Where he stands over the runner: beside and behind."), SerializeField] Vector2 catchAt = new Vector2(0.62f, 0.45f);
        [Tooltip("Seconds after the last hit: bends down, has him on the shoulder, turns, walks."), SerializeField] Vector4 end = new Vector4(1.15f, 1.55f, 2.35f, 2.6f);
        [SerializeField] float walkSpeed = 1.7f;

        public ChaseRules Rules => rules;
        /// <summary>The runner hit something and runs on. Carries the hits he has left.</summary>
        public event System.Action<int> Stumbled;
        /// <summary>Drawn at all: he is switched off while he is out of the picture.</summary>
        public bool Shown => shown;

        readonly RunnerTrail trail = new RunnerTrail();
        Animator animator; Renderer[] looks; Transform hips, toeL, toeR, shoulder;
        float side = 1f, offset, offsetSpeed, x, xSpeed, safe, lean, hop, hopHeight, over, turned, carry; Vector3 walked;
        bool shown = true, ducking, holds; int playing;

        void Awake()
        {
            animator = GetComponent<Animator>(); looks = GetComponentsInChildren<Renderer>(true);
            hips = animator.GetBoneTransform(HumanBodyBones.Hips); toeL = animator.GetBoneTransform(HumanBodyBones.LeftToes); toeR = animator.GetBoneTransform(HumanBodyBones.RightToes); shoulder = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            Grip(); Begin();
        }

        readonly Transform[] fingers = new Transform[12]; readonly Quaternion[] curled = new Quaternion[12];
        /// <summary>Works out, from the rest pose, how the left hand closes round the baton. The clips leave the hand open.</summary>
        void Grip()
        {
            Vector3 index = animator.GetBoneTransform(HumanBodyBones.LeftIndexProximal).position, little = animator.GetBoneTransform(HumanBodyBones.LeftLittleProximal).position, wrist = animator.GetBoneTransform(HumanBodyBones.LeftHand).position;
            Vector3 along = (index - little).normalized, palm = Vector3.Cross((index + little) * 0.5f - wrist, along).normalized; if (palm.y > 0f) palm = -palm;      // the palms look down in the rest pose
            for (int i = 0; i < 12; i++)
            {
                var b = fingers[i] = animator.GetBoneTransform(HumanBodyBones.LeftIndexProximal + i); if (b == null) continue;
                Vector3 axis = Vector3.Cross((index + little) * 0.5f - wrist, palm).normalized; var rest = b.localRotation;
                curled[i] = Quaternion.AngleAxis(i % 3 == 0 ? 62f : i % 3 == 1 ? 78f : 45f, b.parent.InverseTransformDirection(axis)) * rest;
            }
        }

        void OnEnable() { flow.Restarted += Begin; obstacles.Stumble = Hit; }
        void OnDisable() { flow.Restarted -= Begin; obstacles.Stumble = null; }

        void Begin()
        {
            rules.Begin(); trail.Clear(); side = 1f; offset = beside; safe = lean = x = xSpeed = offsetSpeed = over = turned = carry = 0f; hop = -1f; walked = Vector3.zero; ducking = holds = false; playing = 0;
            if (hero != null) hero.Carried = false;
        }

        /// <summary>Asked by the obstacles when nothing protects the runner. True: he only stumbles.</summary>
        bool Hit()
        {
            if (safe > 0f) return true;
            if (!rules.Hit()) return false;
            safe = grace; motor.Stumble(stumble); Stumbled?.Invoke(rules.hits - rules.Strikes); return true;
        }

        void Update()
        {
            float dt = Time.deltaTime; var state = flow.State;
            bool show = state != GameState.Menu && (rules.Near || state == GameState.GameOver);
            if (show != shown) { shown = show; animator.enabled = show; playing = 0; hop = -1f; foreach (var r in looks) r.enabled = show; }
            if (state == GameState.Menu || dt <= 0f) return;
            safe -= dt; trail.Add(motor.Distance, motor.Lanes.X);
            if (state == GameState.GameOver) { TakeAway(dt); return; }

            rules.Tick(dt, motor.Speed, motor.Vertical.Phase == VerticalPhase.Fly, state == GameState.Running);
            if (!shown) { x = trail.At(motor.Distance - rules.Gap); xSpeed = 0f; return; }
            float at = motor.Distance - rules.Gap, was = x;
            x = Mathf.SmoothDamp(x, trail.At(at), ref xSpeed, lag, Mathf.Infinity, dt);
            if (x > 0.6f) side = -1f; else if (x < -0.6f) side = 1f;                                       // on the outer lanes he keeps to the middle of the road
            offset = Mathf.SmoothDamp(offset, side * beside * (Screen.width < Screen.height ? 0.85f : 1f), ref offsetSpeed, 0.35f, Mathf.Infinity, dt);

            float y = Path(at, dt);
            if (hop >= 0f) Play(Hop, 0.08f); else if (ducking) Play(Duck, 0.12f); else Play(Run, 0.13f);
            float pace = Mathf.InverseLerp(motor.Config.startSpeed, motor.Config.maxSpeed, motor.Speed);
            animator.SetFloat(Rate, Mathf.Lerp(1f, 1.35f, pace) + (rules.Gap > rules.Close + 0.3f ? 0.12f : 0f));

            lean = Mathf.Lerp(lean, Mathf.Clamp((x - was) / dt / (motor.Config.laneWidth / motor.Config.laneChangeTime), -1f, 1f), 1f - Mathf.Exp(-12f * dt));
            transform.SetPositionAndRotation(new Vector3(x + offset, y, motor.transform.position.z - rules.Gap), Quaternion.Euler(0f, lean * turnAngle, -lean * leanAngle));
        }

        /// <summary>Looks at the road in front of himself. Returns his height above it.</summary>
        float Path(float at, float dt)
        {
            float speed = Mathf.Max(motor.Speed, 4f); ducking = false;
            if (obstacles.Next(at, x, 0.3f, out var thing, out float gap))
            {
                if (thing.pass == PassBy.Jump && hop < 0f && gap <= speed * hopTime * 0.5f) { hop = 0f; hopHeight = Mathf.Min(thing.top + 0.3f, 1.4f); }
                if (thing.pass == PassBy.Slide && gap - thing.halfLength < speed * 0.22f) ducking = true;
            }
            if (hop < 0f) return 0f;
            hop += dt / hopTime; if (hop >= 1f) { hop = -1f; return 0f; }
            animator.SetFloat(Air, hop); return 4f * hopHeight * hop * (1f - hop);
        }

        /// <summary>The end of the run: he comes up, bends down, takes the runner on his shoulder and walks off with him.</summary>
        void TakeAway(float dt)
        {
            float before = over; over += dt; hop = -1f; rules.CloseIn(dt, catchAt.y);
            bool there = rules.Gap <= catchAt.y + 0.03f; if (!there) over = Mathf.Min(over, end.x - 0.01f);
            x = Mathf.SmoothDamp(x, motor.Lanes.X, ref xSpeed, 0.12f, Mathf.Infinity, dt); offset = Mathf.SmoothDamp(offset, side * catchAt.x, ref offsetSpeed, 0.2f, Mathf.Infinity, dt); lean = Mathf.Lerp(lean, 0f, 1f - Mathf.Exp(-10f * dt));

            if (over >= end.y && !holds) { holds = true; if (hero != null) hero.Carried = true; }
            animator.SetFloat(Rate, 1f);
            Play(over >= end.w - 0.2f ? Walk : over >= end.y + 0.3f ? Hold : there ? Lift : Run, over >= end.y ? 0.4f : 0.2f);
            carry = Mathf.MoveTowards(carry, holds ? 1f : 0f, dt / 0.45f); animator.SetLayerWeight(1, carry);
            turned = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(end.z, end.z + 0.75f, over));
            var way = Quaternion.Euler(0f, (over < end.y ? (there ? -side * 25f : 0f) : 0f) + side * turned * 164f, 0f);
            if (over > end.w) walked += way * Vector3.forward * (walkSpeed * Mathf.Clamp01((over - end.w) / 0.4f) * dt);
            transform.SetPositionAndRotation(new Vector3(x + offset, 0f, motor.transform.position.z - rules.Gap) + walked, Quaternion.Slerp(transform.rotation, way, 1f - Mathf.Exp(-14f * dt)));
        }

        void Play(int state, float fade)
        {
            if (playing == state) return;
            playing = state; animator.CrossFadeInFixedTime(state, fade, 0, state == Run ? 0.15f : 0f);
        }

        /// <summary>Between two poses a foot can end up under the road: then the whole body is lifted.</summary>
        void LateUpdate()
        {
            if (!shown || Time.deltaTime <= 0f) return;
            float under = -0.04f - Mathf.Min(toeL.position.y, toeR.position.y);
            if (under > 0f) hips.position += Vector3.up * under;
            for (int i = 0; i < 12; i++) if (fingers[i] != null) fingers[i].localRotation = curled[i];
            if (holds && hero != null) hero.HangOver(shoulder.position, transform.forward);
        }
    }
}
