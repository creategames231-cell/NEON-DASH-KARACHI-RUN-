using UnityEngine;
using UnityEngine.UI;

namespace NeonDash
{
    /// <summary>Distance and best while running, pause, and the game over panel.</summary>
    public sealed class RunHud : MonoBehaviour
    {
        const string BestKey = "neondash.best";

        [SerializeField] GameFlow flow;
        [SerializeField] RunnerMotor runner;
        [SerializeField] Text distance, best, title, result, resultBest;
        [SerializeField] GameObject panel, resumeButton, hint;
        [SerializeField] RectTransform card;

        int shown = -1;
        public int Best { get; private set; }

        void Awake() => Best = PlayerPrefs.GetInt(BestKey, 0);
        void OnEnable() { flow.StateChanged += OnState; OnState(flow.State); }
        void OnDisable() => flow.StateChanged -= OnState;

        void Update()
        {
            var k = UnityEngine.InputSystem.Keyboard.current;
            if (flow.State == GameState.GameOver && k != null && (k.enterKey.wasPressedThisFrame || k.rKey.wasPressedThisFrame)) flow.Restart();
            int d = Mathf.FloorToInt(runner.Distance);
            if (d == shown) return;     // no string garbage on frames where nothing changed
            shown = d;
            distance.text = d + " m";
        }

        void OnState(GameState state)
        {
            bool over = state == GameState.GameOver;
            panel.SetActive(over || state == GameState.Paused);
            resumeButton.SetActive(state == GameState.Paused);
            card.sizeDelta = new Vector2(card.sizeDelta.x, state == GameState.Paused ? 640f : 520f);
            hint.SetActive(state == GameState.Ready);
            if (over)
            {
                int d = Mathf.FloorToInt(runner.Distance);
                title.text = d > Best ? "NEW BEST!" : "GAME OVER";
                if (d > Best) { Best = d; PlayerPrefs.SetInt(BestKey, d); PlayerPrefs.Save(); }
                result.text = d + " m";
            }
            else if (state == GameState.Paused) { title.text = "PAUSED"; result.text = Mathf.FloorToInt(runner.Distance) + " m"; }
            resultBest.text = best.text = "BEST  " + Best + " m";
        }

        // Button targets
        public void Pause() => flow.TogglePause();
        public void Restart() => flow.Restart();
    }
}
