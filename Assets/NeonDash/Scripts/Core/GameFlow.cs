using System;
using UnityEngine;

namespace NeonDash
{
    public enum GameState { Ready, Running, Paused, GameOver, Menu }

    /// <summary>Owns the run state. Other systems listen to <see cref="StateChanged"/>.</summary>
    [DefaultExecutionOrder(-100)]
    public sealed class GameFlow : MonoBehaviour
    {
        [SerializeField] RunnerInput input;
        [SerializeField, Min(0f)] float readyTime = 1.2f;
        [SerializeField, Tooltip("Wait in the main menu instead of starting at once.")] bool menuFirst;

        public GameState State { get; private set; } = GameState.Ready;
        public event Action<GameState> StateChanged;
        /// <summary>Everything that belongs to one run goes back to its start here. No scene reload, so restarting is instant.</summary>
        public event Action Restarted;
        float readyLeft;
        /// <summary>Seconds since the opening scene of this run began, and how long it is.</summary>
        public float ReadyFor => readyTime - readyLeft;
        public float ReadyTime => readyTime;

        void Awake() { if (menuFirst) State = GameState.Menu; }

        void OnEnable() { readyLeft = readyTime; input.PausePressed += TogglePause; }

        void OnDisable() { input.PausePressed -= TogglePause; Time.timeScale = 1f; }

        void Update()
        {
            if (State == GameState.Ready && (readyLeft -= Time.deltaTime) <= 0f) Set(GameState.Running);
        }

        void OnApplicationPause(bool paused) { if (paused && State == GameState.Running) Set(GameState.Paused); }

        /// <summary>The runner hit something.</summary>
        public void Crash() { if (State == GameState.Running) Set(GameState.GameOver); }

        public void Restart()
        {
            readyLeft = readyTime;
            Restarted?.Invoke();
            Set(GameState.Ready);
        }

        /// <summary>From the main menu.</summary>
        public void Play() { if (State == GameState.Menu) { readyLeft = readyTime; Set(GameState.Ready); } }

        public void GoToMenu() { Restarted?.Invoke(); Set(GameState.Menu); }

        public void TogglePause()
        {
            if (State == GameState.Running) Set(GameState.Paused);
            else if (State == GameState.Paused) Set(GameState.Running);
        }

        void Set(GameState next)
        {
            State = next;
            Time.timeScale = next == GameState.Paused ? 0f : 1f;
            StateChanged?.Invoke(next);
        }
    }
}
