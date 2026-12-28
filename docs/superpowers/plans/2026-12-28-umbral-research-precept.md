# Umbral research precept Implementation Plan

> Every task by the same implementer, then one review over the whole change.

**Goal:** Followers of the Umbral ideoligion research umbral projects and nothing else, in new worlds and in existing saves.

**Architecture:** `PreceptComp_UmbralResearchOnly` extends vanilla's `PreceptComp_UnwillingToDo`, so the game refuses the job wherever it enforces `Research_None`. A postfix on `JobDriver_Research.MakeNewToils` ends a job whose project turns ordinary midway. A game component swaps the precept when a save loads.

**Tech Stack:** C# (.NET 10), Harmony, RimWorld 1.7 defs, xunit, the in-game self-test.

**Spec:** `docs/superpowers/specs/2026-12-28-umbral-research-precept-design.md`

## Global Constraints

- A project is umbral when its `requiredResearchBuilding` is `BOR_Research_Unlocker_IV`.
- The rule follows the ideoligion, not the xenotype. Dark pacts and the commune do not change.
- Only the `BOR_Umbrals` faction's own ideoligion is swapped, and never in classic mode, where every faction holds the player's.
- Nothing changes without Ideology. Texts in English and Polish. No commits unless the user asks.

## Review Focus

- The project is switched while an Umbral is at the bench: they stop at once.
- A save from before the change: swapped once, without a random research precept appearing beside it.
- Another ideoligion with `Research_None`: untouched on load.
- Colonists of other ideoligions: not stopped by the job patch.
- Ideology off: no errors about the missing precept.

### Task 1: The precept and its files

**Files:** create `Mods/Ideology/Defs/ResearchPrecepts.xml`, `Languages/Polish/DefInjected/PreceptDef/BOR_Precepts.xml`, `Source/Tests/UmbralResearchTests.cs`; modify `Mods/Ideology/Ideos/Umbrals.rid`.

- [x] Tests: the ideoligion file holds `BOR_Research_UmbralOnly` once and no `Research_None`; the def sits in issue `Research` with selection weight 0; its label, description and prohibition text have Polish.
- [x] Run `dotnet test Source/Tests/BeyondOurReach.Tests.csproj`: the new ones fail.
- [x] Write the files. Run again: all pass.

### Task 2: The rule, the switch and the swap

**Files:** create `Source/Umbral/UmbralResearch.cs`, `Source/Umbral/UmbralResearchSelfTest.cs`; modify `Source/Umbral/UmbralDefs.cs`, `Source/Ending/SkipGateSelfTest.cs` (`-borselftestonly=umbralresearch`).

**Interfaces:** `UmbralResearch.IsUmbral(ResearchProjectDef?) : bool`, `UmbralResearch.Refuses(Pawn) : bool`, `UmbralResearch.SwapOldPrecept() : bool`.

- [x] Self-test before a reload: a new world's ideoligion holds the precept; an Umbral is willing with an umbral project active and unwilling with an ordinary one; a colonist is willing with both; an Umbral at the spire stops when the project turns ordinary; a colonist at a bench does not. Then put `Research_None` back, give it to the colony's ideoligion too, and reload.
- [x] After the reload: the Umbral ideoligion is swapped, holds one research precept, and the colony's is untouched. Reload again: the same.
- [x] With Ideology off: the precept is absent, nobody refuses, no errors.
- [x] Run the self-test in both mod lists, then rebuild Release.

### Task 3: Documents

**Files:** modify `openspec/specs/umbral-rework/spec.md`, `TESTPLAN.md`, `site/content/path-of-dark.md`.

- [x] Describe the rule in each; build the site with `--strict`.
