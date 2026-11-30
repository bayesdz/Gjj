using UnityEngine;

namespace FalseParadise
{
    /// <summary>
    /// Оружие в руке от первого лица: покачивание при ходьбе, инерция от мыши, взмах при ударе.
    /// Повесить на объект-ребёнок камеры, в котором лежит модель руки с кинжалом.
    /// </summary>
    public class ViewModel : MonoBehaviour
    {
        [SerializeField] float bobAmount = 0.025f;
        [SerializeField] float bobSpeed = 9f;
        [SerializeField] float swayAmount = 0.02f;
        [SerializeField] float swingDuration = 0.28f;

        FirstPersonController controller;
        PlayerMelee melee;
        Vector3 basePos;
        Quaternion baseRot;
        float bobT;
        float swingT = 1f;
        Vector3 sway;

        void Awake()
        {
            basePos = transform.localPosition;
            baseRot = transform.localRotation;
            controller = GetComponentInParent<FirstPersonController>();
            melee = GetComponentInParent<PlayerMelee>();
            if (melee != null) melee.Swung += () => swingT = 0f;
        }

        void Update()
        {
            float move = controller != null ? controller.MoveAmount : 0f;
            bobT += Time.deltaTime * bobSpeed * Mathf.Max(0.15f, move);
            Vector3 bob = new Vector3(Mathf.Cos(bobT) * bobAmount, Mathf.Abs(Mathf.Sin(bobT)) * bobAmount, 0f) * Mathf.Max(0.2f, move);

            var mouse = UnityEngine.InputSystem.Mouse.current;
            Vector2 d = mouse != null && Cursor.lockState == CursorLockMode.Locked ? mouse.delta.ReadValue() : Vector2.zero;
            sway = Vector3.Lerp(sway, new Vector3(-d.x, -d.y, 0f) * swayAmount * 0.02f, Time.deltaTime * 8f);

            // Взмах: замах вверх-вправо, затем удар вниз-влево
            Quaternion swingRot = Quaternion.identity;
            Vector3 swingPos = Vector3.zero;
            if (swingT < 1f)
            {
                swingT = Mathf.Min(1f, swingT + Time.deltaTime / swingDuration);
                float k = Mathf.Sin(swingT * Mathf.PI);
                float slash = swingT < 0.35f ? swingT / 0.35f : 1f - (swingT - 0.35f) / 0.65f;
                swingRot = Quaternion.Euler(-55f * slash, -35f * slash, 25f * k);
                swingPos = new Vector3(-0.12f * k, 0.05f * slash, 0.18f * k);
            }

            transform.localPosition = basePos + bob + sway + swingPos;
            transform.localRotation = baseRot * swingRot;
        }
    }
}
