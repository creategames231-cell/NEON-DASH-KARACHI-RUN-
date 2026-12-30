using UnityEngine;

namespace NeonDash
{
    /// <summary>Moves the player forward, across lanes, and through jumps and slides.</summary>
    [DefaultExecutionOrder(-20)]
    public sealed class RunnerMotor : MonoBehaviour
    {
        [SerializeField] RunnerConfig config;
        [SerializeField] RunnerInput input;
        [SerializeField] GameFlow flow;

        public RunnerConfig Config => config;
        public float Speed { get; private set; }
        /// <summary>1 normally, more while boosted.</summary>
        public float SpeedFactor { get; set; } = 1f;
        /// <summary>How the weather and his clothes let him move in this run.</summary>
        public Handling Handling { get; private set; } = Handling.Normal;
        /// <summary>Metres run. Unaffected by world origin shifts.</summary>
        public float Distance { get; private set; }
        public LaneMover Lanes { get; private set; }
        public VerticalMover Vertical { get; private set; }
        /// <summary>Top of the runner above the road, for collisions.</summary>
        public float Top => Vertical.Y + (Vertical.Phase == VerticalPhase.Slide ? 0.75f : 1.7f);

        /// <summary>Seconds since he last stumbled over something.</summary>
        public float SinceStumble { get; private set; } = 99f;
        /// <summary>He hit something and keeps only this share of his speed. He picks it up again by himself.</summary>
        public void Stumble(float keep) { Speed *= keep; SinceStumble = 0f; }

        void Awake() => ResetRun();
        void OnEnable() { input.Command += OnCommand; flow.Restarted += ResetRun; }
        void OnDisable() { input.Command -= OnCommand; flow.Restarted -= ResetRun; }

        void ResetRun()
        {
            Movers();
            Speed = Distance = 0f; SpeedFactor = 1f; SinceStumble = 99f;
            transform.position = Vector3.zero;
        }

        /// <summary>Set before a run starts. A lower jump is also a shorter one: the pull of the earth stays the same.</summary>
        public void Handle(Handling h) { Handling = h; Movers(); }
        void Movers()
        {
            Lanes = new LaneMover(config.laneWidth, config.laneChangeTime * Handling.laneTime, Handling.slip);
            Vertical = new VerticalMover(config.jumpHeight * Handling.jump, config.jumpTime * Mathf.Sqrt(Handling.jump), config.slideTime, config.commandBuffer);
        }

        void OnCommand(RunnerCommand c)
        {
            if (flow.State != GameState.Running) return;
            if (c == RunnerCommand.Left) Lanes.Shift(-1);
            else if (c == RunnerCommand.Right) Lanes.Shift(1);
            else if (c == RunnerCommand.Jump) Vertical.Jump();
            else if (c == RunnerCommand.Slide) Vertical.Slide();
        }

        void Update()
        {
            if (flow.State == GameState.GameOver) { Speed = 0f; Vertical.Tick(Time.deltaTime); Place(0f); return; }
            if (flow.State != GameState.Running) return;
            float dt = Time.deltaTime; SinceStumble += dt;
            Speed = Mathf.MoveTowards(Speed, config.SpeedAt(Distance) * SpeedFactor * Handling.speed, config.startSpeed / config.launchTime * dt);
            float step = Speed * dt;
            Distance += step;
            Lanes.Tick(dt);
            Vertical.Tick(dt);
            Place(step);
        }

        void Place(float step) => transform.position = new Vector3(Lanes.X, Vertical.Y, transform.position.z + step);
    }
}
