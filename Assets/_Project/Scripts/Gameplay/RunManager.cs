using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TowerClimber.Core;

namespace TowerClimber.Gameplay
{
    /// <summary>Plain data reset on every Redo.</summary>
    public class RunState
    {
        public int seed, floor = 1, kills;
        public List<float> floorTimes = new List<float>();
        public float AvgFloorTime { get { if (floorTimes.Count == 0) return 0; float s = 0; foreach (var t in floorTimes) s += t; return s / floorTimes.Count; } }
    }

    public class RunManager : MonoBehaviour
    {
        public static RunManager Instance { get; private set; }
        public FloorManager floors;
        public PlayerController player;
        public RunState State { get; private set; }
        public int TotalDeaths { get; private set; }
        public bool Dead { get; private set; }

        Health playerHealth;

        void Awake() { Instance = this; }

        void Start()
        {
            playerHealth = player.GetComponent<Health>();
            playerHealth.Died += _ => StartCoroutine(Redo());
            StartRun();
        }

        public void StartRun()
        {
            State = new RunState { seed = Random.Range(1, 1_000_000) };
            Dead = false;
            playerHealth.ResetHealth();
            floors.LoadFloor(State.floor, State.seed);
        }

        public void NextFloor() => JumpToFloor(State.floor + 1);

        public void JumpToFloor(int f)
        {
            if (f > 100) { Debug.Log($"Tower cleared! {State.kills} kills, avg floor {State.AvgFloorTime:F1}s"); StartRun(); return; }
            State.floor = Mathf.Max(1, f);
            floors.LoadFloor(State.floor, State.seed);
        }

        public void RecordFloorTime(float t) { State.floorTimes.Add(t); }

        IEnumerator Redo()
        {
            Dead = true; TotalDeaths++;
            Debug.Log($"Died on floor {State.floor}. Kills {State.kills}. Avg floor {State.AvgFloorTime:F1}s. (Redo: later this routes to the Soul Room.)");
            yield return new WaitForSeconds(1.5f);
            StartRun(); // Redo == discard RunState, start over at floor 1
        }
    }
}
