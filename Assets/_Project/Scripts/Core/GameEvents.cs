using System;
using UnityEngine;

namespace TowerClimber.Core
{
    public readonly struct DamageInfo
    {
        public readonly float Amount; public readonly GameObject Source; public readonly GameObject Target;
        public DamageInfo(float a, GameObject s, GameObject t) { Amount = a; Source = s; Target = t; }
    }

    /// <summary>Static event bus. The Behavior Tracker will subscribe to these later.</summary>
    public static class GameEvents
    {
        public static event Action<GameObject> OnEnemyKilled;
        public static event Action<DamageInfo> OnDamageDealt;
        public static event Action<int> OnFloorStarted;
        public static event Action<int> OnFloorCleared;
        public static event Action OnPlayerDied;
        public static event Action<string> OnItemPickedUp;

        public static void RaiseEnemyKilled(GameObject e) => OnEnemyKilled?.Invoke(e);
        public static void RaiseDamageDealt(DamageInfo d) => OnDamageDealt?.Invoke(d);
        public static void RaiseFloorStarted(int f) => OnFloorStarted?.Invoke(f);
        public static void RaiseFloorCleared(int f) => OnFloorCleared?.Invoke(f);
        public static void RaisePlayerDied() => OnPlayerDied?.Invoke();
        public static void RaiseItemPickedUp(string id) => OnItemPickedUp?.Invoke(id);
    }
}
