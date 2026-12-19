using System;
using System.Collections.Generic;
using UnityEngine;
using TowerClimber.Data;

namespace TowerClimber.Gameplay
{
    public enum RoomRole { Start, Combat, Empty, Shrine, Loot, Exit }

    /// <summary>One room in a floor layout. Doors are indexed N, E, S, W (grid y = world z).</summary>
    public class PlanRoom
    {
        public Vector2Int cell;
        public RoomDefinition def;
        public RoomRole role = RoomRole.Empty;
        public bool[] doors = new bool[4];
        public int dist;
        public List<EnemyDefinition> enemies = new List<EnemyDefinition>();
        public int DoorCount { get { int n = 0; foreach (var d in doors) if (d) n++; return n; } }
    }

    public class FloorPlan
    {
        public int floor, seed;
        public FloorType type;
        public List<PlanRoom> rooms = new List<PlanRoom>();
        public List<FloorModifier> modifiers = new List<FloorModifier>();
        public List<EnemyDefinition> enemies = new List<EnemyDefinition>();
        public float budget, budgetSpent;

        public float HealthMul { get { float v = 1; foreach (var m in modifiers) v *= m.enemyHealthMultiplier; return v; } }
        public float SpeedMul  { get { float v = 1; foreach (var m in modifiers) v *= m.enemySpeedMultiplier;  return v; } }
        public float DamageMul { get { float v = 1; foreach (var m in modifiers) v *= m.enemyDamageMultiplier; return v; } }
        public string ModifierNames { get { if (modifiers.Count == 0) return "-"; var n = new List<string>(); foreach (var m in modifiers) n.Add(m.displayName); return string.Join(", ", n); } }
    }

    /// <summary>Deterministic: same runSeed + floor always yields the same plan.</summary>
    public static class FloorGenerator
    {
        /// <summary>N, E, S, W as grid offsets. Grid (x, y) maps to world (x * pitch, 0, y * pitch).</summary>
        public static readonly Vector2Int[] DirVec =
            { new Vector2Int(0, 1), new Vector2Int(1, 0), new Vector2Int(0, -1), new Vector2Int(-1, 0) };
        public static int Opp(int d) => (d + 2) % 4;

        public static int ZoneOf(int floor) => floor <= 10 ? 1 : floor <= 30 ? 2 : floor <= 60 ? 3 : 4;

        public static FloorPlan Generate(GameDatabase db, int runSeed, int floor)
        {
            var rng = new System.Random(runSeed + floor);
            var plan = new FloorPlan { floor = floor, seed = runSeed + floor };
            plan.type = RollType(db, floor, rng);
            int zone = ZoneOf(floor);

            if (plan.type != FloorType.Boss) RollModifiers(db, plan, floor, rng);

            BuildLayout(db, plan, floor, zone, rng);

            var combatRooms = new List<PlanRoom>();
            foreach (var pr in plan.rooms) if (pr.role == RoomRole.Combat || pr.role == RoomRole.Exit) combatRooms.Add(pr);

            float budget = (db.baseBudget + floor * db.perFloorGrowth) * Mathf.Max(1f, combatRooms.Count * db.roomBudgetFactor);
            foreach (var m in plan.modifiers) budget *= m.budgetMultiplier;
            plan.budget = budget;

            switch (plan.type)
            {
                case FloorType.Combat: Spend(db, plan, floor, budget, rng); break;
                case FloorType.Elite:
                    AddRole(db, plan, floor, EnemyRole.Elite, rng); Spend(db, plan, floor, budget * 0.5f, rng); break;
                case FloorType.Boss:
                    AddRole(db, plan, floor, EnemyRole.Boss, rng); Spend(db, plan, floor, budget * 0.3f, rng); break;
            }

            Distribute(plan, combatRooms, rng);
            return plan;
        }

        // ---------------- layout ----------------

        static void BuildLayout(GameDatabase db, FloorPlan plan, int floor, int zone, System.Random rng)
        {
            int target = plan.type == FloorType.Boss ? 1 : zone switch
            {
                1 => rng.Next(10, 16),   // 10-15
                2 => rng.Next(15, 21),  // 15-20
                3 => rng.Next(20, 26),  // 20-25
                _ => rng.Next(25, 31)   // 25-30
            };

            var map = new Dictionary<Vector2Int, PlanRoom>();
            var list = plan.rooms;
            var first = new PlanRoom { cell = Vector2Int.zero };
            map[first.cell] = first; list.Add(first);

            // Grow outward. Biasing toward the newest room makes longer arms; picking any room makes branches.
            int guard = 0;
            while (list.Count < target && guard++ < 1000)
            {
                var from = rng.NextDouble() < 0.5 ? list[list.Count - 1] : list[rng.Next(list.Count)];
                int d = rng.Next(4);
                var c = from.cell + DirVec[d];
                if (map.ContainsKey(c)) continue;
                var added = new PlanRoom { cell = c };
                from.doors[d] = true; added.doors[Opp(d)] = true;
                map[c] = added; list.Add(added);
            }

            // A couple of loops so the map isn't a pure tree.
            int loops = 0;
            foreach (var a in list)
                for (int d = 0; d < 2 && loops < 2; d++)
                {
                    if (a.doors[d]) continue;
                    if (map.TryGetValue(a.cell + DirVec[d], out var other) && rng.NextDouble() < 0.3)
                    { a.doors[d] = true; other.doors[Opp(d)] = true; loops++; }
                }

            // BFS distance from start.
            var start = list[0]; start.dist = 0;
            var queue = new Queue<PlanRoom>(); var seen = new HashSet<PlanRoom> { start };
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                for (int d = 0; d < 4; d++)
                    if (cur.doors[d] && map.TryGetValue(cur.cell + DirVec[d], out var nb) && seen.Add(nb))
                    { nb.dist = cur.dist + 1; queue.Enqueue(nb); }
            }

