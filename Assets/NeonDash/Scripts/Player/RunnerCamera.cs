using UnityEngine;

namespace NeonDash
{
    /// <summary>Chase camera: locked to the player's z (safe across origin shifts), soft sideways, wider at speed.</summary>
    [RequireComponent(typeof(Camera)), DefaultExecutionOrder(50)]
    public sealed class RunnerCamera : MonoBehaviour
    {
        [SerializeField] RunnerMotor target;
        [SerializeField, Tooltip("Optional: shows the runner from the front while the main menu is open.")] GameFlow flow;
        [SerializeField] Vector3 menuFrom = new Vector3(-1.0f, 1.45f, 3.6f), menuLook = new Vector3(-0.95f, 0.95f, 0f);
        [SerializeField] float menuFov = 40f;
        [SerializeField] Vector3 offset = new Vector3(0f, 3.15f, -5.2f);
        [SerializeField] float lookAhead = 7f, lookHeight = 1.35f, sideFollow = 0.78f, sideSharpness = 11f;
        [SerializeField] float slowFov = 60f, fastFov = 72f;
        [SerializeField, Range(0f, 1f), Tooltip("How much of a jump the camera follows.")] float jumpFollow = 0.45f;

        Camera cam;
        float x, up, menu;

        void Awake() { cam = GetComponent<Camera>(); menu = flow != null && flow.State == GameState.Menu ? 1f : 0f; }

        void LateUpdate()
        {
            Vector3 p = target.transform.position;
            x = Mathf.Lerp(x, p.x * sideFollow, 1f - Mathf.Exp(-sideSharpness * Time.deltaTime));
            float follow = target.Vertical.Phase == VerticalPhase.Fly ? 0.8f : jumpFollow;
            up = Mathf.Lerp(up, p.y * follow, target.Vertical.Phase == VerticalPhase.Ground ? 1f - Mathf.Exp(-14f * Time.deltaTime) : 1f - Mathf.Exp(-24f * Time.deltaTime));
            transform.position = new Vector3(x + offset.x, up + offset.y, p.z + offset.z);
            Vector3 look = new Vector3(Mathf.Lerp(x, p.x, 0.35f), up + lookHeight, p.z + lookAhead);
            transform.rotation = Quaternion.LookRotation(look - transform.position);
            float pace = Mathf.InverseLerp(target.Config.startSpeed, target.Config.maxSpeed, target.Speed);
            // Portrait phones need a wider vertical view to keep all three lanes on screen.
            float portrait = Mathf.Clamp01(1f - cam.aspect) * 26f;
            cam.fieldOfView = Mathf.Lerp(slowFov, fastFov, pace) + portrait;
            if (flow != null) Menu(p, look);
        }

        /// <summary>Swings round the runner from the menu view to the chase view.</summary>
        void Menu(Vector3 p, Vector3 look)
        {
            menu = Mathf.MoveTowards(menu, flow.State == GameState.Menu ? 1f : 0f, Time.deltaTime / 1.05f);
            if (menu <= 0f) return;
            float t = menu * menu * (3f - 2f * menu);
            bool tall = cam.aspect < 1f;
            Vector3 from = tall ? new Vector3(0.25f, menuFrom.y, menuFrom.z * 1.4f) : menuFrom, at = p + (tall ? new Vector3(0f, 0.98f, 0f) : menuLook);
            Vector3 a = transform.position - p, b = from;
            float end = Mathf.Atan2(b.x, b.z) * Mathf.Rad2Deg, angle = Mathf.Lerp(180f, end < 0f ? end + 360f : end, t) * Mathf.Deg2Rad;
            float far = Mathf.Lerp(new Vector2(a.x, a.z).magnitude, new Vector2(b.x, b.z).magnitude, t);
            transform.position = p + new Vector3(Mathf.Sin(angle) * far, Mathf.Lerp(a.y, b.y, t), Mathf.Cos(angle) * far);
            transform.rotation = Quaternion.LookRotation(Vector3.Lerp(look, at, 1f - Mathf.Pow(1f - t, 4f)) - transform.position);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, menuFov, t);
        }
    }
}
