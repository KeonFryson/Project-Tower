using UnityEngine;
using UnityEngine.InputSystem;

namespace TowerClimber.Gameplay
{
    /// <summary>FPS, floor time, enemies, budget. N = next floor, J = +10 floors, R = new run.</summary>
    public class DebugOverlay : MonoBehaviour
    {
        float fps; GUIStyle style;

        void Update()
        {
            fps = Mathf.Lerp(fps, 1f / Mathf.Max(Time.unscaledDeltaTime, 0.0001f), 0.1f);
            var k = Keyboard.current; var rm = RunManager.Instance;
            if (k == null || rm == null || rm.State == null) return;
            if (k.nKey.wasPressedThisFrame) rm.JumpToFloor(rm.State.floor + 1);
            if (k.jKey.wasPressedThisFrame) rm.JumpToFloor(rm.State.floor + 10);
            if (k.rKey.wasPressedThisFrame) rm.StartRun();
        }

        void OnGUI()
        {
            var rm = RunManager.Instance; if (rm == null || rm.State == null) return;
            if (style == null) style = new GUIStyle(GUI.skin.label) { fontSize = 16, normal = { textColor = Color.white } };
            var f = rm.floors; var plan = f.CurrentPlan; var hp = rm.player.GetComponent<Health>();
            string t = $"FPS {fps:F0}\nHP {hp.Current:F0}/{hp.maxHealth:F0}   Deaths {rm.TotalDeaths}   Kills {rm.State.kills}\n";
            if (plan != null)
                t += $"Floor {plan.floor} [{plan.type}]  Mods: {plan.ModifierNames}\n" +
                     $"Floor time {f.FloorTime:F1}s   Avg clear {rm.State.AvgFloorTime:F1}s (target 18-30)\n" +
                     $"Enemies {f.EnemiesAlive}   Budget {plan.budgetSpent:F0}/{plan.budget:F0}   Rooms {plan.rooms.Count}\n" +
                     (f.FloorIsCleared ? "CLEARED - walk onto the green pad\n" : "");
            t += "WASD move | LMB attack | Space dodge | N next | J +10 | R new run";
            GUI.Label(new Rect(10, 10, 900, 220), t, style);
            if (rm.Dead) GUI.Label(new Rect(Screen.width / 2 - 60, Screen.height / 2, 300, 40), "YOU DIED", style);
        }
    }
}
