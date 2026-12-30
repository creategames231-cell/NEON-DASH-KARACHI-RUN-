using UnityEngine;

namespace NeonDash
{
    /// <summary>What stands at the place where every run begins. It stays behind on the road when the runner leaves.</summary>
    [DefaultExecutionOrder(5)]
    public sealed class StartScene : MonoBehaviour
    {
        [SerializeField] RunnerMotor motor;
        [SerializeField, Tooltip("Hidden once the runner is this far away.")] float until = 30f;
        [SerializeField] GameObject things;

        void LateUpdate()
        {
            bool show = motor.Distance < until; if (things.activeSelf != show) things.SetActive(show);
            if (show) transform.position = new Vector3(0f, 0f, motor.transform.position.z - motor.Distance);
        }
    }
}
