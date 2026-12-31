using UnityEngine;

namespace NeonDash
{
    /// <summary>Fair warning: a sign floats over whatever is about to happen, and the lane where he will meet it is marked on the road.</summary>
    [DefaultExecutionOrder(35)]
    public sealed class EventMarks : MonoBehaviour
    {
        [SerializeField] ObstacleField obstacles;
        [SerializeField] RunnerMotor motor;
        [SerializeField] GameFlow flow;
        [SerializeField] Transform sign, lane;
        [Tooltip("Seconds before the meeting that the marks appear, and go."), SerializeField] Vector2 shown = new Vector2(3.8f, 0.25f);

        void LateUpdate()
        {
            var t = obstacles.EventAhead; float gap = obstacles.EventGap, speed = Mathf.Max(motor.Speed, 8f);
            bool on = flow.State == GameState.Running && t != null && gap < speed * shown.x && gap > speed * shown.y;
            if (sign.gameObject.activeSelf != on) { sign.gameObject.SetActive(on); lane.gameObject.SetActive(on); }
            if (!on) return;
            float beat = 1f + 0.14f * Mathf.Sin(Time.time * 10f), size = Mathf.Lerp(0.8f, 1.9f, Mathf.InverseLerp(10f, 80f, t.position.z - motor.transform.position.z)) * beat;
            sign.SetPositionAndRotation(t.position + Vector3.up * (obstacles.EventTop + 0.45f + size * 0.5f), Quaternion.identity); sign.localScale = Vector3.one * size;
            lane.position = new Vector3(obstacles.EventLane * motor.Config.laneWidth, 0.02f, motor.transform.position.z + gap - 4.2f);
        }
    }
}
