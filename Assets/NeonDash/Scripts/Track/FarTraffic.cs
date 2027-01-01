using UnityEngine;

namespace NeonDash
{
    /// <summary>The other carriageway beyond the divider: its traffic comes towards the runner and goes round again.</summary>
    public sealed class FarTraffic : MonoBehaviour
    {
        [SerializeField] Transform eye;
        [SerializeField, Tooltip("Metres of road in use; a vehicle left behind comes back this far ahead.")] float span = 160f;
        [SerializeField] float slow = 7f, fast = 11f;

        void Update()
        {
            for (int i = 0; i < transform.childCount; i++)
            {
                var t = transform.GetChild(i); var p = t.position;
                p.z -= (i % 2 == 0 ? slow : fast) * Time.deltaTime;
                if (p.z < eye.position.z - 15f) p.z += span;
                else if (p.z > eye.position.z + span) p.z -= span;      // the road was started again behind him
                t.position = p;
            }
        }
    }
}
