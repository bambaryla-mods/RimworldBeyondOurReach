using RimWorld;
using UnityEngine;
using Verse;

namespace BeyondOurReach;

// The mothership's last seconds, once every console is hacked: where it blows up, and how white the screen has gone.
public static class MothershipShutdown
{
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
