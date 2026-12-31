using UnityEngine;

namespace NeonDash
{
    /// <summary>Walks as fast as he is really moved over the road, and stands still when he is not.</summary>
    [DefaultExecutionOrder(12)]
    public sealed class Crosser : MonoBehaviour
    {
        [Tooltip("Metres a second his walk was made for."), SerializeField] float stride = 1.35f;
        Animator animator; float x, rate;
        void Awake() => animator = GetComponent<Animator>();
        void OnEnable() { x = transform.position.x; rate = 1f; }
        void Update()
        {
            float dt = Time.deltaTime; if (dt <= 0f) return;
            rate = Mathf.Lerp(rate, Mathf.Clamp(Mathf.Abs(transform.position.x - x) / dt / stride, 0f, 2.2f), 1f - Mathf.Exp(-10f * dt)); x = transform.position.x; animator.speed = rate;
        }
    }
}
