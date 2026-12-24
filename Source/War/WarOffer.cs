using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace BeyondOurReach;

// Who is offered a place in the war, and the letter that offers it.
public static class WarOffer
{
    // The side the colony could join now. Saves that chose a path long ago qualify as soon as they meet the rest.
    public static WarSide Qualified()
    {
        WarSide path = GameComponent_OrientisPath.Instance.Path switch
        {
            ColonyPath.Dark => WarSide.Dark,
            ColonyPath.Light => WarSide.Light,
            _ => WarSide.None
        };
        // Counting pawns and quests is only worth it for a colony on a path.
        return path != WarSide.None && WarRules.Qualifies(path, path == WarSide.Dark ? Umbrals() : 0,
            GameComponent_War.Settings.darkResearch!.IsFinished, path == WarSide.Light ? KeptLightPacts() : 0,
            GameComponent_War.Settings.lightPactsNeeded) ? path : WarSide.None;
    }

    public static int Umbrals() => Orientis.ColonyPawns().Count(Umbral.IsUmbral);

    // Kept pacts stay in the quest history, so old saves count too. Should something have cleared it, what the pacts granted
    // still shows: their research, and touches of the holy.
    public static int KeptLightPacts()
    {
        int history = Find.QuestManager.QuestsListForReading.Count(q => q.root == BOR_LightPactDefOf.BOR_LightPact && q.State == QuestState.EndedSuccess);
        int granted = LightPacts.All.Count(r => r.IsFinished) + Orientis.ColonyPawns().Count(Blessings.HasTouch);
        return Mathf.Max(history, granted);
    }

    public static ChoiceLetter MakeLetter(WarSide side) => LetterMaker.MakeLetter("BOR_War_OfferLabel".Translate(),
        string.Join("\n\n", ("BOR_War_Offer_" + side).Translate(), "BOR_War_OfferWarning".Translate() + " " + "BOR_War_OfferTerms".Translate(),
            "BOR_War_OfferWait".Translate()), BOR_WarDefOf.BOR_War_Offer);
}

// Has to be answered: a right click doesn't dismiss it.
public class ChoiceLetter_WarOffer : ChoiceLetter
{
    public override bool CanDismissWithRightClick => false;

    private static bool Open => GameComponent_War.Instance.State == WarState.Offered;

    private void Accept()
    {
        Find.LetterStack.RemoveLetter(this);
        GameComponent_War.Instance.Accept();
    }

    // The offer stays open at the mirror or the bench.
    private void NotYet() => Find.LetterStack.RemoveLetter(this);

    public override void OpenLetter()
    {
        WarSide side = GameComponent_War.Instance.Side;
        if (side == WarSide.None)
        {
            base.OpenLetter();
            return;
        }
        // Read again from the history once it has been answered: nothing left to choose.
        List<(string, bool, Action?)> choices = Open
            ? new() { ("BOR_War_NotYet".Translate(), false, NotYet), ("BOR_War_Accept".Translate(), true, Accept) }
            : new() { ("Close".Translate(), false, null) };
        Find.WindowStack.Add(new Window_WarLetter(side, ("BOR_War_OfferTitle_" + side).Translate(), ("BOR_War_Offer_" + side).Translate(), choices,
            ("BOR_War_OfferWarning".Translate(), "BOR_War_OfferTerms".Translate()), "BOR_War_OfferWait".Translate()));
    }

    public override IEnumerable<DiaOption> Choices
    {
        get
        {
            yield return new DiaOption("BOR_War_Accept".Translate()) { action = Accept, resolveTree = true };
            yield return new DiaOption("BOR_War_NotYet".Translate()) { action = NotYet, resolveTree = true };
        }
    }
}

// News of the war, with a way to the war screen.
public class ChoiceLetter_War : StandardLetter
{
    public override void OpenLetter()
    {
        GameComponent_War war = GameComponent_War.Instance;
        if (war.Side == WarSide.None)
        {
            base.OpenLetter();
            return;
        }
        void Done() => Find.LetterStack.RemoveLetter(this);
        List<(string, bool, Action?)> choices = new() { ("Close".Translate(), false, Done) };
        GlobalTargetInfo target = lookTargets.TryGetPrimaryTarget();
        if (LookTargetsUtility.IsValid(lookTargets) && CameraJumper.CanJump(target))
        {
            choices.Add(("JumpToLocation".Translate(), false, () =>
            {
                CameraJumper.TryJumpAndSelect(target);
                Done();
            }));
        }
        if (Window_War.CanOpen)
        {
            choices.Add(("BOR_War_OpenScreen".Translate(), true, () =>
            {
                Done();
                Window_War.Open();
            }));
        }
        Find.WindowStack.Add(new Window_WarLetter(war.Side, Label.Resolve(), Text.Resolve(), choices));
    }

    public override IEnumerable<DiaOption> Choices
    {
        get
        {
            foreach (DiaOption option in base.Choices)
            {
                yield return option;
            }
            if (Window_War.CanOpen)
            {
                yield return new DiaOption("BOR_War_OpenScreen".Translate())
                {
                    action = () =>
                    {
                        Find.LetterStack.RemoveLetter(this);
                        Window_War.Open();
                    },
                    resolveTree = true
                };
            }
        }
    }
}

public static class WarLetters
{
    public static void Send(string labelKey, string textKey, LetterDef def, params NamedArgument[] args) => Send(labelKey, textKey, def, LookTargets.Invalid, args);

    public static void Send(string labelKey, string textKey, LetterDef def, LookTargets targets, params NamedArgument[] args) =>
        Find.LetterStack.ReceiveLetter(LetterMaker.MakeLetter(labelKey.Translate(args), textKey.Translate(args), def, targets));
}
