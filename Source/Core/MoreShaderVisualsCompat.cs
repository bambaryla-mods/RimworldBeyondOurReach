using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace BeyondOurReach;

// How a shield looks when More Shader Visuals draws it. Read only by MoreShaderVisualsCompat.
public class ShieldVisualsExtension : DefModExtension
{
    // Personal shields only. MSV tints domes with the interceptor's own color already.
    public Color color = Color.white;

    // One of MSV's dome styles: Crisp, Hex, Vanilla, Bubble, HexBubble. Empty keeps the player's choice.
    public string? domeStyle;
}

// Draws our shields through More Shader Visuals in our own colors and styles. Their code is never referenced, only
// patched by name. If a name changes in an update, the compat logs once and their normal drawing stays.
//
// MSV works out a style for each shield: the player's choice for that one shield or its kind, else the style set for all
// shields. While it does so for one of ours, the style for all shields is swapped to ours and put back after. What the
// player chose for our shield in MSV's own window still wins, in color too.
[StaticConstructorOnStartup]
public static class MoreShaderVisualsCompat
{
    private const string PackageId = "assssssqwww.visualtweaks";
    private const string Ns = "VisualTweaks.";

    private static FieldInfo largeStyleField = null!;
    private static FieldInfo personalStyleField = null!;
    private static object personalTarget = null!;

    private static readonly Dictionary<Def, object> StyleByDef = new();

    static MoreShaderVisualsCompat()
    {
        if (!ModsConfig.IsActive(PackageId))
        {
            return;
        }
        try
        {
            Setup();
        }
        catch (Exception e)
        {
            Log.Error($"[BOR] More Shader Visuals compat failed; shields keep its normal drawing. {e}");
        }
    }

    private static void Setup()
    {
        Type? settings = AccessTools.TypeByName(Ns + "VisualTweaksSettings");
        Type? target = AccessTools.TypeByName(Ns + "ShieldHexTarget");
        FieldInfo? large = settings == null ? null : AccessTools.Field(settings, "shieldDomeStyle");
        FieldInfo? personal = settings == null ? null : AccessTools.Field(settings, "personalShieldDomeStyle");
        MethodInfo? resolve = FindMethod("ShieldStyle", "For", "target", "source");
        MethodInfo? largeDraw = FindMethod("ShieldDomeRenderer", "DrawCore", "comp");
        MethodInfo? personalDraw = FindMethod("PersonalShieldRenderer", "DrawCore", "comp", "baseColor");
        if (target == null || large == null || personal == null || resolve == null || largeDraw == null || personalDraw == null)
        {
            Log.Warning("[BOR] More Shader Visuals has changed; our shields keep its normal drawing.");
            return;
        }
        largeStyleField = large;
        personalStyleField = personal;
        personalTarget = Enum.Parse(target, "Personal");
        ReadStyles(large.FieldType);

        Harmony harmony = new("bambaryla.bor.redux.moreshadervisuals");
        harmony.Patch(resolve, prefix: Method(nameof(StylePrefix)), finalizer: Method(nameof(StyleFinalizer)));
        harmony.Patch(largeDraw, prefix: Method(nameof(LargeDrawPrefix)));
        harmony.Patch(personalDraw, prefix: Method(nameof(PersonalDrawPrefix)));
    }

    // Null unless the method still has the parameters our patches read by name.
    private static MethodInfo? FindMethod(string type, string name, params string[] parameters)
    {
        MethodInfo? method = AccessTools.TypeByName(Ns + type) is { } found ? AccessTools.Method(found, name) : null;
        return method != null && parameters.All(p => method.GetParameters().Any(x => x.Name == p)) ? method : null;
    }

    private static HarmonyMethod Method(string name) => new(AccessTools.Method(typeof(MoreShaderVisualsCompat), name));

    private static void ReadStyles(Type styleType)
    {
        foreach (ThingDef def in DefDatabase<ThingDef>.AllDefs)
        {
            string? name = def.GetModExtension<ShieldVisualsExtension>()?.domeStyle;
            if (name.NullOrEmpty())
            {
                continue;
            }
            if (Enum.IsDefined(styleType, name!))
            {
                StyleByDef[def] = Enum.Parse(styleType, name!);
            }
            else
            {
                Log.Error($"[BOR] {def.defName} asks for shield style '{name}', which More Shader Visuals does not have.");
            }
        }
    }

    public static void StylePrefix(object target, Def source, out (FieldInfo field, object? style)? __state)
    {
        __state = null;
        if (source == null || !StyleByDef.TryGetValue(source, out object? style))
        {
            return;
        }
        FieldInfo field = target.Equals(personalTarget) ? personalStyleField : largeStyleField;
        __state = (field, field.GetValue(null));
        field.SetValue(null, style);
    }

    public static void StyleFinalizer((FieldInfo field, object? style)? __state)
    {
        if (__state is { } saved)
        {
            saved.field.SetValue(null, saved.style);
        }
    }

    // Reported as drawn, so neither MSV nor vanilla draws the hidden dome.
    public static bool LargeDrawPrefix(ThingComp comp, ref bool __result)
    {
        if (comp?.parent?.TryGetComp<CompUmbralShield>() is { DomeHidden: true })
        {
            __result = true;
            return false;
        }
        return true;
    }

    public static void PersonalDrawPrefix(object comp, ref Color baseColor)
    {
        if ((comp as ThingComp)?.parent?.def.GetModExtension<ShieldVisualsExtension>() is { } ext)
        {
            baseColor = ext.color;
        }
    }
}
