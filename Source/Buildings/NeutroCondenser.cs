using System.Collections.Generic;
using HarmonyLib;
using PipeSystem;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace BeyondOurReach;

public class CompProperties_NeutroCondenser : CompProperties_Resource
{
    public int ticksPerPortion = 250;
    public int portionSize = 200;

    // Unpowered (or switched off) this long in a row, the condenser loses its deposit.
    public int graceTicks = GenDate.TicksPerHour;

    public CompProperties_NeutroCondenser()
    {
        compClass = typeof(CompNeutroCondenser);
    }
}

// A neutronium condenser holds at most one deposit, found by scanning in its Neutro tab, and drains it into the pipe
// net the way PipeSystem's deep extractor drained the deep grid: a portion every ticksPerPortion, into storage when
// the net has any, else onto the ground beside it.
public partial class CompNeutroCondenser : CompResource
{
    private int depositLeft;
    private int depositSize;
    private int unpoweredTicks;
    private int nextPortionTick = -1;
    private bool noCapacity;
    private CompPowerTrader? powerTrader;

    public CompProperties_NeutroCondenser CondenserProps => (CompProperties_NeutroCondenser)props;

    public int DepositLeft => depositLeft;

    public int DepositSize => depositSize;

    public bool HasDeposit => depositLeft > 0;

    public bool Powered => powerTrader?.PowerOn ?? true;

    // A tank somewhere on the condenser's neutronium net. Scanning needs one, and so does extraction.
    public bool HasStorage => PipeNet != null && PipeNet.storages.Count > 0;

    public float RawProductionPerDay => HasDeposit && Powered && !noCapacity && parent.Spawned
        ? (float)GenDate.TicksPerDay / CondenserProps.ticksPerPortion * CondenserProps.portionSize
        : 0f;

    public void SetDeposit(int size)
    {
        depositSize = size;
        depositLeft = size;
        nextPortionTick = -1;
    }

    public void AbandonDeposit()
    {
        depositSize = 0;
        depositLeft = 0;
        nextPortionTick = -1;
        noCapacity = false;
        EndSustainer();
    }

    public override void PostSpawnSetup(bool respawningAfterLoad)
    {
        base.PostSpawnSetup(respawningAfterLoad);
        powerTrader = parent.GetComp<CompPowerTrader>();
        MapComponent_WorkBuildings.Of(parent.Map).condensers.Add(this);
    }

