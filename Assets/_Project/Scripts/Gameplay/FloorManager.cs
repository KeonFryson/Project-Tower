using System.Collections;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using TowerClimber.Core;
using TowerClimber.Data;

namespace TowerClimber.Gameplay
{
    /// <summary>Builds a floor from a FloorPlan: rooms on a grid, corridors between them, combat rooms that lock while fighting.</summary>
    public class FloorManager : MonoBehaviour
    {
        public GameDatabase database;
        public PlayerController player;
        public Material corridorFloor, corridorWall;

        [Tooltip("Off: stairs appear once the exit room is cleared, side rooms are optional. On: every room with enemies must be cleared.")]
        public bool requireAllCombatRooms = false;
        [Range(0f, 1f)] public float shrineHeal = 0.4f;

        class RoomRuntime
        {
            public PlanRoom plan; public RoomView view; public Bounds bounds;
            public List<EnemyDefinition> pending = new List<EnemyDefinition>();
            public List<EnemyDefinition> wave2 = new List<EnemyDefinition>();
            public List<Health> alive = new List<Health>();
            public bool entered, cleared, reinforced; public int wave1Count; public float lastKillTime;
        }

        GameObject floorRoot; List<RoomRuntime> rooms; RoomRuntime exitRoom; FloorPlan plan;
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
            IsLoading = true; rooms = null; exitRoom = null; stairsActive = false;
            if (floorRoot) Destroy(floorRoot);
            yield return null; // let the old floor and its NavMesh vanish before baking the new one

            plan = FloorGenerator.Generate(database, runSeed, floor);
            rng = new System.Random(plan.seed * 31 + 7);
            floorRoot = new GameObject("Floor_" + floor);
            float pitch = database.cellPitch;

            var list = new List<RoomRuntime>();
            var byCell = new Dictionary<Vector2Int, RoomRuntime>();
            foreach (var pr in plan.rooms)
            {
                var go = Instantiate(pr.def.prefab, floorRoot.transform);
                var view = go.GetComponent<RoomView>();
                go.transform.position = new Vector3(pr.cell.x * pitch, 0, pr.cell.y * pitch);
                view.SetDoors(pr.doors, false);
                if (view.shrine) view.shrine.SetActive(pr.role == RoomRole.Shrine);
                if (view.chest) view.chest.SetActive(pr.role == RoomRole.Loot);
                if (view.stairs) view.stairs.SetActive(false);

                var rt = new RoomRuntime
                {
                    plan = pr, view = view,
                    bounds = new Bounds(go.transform.position + Vector3.up, new Vector3(view.size - 3f, 8f, view.size - 3f))
                };
                rt.pending.AddRange(pr.enemies);
                list.Add(rt); byCell[pr.cell] = rt;
                if (pr.role == RoomRole.Exit) exitRoom = rt;
            }
            if (exitRoom == null) exitRoom = list[list.Count - 1];

            // Corridors: only build N and E links so each connection is made once.
            foreach (var a in list)
                for (int d = 0; d < 2; d++)
                {
                    if (!a.plan.doors[d]) continue;
                    if (!byCell.TryGetValue(a.plan.cell + FloorGenerator.DirVec[d], out var b)) continue;
                    BuildCorridor(floorRoot.transform, a.view.transform.position, a.view.size, b.view.transform.position, b.view.size, d);
                }

            var surface = floorRoot.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.BuildNavMesh();

            stairsPos = exitRoom.view.stairs.transform.position;
            rooms = list;
            var startRoom = list[0].view;
            player.Teleport(list.Count == 1 ? startRoom.playerSpawn.position : startRoom.transform.position);
            floorStart = Time.time;
            IsLoading = false;
            GameEvents.RaiseFloorStarted(floor);
        }

        void BuildCorridor(Transform parent, Vector3 aCenter, float aSize, Vector3 bCenter, float bSize, int dir)
        {
            var dv = FloorGenerator.DirVec[dir];
            Vector3 n = new Vector3(dv.x, 0, dv.y);
            Vector3 s = aCenter + n * (aSize / 2f), e = bCenter - n * (bSize / 2f);
            Vector3 mid = (s + e) / 2f; float len = Vector3.Distance(s, e);
            bool alongZ = dir == 0 || dir == 2;

            var root = new GameObject("Corridor"); root.transform.SetParent(parent, false);
            Slab(root.transform, mid + Vector3.down * 0.5f, alongZ ? new Vector3(4, 1, len) : new Vector3(len, 1, 4), corridorFloor);
            Vector3 side = alongZ ? Vector3.right : Vector3.forward;
            foreach (float sg in new[] { -1f, 1f })
                Slab(root.transform, mid + side * (sg * 2.5f) + Vector3.up * 1.5f,
                     alongZ ? new Vector3(1, 3, len) : new Vector3(len, 3, 1), corridorWall);
        }

