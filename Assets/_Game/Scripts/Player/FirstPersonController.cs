using UnityEngine;
using UnityEngine.InputSystem;

namespace FalseParadise
{
    /// <summary>
    /// Контроллер от первого лица: WASD, мышь, Shift — бег, Space — прыжок.
    /// Иерархия: Player (этот скрипт + CharacterController) → CameraPivot (наклон) → Main Camera.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonController : MonoBehaviour
    {
        [SerializeField] Transform cameraPivot;
        [SerializeField] float walkSpeed = 4f;
        [SerializeField] float sprintSpeed = 6.5f;
        [SerializeField] float jumpHeight = 1f;
        [SerializeField] float gravity = -20f;
        [Tooltip("Градусов на пиксель движения мыши")]
        [SerializeField] float mouseSensitivity = 0.12f;
        [SerializeField] float maxPitch = 85f;
        [Tooltip("С поверхностей круче slopeLimit контроллера нельзя прыгать, игрок плавно съезжает вниз (м/с)")]
        [SerializeField] float steepSlideSpeed = 2.5f;
        [Tooltip("Сколько секунд без движения на склоне/в воздухе считать застреванием (разрешается прыжок)")]
        [SerializeField] float wedgeTime = 0.25f;
        [Tooltip("Через сколько секунд застревания вернуть игрока на последнюю надёжную точку")]
        [SerializeField] float rescueTime = 2f;

        /// <summary>Блокирует движение и обзор (осмотр предмета, диалог, катсцена).</summary>
        public bool InputLocked { get; set; }

        /// <summary>Скорость по горизонтали, 0..1, для покачивания оружия и звуков шагов.</summary>
        public float MoveAmount { get; private set; }

        CharacterController cc;
        float pitch;
        float verticalVelocity;
        Vector3 groundNormal = Vector3.up;
        bool onSteep;
        bool hadGroundHit;
        float stuckTimer;
        Vector3 lastSafePos;
        bool hasSafePos;
        float safeTimer;
        readonly Collider[] overlaps = new Collider[16];

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            if (cameraPivot == null)
            {
                var cam = GetComponentInChildren<Camera>();
                if (cam != null) cameraPivot = cam.transform;
            }
        }

        void OnEnable() => LockCursor(true);