    // The deposit is in the ground where the condenser stood: moving it, a gravship flight included, loses it.
    public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish)
    {
        base.PostDeSpawn(map, mode);
        MapComponent_WorkBuildings.Of(map).condensers.Remove(this);
        AbandonDeposit();
    }

    public override void CompTick()
    {
        base.CompTick();
        if (!parent.Spawned)
        {
            return;
        }
        if (!Powered)
        {
            unpoweredTicks++;
            EndSustainer();
            if (HasDeposit && unpoweredTicks >= CondenserProps.graceTicks)
            {
                AbandonDeposit();
                Messages.Message("BOR_Neutro_DepositLost".Translate(parent.LabelCap), parent, MessageTypeDefOf.NegativeEvent);
            }
            return;
        }
        unpoweredTicks = 0;
        if (!HasDeposit)
        {
            return;
        }
        int now = Find.TickManager.TicksGame;
        if (nextPortionTick < 0)
        {
            nextPortionTick = now + CondenserProps.ticksPerPortion;
        }
        else if (now >= nextPortionTick)
        {
            ProducePortion();
            nextPortionTick = now + CondenserProps.ticksPerPortion;
        }
        if (noCapacity)
        {
            EndSustainer();
        }
        else
        {
            sustainer?.Maintain();
        }
    }

    private void ProducePortion()
    {
        int portion = Mathf.Min(CondenserProps.portionSize, depositLeft);
        // Neutronium only ever goes into tanks: with no storage on the net (a tank taken away mid-deposit), it waits.
        PipeNet? net = PipeNet;
        int capacity = HasStorage ? (int)net!.AvailableCapacity : 0;
        noCapacity = capacity <= 1;
        if (noCapacity)
        {
            return;
        }
        int moved = Mathf.Min(portion, capacity);
        net!.DistributeAmongStorage(moved, out _, null, true);
        StartSustainer();
        depositLeft -= moved;
        if (depositLeft <= 0)
        {
            AbandonDeposit();
            Messages.Message("BOR_Neutro_DepositExhausted".Translate(parent.LabelCap), parent, MessageTypeDefOf.NeutralEvent);
        }
    }

    public override string CompInspectStringExtra()
    {
        List<string> lines = new();
        string text = base.CompInspectStringExtra();
        if (!text.NullOrEmpty())
        {
            lines.Add(text);
        }
        lines.Add(HasDeposit
            ? "BOR_Neutro_DepositLeft".Translate(depositLeft.ToString("N0"), depositSize.ToString("N0")).Resolve()
            : "BOR_Neutro_NoDeposit".Translate().Resolve());
        if (HasDeposit && !Powered)
        {
            lines.Add("BOR_Neutro_LosingDeposit".Translate((CondenserProps.graceTicks - unpoweredTicks).ToStringTicksToPeriod()).Resolve());
        }
        else if (!HasStorage)
        {
            lines.Add("BOR_Neutro_NoStorage".Translate().Resolve());
        }
        else if (HasDeposit && noCapacity)
        {
            lines.Add("BOR_Neutro_StorageFull".Translate().Resolve());
        }
        return string.Join("\n", lines);
    }

    public override IEnumerable<Gizmo> CompGetGizmosExtra()
    {
        foreach (Gizmo gizmo in base.CompGetGizmosExtra())
        {
            yield return gizmo;
        }
        if (!DebugSettings.ShowDevGizmos)
        {
            yield break;
        }
        yield return new Command_Action { defaultLabel = "DEV: Deposit 1M", action = () => SetDeposit(1000000) };
        if (HasDeposit)
        {
            yield return new Command_Action { defaultLabel = "DEV: Deposit 1k left", action = () => depositLeft = Mathf.Min(depositLeft, 1000) };
        }
        yield return new Command_Action { defaultLabel = "DEV: Unpowered 2499 ticks", action = () => unpoweredTicks = CondenserProps.graceTicks - 1 };
    }

    // Scanning state, never saved: the Neutro tab stamps the frame it was last drawn, the scanning pawn stamps the tick.
    // Frames rather than real seconds, so a long frame (an autosave) does not count as the tab closing.
    private const int TabOpenFrames = 3;
    private int lastTabFrame = -100;
    private int lastScanTick = -100;

    public Pawn? Scanner { get; private set; }

    public NeutroRadar? Radar { get; private set; }

    public bool TabOpen => Time.frameCount - lastTabFrame <= TabOpenFrames;

    public bool ScannerAtConsole => Scanner != null && Find.TickManager.TicksGame - lastScanTick <= 1;

    // A fresh field of hidden deposits each time the tab is opened.
    public void TabHeartbeat()
    {
        if (!TabOpen)
        {
            Radar = null;
        }
        lastTabFrame = Time.frameCount;
    }

    public void NotifyScanning(Pawn pawn)
    {
        Scanner = pawn;
        lastScanTick = Find.TickManager.TicksGame;
        float skill = ScanSkill(pawn);
        if (Radar == null)
        {
            Radar = new NeutroRadar(skill);
        }
        else
        {
            Radar.SkillLevel = skill;
        }
    }

    // The average of Intellectual and Mining, 0..20.
    public static float ScanSkill(Pawn pawn)
    {
        int intellectual = pawn.skills?.GetSkill(SkillDefOf.Intellectual)?.Level ?? 0;
        int mining = pawn.skills?.GetSkill(SkillDefOf.Mining)?.Level ?? 0;
        return (intellectual + mining) / 2f;
    }

    // Why this pawn can or cannot be sent to scan here; the Detect menu shows the reason on a greyed-out entry.
    public AcceptanceReport CanScan(Pawn pawn)
    {
        if (pawn.Downed || pawn.Drafted || pawn.InMentalState)
        {
            return "BOR_Neutro_ReasonBusy".Translate();
        }
        if (pawn.skills == null || pawn.skills.GetSkill(SkillDefOf.Intellectual).TotallyDisabled
            || pawn.skills.GetSkill(SkillDefOf.Mining).TotallyDisabled)
        {
            return "BOR_Neutro_ReasonIncapable".Translate();
        }
        int combined = pawn.skills.GetSkill(SkillDefOf.Intellectual).Level + pawn.skills.GetSkill(SkillDefOf.Mining).Level;
        if (combined < NeutroRadar.MinCombinedSkill)
        {
            return "BOR_Neutro_ReasonSkill".Translate(combined, NeutroRadar.MinCombinedSkill);
        }
        if (parent.IsForbidden(pawn))
        {
            return "BOR_Neutro_ReasonForbidden".Translate();
        }
        if (!pawn.CanReach(parent, PathEndMode.InteractionCell, Danger.Deadly))
        {
            return "BOR_Neutro_ReasonNoPath".Translate();
        }
        if (!pawn.CanReserve(parent))
        {
            return "BOR_Neutro_ReasonInUse".Translate();
        }
        return true;
    }

    // The pawn on their way to scan, or scanning, here; null if none.
    public Pawn? ActiveScanner
    {
        get
        {
            foreach (Pawn pawn in parent.Map.mapPawns.FreeColonistsSpawned)
            {
                if (pawn.CurJobDef == BOR_NeutroDefOf.BOR_NeutroScan && pawn.CurJob.targetA.Thing == parent)
                {
                    return pawn;
                }
            }
            return null;
        }
    }

    public override void PostExposeData()
    {
        base.PostExposeData();
        Scribe_Values.Look(ref depositLeft, "borDepositLeft");
        Scribe_Values.Look(ref depositSize, "borDepositSize");
        Scribe_Values.Look(ref unpoweredTicks, "borUnpoweredTicks");
        Scribe_Values.Look(ref nextPortionTick, "borNextPortionTick", -1);
    }
}

[DefOf]
public static class BOR_NeutroDefOf
{
    public static JobDef BOR_NeutroScan = null!;
    public static SoundDef BOR_NeutroPing = null!;
    public static SoundDef BOR_NeutroFound = null!;
    public static SoundDef BOR_NeutroLost = null!;

    static BOR_NeutroDefOf()
    {
        DefOfHelper.EnsureInitializedInCtor(typeof(BOR_NeutroDefOf));
    }
}

// The pipe net's per-day readout only counts PipeSystem's own deep extractors; condensers are added here.
// Patched via the assembly-wide PatchAll in SettingsWindowPatch.
[HarmonyPatch(typeof(PipeNet), nameof(PipeNet.ExtractorRawProduction), MethodType.Getter)]
public static class PipeNet_ExtractorRawProduction_Patch
{
    public static void Postfix(PipeNet __instance, ref float __result)
    {
        if (__instance.map == null)
        {
            return;
        }
        foreach (CompNeutroCondenser condenser in MapComponent_WorkBuildings.Of(__instance.map).condensers)
        {
            if (condenser.PipeNet == __instance)
            {
                __result += condenser.RawProductionPerDay;
            }
        }
    }
}
