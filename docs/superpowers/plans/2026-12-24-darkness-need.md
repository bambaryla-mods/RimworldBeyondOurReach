# Darkness need Implementation Plan

> Every task by the same implementer, then one review over the whole change.

**Goal:** A second tenebral need that worsens in mood and pain until another tenebral part goes in.

**Architecture:** `Need_Darkness` holds the only clock. It sets the severity of the `BOR_DarknessRejection` hediff (pain), and `ThoughtWorker_Darkness` reads its stage (mood). The existing bloodlust patches decide who has it and notice new parts.

**Tech Stack:** C# (.NET 10), Harmony, RimWorld 1.7 defs, xunit.

**Spec:** `docs/superpowers/specs/2026-12-24-darkness-need-design.md`

## Global Constraints

- Stages from day 15 / 30 / 45 / 60; mood -5 / -15 / -30 / -50; pain +5% / +15% / +35% / +50%.
- The need is gone at 50% crystallization (`Crystallization.ReadyForPod`), not before.
- Everything in the `BeyondOurReach` namespace. No file may share a relative path with one in another load folder.
- Texts in English and Polish. No commits unless the user asks.

## Review Focus

- A save from before the update: pawns with parts get the need at day 0 on load.
- The kill that reaches 50% crystallization: need, pain and mood all go at once.
- Need removed any other way (Orientis, Umbral, defection): the pain does not stay behind.
- A part installed at a late stage: pain and mood clear at once, not at the next need tick.
- Save and load at a late stage: the clock and stage are kept.

These need the running game, so each gets a step in `TESTPLAN.md`.

### Task 1: The stage rule

**Files:** create `Source/Tenebral/Logic/DarknessRules.cs`, `Source/Tests/DarknessTests.cs`; modify `Source/Tests/BeyondOurReach.Tests.csproj` (compile `..\Tenebral\Logic\**\*.cs`).

**Produces:** `DarknessRules.Stage(float days, IReadOnlyList<float> from): int` (0 = satisfied, then 1 to 4) and `DarknessRules.Level(float days, float fullDays): float` (1 down to 0).

- [ ] Tests: 0 and 14.9 days give 0; 15 gives 1; 30 gives 2; 45 gives 3; 60 and 500 give 4. Level is 1 at 0, 0.5 at 7.5, 0 at 15 and 90.
- [ ] See them fail, implement, see them pass.

### Task 2: Need, pain and mood

**Files:** create `Source/Tenebral/DarknessNeed.cs`, `Common/Defs/NeedDefs/DarknessNeed.xml`, `Common/Defs/HediffDefs/Hediffs_Darkness.xml`, `Common/Defs/ThoughtDefs/DarknessNeed.xml`; modify `Source/Tenebral/MurderNeed.cs`, `Mods/MedPod/Patches/MedPod.xml`, `Source/Tests/DarknessTests.cs`.

- [ ] Test: the three def files carry the values under Global Constraints, four stages each.
- [ ] `Need_Darkness : Need`: saved `ticksSincePart`; `Days`, `Stage`; `Notify_PartInstalled()`; `Advance(int ticks)`; `OnNeedRemoved` takes the hediff off.
- [ ] Patches: `ShouldHaveNeed` also refuses `BOR_Darkness` when `ReadyForPod`; hediff added, changed or removed also rechecks needs for `BOR_Crystallized`; a tenebral implant added calls `Notify_PartInstalled`.
- [ ] On load, recheck the needs of every living pawn with a tenebral part.
- [ ] Dev action "Advance darkness 15 days".
- [ ] Build without warnings, tests pass.

### Task 3: Texts and docs

**Files:** `Languages/{English,Polish}/Keyed/BOR_Darkness.xml`, Polish DefInjected for the need, hediff and thought, `TESTPLAN.md`, `site/content/tenebral-road.md`.

- [ ] Write them; build the site with `--strict`.
