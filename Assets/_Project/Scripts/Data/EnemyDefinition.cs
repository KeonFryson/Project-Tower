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
}
