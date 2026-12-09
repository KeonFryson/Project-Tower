using System.Collections;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using TowerClimber.Core;
using TowerClimber.Data;

namespace TowerClimber.Gameplay
{
    /// <summary>Builds a floor from a FloorPlan, runs waves, locks doors, activates stairs.</summary>
    public class FloorManager : MonoBehaviour
    {
        public GameDatabase database;
        public PlayerController player;

        class RoomRuntime
        {
            public RoomView view; public Bounds bounds;
            public List<EnemyDefinition> pending = new List<EnemyDefinition>();
            public List<EnemyDefinition> wave2 = new List<EnemyDefinition>();
            public List<Health> alive = new List<Health>();
            public bool entered, cleared, reinforced; public int wave1Count; public float lastKillTime;
        }

        GameObject floorRoot; List<RoomRuntime> rooms; FloorPlan plan;
        bool stairsActive; Vector3 stairsPos; System.Random rng; float floorStart;
        public bool IsLoading { get; private set; }
        public FloorPlan CurrentPlan => plan;
        public float FloorTime => Time.time - floorStart;
        public bool FloorIsCleared => stairsActive;
        public int EnemiesAlive
        {
            get { int n = 0; if (rooms != null) foreach (var r in rooms) { r.alive.RemoveAll(h => h == null || h.IsDead); n += r.alive.Count; } return n; }
        }

        public void LoadFloor(int floor, int runSeed) { StopAllCoroutines(); StartCoroutine(LoadRoutine(floor, runSeed)); }

        IEnumerator LoadRoutine(int floor, int runSeed)
        {
            IsLoading = true; rooms = null; stairsActive = false;
            if (floorRoot) Destroy(floorRoot);
            yield return null; // let the old floor and its NavMesh vanish before baking the new one

            plan = FloorGenerator.Generate(database, runSeed, floor);
            rng = new System.Random(plan.seed * 31 + 7);
            floorRoot = new GameObject("Floor_" + floor);
            var list = new List<RoomRuntime>();
            float cursor = 0; int count = plan.rooms.Count;

            for (int i = 0; i < count; i++)
            {
                var go = Instantiate(plan.rooms[i].prefab, floorRoot.transform);
                var view = go.GetComponent<RoomView>();
                go.transform.position = new Vector3(cursor + view.size / 2f, 0, 0);
                cursor += view.size;
                view.SetDoors(false, i == 0, i == count - 1);
                list.Add(new RoomRuntime
                {
                    view = view,
                    bounds = new Bounds(go.transform.position + Vector3.up, new Vector3(view.size - 3f, 8f, view.size - 3f))
                });
            }
            for (int i = 0; i < plan.enemies.Count; i++) list[i % count].pending.Add(plan.enemies[i]);

            var surface = floorRoot.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.BuildNavMesh();

            stairsPos = list[count - 1].view.stairs.transform.position;
            rooms = list;
            player.Teleport(list[0].view.playerSpawn.position);
            floorStart = Time.time;
            IsLoading = false;
            GameEvents.RaiseFloorStarted(floor);

            if (plan.enemies.Count == 0) { foreach (var r in rooms) { r.entered = true; r.cleared = true; } FloorCleared(); }
        }

        void Update()
        {
            if (IsLoading || rooms == null || player == null) return;
            Vector3 p = player.transform.position;

            for (int i = 0; i < rooms.Count; i++)
            {
                var r = rooms[i];
                if (!r.entered && r.bounds.Contains(p)) EnterRoom(r, i);
                else if (r.entered && !r.cleared) TickRoom(r, i);
            }
            if (stairsActive && (p - stairsPos).sqrMagnitude < 4f) { stairsActive = false; RunManager.Instance.NextFloor(); }
        }

        void EnterRoom(RoomRuntime r, int idx)
        {
            r.entered = true; r.lastKillTime = Time.time;
            if (r.pending.Count == 0) { ClearRoom(r, idx); return; }
            r.view.SetDoors(true, idx == 0, idx == rooms.Count - 1);
            int n1 = Mathf.CeilToInt(r.pending.Count * 0.6f);
            r.wave1Count = n1;
            r.wave2 = r.pending.GetRange(n1, r.pending.Count - n1);
            SpawnWave(r, r.pending.GetRange(0, n1));
        }

        void TickRoom(RoomRuntime r, int idx)
        {
            r.alive.RemoveAll(h => h == null || h.IsDead);
            if (r.wave2.Count > 0 && r.alive.Count <= Mathf.FloorToInt(r.wave1Count * database.waveTwoTriggerFraction))
            { SpawnWave(r, r.wave2); r.wave2 = new List<EnemyDefinition>(); return; }

            if (r.wave2.Count == 0 && r.alive.Count == 0) { ClearRoom(r, idx); return; }

            // idle pacing: reinforce once if the player stalls
            if (!r.reinforced && Time.time - r.lastKillTime > database.idleReinforceSeconds)
            {
                var cheap = database.enemies.Find(e => e.role == EnemyRole.Normal);
                if (cheap != null) SpawnWave(r, new List<EnemyDefinition> { cheap });
                r.reinforced = true;
            }
        }

        void ClearRoom(RoomRuntime r, int idx)
        {
            r.cleared = true;
            r.view.SetDoors(false, idx == 0, idx == rooms.Count - 1);
            foreach (var room in rooms) if (!room.cleared) return;
            FloorCleared();
        }

        void FloorCleared()
        {
            stairsActive = true;
            rooms[rooms.Count - 1].view.stairs.SetActive(true);
            if (plan.type == FloorType.Boss) player.GetComponent<Health>().Heal(9999f); // stand-in for the safe room
            RunManager.Instance.RecordFloorTime(FloorTime);
            GameEvents.RaiseFloorCleared(plan.floor);
        }

        void SpawnWave(RoomRuntime r, List<EnemyDefinition> defs)
        {
            var marks = r.view.enemySpawns; int slot = 0;
            foreach (var def in defs)
            {
                Vector3 pos = marks[slot++ % marks.Length].position + new Vector3((float)rng.NextDouble() * 2 - 1, 0, (float)rng.NextDouble() * 2 - 1);
                if (NavMesh.SamplePosition(pos, out var hit, 4f, NavMesh.AllAreas)) pos = hit.position;

                var go = Instantiate(def.prefab, pos, Quaternion.identity, floorRoot.transform);
                float hp = def.baseHealth * (1f + plan.floor * database.perFloorHealthGrowth) * plan.HealthMul;
                float dmg = def.baseDamage * (1f + plan.floor * database.perFloorDamageGrowth) * plan.DamageMul;
                var h = go.GetComponent<Health>(); h.Init(hp);
                go.GetComponent<EnemyAI>().Init(def, player.transform, dmg, def.moveSpeed * plan.SpeedMul);
                h.Died += _ => { r.lastKillTime = Time.time; RunManager.Instance.State.kills++; };
                r.alive.Add(h);
            }
        }
    }
}
