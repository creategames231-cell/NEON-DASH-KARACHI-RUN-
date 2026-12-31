using UnityEngine;

namespace NeonDash
{
    /// <summary>The tea that falls from the kettle into the glass while he pours, wherever his hands are.</summary>
    [DefaultExecutionOrder(31)]
    public sealed class TeaStream : MonoBehaviour
    {
        [SerializeField] Transform spout, glass, stream;
        Renderer look; Animator body;
        void Awake() { look = stream.GetComponent<Renderer>(); body = GetComponent<Animator>(); }
        void OnDisable() { if (look != null) look.enabled = false; }
        void LateUpdate()
        {
            Vector3 a = spout.position, b = glass.position, d = a - b; bool pours = d.y > 0.12f && new Vector2(d.x, d.z).sqrMagnitude < 0.03f && !body.IsInTransition(0) && body.GetCurrentAnimatorStateInfo(0).IsName("Vendor_Pour_0"); look.enabled = pours; if (!pours) return;
            stream.SetPositionAndRotation((a + b) * 0.5f, Quaternion.FromToRotation(Vector3.up, d)); float thick = 0.011f / Mathf.Max(0.01f, stream.parent.lossyScale.x); stream.localScale = new Vector3(thick, d.magnitude * 0.5f / Mathf.Max(0.01f, stream.parent.lossyScale.y), thick);
        }
    }
}
