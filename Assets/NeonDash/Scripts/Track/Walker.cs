using UnityEngine;

namespace NeonDash
{
    /// <summary>A pedestrian strolling along the pavement. Starts again from his place whenever his piece of street is reused.</summary>
    public sealed class Walker : MonoBehaviour
    {
        [SerializeField] float speed = 1.25f;
        Vector3 home;
        void Awake() => home = transform.localPosition;
        void OnEnable()
        {
            transform.localPosition = home;
            GetComponent<Animator>().Play(0, 0, Random.value);
        }
        void Update() => transform.localPosition += transform.localRotation * Vector3.forward * (speed * Time.deltaTime);
    }
}
