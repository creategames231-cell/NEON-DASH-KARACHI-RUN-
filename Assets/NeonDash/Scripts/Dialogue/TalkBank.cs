using System;
using UnityEngine;

namespace NeonDash
{
    /// <summary>What is being talked about. The names are the same as in Blender/audio/talk.py. New ones go to the end: the numbers are stored in the scene.</summary>
    public enum TalkTopic
    {
        ChaseStart, PoliceClose, LastChance, PoliceGone, NearMiss, NakaAhead, NakaEscaped, Caught,
        ChaiStall, FruitStall, RickshawStand, Street,
        RainStart, ColdStart, HotStart, HotCoat, RainReady, ColdReady, WearRaincoat, WearJacket, CoatOff,
        ManyCoins, GoodJump, Jetpack, SpeedChai, Saved,
        PedestrianCrossing, CartCrossing, FastBike, BusStopping, LaneRickshaw,
    }

    public enum Speaker { Hero, Police, ChaiWala, FruitWala, Rickshaw, Uncle, Aunty }

    [Serializable] public sealed class TalkLine
    {
        public string id; public Speaker who; [TextArea(1, 2)] public string text;
        [Tooltip("Without one, only the words are shown.")] public AudioClip clip;
        /// <summary>Seconds the words stay: as long as the voice, but never too short to read.</summary>
        public float Seconds => Mathf.Max(clip != null ? clip.length + 0.15f : 0f, 0.55f + text.Length * 0.036f);
    }

    /// <summary>One line, or a line and its answer.</summary>
    [Serializable] public sealed class Talk { public TalkTopic topic; public TalkLine[] lines; }

    /// <summary>How a topic behaves among the others.</summary>
    [Serializable] public struct TalkManner
    {
        public TalkTopic topic;
        [Tooltip("The higher one speaks when two want to. Much higher: it cuts the other short.")] public int weight;
        [Tooltip("How often something is said at all when it happens."), Range(0f, 1f)] public float chance;
        [Tooltip("Seconds before the same topic comes up again.")] public float rest;
        [Tooltip("Seconds after it happened that it is still worth saying.")] public float fresh;
    }

    [Serializable] public struct TalkVoice { public string name; public Color color; [Range(0f, 1.5f)] public float volume; }

    /// <summary>All lines of the game, who says them and when.</summary>
    [CreateAssetMenu(menuName = "Neon Dash/Talk Bank")]
    public sealed class TalkBank : ScriptableObject
    {
        public Talk[] talks = new Talk[0];
        public TalkManner[] manners = new TalkManner[0];
        [Tooltip("In the order of the Speaker enum.")] public TalkVoice[] voices = new TalkVoice[0];
        [Tooltip("Quiet seconds after somebody spoke.")] public float pause = 2.2f;
        [Tooltip("From this weight on, nobody waits for that pause.")] public int urgent = 55;
        [Tooltip("Cuts another one short when it weighs this much more.")] public int cuts = 25;
    }
}
