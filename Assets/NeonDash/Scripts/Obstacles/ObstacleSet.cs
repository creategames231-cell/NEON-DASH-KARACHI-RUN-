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
        [Tooltip("Part of a police naka: whoever runs into it is arrested at once. Never placed at random.")] public bool arrests;
    }

    /// <summary>What a pattern asks for in one lane: letters are listed at ObstaclePattern.rows.</summary>
    [Serializable]
    public sealed class ObstaclePattern
    {
        public string name;
        [Tooltip("One text per row, one letter per lane, left to right. '.' free, 'D' dodge, 'J' jump, 'S' slide, 'M' moving vehicle, 'P' parked and too big to jump. Mirrored at random.")] public string[] rows;
        [Tooltip("Seconds between its rows."), Min(1f)] public float gap = 1.15f;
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

        [Header("Patterns")] public ObstaclePattern[] patterns = new ObstaclePattern[0];
        [Tooltip("Chance that a pattern starts instead of a loose row."), Range(0f, 1f)] public float patternShare = 0.22f;
        [Header("Police naka")][Tooltip("Metres before the first one.")] public float firstNaka = 380f;
        [Tooltip("Metres between them, least and most.")] public Vector2 nakaGap = new Vector2(450f, 700f);
        [Tooltip("Seconds of free road before one."), Min(1f)] public float nakaRoom = 2.1f;
        [Header("Coins and power-ups")][Range(0f, 1f)] public float coinShare = 0.72f;
        public float firstPowerUp = 130f;
        [Tooltip("Metres between power-ups, least and most.")] public Vector2 powerUpGap = new Vector2(230f, 380f);
        [Tooltip("In the order of the PowerUp enum.")] public float[] powerUpWeights = { 1.2f, 1.1f, 1.1f, 0.9f, 0.7f };

        public float Difficulty(float distance) => 1f - Mathf.Exp(-Mathf.Max(0f, distance) / difficultyDistance);
    }
}