        public static void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        void Update()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb == null || mouse == null) return;

            // Esc отпускает курсор, клик возвращает (удобно в редакторе).
            if (kb.escapeKey.wasPressedThisFrame) LockCursor(false);
            else if (mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked && !InputLocked) LockCursor(true);

            bool canControl = !InputLocked && Cursor.lockState == CursorLockMode.Locked;

            if (canControl && cameraPivot != null)
            {
                Vector2 d = mouse.delta.ReadValue() * mouseSensitivity;
                transform.Rotate(0f, d.x, 0f);
                pitch = Mathf.Clamp(pitch - d.y, -maxPitch, maxPitch);
                cameraPivot.localEulerAngles = new Vector3(pitch, 0f, 0f);
            }

            Vector2 move = Vector2.zero;
            if (canControl)
            {
                if (kb.wKey.isPressed) move.y += 1f;
                if (kb.sKey.isPressed) move.y -= 1f;
                if (kb.dKey.isPressed) move.x += 1f;
                if (kb.aKey.isPressed) move.x -= 1f;
            }
            move = Vector2.ClampMagnitude(move, 1f);
            MoveAmount = move.magnitude;

            float speed = canControl && kb.leftShiftKey.isPressed ? sprintSpeed : walkSpeed;
            Vector3 horizontal = (transform.right * move.x + transform.forward * move.y) * speed;

            // Крутой склон (камни, стены пещеры): прыгать нельзя — иначе по стене можно забраться прыжками.
            // Шагом вверх не пускает сам CharacterController (slopeLimit). Мягко сносит вниз по склону,
            // управление не блокируем, чтобы не застревать в складках между склонами.
            onSteep = cc.isGrounded && Vector3.Angle(groundNormal, Vector3.up) > cc.slopeLimit;
            // Клин между склонами/лестницей и стеной: стоим на крутом или висим на рёбрах и не двигаемся.
            // Тогда это опора: можно прыгнуть, сползание не толкает глубже в щель.
            bool wedged = stuckTimer > wedgeTime;
            if (onSteep && !wedged)
            {
                var downFlat = new Vector3(groundNormal.x, 0f, groundNormal.z);
                if (downFlat.sqrMagnitude > 0.0001f) horizontal += downFlat.normalized * steepSlideSpeed;
            }

            if (cc.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
            bool canJump = (cc.isGrounded && !onSteep) || wedged;
            if (canControl && canJump && kb.spaceKey.wasPressedThisFrame)
            {
                verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
                stuckTimer = 0f;
            }
            verticalVelocity += gravity * Time.deltaTime;

            Vector3 before = transform.position;
            hadGroundHit = false;
            cc.Move((horizontal + Vector3.up * verticalVelocity) * Time.deltaTime);
            if (!hadGroundHit) groundNormal = Vector3.up;

            Depenetrate();
            TrackStuck(before);
        }

        /// <summary>
        /// CharacterController не выталкивается из невыпуклых меш-коллайдеров (лестницы, леса, ящики):
        /// если капсула оказалась внутри, сдвигаем её наружу по кратчайшему пути.
        /// </summary>
        void Depenetrate()
        {
            Vector3 c = transform.TransformPoint(cc.center);
            float half = Mathf.Max(0f, cc.height * 0.5f - cc.radius);
            Vector3 a = c + Vector3.up * half, b = c - Vector3.up * half;
            int n = Physics.OverlapCapsuleNonAlloc(a, b, cc.radius, overlaps, ~0, QueryTriggerInteraction.Ignore);
            Vector3 push = Vector3.zero;
            for (int i = 0; i < n; i++)
            {
                var col = overlaps[i];
                if (col == cc || col.transform.IsChildOf(transform)) continue;
                if (Physics.ComputePenetration(cc, transform.position, transform.rotation,
                        col, col.transform.position, col.transform.rotation, out var dir, out var dist) && dist > 0.001f)
                    push += dir * dist;
            }
            if (push.sqrMagnitude < 1e-6f) return;
            push = Vector3.ClampMagnitude(push, 0.5f);
            cc.enabled = false;
            transform.position += push;
            cc.enabled = true;
        }

        void TrackStuck(Vector3 before)
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            float moved = (transform.position - before).magnitude / dt;
            bool solidGround = cc.isGrounded && !onSteep && groundNormal.y > 0.8f;

            if (solidGround)
            {
                stuckTimer = 0f;
                safeTimer += dt;
                if (safeTimer > 0.5f) { lastSafePos = transform.position; hasSafePos = true; safeTimer = 0f; }
                return;
            }
            safeTimer = 0f;
            // Не на ровной опоре и почти не движемся — застряли (на склоне обычно сползаем со скоростью ~2.5 м/с)
            if (moved < 0.3f) stuckTimer += dt;
            else stuckTimer = Mathf.Max(0f, stuckTimer - dt * 2f);

            if (stuckTimer > rescueTime && hasSafePos)
            {
                cc.enabled = false;
                transform.position = lastSafePos;
                cc.enabled = true;
                verticalVelocity = 0f;
                stuckTimer = 0f;
            }
        }

        /// <summary>Для телепортов и респауна: сбросить запомненную точку и таймеры.</summary>
        public void ResetStuckTracking()
        {
            stuckTimer = 0f;
            lastSafePos = transform.position;
            hasSafePos = true;
        }

        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            // Опора под ногами: контакт в нижней полусфере капсулы. Берём самый пологий за кадр.
            if (hit.point.y > transform.position.y + cc.center.y - cc.height * 0.5f + cc.radius) return;
            if (hit.normal.y < 0.1f) return; // почти вертикальная стена у ног — это не опора
            if (!hadGroundHit || hit.normal.y > groundNormal.y) groundNormal = hit.normal;
            hadGroundHit = true;
        }
    }
}
