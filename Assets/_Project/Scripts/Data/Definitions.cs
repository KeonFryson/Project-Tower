using System.Collections.Generic;
using UnityEngine;

namespace TowerClimber.Data
{
    public enum FloorType { Combat, Elite, Boss }
    public enum EnemyRole { Normal, Elite, Boss }

    [CreateAssetMenu(menuName = "Tower/Enemy Definition")]
    public class EnemyDefinition : ScriptableObject
    {
        public string id;
        public GameObject prefab;
        public EnemyRole role;
        public int threatCost = 1;
        public int minFloor = 1;
        public float baseHealth = 30, baseDamage = 5, moveSpeed = 3.5f, attackRange = 1.8f, attackCooldown = 1f;
    }

    [CreateAssetMenu(menuName = "Tower/Room Definition")]
    public class RoomDefinition : ScriptableObject
    {
        public GameObject prefab;
        public FloorType[] compatibleTypes = { FloorType.Combat, FloorType.Elite };
        public int minFloor = 1, maxFloor = 100;
        public float weight = 1f;
    }

    [CreateAssetMenu(menuName = "Tower/Floor Modifier")]
    public class FloorModifier : ScriptableObject
    {
        public string displayName;
        public float budgetMultiplier = 1f, enemyHealthMultiplier = 1f, enemySpeedMultiplier = 1f, enemyDamageMultiplier = 1f;
    }

    [CreateAssetMenu(menuName = "Tower/Game Database")]
    public class GameDatabase : ScriptableObject
    {
        public List<EnemyDefinition> enemies = new List<EnemyDefinition>();
        public List<RoomDefinition> rooms = new List<RoomDefinition>();
        public List<FloorModifier> modifiers = new List<FloorModifier>();

        [Header("Budget: (baseBudget + floor * perFloorGrowth) * max(1, combatRooms * roomBudgetFactor)")]
        public float baseBudget = 4f;
        public float perFloorGrowth = 0.8f;
        public float perFloorHealthGrowth = 0.04f;
        public float perFloorDamageGrowth = 0.03f;
        public float roomBudgetFactor = 0.5f;

        [Header("Layout")]
        [Tooltip("Distance between room centers on the layout grid. Must be >= largest normal room (32) + 4.")]
        public float cellPitch = 36f;

        [Header("Pacing")]
        public float waveTwoTriggerFraction = 0.3f;   // wave 2 when <=30% of wave 1 alive (i.e. ~70% dead)
        public float idleReinforceSeconds = 35f;
    }
}
