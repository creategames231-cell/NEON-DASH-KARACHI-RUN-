using UnityEngine;

namespace NeonDash
{
    /// <summary>Chase camera: locked to the player's z (safe across origin shifts), soft sideways, wider at speed.</summary>
    [RequireComponent(typeof(Camera)), DefaultExecutionOrder(50)]
    public sealed class RunnerCamera : MonoBehaviour
    {
        [SerializeField] RunnerMotor target;
        [SerializeField] Vector3 offset = new Vector3(0f, 3.15f, -5.2f);
        [SerializeField] float lookAhead = 7f, lookHeight = 1.35f, sideFollow = 0.78f, sideSharpness = 11f;
        [SerializeField] float slowFov = 60f, fastFov = 72f;
        [SerializeField, Range(0f, 1f), Tooltip("How much of a jump the camera follows.")] float jumpFollow = 0.45f;

        Camera cam;
        float x;

        void Awake() => cam = GetComponent<Camera>();

        void LateUpdate()
        {
            Vector3 p = target.transform.position;
            x = Mathf.Lerp(x, p.x * sideFollow, 1f - Mathf.Exp(-sideSharpness * Time.deltaTime));
            transform.position = new Vector3(x + offset.x, p.y * jumpFollow + offset.y, p.z + offset.z);
            Vector3 look = new Vector3(Mathf.Lerp(x, p.x, 0.35f), p.y * jumpFollow + lookHeight, p.z + lookAhead);
            transform.rotation = Quaternion.LookRotation(look - transform.position);
            float pace = Mathf.InverseLerp(target.Config.startSpeed, target.Config.maxSpeed, target.Speed);
            // Portrait phones need a wider vertical view to keep all three lanes on screen.
            float portrait = Mathf.Clamp01(1f - cam.aspect) * 26f;
            cam.fieldOfView = Mathf.Lerp(slowFov, fastFov, pace) + portrait;
        }
    }
}
