using UnityEngine;

namespace FalseParadise
{
    /// <summary>
    /// Мирный NPC (Огр-кузнец). Говорить можно только через Око истины:
    /// без него NPC для героя — рычащее чудовище.
    /// E → GameEvents.NpcDialogueRequested(npcId), окно диалога открывает ИИ-модуль Абу.
    /// Пока модуля нет — запасные реплики субтитрами.
    /// </summary>
    public class TalkableNpc : MonoBehaviour, IInteractable
    {
        [SerializeField] string npcId = "ogre_smith";
        [SerializeField] string displayName = "Огр-кузнец";
        [SerializeField] bool requiresEye = true;
        [TextArea] [SerializeField] string illusionGrowl = "Р-р-р-р…";
        [TextArea] [SerializeField] string[] fallbackLines =
        {
            "Я кую подковы и ограды. Не мечи. Нам не с кем было воевать… до вас.",
            "Пришельцы с сиянием жгут наши деревни. Третий месяц уже.",
            "Вождь наверху, в крепости. Он не хочет войны. Поговори с ним, прежде чем поднимешь клинок."
        };

        int nextLine;

        public bool CanInteract => true;
        public string Prompt => !requiresEye || EyeOfTruth.Active ? $"[E] Говорить: {displayName}" : "[E] ???";

        public void Interact()
        {
            if (requiresEye && !EyeOfTruth.Active)
            {
                GameHUD.ShowSubtitle("???", illusionGrowl, 2.5f);
                return;
            }

            if (GameEvents.HasDialogueHandler)
            {
                GameEvents.RaiseNpcDialogueRequested(npcId);
                return;
            }

            // Запасной режим без ИИ-модуля
            if (fallbackLines == null || fallbackLines.Length == 0) return;
            GameHUD.ShowSubtitle(displayName, fallbackLines[nextLine % fallbackLines.Length], 6f);
            if (nextLine == 0) GameEvents.RaiseNpcTalked(npcId);
            nextLine++;
        }
    }
}
