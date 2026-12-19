using UnityEngine;

namespace TowerClimber.Data
{
    [CreateAssetMenu(menuName = "Tower/Floor Modifier")]
    public class FloorModifier : ScriptableObject
    {
        public string displayName;
        public float budgetMultiplier = 1f, enemyHealthMultiplier = 1f, enemySpeedMultiplier = 1f, enemyDamageMultiplier = 1f;
    }
}
