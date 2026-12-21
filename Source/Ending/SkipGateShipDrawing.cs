using RimWorld;
using UnityEngine;
using Verse;

namespace BeyondOurReach;

// Draws the ship from the record of its parts, for the launch and for the pass over the mothership. The ship can be drawn
// turned: `turn` is the number of quarter turns clockwise from how it was built.
public static class SkipGateShipDrawer
{
    // How far along its length an engine's flame sits from its middle, towards the nozzle end.
    private const float FlameOffset = 0.25f;

    // How far across its width each of an engine's two nozzles sits from its middle line.
    private const float FlameSide = 1f / 3f;

    private const int FlameLayers = 14;

    private static CellRect Bounds(List<SkipGateShipPart> parts)
    {
        CellRect? bounds = null;
        foreach (SkipGateShipPart part in parts)
        {
            CellRect rect = GenAdj.OccupiedRect(part.offset, part.rot, part.def.size);
            bounds = bounds == null ? rect : bounds.Value.Encapsulate(rect);
        }
        return bounds ?? CellRect.SingleCell(IntVec3.Zero);
    }

    // The way the ship flies: the way most of its engines face, since an engine pushes the way it faces. North with none.
    public static Rot4 Heading(List<SkipGateShipPart> parts)
    {
        int[] votes = new int[4];
        foreach (SkipGateShipPart part in parts)
        {
            if (part.def == ThingDefOf.Ship_Engine)
            {
                votes[part.rot.AsInt]++;
            }
        }
        int best = 0;
        for (int i = 1; i < 4; i++)
        {
            if (votes[i] > votes[best])
            {
                best = i;
            }
        }
        return new Rot4(best);
    }

    // Quarter turns clockwise that bring a ship built to fly one way round to fly another.
    public static int TurnTo(Rot4 from, Rot4 to) => (to.AsInt - from.AsInt + 4) % 4;

    private static Rot4 Turned(Rot4 rot, int turn) => new((rot.AsInt + turn) % 4);

    private static Vector3 Turned(Vector3 v, int turn)
    {
        for (int i = 0; i < turn % 4; i++)
        {
            v = new Vector3(v.z, v.y, -v.x);
        }
        return v;
    }

    // The middle of the ship, measured from the corner of the computer core's cell.
    public static Vector3 CenterOffset(List<SkipGateShipPart> parts)
    {
        CellRect all = Bounds(parts);
        return new Vector3((all.minX + all.maxX + 1) / 2f, 0f, (all.minZ + all.maxZ + 1) / 2f);
    }

    // The ship's width and depth in cells.
    public static Vector2 Footprint(List<SkipGateShipPart> parts, int turn = 0)
    {
        CellRect all = Bounds(parts);
        return turn % 2 == 0 ? new Vector2(all.Width, all.Height) : new Vector2(all.Height, all.Width);
    }

    // Where one part is drawn when the middle of the ship is here: its place in the ship, turned with the ship and pulled
    // towards the middle by the scale.
    public static Vector3 PartPos(List<SkipGateShipPart> parts, SkipGateShipPart part, Vector3 shipCenter, float scale, int turn = 0)
    {
        Vector3 fromCenter = GenThing.TrueCenter(part.offset, part.rot, part.def.size, 0f) - CenterOffset(parts);
        Vector3 pos = shipCenter + Turned(fromCenter, turn) * scale;
        // Pods hang over the beams they are docked to.
        pos.y = AltitudeLayer.Skyfaller.AltitudeFor() + (part.def.altitudeLayer == AltitudeLayer.BuildingOnTop ? 0.05f : 0f);
        return pos;
    }

    // Where one of an engine's two flames is drawn: over the nozzle on its left (side -1) or its right (side 1), at the
    // end it faces away from.
    public static Vector3 FlamePos(List<SkipGateShipPart> parts, SkipGateShipPart engine, int side, Vector3 shipCenter, float scale, int turn = 0)
    {
        Rot4 rot = Turned(engine.rot, turn);
        Vector3 pos = PartPos(parts, engine, shipCenter, scale, turn)
            - rot.FacingCell.ToVector3() * (engine.def.size.z * FlameOffset * scale)
            + rot.RighthandCell.ToVector3() * (side * engine.def.size.x * FlameSide * scale);
        pos.y = AltitudeLayer.Skyfaller.AltitudeFor() + 0.1f;
        return pos;
    }

