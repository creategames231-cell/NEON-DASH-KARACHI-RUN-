using UnityEngine;

namespace NeonDash
{
    /// <summary>All movement tuning lives here so feel can be changed without touching code.</summary>
    [CreateAssetMenu(menuName = "Neon Dash/Runner Config")]
    public sealed class RunnerConfig : ScriptableObject
    {
        [Header("Lanes")]
        [Min(0.5f)] public float laneWidth = 2.5f;
        [Tooltip("Seconds to cross one full lane."), Min(0.05f)] public float laneChangeTime = 0.2f;

        [Header("Speed (m/s)")]
        public float startSpeed = 11f;
        public float maxSpeed = 26f;
        [Tooltip("Metres after which about 63% of the extra speed has been gained."), Min(1f)] public float speedRampDistance = 1800f;
        [Min(0.01f)] public float launchTime = 0.6f;

        [Header("Jump and slide")]
        public float jumpHeight = 1.75f;
        [Tooltip("Seconds from take-off to landing."), Min(0.1f)] public float jumpTime = 0.72f;
        [Min(0.1f)] public float slideTime = 0.75f;
        [Tooltip("A command pressed this many seconds too early still counts."), Min(0f)] public float commandBuffer = 0.18f;

        /// <summary>Quick gains early, then a gentle approach to the maximum.</summary>
        public float SpeedAt(float distance) =>
            maxSpeed - (maxSpeed - startSpeed) * Mathf.Exp(-Mathf.Max(0f, distance) / speedRampDistance);
    }
}
