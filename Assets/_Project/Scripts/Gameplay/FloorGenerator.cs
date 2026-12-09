using System;
using System.Collections.Generic;
using TowerClimber.Data;

namespace TowerClimber.Gameplay
{
    public class FloorPlan
    {
        public int floor, seed;
        public FloorType type;
        public List<RoomDefinition> rooms = new List<RoomDefinition>();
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
        public static int ZoneOf(int floor) => floor <= 10 ? 1 : floor <= 30 ? 2 : floor <= 60 ? 3 : 4;

        public static FloorPlan Generate(GameDatabase db, int runSeed, int floor)
        {
            var rng = new System.Random(runSeed + floor);
            var plan = new FloorPlan { floor = floor, seed = runSeed + floor };
            plan.type = RollType(db, floor, rng);
            int zone = ZoneOf(floor);

            if (plan.type != FloorType.Boss) RollModifiers(db, plan, floor, rng);

            float budget = db.baseBudget + floor * db.perFloorGrowth;
            foreach (var m in plan.modifiers) budget *= m.budgetMultiplier;
            plan.budget = budget;

            int roomCount = plan.type switch
            {
                FloorType.Boss => 1,                       // single arena
                FloorType.Loot => 2,
                FloorType.Elite => rng.Next(2, 4),          // 2-3
                _ => zone switch
                {
                    1 => rng.Next(2, 4),                    // 2-3
                    2 => rng.Next(2, 4),                    // 2-3
                    3 => rng.Next(3, 5),                    // 3-4
                    _ => rng.Next(3, 6)                     // 3-5
                }
            };
            for (int i = 0; i < roomCount; i++) plan.rooms.Add(PickRoom(db, plan.type, floor, rng));

            switch (plan.type)
            {
                case FloorType.Combat: Spend(db, plan, floor, budget, rng); break;
                case FloorType.Elite:
                    AddRole(db, plan, floor, EnemyRole.Elite, rng); Spend(db, plan, floor, budget * 0.5f, rng); break;
                case FloorType.Boss:
                    AddRole(db, plan, floor, EnemyRole.Boss, rng); Spend(db, plan, floor, budget * 0.3f, rng); break;
            }
            return plan;
        }

        static FloorType RollType(GameDatabase db, int floor, System.Random rng)
        {
            if (floor % 10 == 0) return FloorType.Boss;
            double r = rng.NextDouble();               // ~15% loot, ~12% elite, rest combat
            if (r < 0.15) return FloorType.Loot;
            if (r < 0.27 && db.enemies.Exists(e => e.role == EnemyRole.Elite && e.minFloor <= floor)) return FloorType.Elite;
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
            while (guard++ < 30)
            {
                var afford = db.enemies.FindAll(e => e.role == EnemyRole.Normal && e.minFloor <= floor && e.threatCost <= remaining);
                if (afford.Count == 0) break;
                var pick = afford[rng.Next(afford.Count)];
                plan.enemies.Add(pick); remaining -= pick.threatCost; plan.budgetSpent += pick.threatCost;
            }
        }
    }
}
