using System.Collections.Generic;
using UnityEngine;

namespace NeonDash
{
    /// <summary>Somebody at the roadside who may call out when the runner comes by: a chai stall, a fruit cart, a rickshaw stand.</summary>
    public sealed class TalkSpot : MonoBehaviour
    {
        public static readonly List<TalkSpot> Open = new List<TalkSpot>();
        public TalkTopic topic;
        /// <summary>He has seen the runner. Forgotten when his piece of street is used again.</summary>
        public bool Called { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() => Open.Clear();
        void OnEnable() { Called = false; Open.Add(this); }
        void OnDisable() => Open.Remove(this);
    }
}
