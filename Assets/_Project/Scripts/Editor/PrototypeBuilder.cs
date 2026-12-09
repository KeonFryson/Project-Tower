using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using TowerClimber.Data;
using TowerClimber.Gameplay;

namespace TowerClimber.EditorTools
{
    /// <summary>Tools > Tower > Build Prototype. Creates materials, prefabs, data assets and the Sandbox scene from primitives.</summary>
    public static class PrototypeBuilder
    {
        const string Root = "Assets/_Project";

        [MenuItem("Tools/Tower/Build Prototype (assets + Sandbox scene)")]
        public static void Build()
        {
            foreach (var f in new[] { "Data", "Prefabs", "Materials", "Scenes" }) EnsureFolder($"{Root}/{f}");

            var floorM = Mat("Floor", new Color(0.35f, 0.37f, 0.42f));
            var wallM = Mat("Wall", new Color(0.18f, 0.19f, 0.24f));
            var capM = Mat("DoorCap", new Color(0.6f, 0.25f, 0.2f));
            var stairsM = Mat("Stairs", new Color(0.2f, 0.85f, 0.4f));
            var playerM = Mat("Player", new Color(0.25f, 0.55f, 1f));
            var noseM = Mat("Nose", Color.white);

            // ---- Enemies ----
            var grunt = MakeEnemy("Grunt", 1f, Mat("Grunt", new Color(0.85f, 0.3f, 0.3f)), EnemyRole.Normal, 1, 1, 30, 5, 3.5f, 1.8f, 1f);
            var brute = MakeEnemy("Brute", 1.4f, Mat("Brute", new Color(0.95f, 0.55f, 0.2f)), EnemyRole.Normal, 3, 5, 90, 12, 2.8f, 2.2f, 1.4f);
            var champ = MakeEnemy("Champion", 1.7f, Mat("Champion", new Color(0.9f, 0.8f, 0.2f)), EnemyRole.Elite, 8, 3, 260, 15, 3.2f, 2.4f, 1.2f);
            var boss = MakeEnemy("Warden", 2.6f, Mat("Warden", new Color(0.6f, 0.2f, 0.8f)), EnemyRole.Boss, 0, 1, 900, 25, 3f, 3.4f, 1.5f);

            // ---- Rooms ----
            var all = new[] { FloorType.Combat, FloorType.Loot, FloorType.Elite };
            var small = MakeRoomDef("Room_Small", 16f, floorM, wallM, capM, stairsM, all);
            var med = MakeRoomDef("Room_Medium", 24f, floorM, wallM, capM, stairsM, all);
            var large = MakeRoomDef("Room_Large", 32f, floorM, wallM, capM, stairsM, all);
            var arena = MakeRoomDef("Room_BossArena", 40f, floorM, wallM, capM, stairsM, new[] { FloorType.Boss });

            // ---- Modifiers ----
            var swarm = MakeMod("Swarm", 1.6f, 0.6f, 1f, 1f);
            var armored = MakeMod("Armored", 0.8f, 1.7f, 0.9f, 1f);
            var fast = MakeMod("Fast", 1f, 1f, 1.4f, 1f);

            // ---- Database ----
            var db = ScriptableObject.CreateInstance<GameDatabase>();
            db.enemies.AddRange(new[] { grunt, brute, champ, boss });
            db.rooms.AddRange(new[] { small, med, large, arena });
            db.modifiers.AddRange(new[] { swarm, armored, fast });
            Save(db, $"{Root}/Data/GameDatabase.asset");

            // ---- Player prefab ----
            var proot = new GameObject("Player") { tag = "Player" };
            var cc = proot.AddComponent<CharacterController>(); cc.center = new Vector3(0, 1, 0); cc.height = 2; cc.radius = 0.5f;
            var ph = proot.AddComponent<Health>(); ph.team = Team.Player; ph.maxHealth = 100;
            proot.AddComponent<PlayerController>(); proot.AddComponent<PlayerCombat>();
            var body = Prim(PrimitiveType.Capsule, "Body", proot.transform, new Vector3(0, 1, 0), Vector3.one, playerM);
            Object.DestroyImmediate(body.GetComponent<Collider>());
            var nose = Prim(PrimitiveType.Cube, "Facing", proot.transform, new Vector3(0, 1.2f, 0.55f), new Vector3(0.25f, 0.25f, 0.5f), noseM);
            Object.DestroyImmediate(nose.GetComponent<Collider>());
            var playerPrefab = PrefabUtility.SaveAsPrefabAsset(proot, $"{Root}/Prefabs/Player.prefab");
            Object.DestroyImmediate(proot);

            // ---- Sandbox scene ----
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
            var pc = player.GetComponent<PlayerController>();

            var cam = Camera.main;
            var follow = cam.gameObject.AddComponent<CameraFollow>(); follow.target = player.transform;
            cam.transform.position = new Vector3(0, 18, -11);

            var sys = new GameObject("Systems");
            var fm = sys.AddComponent<FloorManager>(); fm.database = db; fm.player = pc;
            var rm = sys.AddComponent<RunManager>(); rm.floors = fm; rm.player = pc;
            sys.AddComponent<DebugOverlay>();

            EditorSceneManager.SaveScene(scene, $"{Root}/Scenes/Sandbox.unity");
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            Debug.Log("Tower prototype built. Open Assets/_Project/Scenes/Sandbox.unity and press Play.");
        }

