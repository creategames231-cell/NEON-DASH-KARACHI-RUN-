using System;
using UnityEngine;

namespace NeonDash
{
    /// <summary>How the runner gets past an obstacle in its own lane.</summary>
    public enum PassBy { Dodge, Jump, Slide }

    /// <summary>What an obstacle does while the runner approaches.</summary>
    [Flags] public enum Motions { Parked = 1, Oncoming = 2, SameWay = 4, Crossing = 8 }

    [Serializable]
    public sealed class ObstacleType
    {
        public string name;
        [Tooltip("One is picked at random, for example different rickshaw colours.")] public GameObject[] variants;
        public PassBy pass;
        public Motions motions = Motions.Parked;
        [Header("Collision box (metres)")] public float halfWidth = 0.6f, halfLength = 0.5f, bottom = 0f, top = 1f;
        [Min(0f)] public float weight = 1f;
        [Tooltip("Metres run before it first appears."), Min(0f)] public float from;
    }

    /// <summary>One environment's obstacles and how hard they get.</summary>
    [CreateAssetMenu(menuName = "Neon Dash/Obstacle Set")]
    public sealed class ObstacleSet : ScriptableObject
    {
        public ObstacleType[] types;
        [Tooltip("Metres before the first obstacle.")] public float quietStart = 45f;
        [Tooltip("Seconds between rows at the start and at full difficulty.")] public float easyGap = 1.75f, hardGap = 1.05f;
        [Min(8f)] public float minimumGap = 17f;
        [Tooltip("Metres until difficulty is about two thirds of the way up.")] public float difficultyDistance = 1500f;
        [Tooltip("How far ahead obstacles appear.")] public float visibleRange = 120f;
        [Tooltip("Moving obstacles cover this many metres per metre the runner covers."), Range(0f, 0.6f)] public float drive = 0.32f;
        [Range(0f, 1f)] public float movingShare = 0.6f;

        public float Difficulty(float distance) => 1f - Mathf.Exp(-Mathf.Max(0f, distance) / difficultyDistance);
    }
}
