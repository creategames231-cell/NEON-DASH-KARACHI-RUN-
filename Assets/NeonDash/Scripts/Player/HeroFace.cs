using UnityEngine;

namespace NeonDash
{
    public enum Mood { Calm, Happy, Scared, Strained }

    /// <summary>Moves the bones of the hero's face and turns his head: he talks, blinks, looks frightened and looks back. Runs after the clips have posed him.</summary>
    [RequireComponent(typeof(Animator)), DefaultExecutionOrder(30)]
    public sealed class HeroFace : MonoBehaviour
    {
        [SerializeField, Tooltip("Has the shapes Up, Worried and Strained.")] SkinnedMeshRenderer brows;
        [SerializeField, Tooltip("Has the shape Smile.")] SkinnedMeshRenderer face;
        [Tooltip("Degrees: jaw while he talks loudest, and while he is frightened."), SerializeField] Vector2 jawOpen = new Vector2(9f, 5f);
        [Tooltip("Degrees the upper lids move: shut, and wide open."), SerializeField] Vector2 lids = new Vector2(26f, -9f);

        /// <summary>0 to 1: how far the voice opens his mouth now.</summary>
        public float Talk { get; set; }
        public Mood Mood { get; private set; }
        int smileShape; float moodLeft, lookLeft, lookSide = 1f, look, blinkIn = 2f, blink, wide, smile, open; Transform jaw, lidL, lidR, neck, head, chest; Quaternion jaw0, lidL0, lidR0; Vector3 jawAxis, lidLAxis, lidRAxis;

        void Awake()
        {
            var a = GetComponent<Animator>(); neck = a.GetBoneTransform(HumanBodyBones.Neck); head = a.GetBoneTransform(HumanBodyBones.Head); chest = a.GetBoneTransform(HumanBodyBones.Chest);
            foreach (var t in head.GetComponentsInChildren<Transform>()) { if (t.name.EndsWith("Jaw")) jaw = t; else if (t.name.EndsWith("LeftOrbicularisTop")) lidL = t; else if (t.name.EndsWith("RightOrbicularisTop")) lidR = t; }
            Vector3 right = Vector3.ProjectOnPlane(a.GetBoneTransform(HumanBodyBones.RightUpperLeg).position - a.GetBoneTransform(HumanBodyBones.LeftUpperLeg).position, Vector3.up).normalized;
            Vector3 In(Transform t) => t.parent.InverseTransformDirection(right).normalized;
            if (face != null) smileShape = face.sharedMesh.GetBlendShapeIndex("Smile");      // one mesh may hold the brows and the mouth
            jaw0 = jaw.localRotation; lidL0 = lidL.localRotation; lidR0 = lidR.localRotation; jawAxis = In(jaw); lidLAxis = In(lidL); lidRAxis = In(lidR);
        }

        public void Feel(Mood mood, float seconds) { Mood = mood; moodLeft = seconds; }
        /// <summary>Over the shoulder. side: 1 to the right.</summary>
        public void LookBack(float side, float seconds) { if (lookLeft <= 0f) lookSide = Mathf.Sign(side); lookLeft = seconds; }
        public void Rest() { Mood = Mood.Calm; moodLeft = lookLeft = look = Talk = 0f; }

        void LateUpdate()
        {
            float dt = Time.deltaTime; if (dt <= 0f) return;
            if ((moodLeft -= dt) <= 0f) Mood = Mood.Calm;
            float quick = 1f - Mathf.Exp(-14f * dt);
            wide = Mathf.Lerp(wide, Mood == Mood.Scared ? 1f : Mood == Mood.Strained ? -0.45f : Mood == Mood.Happy ? -0.15f : 0f, quick); smile = Mathf.Lerp(smile, Mood == Mood.Happy ? 1f : 0f, quick);
            open = Mathf.Lerp(open, Mathf.Max(Talk * jawOpen.x, Mood == Mood.Scared ? jawOpen.y : Mood == Mood.Happy ? 2.5f : 0f), 1f - Mathf.Exp(-26f * dt));
            if ((blinkIn -= dt) <= 0f) { blinkIn = Random.Range(1.8f, 4.5f); blink = 1f; }
            blink = Mathf.Max(0f, blink - dt * 7f); float shut = Mathf.Max(Mathf.Sin(blink * Mathf.PI), -wide), lid = shut > 0.001f ? shut * lids.x : Mathf.Max(0f, wide) * lids.y;
            jaw.localRotation = Quaternion.AngleAxis(open, jawAxis) * jaw0; lidL.localRotation = Quaternion.AngleAxis(lid, lidLAxis) * lidL0; lidR.localRotation = Quaternion.AngleAxis(lid, lidRAxis) * lidR0;
            if (brows != null) { brows.SetBlendShapeWeight(0, Mathf.Clamp01(Mathf.Max(wide, smile * 0.4f, Talk * 0.25f)) * 100f); brows.SetBlendShapeWeight(1, Mood == Mood.Scared ? wide * 100f : 0f); brows.SetBlendShapeWeight(2, Mathf.Clamp01(-wide * 2f) * 100f * (Mood == Mood.Strained ? 1f : 0f)); }
            if (face != null) face.SetBlendShapeWeight(smileShape, smile * 100f);

            look = Mathf.MoveTowards(look, (lookLeft -= dt) > 0f ? 1f : 0f, dt * 5.5f);
            if (look > 0f) { float t = Mathf.SmoothStep(0f, 1f, look) * lookSide; Vector3 up = Vector3.up; chest.rotation = Quaternion.AngleAxis(16f * t, up) * chest.rotation; neck.rotation = Quaternion.AngleAxis(38f * t, up) * neck.rotation; head.rotation = Quaternion.AngleAxis(42f * t, up) * head.rotation; }
        }
    }
}
