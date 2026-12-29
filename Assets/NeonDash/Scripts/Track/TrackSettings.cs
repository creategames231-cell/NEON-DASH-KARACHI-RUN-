using UnityEngine;

namespace NeonDash
{
    /// <summary>One environment's track pieces. A new environment is a new asset, not new code.</summary>
    [CreateAssetMenu(menuName = "Neon Dash/Track Settings")]
    public sealed class TrackSettings : ScriptableObject
    {
        public GameObject[] chunks;
        [Min(1f)] public float chunkLength = 40f;
        [Min(1)] public int chunksAhead = 6;
        [Min(1)] public int chunksBehind = 1;
        [Tooltip("Chunk numbers every run starts with. Empty: random from the start.")] public int[] opening = new int[0];
        [Tooltip("World is moved back to zero after this many chunks, to keep float precision.")] [Min(4)] public int originShiftChunks = 25;
        [Tooltip("Distance to a chunk at which it drops to the next Mesh LOD. Needs meshes with LODs.")] public float[] detailUntil = new float[0];
    }
}