    private static readonly Dictionary<Material, Material> overGateMaterials = new();

    private static int? gateQueue;

    // The material to draw with while the gate is open. The game draws by render queue before height, and the skip's hole
    // comes late in that order, after buildings and glows: drawn as usual, the ship would be hidden under the hole it
    // flies into. This is the same material, moved to just after the hole.
    public static Material OverGate(Material material)
    {
        if (!overGateMaterials.TryGetValue(material, out Material over))
        {
            gateQueue ??= DefDatabase<FleckDef>.GetNamedSilentFail("BOR_SkipGateInner")?.graphicData.Graphic.MatSingle.renderQueue ?? 0;
            over = new Material(material) { renderQueue = Mathf.Max(material.renderQueue, gateQueue.Value + 1) };
            overGateMaterials[material] = over;
        }
        return over;
    }

    public static void Draw(List<SkipGateShipPart> parts, Vector3 shipCenter, float scale, int turn = 0, bool overGate = false)
    {
        if (scale <= 0.01f)
        {
            return;
        }
        foreach (SkipGateShipPart part in parts)
        {
            Rot4 rot = Turned(part.rot, turn);
            Graphic graphic = part.def.graphic;
            if (part.stuff != null)
            {
                graphic = graphic.GetColoredVersion(graphic.Shader, part.def.GetColorForStuff(part.stuff), graphic.ColorTwo);
            }
            // As Graphic.DrawWorker places a building, with the scale added.
            Vector3 pos = PartPos(parts, part, shipCenter, scale, turn) + graphic.DrawOffset(rot) * scale;
            Matrix4x4 matrix = Matrix4x4.TRS(pos, graphic.QuatFromRot(rot), new Vector3(scale, 1f, scale));
            Material material = graphic.MatAt(rot);
            Graphics.DrawMesh(graphic.MeshAt(rot), matrix, overGate ? OverGate(material) : material, 0);
        }
    }

    // Two flickering flames over the nozzle end of every engine, one for each nozzle, lying along the engine. The glow
    // texture is faint on its own (the game piles dozens of them into one fire), so it is laid down in layers from a wide
    // halo to a hot core.
    public static void DrawFlames(List<SkipGateShipPart> parts, Vector3 shipCenter, float scale, int turn = 0, bool overGate = false)
    {
        if (scale <= 0.01f)
        {
            return;
        }
        int ticks = Find.TickManager.TicksGame;
        Material flame = overGate ? OverGate(SkipGateLaunchTex.Flame) : SkipGateLaunchTex.Flame;
        for (int i = 0; i < parts.Count; i++)
        {
            SkipGateShipPart part = parts[i];
            if (part.def != ThingDefOf.Ship_Engine)
            {
                continue;
            }
            Quaternion along = Turned(part.rot, turn).AsQuat;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 pos = FlamePos(parts, part, side, shipCenter, scale, turn);
                for (int layer = 0; layer < FlameLayers; layer++)
                {
                    float flicker = 0.9f + 0.2f * Mathf.PerlinNoise(ticks * 0.15f, i * 7.3f + side * 3.1f + layer * 1.7f);
                    float spread = Mathf.Lerp(1.7f, 0.5f, layer / (FlameLayers - 1f)) * flicker * scale;
                    // Each flame is as wide as its nozzle, half the engine, and as long as the one flame was.
                    Vector3 size = new(part.def.size.x * 0.5f * spread, 1f, part.def.size.z * spread);
                    pos.y += 0.001f;
                    Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(pos, along, size), flame, 0);
                }
            }
        }
    }

    // The ship's shadow on the ground.
    public static void DrawShadow(Vector3 centerOnGround, Vector2 size, float alpha)
    {
        Vector3 pos = centerOnGround;
        pos.y = AltitudeLayer.Shadows.AltitudeFor();
        SkipGateLaunchTex.ShadowBlock.SetColor(ShaderPropertyIDs.Color, new Color(1f, 1f, 1f, alpha));
        Matrix4x4 matrix = Matrix4x4.TRS(pos, Quaternion.identity, new Vector3(size.x, 1f, size.y));
        Graphics.DrawMesh(MeshPool.plane10Back, matrix, SkipGateLaunchTex.Shadow, 0, null, 0, SkipGateLaunchTex.ShadowBlock);
    }
}
