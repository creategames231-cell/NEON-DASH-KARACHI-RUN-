using UnityEngine;
using UnityEngine.UI;

namespace NeonDash
{
    /// <summary>The words of whoever speaks, small at the lower edge, away from the lanes ahead.</summary>
    [DefaultExecutionOrder(61)]
    public sealed class Subtitles : MonoBehaviour
    {
        [SerializeField] TalkDirector talk;
        [SerializeField] GameFlow flow;
        [SerializeField] RectTransform plate;
        [SerializeField] CanvasGroup group;
        [SerializeField] Text words;
        [Tooltip("Metres above the lower edge of the screen: wide, tall, and tall while the jetpack button is there."), SerializeField] Vector3 height = new Vector3(26f, 40f, 262f);
        [SerializeField] float widest = 1000f;
        float shown;

        void OnEnable() { talk.Said += Show; group.alpha = shown = 0f; }
        void OnDisable() => talk.Said -= Show;

        void Show(TalkLine l)
        {
            if (l == null) return;
            var v = talk.Bank.voices[(int)l.who];
            words.text = $"<color=#{ColorUtility.ToHtmlStringRGB(v.color)}>{v.name}:</color>  {l.text}"; plate.localScale = Vector3.one * 0.92f;
            float wide = words.preferredWidth; words.transform.localScale = Vector3.one * Mathf.Min(1f, (widest - 60f) / wide);       // long lines get a little smaller instead of leaving the screen
            plate.sizeDelta = new Vector2(Mathf.Min(wide + 60f, widest), plate.sizeDelta.y);
        }

        void Update()
        {
            bool on = talk.Speaking && flow.State != GameState.Paused; shown = Mathf.MoveTowards(shown, on ? 1f : 0f, Time.unscaledDeltaTime * 7f); group.alpha = shown;
            plate.localScale = Vector3.one * Mathf.MoveTowards(plate.localScale.x, 1f, Time.unscaledDeltaTime);
            bool tall = Screen.height > Screen.width; plate.anchoredPosition = new Vector2(0f, !tall ? height.x : flow.State == GameState.Menu ? height.y : height.z);
        }
    }
}
