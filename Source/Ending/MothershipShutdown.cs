using RimWorld;
using UnityEngine;
using Verse;

namespace BeyondOurReach;

// The mothership's last seconds, once every console is hacked: where it blows up, and how white the screen has gone.
public static class MothershipShutdown
{
    // Whether the white over the screen is this mission's doing. Not saved: it is put back from the tick count.
    private static bool veil;

    public static void ShowVeil(float alpha)
    {
        veil = true;
        ScreenFader.SetColor(new Color(1f, 1f, 1f, alpha));
    }

    public static bool Won => SkipGateSettings.Def != null && Current.Game?.GetComponent<GameComponent_SkipGateMission>()?.State == SkipGateState.Won;

    // The shutdown is over, or the game is. Credits fade the white out themselves; with none on screen it goes at once.
    public static void DropVeil()
    {
        if (!veil)
        {
            return;
        }
        veil = false;
        if (Current.ProgramState != ProgramState.Playing || Find.WindowStack.WindowOfType<Screen_Credits>() == null)
        {
            ScreenFader.SetColor(Color.clear);
        }
    }

    // How far from a team member a blast beside the team goes off. The cell is rounded, so the true spread is about a
    // cell wider either way.
    private static readonly FloatRange NearTeam = new(8f, 17f);

    // Even blasts, the first among them, go off beside someone of the team who is still alive, so the complex is seen to
    // go up around them. Odd ones, and all of them once nobody is left, go off in a room somewhere in the complex.
    public static IntVec3 BlastCell(Map map, int index, List<Pawn> team)
    {
        if (index % 2 == 0)
        {
            List<Pawn> alive = team.Where(p => p != null && !p.Dead && p.Spawned && p.Map == map).ToList();
            for (int i = 0; alive.Count > 0 && i < 30; i++)
            {
                Vector3 offset = Vector3Utility.HorizontalVectorFromAngle(Rand.Range(0f, 360f)) * NearTeam.RandomInRange;
                IntVec3 cell = alive.RandomElement().Position + new IntVec3(Mathf.RoundToInt(offset.x), 0, Mathf.RoundToInt(offset.z));
                if (cell.InBounds(map))
                {
                    return cell;
                }
            }
        }
        List<LayoutRoom> rooms = SkipGateMothership.Rooms(map).Where(r => r.rects.Count > 0).ToList();
        return rooms.Count == 0 ? map.Center : rooms.RandomElement().rects.RandomElement().RandomCell;
    }

    public static void Blast(Map map, IntVec3 cell)
    {
        SkipGateSettingsDef? settings = SkipGateSettings.Def;
        if (settings == null || !cell.InBounds(map))
        {
            return;
        }
        GenExplosion.DoExplosion(cell, map, settings.shutdownBlastRadius, DamageDefOf.Bomb, null);
        if (Find.CurrentMap == map)
        {
            Find.CameraDriver.shaker.DoShake(1f);
        }
    }

    // How white the screen is: clear until the fade begins, then evenly up to white at the end.
    public static float FadeAlpha(int ticksDone, SkipGateSettingsDef settings) => settings.shutdownFadeTicks <= 0
        ? (ticksDone >= settings.shutdownTicks ? 1f : 0f)
        : Mathf.InverseLerp(settings.shutdownTicks - settings.shutdownFadeTicks, settings.shutdownTicks, ticksDone);
}

// Quitting to the main menu in the middle of the fade would leave the menu under the white: the game clears its fade
// when a game starts, not when the menu does. Patched via the assembly-wide PatchAll in SettingsWindowPatch.
[HarmonyLib.HarmonyPatch(typeof(Root_Entry), nameof(Root_Entry.Start))]
public static class Patch_NoWhiteOverTheMenu
{
    public static void Postfix() => MothershipShutdown.DropVeil();
}

// After the win there is no mechanoid force left to send a cluster or a ship part. The game holds back only raids for a
// faction that is switched off; these two it would still send, with their condition causers working.
[HarmonyLib.HarmonyPatch(typeof(IncidentWorker_MechCluster), "CanFireNowSub")]
public static class Patch_NoMechClusterAfterTheWin
{
    public static void Postfix(ref bool __result) => __result = __result && !MothershipShutdown.Won;
}

[HarmonyLib.HarmonyPatch(typeof(IncidentWorker_CrashedShipPart), "CanFireNowSub")]
public static class Patch_NoShipPartAfterTheWin
{
    public static void Postfix(ref bool __result) => __result = __result && !MothershipShutdown.Won;
}
