using UnityEngine;
using UnityEngine.AI;
using TowerClimber.Data;

namespace TowerClimber.Gameplay
{
    [RequireComponent(typeof(NavMeshAgent), typeof(Health))]
    public class EnemyAI : MonoBehaviour
    {
        NavMeshAgent agent; Transform target; Health targetHealth;
        float damage, range, cooldown, nextAttack;

        public void Init(EnemyDefinition def, Transform t, float dmg, float speed)
        {
            agent = GetComponent<NavMeshAgent>();
            target = t; targetHealth = t.GetComponent<Health>();
            damage = dmg; range = def.attackRange; cooldown = def.attackCooldown;
            agent.speed = speed; agent.stoppingDistance = range * 0.8f;
            nextAttack = Time.time + 0.6f;
        }

        void Update()
        {
            if (target == null || agent == null || !agent.isOnNavMesh) return;
            if (targetHealth.IsDead) { agent.ResetPath(); return; }

            Vector3 to = target.position - transform.position; to.y = 0;
            if (to.magnitude > range) { agent.SetDestination(target.position); return; }

            agent.ResetPath();
            if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(to);
            if (Time.time >= nextAttack) { nextAttack = Time.time + cooldown; targetHealth.TakeDamage(damage, gameObject); }
        }
    }
}
