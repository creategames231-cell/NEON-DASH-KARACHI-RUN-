using UnityEngine;

namespace NeonDash
{
    /// <summary>Traffic that can be heard where it is: an engine that follows each near vehicle, sinks in pitch as it passes, and the rush of air beside the ear.</summary>
    [DefaultExecutionOrder(41)]
    public sealed class StreetEars : MonoBehaviour
    {
        [SerializeField] ObstacleField obstacles;
        [SerializeField] RunnerMotor motor;
        [SerializeField] GameFlow flow;
        [SerializeField] AudioClip rickshaw, bus, bike, whoosh;
        [SerializeField, Tooltip("Stronger than in nature (1), so it is noticed at a run.")] float doppler = 1.7f;
        [SerializeField, Tooltip("Metres: engines are heard up to here.")] float hearing = 48f;

        sealed class Voice { public AudioSource source; public Transform on; public float lastGap; public bool taken; }
        readonly Voice[] engines = new Voice[4]; readonly AudioSource[] shots = new AudioSource[4]; readonly Transform[] shotOn = new Transform[4]; int shot;
        /// <summary>Vehicles heard now, and how many rushed past in this run.</summary>
        public int Heard { get; private set; }
        public int Rushes { get; private set; }

        /// <summary>A sound with a place. It is as loud as it is told to be, wherever it is: only its direction comes from the place.</summary>
        public static AudioSource Placed(Transform parent, string name, bool loop)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); var s = go.AddComponent<AudioSource>(); s.playOnAwake = false; s.loop = loop; s.spatialBlend = 1f; s.dopplerLevel = 0f; s.spread = 35f; s.volume = 0f;
            s.rolloffMode = AudioRolloffMode.Custom; s.maxDistance = 400f; s.SetCustomCurve(AudioSourceCurveType.CustomRolloff, AnimationCurve.Constant(0f, 1f, 1f)); return s;
        }

        void Awake()
        {
            for (int i = 0; i < engines.Length; i++) engines[i] = new Voice { source = Placed(transform, "Engine", true) };
            for (int i = 0; i < shots.Length; i++) shots[i] = Placed(transform, "Passing", false);
        }
        void OnEnable() => flow.Restarted += Begin;
        void OnDisable() => flow.Restarted -= Begin;
        void Begin() { Rushes = 0; foreach (var e in engines) { e.on = null; e.source.Stop(); } }

        /// <summary>One sound that stays with a thing: a horn, a bell, brakes.</summary>
        public void Say(AudioClip clip, Transform on, float volume, float pitch = 1f)
        {
            shot = (shot + 1) % shots.Length; var s = shots[shot]; shotOn[shot] = on; s.transform.position = on.position + Vector3.up; s.clip = clip; s.pitch = pitch; s.volume = volume * Save.Data.sound; s.Play();
        }

        void LateUpdate()
        {
            for (int i = 0; i < shots.Length; i++) if (shots[i].isPlaying && shotOn[i] != null) { if (shotOn[i].gameObject.activeInHierarchy) shots[i].transform.position = shotOn[i].position + Vector3.up; else shotOn[i] = null; }
            bool on = flow.State == GameState.Running; float dt = Time.unscaledDeltaTime; Heard = 0;
            foreach (var e in engines) e.taken = false;
            if (on)
            {
                foreach (var v in obstacles.Traffic) if (Mathf.Abs(v.gap) < hearing) Engine(v);
            }
            foreach (var e in engines)
            {
                if (e.taken) { Heard++; continue; }
                e.source.volume = Mathf.MoveTowards(e.source.volume, 0f, dt * 2.5f); if (e.source.volume <= 0f) { if (e.source.isPlaying) e.source.Stop(); e.on = null; }
            }
        }

        void Engine(ObstacleField.Vehicle v)
        {
            Voice mine = null, free = null; foreach (var e in engines) { if (e.on == v.t) mine = e; else if (e.on == null) free = e; }
            bool big = v.type.halfLength > 2f, small = v.type.halfWidth < 0.5f;
            if (mine == null)
            {
                if (free == null) return;
                mine = free; mine.on = v.t; mine.lastGap = v.gap; mine.source.clip = big ? bus : small ? bike : rickshaw; mine.source.volume = 0f; mine.source.time = Random.value * mine.source.clip.length * 0.9f; mine.source.Play();
            }
            mine.taken = true; mine.source.transform.position = v.t.position + Vector3.up * 0.6f;
            // measured from the eye and ear behind him, which move as he does
            float away = Mathf.Abs(v.gap), closing = motor.Speed - v.speed;
            float near = Mathf.Clamp01(1f - away / hearing); mine.source.volume = Mathf.MoveTowards(mine.source.volume, Save.Data.sound * (big ? 0.62f : small ? 0.42f : 0.5f) * near * near, Time.unscaledDeltaTime * 3f);
            float towards = closing * Mathf.Clamp((v.gap + 2f) / 7f, -1f, 1f); mine.source.pitch = Mathf.Clamp(343f / (343f - towards * doppler), 0.75f, 1.35f) * (v.speed == 0f ? 0.82f : 1f);
            if (mine.lastGap > 0f && v.gap <= 0f && Mathf.Abs(closing) > 6f) { Rushes++; Say(whoosh, v.t, Mathf.Clamp01(closing / 34f) * (big ? 0.85f : 0.6f), big ? 0.82f : small ? 1.25f : 1f); }
            mine.lastGap = v.gap;
        }
    }
}
