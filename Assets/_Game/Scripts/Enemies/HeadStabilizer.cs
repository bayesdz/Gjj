using UnityEngine;

namespace FalseParadise
{
    /// <summary>
    /// Поправка головы после анимации (Humanoid). У гоблина голова вынесена вперёд, а клипы Mixamo
    /// часто опускают шею и голову: без поправки лицо смотрит в пол и подбородок проходит сквозь грудь.
    /// Ограничивает наклон взгляда вниз/вверх относительно горизонта, поворачивая шею и голову.
    /// Пока аниматор в состоянии смерти (bool Dead), поправка плавно выключается.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class HeadStabilizer : MonoBehaviour
    {
        [Tooltip("Насколько можно опустить взгляд ниже горизонта, градусы")]
        [SerializeField] float maxDown = 15f;
        [Tooltip("Насколько можно поднять взгляд выше горизонта, градусы")]
        [SerializeField] float maxUp = 25f;
        [Range(0f, 1f)] [SerializeField] float neckShare = 0.4f;

        static readonly int DeadHash = Animator.StringToHash("Dead");

        Animator animator;
        Transform neck, head;
        Vector3 faceLocal;   // направление взгляда в локальных осях кости головы (из позы привязки)
        float weight = 1f;
        bool hasDead;

        void Awake()
        {
            animator = GetComponent<Animator>();
            Init();
        }

        public void Init()
        {
            if (animator == null) animator = GetComponent<Animator>();
            if (animator == null || !animator.isHuman) { enabled = false; return; }
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            neck = animator.GetBoneTransform(HumanBodyBones.Neck);
            if (head == null) { enabled = false; return; }
            // В позе привязки модель смотрит вдоль forward корня
            faceLocal = Quaternion.Inverse(head.rotation) * transform.forward;
            hasDead = false;
            foreach (var p in animator.parameters) if (p.nameHash == DeadHash) hasDead = true;
        }

        void LateUpdate() => Apply(Time.deltaTime);

        public void Apply(float dt)
        {
            if (head == null) return;
            bool dead = hasDead && animator.GetBool(DeadHash);
            weight = dt > 0f ? Mathf.MoveTowards(weight, dead ? 0f : 1f, dt * 3f) : (dead ? 0f : 1f);
            if (weight <= 0f) return;

            Vector3 face = head.rotation * faceLocal;
            float pitch = Mathf.Asin(Mathf.Clamp(face.y, -1f, 1f)) * Mathf.Rad2Deg; // + вверх
            float clamped = Mathf.Clamp(pitch, -maxDown, maxUp);
            float fix = (clamped - pitch) * weight;
            if (Mathf.Abs(fix) < 0.1f) return;

            Vector3 flat = new Vector3(face.x, 0f, face.z);
            if (flat.sqrMagnitude < 1e-6f) flat = transform.forward;
            Vector3 axis = Vector3.Cross(flat.normalized, Vector3.up); // поворот вокруг «ушей»: + поднимает взгляд
            if (axis.sqrMagnitude < 1e-6f) return;
            axis.Normalize();

            // Знак: положительный угол вокруг axis должен поднимать взгляд
            float sign = Vector3.Dot(Quaternion.AngleAxis(1f, axis) * face, Vector3.up) > face.y ? 1f : -1f;
            if (neck != null && neckShare > 0f)
            {
                var qn = Quaternion.AngleAxis(sign * fix * neckShare, axis);
                neck.rotation = qn * neck.rotation;
            }
            float rest = neck != null ? fix * (1f - neckShare) : fix;
            head.rotation = Quaternion.AngleAxis(sign * rest, axis) * head.rotation;
        }
    }
}