        // ---------- helpers ----------
        static EnemyDefinition MakeEnemy(string name, float s, Material m, EnemyRole role, int cost, int minFloor,
            float hp, float dmg, float speed, float range, float cd)
        {
            var root = new GameObject("Enemy_" + name);
            var agent = root.AddComponent<NavMeshAgent>(); agent.radius = 0.5f * s; agent.height = 2f * s; agent.acceleration = 30f;
            var h = root.AddComponent<Health>(); h.team = Team.Enemy; h.maxHealth = hp;
            root.AddComponent<EnemyAI>();
            Prim(PrimitiveType.Capsule, "Body", root.transform, new Vector3(0, s, 0), Vector3.one * s, m);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{Root}/Prefabs/Enemy_{name}.prefab");
            Object.DestroyImmediate(root);

            var def = ScriptableObject.CreateInstance<EnemyDefinition>();
            def.id = name.ToLower(); def.prefab = prefab; def.role = role; def.threatCost = cost; def.minFloor = minFloor;
            def.baseHealth = hp; def.baseDamage = dmg; def.moveSpeed = speed; def.attackRange = range; def.attackCooldown = cd;
            return Save(def, $"{Root}/Data/Enemy_{name}.asset");
        }

        static RoomDefinition MakeRoomDef(string name, float size, Material floorM, Material wallM, Material capM, Material stairsM, FloorType[] types)
        {
            var root = new GameObject(name);
            float h = size / 2f, wx = h - 0.5f, seg = (size - 4f) / 2f, segZ = 2f + seg / 2f;

            Prim(PrimitiveType.Cube, "Floor", root.transform, new Vector3(0, -0.5f, 0), new Vector3(size, 1, size), floorM);
            Prim(PrimitiveType.Cube, "Wall_N", root.transform, new Vector3(0, 1.5f, h - 0.5f), new Vector3(size, 3, 1), wallM);
            Prim(PrimitiveType.Cube, "Wall_S", root.transform, new Vector3(0, 1.5f, -h + 0.5f), new Vector3(size, 3, 1), wallM);
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    Prim(PrimitiveType.Cube, "Wall_Side", root.transform, new Vector3(sx * wx, 1.5f, sz * segZ), new Vector3(1, 3, seg), wallM);

            var west = Prim(PrimitiveType.Cube, "WestCap", root.transform, new Vector3(-wx, 1.5f, 0), new Vector3(1, 3, 4), capM);
            var east = Prim(PrimitiveType.Cube, "EastCap", root.transform, new Vector3(wx, 1.5f, 0), new Vector3(1, 3, 4), capM);
            west.SetActive(false); east.SetActive(false);

            var stairs = Prim(PrimitiveType.Cylinder, "Stairs", root.transform, new Vector3(h - 3f, 0.05f, 0), new Vector3(2, 0.05f, 2), stairsM);
            Object.DestroyImmediate(stairs.GetComponent<Collider>()); stairs.SetActive(false);

            var spawnRoot = new GameObject("Markers").transform; spawnRoot.SetParent(root.transform, false);
            var player = Marker("PlayerSpawn", spawnRoot, new Vector3(-h + 3f, 0, 0));
            var pts = new[] { new Vector2(.15f, .3f), new Vector2(.15f, -.3f), new Vector2(.3f, 0), new Vector2(.0f, .3f), new Vector2(.0f, -.3f), new Vector2(.3f, .3f), new Vector2(.3f, -.3f), new Vector2(.05f, 0) };
            var spawns = new Transform[pts.Length];
            for (int i = 0; i < pts.Length; i++) spawns[i] = Marker("EnemySpawn_" + i, spawnRoot, new Vector3(pts[i].x * size, 0, pts[i].y * size));

            var view = root.AddComponent<RoomView>();
            view.size = size; view.playerSpawn = player; view.enemySpawns = spawns;
            view.stairs = stairs; view.westCap = west; view.eastCap = east;

            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{Root}/Prefabs/{name}.prefab");
            Object.DestroyImmediate(root);

            var def = ScriptableObject.CreateInstance<RoomDefinition>();
            def.prefab = prefab; def.compatibleTypes = types;
            return Save(def, $"{Root}/Data/{name}.asset");
        }

        static FloorModifier MakeMod(string n, float budget, float hp, float speed, float dmg)
        {
            var m = ScriptableObject.CreateInstance<FloorModifier>();
            m.displayName = n; m.budgetMultiplier = budget; m.enemyHealthMultiplier = hp; m.enemySpeedMultiplier = speed; m.enemyDamageMultiplier = dmg;
            return Save(m, $"{Root}/Data/Mod_{n}.asset");
        }

        static Transform Marker(string n, Transform parent, Vector3 pos)
        { var g = new GameObject(n); g.transform.SetParent(parent, false); g.transform.localPosition = pos; return g.transform; }

        static GameObject Prim(PrimitiveType t, string n, Transform parent, Vector3 pos, Vector3 scale, Material m)
        {
            var g = GameObject.CreatePrimitive(t); g.name = n;
            g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = m; return g;
        }

        static Material Mat(string n, Color c)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var m = new Material(shader) { name = n }; m.SetColor("_BaseColor", c); m.color = c;
            return Save(m, $"{Root}/Materials/{n}.mat");
        }

        static T Save<T>(T obj, string path) where T : Object
        { AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(obj, path); return AssetDatabase.LoadAssetAtPath<T>(path); }

        static void EnsureFolder(string path)
        { if (AssetDatabase.IsValidFolder(path)) return; AssetDatabase.CreateFolder(Path.GetDirectoryName(path).Replace('\\', '/'), Path.GetFileName(path)); }
    }
}
