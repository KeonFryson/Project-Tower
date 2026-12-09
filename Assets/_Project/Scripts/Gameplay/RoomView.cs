using UnityEngine;

namespace TowerClimber.Gameplay
{
    /// <summary>Lives on every room prefab. Rooms chain west to east; doors are cap blockers in the W/E wall gaps.</summary>
    public class RoomView : MonoBehaviour
    {
        public float size = 16f;
        public Transform playerSpawn;
        public Transform[] enemySpawns;
        public GameObject stairs, westCap, eastCap;

        public void SetDoors(bool locked, bool isFirst, bool isLast)
        {
            if (westCap) westCap.SetActive(locked || isFirst);
            if (eastCap) eastCap.SetActive(locked || isLast);
        }
    }
}
