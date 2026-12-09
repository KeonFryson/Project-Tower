using UnityEngine;

namespace TowerClimber.Gameplay
{
    /// <summary>Lives on every room prefab. Four door gaps (N, E, S, W) each filled by a cap that can be toggled.</summary>
    public class RoomView : MonoBehaviour
    {
        public float size = 16f;
        public Transform playerSpawn;
        /// <summary>Ring of spawn points; the LAST entry is the room center (used for bosses).</summary>
        public Transform[] enemySpawns;
        public GameObject[] caps = new GameObject[4];   // N, E, S, W
        public GameObject stairs, shrine, chest;

        /// <param name="open">Which of N/E/S/W lead somewhere. Unconnected doorways stay sealed.</param>
        /// <param name="locked">True while a fight is on: seals every doorway.</param>
        public void SetDoors(bool[] open, bool locked)
        {
            for (int i = 0; i < caps.Length; i++)
                if (caps[i]) caps[i].SetActive(locked || !open[i]);
        }
    }
}
