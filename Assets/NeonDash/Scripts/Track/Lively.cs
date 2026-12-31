using UnityEngine;

namespace NeonDash
{
    /// <summary>Somebody at the roadside who moves: a vendor, a driver, a guest. Costs nothing until the runner is near, and is not drawn far away.</summary>
    public sealed class Lively : MonoBehaviour
    {
        [Tooltip("Metres: moves from here on, and is drawn from here on."), SerializeField] Vector2 range = new Vector2(44f, 95f);
        [Tooltip("Only there while he moves, such as steam."), SerializeField] GameObject[] near = new GameObject[0];
        Animator body; Renderer[] looks; Behaviour cloth, extra; static Transform eye; float next; int level = -1;

        void Awake() { body = GetComponent<Animator>(); looks = GetComponentsInChildren<Renderer>(true); cloth = GetComponent<Kameez>(); extra = GetComponent<TeaStream>(); }
        void OnEnable() { level = -1; next = 0f; }

        void Update()
        {
            if ((next -= Time.deltaTime) > 0f) return;
            next = 0.2f + Random.value * 0.1f; if (eye == null) { var c = Camera.main; if (c == null) return; eye = c.transform; }
            float to = transform.position.z - eye.position.z; int now = to < -6f || to > range.y ? 0 : to > range.x ? 1 : 2; if (now == level) return;
            bool fresh = now == 2 && level != 2; level = now;
            body.enabled = now == 2; if (cloth != null) cloth.enabled = now == 2; if (extra != null) extra.enabled = now == 2;
            foreach (var r in looks) r.enabled = now > 0; foreach (var g in near) g.SetActive(now == 2);
            if (fresh) for (int i = 0; i < body.layerCount; i++) body.Play(0, i, Random.value);      // nobody moves in step with his neighbour
        }
    }
}
