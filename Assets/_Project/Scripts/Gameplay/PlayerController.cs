using UnityEngine;
using UnityEngine.InputSystem;

namespace TowerClimber.Gameplay
{
    [RequireComponent(typeof(CharacterController), typeof(Health))]
    public class PlayerController : MonoBehaviour
    {
        public float moveSpeed = 7f, dodgeSpeed = 20f, dodgeDuration = 0.18f, dodgeCooldown = 0.7f;

        CharacterController cc; Health health; Camera cam;
        Vector3 dodgeDir; float dodgeEnd, nextDodge, vy;
        public System.Action OnDodge;
        
        void Awake() { cc = GetComponent<CharacterController>(); health = GetComponent<Health>(); }
        void Start() { cam = Camera.main; }

        public void Teleport(Vector3 pos)
        {
            cc.enabled = false; transform.position = pos; cc.enabled = true; vy = 0;
        }

        void Update()
        {
            if (health.IsDead) return;

            Vector2 mv = ReadMove();
            Vector3 dir = new Vector3(mv.x, 0, mv.y);
            if (dir.sqrMagnitude > 1f) dir.Normalize();

            bool dodging = Time.time < dodgeEnd;
            if (!dodging && DodgePressed() && Time.time >= nextDodge)
            {
                dodgeDir = dir.sqrMagnitude > 0.01f ? dir.normalized : transform.forward;
                dodgeEnd = Time.time + dodgeDuration; nextDodge = Time.time + dodgeCooldown;
                health.invulnerable = true; dodging = true;
                OnDodge?.Invoke();
            }
            if (!dodging) health.invulnerable = false;

            Vector3 vel = dodging ? dodgeDir * dodgeSpeed : dir * moveSpeed;
            vy = cc.isGrounded ? -1f : vy - 25f * Time.deltaTime;
            vel.y = vy;
            cc.Move(vel * Time.deltaTime);

            if (!dodging) Aim(dir);
        }

        void Aim(Vector3 moveDir)
        {
            Vector3 look = Vector3.zero;
            var pad = Gamepad.current;
            if (pad != null && pad.rightStick.ReadValue().sqrMagnitude > 0.09f)
            { var s = pad.rightStick.ReadValue(); look = new Vector3(s.x, 0, s.y); }
            else if (Mouse.current != null && cam != null)
            {
                Ray ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
                var plane = new Plane(Vector3.up, new Vector3(0, transform.position.y, 0));
                if (plane.Raycast(ray, out float d)) { look = ray.GetPoint(d) - transform.position; look.y = 0; }
            }
            else look = moveDir;

            if (look.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look), 20f * Time.deltaTime);
        }

        static Vector2 ReadMove()
        {
            Vector2 v = Vector2.zero;
            var k = Keyboard.current;
            if (k != null)
            {
                if (k.wKey.isPressed) v.y += 1; if (k.sKey.isPressed) v.y -= 1;
                if (k.dKey.isPressed) v.x += 1; if (k.aKey.isPressed) v.x -= 1;
            }
            var p = Gamepad.current;
            if (p != null && p.leftStick.ReadValue().sqrMagnitude > 0.04f) v = p.leftStick.ReadValue();
            return v;
        }

        static bool DodgePressed() =>
            (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame);
    }
}
