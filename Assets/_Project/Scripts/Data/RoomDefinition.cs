using UnityEngine;

namespace TowerClimber.Data
{
    [CreateAssetMenu(menuName = "Tower/Room Definition")]
    public class RoomDefinition : ScriptableObject
    {
        public GameObject prefab;
        public FloorType[] compatibleTypes = { FloorType.Combat, FloorType.Elite };
        public int minFloor = 1, maxFloor = 100;
        public float weight = 1f;
    }
}