            // Exit = farthest room, preferring a dead end.
            var exit = start;
            foreach (var cand in list)
                if (cand.dist > exit.dist || (cand.dist == exit.dist && cand != start && cand.DoorCount == 1 && exit.DoorCount != 1))
                    exit = cand;

            foreach (var pr in list) pr.def = PickRoom(db, plan.type, floor, rng);

            // Dead ends are the reward rooms: at most one loot room and one shrine per floor.
            bool lootGiven = false, shrineGiven = false;
            foreach (var pr in list)
            {
                if (pr == start || pr == exit) continue;
                bool deadEnd = pr.DoorCount == 1;
                if (deadEnd && !lootGiven && rng.NextDouble() < 0.7) { pr.role = RoomRole.Loot; lootGiven = true; }
                else if (deadEnd && !shrineGiven && rng.NextDouble() < 0.5) { pr.role = RoomRole.Shrine; shrineGiven = true; }
                else pr.role = rng.NextDouble() < 0.65 ? RoomRole.Combat : RoomRole.Empty;
            }
            // Guarantee a loot room on any floor with enough rooms: convert an Empty/Combat non-start/exit room if none was placed.
            if (!lootGiven && list.Count >= 4)
                foreach (var pr in list)
                    if (pr != start && pr != exit && pr.role != RoomRole.Shrine) { pr.role = RoomRole.Loot; break; }
            start.role = RoomRole.Start;
            exit.role = RoomRole.Exit;   // wins if the floor is a single room
        }

        /// <summary>First enemy (elite/boss on those floors) guards the exit. The rest are spread over combat rooms.</summary>
        static void Distribute(FloorPlan plan, List<PlanRoom> combat, System.Random rng)
        {
            if (plan.enemies.Count == 0 || combat.Count == 0) return;
            var exit = plan.rooms.Find(x => x.role == RoomRole.Exit);
            exit.enemies.Add(plan.enemies[0]);
            int offset = rng.Next(combat.Count);
            for (int i = 1; i < plan.enemies.Count; i++) combat[(offset + i) % combat.Count].enemies.Add(plan.enemies[i]);
            foreach (var pr in combat) if (pr.role == RoomRole.Combat && pr.enemies.Count == 0) pr.role = RoomRole.Empty;
        }

        // ---------------- rolls ----------------

        static FloorType RollType(GameDatabase db, int floor, System.Random rng)
        {
            if (floor % 10 == 0) return FloorType.Boss;
            double r = rng.NextDouble();               // ~15% elite floors, rest combat (loot is now a room, not a floor)
            if (r < 0.15 && db.enemies.Exists(e => e.role == EnemyRole.Elite && e.minFloor <= floor)) return FloorType.Elite;
            return FloorType.Combat;
        }

        static void RollModifiers(GameDatabase db, FloorPlan plan, int floor, System.Random rng)
        {
            if (db.modifiers.Count == 0) return;
            int count;
            if (floor <= 30) count = rng.NextDouble() < 0.35 ? 1 : 0;
            else { double r = rng.NextDouble(); count = r < 0.4 ? 0 : r < 0.8 ? 1 : 2; }
            for (int i = 0; i < count; i++)
            {
                var m = db.modifiers[rng.Next(db.modifiers.Count)];
                if (!plan.modifiers.Contains(m)) plan.modifiers.Add(m);
            }
        }

        static RoomDefinition PickRoom(GameDatabase db, FloorType type, int floor, System.Random rng)
        {
            var c = new List<RoomDefinition>(); float total = 0;
            foreach (var r in db.rooms)
            {
                if (r == null || floor < r.minFloor || floor > r.maxFloor) continue;
                if (Array.IndexOf(r.compatibleTypes, type) < 0) continue;
                c.Add(r); total += r.weight;
            }
            if (c.Count == 0) return db.rooms[0];
            double roll = rng.NextDouble() * total;
            foreach (var r in c) { roll -= r.weight; if (roll <= 0) return r; }
            return c[c.Count - 1];
        }

        static void AddRole(GameDatabase db, FloorPlan plan, int floor, EnemyRole role, System.Random rng)
        {
            var list = db.enemies.FindAll(e => e.role == role && e.minFloor <= floor);
            if (list.Count == 0) return;
            var e = list[rng.Next(list.Count)];
            plan.enemies.Add(e); plan.budgetSpent += e.threatCost;
        }

        static void Spend(GameDatabase db, FloorPlan plan, int floor, float budget, System.Random rng)
        {
            float remaining = budget; int guard = 0;
            while (guard++ < 60)
            {
                var afford = db.enemies.FindAll(e => e.role == EnemyRole.Normal && e.minFloor <= floor && e.threatCost <= remaining);
                if (afford.Count == 0) break;
                var pick = afford[rng.Next(afford.Count)];
                plan.enemies.Add(pick); remaining -= pick.threatCost; plan.budgetSpent += pick.threatCost;
            }
        }
    }
}
