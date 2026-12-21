using RimWorld;
using UnityEngine;
using Verse;

namespace BeyondOurReach;

// Draws the ship from the record of its parts, for the launch and for the pass over the mothership.
public static class SkipGateShipDrawer
{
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

    // The middle of the ship, measured from the corner of the computer core's cell.
    public static Vector3 CenterOffset(List<SkipGateShipPart> parts)
    {
        CellRect all = Bounds(parts);
        return new Vector3((all.minX + all.maxX + 1) / 2f, 0f, (all.minZ + all.maxZ + 1) / 2f);
    }

    // The ship's width and depth in cells.
    public static Vector2 Footprint(List<SkipGateShipPart> parts)
    {
        CellRect all = Bounds(parts);
        return new Vector2(all.Width, all.Height);
    }

    // Where one part is drawn when the middle of the ship is over this spot on the ground: its place in the ship, pulled
    // towards the middle by the scale, lifted by the height.
    public static Vector3 PartPos(List<SkipGateShipPart> parts, SkipGateShipPart part, Vector3 centerOnGround, float height, float scale)
    {
        Vector3 fromCenter = GenThing.TrueCenter(part.offset, part.rot, part.def.size, 0f) - CenterOffset(parts);
        Vector3 pos = centerOnGround + fromCenter * scale;
        pos.z += height;
        // Pods hang over the beams they are docked to.
        pos.y = AltitudeLayer.Skyfaller.AltitudeFor() + (part.def.altitudeLayer == AltitudeLayer.BuildingOnTop ? 0.05f : 0f);
        return pos;
    }

    public static void Draw(List<SkipGateShipPart> parts, Vector3 centerOnGround, float height, float scale)
    {
        if (scale <= 0.01f)
        {
            return;
        }
        foreach (SkipGateShipPart part in parts)
        {
            Graphic graphic = part.def.graphic;
            if (part.stuff != null)
            {
                graphic = graphic.GetColoredVersion(graphic.Shader, part.def.GetColorForStuff(part.stuff), graphic.ColorTwo);
            }
            // As Graphic.DrawWorker places a building, with the scale added.
            Vector3 pos = PartPos(parts, part, centerOnGround, height, scale) + graphic.DrawOffset(part.rot) * scale;
            Matrix4x4 matrix = Matrix4x4.TRS(pos, graphic.QuatFromRot(part.rot), new Vector3(scale, 1f, scale));
            Graphics.DrawMesh(graphic.MeshAt(part.rot), matrix, graphic.MatAt(part.rot), 0);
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
