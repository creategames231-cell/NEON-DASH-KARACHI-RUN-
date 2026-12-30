using UnityEngine;
using UnityEngine.UI;

namespace NeonDash
{
    /// <summary>Score, coins and running power-ups while playing, plus the pause and game over card.</summary>
    [DefaultExecutionOrder(60)]
    public sealed class RunHud : MonoBehaviour
    {
        [SerializeField] GameFlow flow;
        [SerializeField] RunnerMotor runner;
        [SerializeField] RunScore score;
        [SerializeField] RunnerPowers powers;
        [SerializeField, Tooltip("Optional: the officer behind the runner.")] PoliceChaser police;
        [Header("While running")]
        [SerializeField] GameObject play;
        [SerializeField] GameObject hint;
        [SerializeField] Text points, metres, coins, toast;
        [SerializeField, Tooltip("In the order of the PowerUp enum.")] GameObject[] powerRows;
        [SerializeField] Image[] powerBars;
        [Tooltip("Flies with a bought jetpack. Only there when he has one."), SerializeField] GameObject flyButton;
        [SerializeField] GameObject flyKey;
        [SerializeField] Text flyCount;
        [Header("Card")]
        [SerializeField] GameObject panel;
        [SerializeField] GameObject resumeButton;
        [SerializeField] RectTransform card;
        [SerializeField] Text title, result, resultLine, resultBest;
        [SerializeField, Tooltip("Seconds the end of the run is shown before the card covers it.")] float cardDelay;

        int shownPoints = -1, shownMetres = -1, shownCoins = -1, shownJets = -1;
        float toastLeft, coinPop, cardIn;

        void OnEnable() { flow.StateChanged += OnState; powers.Timers.Started += OnPower; powers.ShieldBroke += OnShield; if (police != null) police.Stumbled += OnStumble; OnState(flow.State); }
        void OnDisable() { flow.StateChanged -= OnState; powers.Timers.Started -= OnPower; powers.ShieldBroke -= OnShield; if (police != null) police.Stumbled -= OnStumble; }

        void OnPower(PowerUp k) { if (flow.State == GameState.Running) Toast(powers.Catalog.powers[(int)k].name.ToUpperInvariant() + "!", powers.Catalog.powers[(int)k].color); }
        void OnShield() => Toast("SAVED!", Color.white);
        void OnStumble(int left) => Toast(left > 1 ? "POLICE!" : "LAST CHANCE!", left > 1 ? new Color(1f, 0.82f, 0.23f) : new Color(1f, 0.36f, 0.28f));
        void Toast(string text, Color c) { toast.text = text; toast.color = c; toastLeft = 1.3f; toast.gameObject.SetActive(true); }

        void Update()
        {
            var k = UnityEngine.InputSystem.Keyboard.current;
            if (k != null && flow.State == GameState.GameOver && (k.enterKey.wasPressedThisFrame || k.rKey.wasPressedThisFrame)) flow.Restart();
            if (k != null && k.fKey.wasPressedThisFrame) Fly();
            bool can = powers.CanFly; if (flyButton.activeSelf != can) { flyButton.SetActive(can); flyKey.SetActive(!Application.isMobilePlatform); }
            if (can && Save.Data.jets != shownJets) flyCount.text = "x" + (shownJets = Save.Data.jets);
            var tap = UnityEngine.InputSystem.Pointer.current;                // whoever has seen the end often enough taps it away
            if (cardIn > 0f && ((cardIn -= Time.deltaTime) <= 0f || (cardIn < cardDelay - 0.7f && tap != null && tap.press.wasPressedThisFrame))) { cardIn = 0f; panel.SetActive(true); }
            // Text is only rebuilt when a number really changes.
            if (score.Score != shownPoints) points.text = (shownPoints = score.Score).ToString("N0");
            if (score.Distance != shownMetres) metres.text = (shownMetres = score.Distance) + " m";
            if (score.Coins != shownCoins) { coinPop = score.Coins > shownCoins ? 1f : 0f; coins.text = (shownCoins = score.Coins).ToString(); }
            coinPop = Mathf.MoveTowards(coinPop, 0f, Time.deltaTime * 6f); coins.transform.localScale = Vector3.one * (1f + 0.25f * coinPop);

            for (int i = 0; i < powerRows.Length; i++)
            {
                bool on = powers.Timers.Has((PowerUp)i);
                if (powerRows[i].activeSelf != on) powerRows[i].SetActive(on);
                if (on) powerBars[i].fillAmount = powers.Timers.Share((PowerUp)i);
            }
            if (toastLeft > 0f)
            {
                toastLeft -= Time.deltaTime; float t = 1.3f - toastLeft;
                toast.transform.localScale = Vector3.one * (t < 0.12f ? Mathf.Lerp(0.4f, 1.15f, t / 0.12f) : Mathf.Lerp(1.15f, 1f, (t - 0.12f) / 0.1f));
                var c = toast.color; c.a = Mathf.Clamp01(toastLeft / 0.35f); toast.color = c;
                if (toastLeft <= 0f) toast.gameObject.SetActive(false);
            }
        }

        void OnState(GameState state)
        {
            bool over = state == GameState.GameOver, paused = state == GameState.Paused;
            play.SetActive(state != GameState.Menu && !over);
            cardIn = over ? cardDelay : 0f;
            panel.SetActive((over && cardIn <= 0f) || paused);
            resumeButton.SetActive(paused);
            card.sizeDelta = new Vector2(card.sizeDelta.x, paused ? 730f : 610f);
            hint.SetActive(state == GameState.Ready && Save.Data.runs < 3);
            if (state == GameState.Ready) { toastLeft = 0f; toast.gameObject.SetActive(false); }
            if (!over && !paused) return;
            title.text = paused ? "PAUSED" : score.NewBestScore ? "NEW BEST!" : "GAME OVER";
            result.text = score.Score.ToString("N0");
            resultLine.text = score.Distance + " m     +" + score.Coins + (score.Coins == 1 ? " coin" : " coins");
            resultBest.text = "BEST  " + Save.Data.bestScore.ToString("N0") + "    " + Save.Data.bestDistance + " m";
        }

        // Button targets
        public void Fly() => powers.UseJet();
        public void Pause() => flow.TogglePause();
        public void Restart() => flow.Restart();
        public void Home() => flow.GoToMenu();
    }
}
