using UnityEngine;

namespace FalseParadise
{
    /// <summary>
    /// Humanoid-враг смотрит на игрока (IK головы поверх анимации): в атаке не опускает голову в грудь,
    /// пощажённый поднимает взгляд на героя. В смерти (bool Dead) поворот плавно выключается.
    /// Нужен IK Pass на базовом слое контроллера.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class LookAtPlayer : MonoBehaviour
    {
        [Range(0f, 1f)] [SerializeField] float headWeight = 0.85f;
        [Range(0f, 1f)] [SerializeField] float bodyWeight = 0.15f;
        [Tooltip("Ограничение поворота: 0 — без ограничений, 1 — голова почти не поворачивается")]
        [Range(0f, 1f)] [SerializeField] float clamp = 0.55f;
        [SerializeField] float maxDistance = 14f;

        static readonly int DeadHash = Animator.StringToHash("Dead");

        Animator animator;
        Transform target;
        float weight;
        bool hasDead;

        void Awake()
        {
            animator = GetComponent<Animator>();
            foreach (var p in animator.parameters) if (p.nameHash == DeadHash) hasDead = true;
        }

        void OnAnimatorIK(int layerIndex)
        {
            if (layerIndex != 0) return;
            if (target == null)
            {
                var cam = Camera.main;
                if (cam != null) target = cam.transform;
            }
            bool dead = hasDead && animator.GetBool(DeadHash);
            bool near = target != null && (target.position - transform.position).sqrMagnitude < maxDistance * maxDistance;
            weight = Mathf.MoveTowards(weight, !dead && near ? 1f : 0f, Time.deltaTime * 2.5f);
            animator.SetLookAtWeight(weight, bodyWeight, headWeight, 0f, clamp);
            if (target != null) animator.SetLookAtPosition(target.position);
        }
    }
}
