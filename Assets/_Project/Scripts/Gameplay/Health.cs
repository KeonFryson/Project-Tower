using System;
using UnityEngine;
using TowerClimber.Core;

namespace TowerClimber.Gameplay
{
    public enum Team { Player, Enemy }

    public class Health : MonoBehaviour
    {
        public Team team;
        public float maxHealth = 100f;
        public bool invulnerable;
        public float Current { get; private set; }
        public bool IsDead => Current <= 0f;
        public event Action<Health> Died;

        void Awake() { Current = maxHealth; }
        public void Init(float max) { maxHealth = max; Current = max; }
        public void ResetHealth() { Current = maxHealth; invulnerable = false; }
        public void Heal(float a) { if (!IsDead) Current = Mathf.Min(maxHealth, Current + a); }

        public void TakeDamage(float amount, GameObject source)
        {
            if (IsDead || invulnerable) return;
            Current = Mathf.Max(0f, Current - amount);
            GameEvents.RaiseDamageDealt(new DamageInfo(amount, source, gameObject));
            if (!IsDead) return;

            Died?.Invoke(this);
            if (team == Team.Enemy) { GameEvents.RaiseEnemyKilled(gameObject); Destroy(gameObject); }
            else GameEvents.RaisePlayerDied();
        }
    }
}
