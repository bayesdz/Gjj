using UnityEngine;

namespace FalseParadise
{
    /// <summary>
    /// При входе в состояние аниматора ставит float-параметр в случайное значение [0..1).
    /// Используется, чтобы чередовать варианты атаки гоблина.
    /// </summary>
    public class RandomizeFloat : StateMachineBehaviour
    {
        public string parameter = "AttackVariant";

        public override void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
        {
            animator.SetFloat(parameter, Random.value);
        }
    }
}
