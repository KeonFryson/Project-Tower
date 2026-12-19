using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using TowerClimber.Core;

namespace TowerClimber.Gameplay
{
    /// <summary>One melee arc attack. Hold left mouse / gamepad West.</summary>
    public class PlayerCombat : MonoBehaviour
    {
        public Stat damage = new Stat(10f);
        public float range = 2.6f, arcDegrees = 140f, cooldown = 0.35f;

        Health health; float nextAttack;
        readonly HashSet<Health> hitSet = new HashSet<Health>();
        public System.Action OnSwing;

        void Awake() { health = GetComponent<Health>(); }

        void Update()
        {
            if (health.IsDead || Time.time < nextAttack || !AttackHeld()) return;
            nextAttack = Time.time + cooldown;
            Swing();
        }

        void Swing()
        {
            OnSwing?.Invoke();
            hitSet.Clear();
            
            foreach (var col in Physics.OverlapSphere(transform.position + Vector3.up, range))
            {
                var h = col.GetComponentInParent<Health>();
                if (h == null || h.team != Team.Enemy || !hitSet.Add(h)) continue;
                Vector3 to = h.transform.position - transform.position; to.y = 0;
                if (to.sqrMagnitude > 0.5f && Vector3.Angle(transform.forward, to) > arcDegrees * 0.5f) continue;
                h.TakeDamage(damage.Value, gameObject);
            }
            StartCoroutine(SlashFx());
        }

        IEnumerator SlashFx()
        {
            var fx = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(fx.GetComponent<Collider>());
            fx.transform.position = transform.position + Vector3.up + transform.forward * range * 0.6f;
            fx.transform.rotation = transform.rotation;
            fx.transform.localScale = new Vector3(range * 1.2f, 0.1f, 0.35f);
            yield return new WaitForSeconds(0.07f);
            Destroy(fx);
        }

        static bool AttackHeld() =>
            (Mouse.current != null && Mouse.current.leftButton.isPressed) ||
            (Gamepad.current != null && Gamepad.current.buttonWest.isPressed);
    }
}