        static void Slab(Transform parent, Vector3 pos, Vector3 scale, Material m)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localScale = scale;
            if (m) g.GetComponent<Renderer>().sharedMaterial = m;
        }

        void Update()
        {
            if (IsLoading || rooms == null || player == null) return;
            Vector3 p = player.transform.position;

            foreach (var r in rooms)
            {
                if (!r.entered && r.bounds.Contains(p)) EnterRoom(r);
                else if (r.entered && !r.cleared) TickRoom(r);
            }
            if (stairsActive && (p - stairsPos).sqrMagnitude < 4f) { stairsActive = false; RunManager.Instance.NextFloor(); }
        }

        void EnterRoom(RoomRuntime r)
        {
            r.entered = true; r.lastKillTime = Time.time;

            if (r.plan.role == RoomRole.Shrine)
            {
                var h = player.GetComponent<Health>();
                h.Heal(h.maxHealth * shrineHeal);
                if (r.view.shrine) r.view.shrine.SetActive(false);
                ClearRoom(r); return;
            }
            if (r.plan.role == RoomRole.Loot)
            {
                // Placeholder reward until the inventory exists: the chest opens and fires the pickup event.
                if (r.view.chest) r.view.chest.SetActive(false);
                GameEvents.RaiseItemPickedUp("loot_chest");
                ClearRoom(r); return;
            }
            if (r.pending.Count == 0) { ClearRoom(r); return; }   // empty rooms never lock you in

            r.view.SetDoors(r.plan.doors, true);
            int n1 = Mathf.CeilToInt(r.pending.Count * 0.6f);
            r.wave1Count = n1;
            r.wave2 = r.pending.GetRange(n1, r.pending.Count - n1);
            SpawnWave(r, r.pending.GetRange(0, n1));
        }

        void TickRoom(RoomRuntime r)
        {
            r.alive.RemoveAll(h => h == null || h.IsDead);
            if (r.wave2.Count > 0 && r.alive.Count <= Mathf.FloorToInt(r.wave1Count * database.waveTwoTriggerFraction))
            { SpawnWave(r, r.wave2); r.wave2 = new List<EnemyDefinition>(); return; }

            if (r.wave2.Count == 0 && r.alive.Count == 0) { ClearRoom(r); return; }

            // idle pacing: reinforce once if the player stalls
            if (!r.reinforced && Time.time - r.lastKillTime > database.idleReinforceSeconds)
            {
                var cheap = database.enemies.Find(e => e.role == EnemyRole.Normal);
                if (cheap != null) SpawnWave(r, new List<EnemyDefinition> { cheap });
                r.reinforced = true;
            }
        }

        void ClearRoom(RoomRuntime r)
        {
            r.cleared = true;
            r.view.SetDoors(r.plan.doors, false);
            CheckFloorDone();
        }

        void CheckFloorDone()
        {
            if (stairsActive || exitRoom == null || !exitRoom.cleared) return;
            if (requireAllCombatRooms)
                foreach (var r in rooms) if (r.plan.enemies.Count > 0 && !r.cleared) return;
            FloorCleared();
        }

        void FloorCleared()
        {
            stairsActive = true;
            exitRoom.view.stairs.SetActive(true);
            if (plan.type == FloorType.Boss) player.GetComponent<Health>().Heal(9999f); // stand-in for the safe room
            RunManager.Instance.RecordFloorTime(FloorTime);
            GameEvents.RaiseFloorCleared(plan.floor);
        }

        void SpawnWave(RoomRuntime r, List<EnemyDefinition> defs)
        {
            var marks = r.view.enemySpawns;
            int ring = Mathf.Max(1, marks.Length - 1);      // last marker = room center
            int slot = rng.Next(ring);
            foreach (var def in defs)
            {
                Transform m = def.role == EnemyRole.Boss ? marks[marks.Length - 1] : marks[slot++ % ring];
                Vector3 pos = m.position + new Vector3((float)rng.NextDouble() * 2 - 1, 0, (float)rng.NextDouble() * 2 - 1);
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
