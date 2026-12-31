using UnityEngine;

namespace NeonDash
{
    /// <summary>What stands round a police naka and makes it seen and heard from far away: the board over the road, flashing lights, signs before it, a police mobile and officers on the pavement. One set, moved from naka to naka and arranged anew each time.</summary>
    [DefaultExecutionOrder(8)]
    public sealed class NakaView : MonoBehaviour
    {
        [SerializeField] ObstacleField obstacles;
        [SerializeField] RunnerMotor motor;
        [SerializeField] GameFlow flow;
        [SerializeField] AudioDirector sound;
        [SerializeField] GameObject things;
        [Tooltip("Parts that stand on one side of the road and change sides."), SerializeField] Transform[] sided;
        [Tooltip("Of these only some are there each time."), SerializeField] GameObject[] sometimes;
        [Tooltip("Metres: heard from here on, and whistles between these."), SerializeField] Vector3 heard = new Vector3(190f, 85f, 12f);

        float at = -1f, whistleIn; bool there;
        /// <summary>Metres to it. Very large when there is none.</summary>
        public float Gap => there ? at - motor.Distance : float.MaxValue;
        public bool Shown => there;

        void OnEnable() { flow.Restarted += Begin; Begin(); }
        void OnDisable() => flow.Restarted -= Begin;
        void Begin() { there = false; at = -1f; things.SetActive(false); }

        void LateUpdate()
        {
            if (there && motor.Distance - at > 16f) Begin();
            if (!there && obstacles.NakaAhead(out _, out float gap)) { there = true; at = motor.Distance + gap; whistleIn = 0f; Arrange(); things.SetActive(true); }
            if (!there) return;
            transform.position = new Vector3(0f, 0f, motor.transform.position.z + at - motor.Distance);
            float to = Gap; if (flow.State != GameState.Running || to > heard.y || to < heard.z) return;
            if ((whistleIn -= Time.deltaTime) <= 0f) { whistleIn = Random.Range(1.3f, 2.1f); sound.Whistle(Mathf.Lerp(0.6f, 0.2f, to / heard.y)); }
        }

        /// <summary>How loud the siren is here, 0 to 1.</summary>
        public float Siren => !there ? 0f : Gap >= 0f ? Mathf.Clamp01(1f - Gap / heard.x) : Mathf.Clamp01(1f + Gap / 14f);

        void Arrange()
        {
            foreach (var s in sided) { float side = Random.value < 0.5f ? -1f : 1f; var p = s.localPosition; p.x = Mathf.Abs(p.x) * side; s.localPosition = p; }
            for (int i = 0; i < sometimes.Length; i++) sometimes[i].SetActive(Random.value < 0.6f);
        }
    }
}
