# Orientis Pod Healing, Harvest Pacts, Light Pacts Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task (the user runs plans Native). Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:**
- Orientis pawns heal and regrow lost parts in the meditation pod.
- Three dark pacts raise the component harvest yield.
- Orientis colonies get pacts of the light at the blessing bench.
- With the Expeditions mod loaded, every light-pact deed can be paid by an expedition.

**Architecture:**
- **Pod healing** is a new comp on the meditation pod that holds the patient in its own container. It does not change the pod's thing class, so pods in existing saves get the comp on load.
- **Harvest pacts** copy the altar-quality chain: pact-only research with a mod extension that the harvest reads.
- **Light pacts** are a third pact type built the way Umbral pacts were. They get their own quest root and part, their own comp and communion job on the blessing bench, their own Pacts tab, and Harmony hooks that count good deeds. The cache and quality rewards are light-pact research. The touch of the holy is a pact that grants no research.
- **Expeditions compat** lives in the existing `Mods/Expeditions` load folder and its own assembly, beside the dark pact sites. The core assembly can't reference Expeditions, so it exposes one hook that the compat assembly fills in at startup.

**Tech Stack:** C# (`Source/BeyondOurReach.csproj`, builds to `Assemblies/`), Harmony, RimWorld 1.7 XML defs, Keyed strings.

**Spec:** `docs/superpowers/specs/2026-11-29-orientis-healing-harvest-pacts-light-pacts-design.md`

**Testing:** the mod has no unit test harness, so it can't follow red-green TDD. Each task is checked in two ways:
- A clean build: `dotnet build Source/BeyondOurReach.csproj -c Release` with 0 errors.
- A short in-game check in dev mode, listed in the task. Keep the debug actions this plan adds, because they're what make those checks possible.

Vanilla method names in this plan come from 1.7's Assembly-CSharp. Check each signature in a decompiler before you patch it. If one differs, patch the method that does the same job and note it in the commit.

## Global Constraints

- **Game version:** RimWorld 1.7 only, with no per-version folders.
- **Namespace and folders:** everything goes in the `BeyondOurReach` namespace. New Orientis code goes in `Source/Orientis/`, harvest code in `Source/Harvest/`.
- **Load folders:** new files in `Common/` must not share a relative path with a file in another load folder.
- **Text:** straight quotes only.
- **Translations:** every new Keyed string gets an English line and a Polish line in the matching `Languages/<lang>/Keyed/` file. The two Keyed folders are kept in sync. Polish DefInjected doesn't cover the Orientis or pact defs, so don't add any.
- **Commits:** plain messages in the repo's style ("...; rebuilt assemblies"). No AI attribution, no `Co-Authored-By`. Commit `Assemblies/BeyondOurReach.dll` with the source.
- **Save safety:** no existing class changes its thing class, saved field names or enum values. `QuestPart_DarkPact`, `QuestPart_UmbralPact` and `DarkPacts.All` keep their behavior.

**Numbers fixed by the spec:**
- **Pod:**
  - Healing runs at 5× the natural rate (natural is 8 per day, times injury healing factor).
  - Each part takes 2 days to regrow (`2 * GenDate.TicksPerDay`).
  - Healing draws 1,200 meditation power a day.
  - The golden scar takes `OrientisPathSettingsDef.scarHealthFraction` (0.25).
- **Harvest:** yield is `componentCount` (10) plus 5 per finished harvest pact, giving 15, 20, 25.
- **Cache:** each finished cache pact adds 500 capacity to every cache, giving 1,500, 2,000, 2,500.
- **Offerings quality:** good, then excellent, masterwork, legendary. The baseline stays normal.
- **Light pact:** lasts 15 days, and one runs at a time, separate from dark pacts.
- **Expeditions:** a successful expedition pays everything a light pact still owes, and a partial success pays half, rounded up. The compat only loads with `bambaryla.expeditions`, and the core must work without it.
- **Deeds:** tend 5 different enemy pawns; release 2 prisoners; gift 1,500 silver of market value; tame 5 animals; 2 installs on outsiders; 10 burials; 1,000 silver of food and medicine to an ally within 25 tiles; free 1 named slave.

## Review Focus

These are cases the spec implies that the build checks don't obviously cover:

- **An old save with meditation pods already built.** The pods must gain healing on load, because the comp comes from the def and isn't saved with the thing class. Covered: Task 1 uses a comp, not a new thing class, and check step 6 loads a save made before this branch.
- **A pod destroyed, deconstructed or minified with a patient inside.** The patient must come out alive on the map. Covered: Task 1 ejects in `PostDeSpawn`, and check step 6 deconstructs the pod with a patient inside.
- **An Orientis pawn auto-meditating in the pod when the player orders a patient in.** The order must win: the meditator stands up and the patient goes in. Covered: Task 2 `Order` ends the meditation job, check step 5.
- **A light pact whose pact maker or touch part is lost, or whose slave dies or leaves.** It must end quietly: no beam and no reward. Covered: Task 5 quiet-end checks in `QuestPartTick`, and Task 6 check step 5.
- **A light pact failing after the blessing bench is gone.** The beam must still empty the caches, on every home map. Covered: Task 5 `LightPacts.Punish` fallback, check step 6.
- **A pact maker or named slave away on an expedition.** They're alive and still the colony's, so the pact must not end quietly. Covered: Task 5 reads the pawn's state, never its map, and Task 8 check step 4 sends the pact maker out with a squad.
- **A squad that comes home after its light pact ended.** It must pay nothing, and must never pay a different pact made while it was away. Covered: Task 8 `OutcomeEffect_LightPactProgress` checks the objective, check step 4.

---

### Task 1: Orientis pod holds and heals a patient

**Files:**
- Create: `Source/Orientis/OrientisPodHealing.cs`
- Modify: `Source/Orientis/Orientis.cs:99-120` (make `MaxHealth` and `AddScar` public)
- Modify: `Common/Defs/ThingDefs_Buildings/orientis/Buildings_Orientis.xml:24-68` (add the comp to `BOR_Orientis_MeditationPod`, extend its description)
- Modify: `Common/Defs/JobDefs/Orientis.xml` (add `BOR_EnterOrientisPod`)
- Modify: `Source/Orientis/Orientis.cs` (`BOR_OrientisDefOf`: add `JobDef BOR_EnterOrientisPod`)
- Modify: `Languages/English/Keyed/BOR_Orientis.xml`, `Languages/Polish/Keyed/BOR_Orientis.xml`

**Interfaces:**
- Produces:
  - `CompProperties_OrientisPodHealing`, with `float powerPerDay = 1200f`, `float healingMultiplier = 5f`, `int regrowTicks = 120000`.
  - `CompOrientisPodHealing : ThingComp, IThingHolder`, with these members:
    - `Pawn? Patient`
    - `AcceptanceReport CanAccept(Pawn pawn)`
    - `bool TryAccept(Pawn pawn)`
    - `void Eject()`
    - `BodyPartRecord? Regrowing`
    - `float RegrowFraction`
    - `static IEnumerable<BodyPartRecord> MissingParts(Pawn pawn)`, largest first
    - `static bool NeedsHealing(Pawn pawn)`
  - `JobDriver_EnterOrientisPod`, where target A is the pod.
  - `Orientis.AddScar(Pawn, BodyPartRecord)` and `Orientis.MaxHealth(BodyPartRecord, Pawn)`, now public.

- [ ] **Step 1: Comp properties and def.** Add the comp to the pod def with `<powerPerDay>1200</powerPerDay>`. Add one sentence to the description: "An Orientis pawn can also be laid in it to heal: wounds close five times faster and lost parts grow back golden-scarred, at a heavy cost in meditation power."

- [ ] **Step 2: Container.** `CompOrientisPodHealing` owns a `ThingOwner<Pawn>` and implements `IThingHolder`, with `ParentHolder => parent`. Save it with `Scribe_Deep`, plus `regrowPart` (`Scribe_BodyParts`) and `regrowTicksDone`.
  - `CanAccept` refuses in these cases:
    - the pawn is not humanlike, or `!Orientis.IsOrientis(pawn)`: `BOR_OrientisPodOrientisOnly`;
    - the pod already has a patient: `BOR_OrientisPodOccupied`;
    - `MapComponent_MeditationPower.Of(map).Stored <= 0`: `BOR_OrientisPodNoPower`;
    - `!NeedsHealing(pawn)`: `BOR_OrientisPodNothingToHeal`.
  - `TryAccept` despawns the pawn into the container. If the container refuses it, respawn the pawn at the interaction cell, the same guard as `Building_TenebralCasket.TryAcceptThing`.
  - `Eject` drops the contents at `parent.InteractionCell` and clears `regrowPart` and `regrowTicksDone`.
  - `PostDeSpawn(map, mode)` drops the contents at `parent.Position` on `map` before calling base. That covers destruction, deconstruction and minifying.

- [ ] **Step 3: Healing tick.** `CompTick` runs every 60 ticks while there's a patient. Each run does the following, in order:
  1. Draw `powerPerDay * 60 / GenDate.TicksPerDay`. If the draw fails, `Eject()` and send `BOR_OrientisPodPowerOut` (negative message) naming the pawn.
  2. Heal the injuries the way `Building_TenebralPod.Heal` does: tend the untended ones, and heal each by `8 * healingMultiplier * InjuryHealingFactor * 60 / TicksPerDay`.
  3. Advance regrowth by 60 ticks. If `regrowPart` is null or no longer missing, pick it again: `MissingParts(pawn).FirstOrDefault()` and reset the counter. When the counter reaches `regrowTicks`, call `pawn.health.RestorePart(part)`, then `Orientis.AddScar(pawn, part)`, then send `BOR_OrientisPodRegrown` (positive message, pawn and part label). Then clear the part.
  4. If `!NeedsHealing(pawn)`, `Eject()` and send `BOR_OrientisPodDone`.
  - `MissingParts` = `hediffSet.GetMissingPartsCommonAncestors()` parts, ordered by `Orientis.MaxHealth` descending. `NeedsHealing` = any injury that `CanHealNaturally() || Bleeding`, or any `MissingParts`.

- [ ] **Step 4: Getting in by hand.** Add the `BOR_EnterOrientisPod` JobDef ("entering TargetA.", not casually interruptible). The driver reserves the pod, goes to its interaction cell, waits 60 ticks, then calls `TryAccept(pawn)`. It fails if `CanAccept(pawn)` turns false. Add `CompFloatMenuOptions(selPawn)` on the comp: either `BOR_OrientisPodHealOption`, which makes the job, or the disabled `CanAccept` reason.

- [ ] **Step 5: Inspect and dev tools.**
  - With a patient, `CompInspectStringExtra` reads `BOR_OrientisPodPatient` (name and draw per day). While regrowing it adds `BOR_OrientisPodRegrowing` (part label and `RegrowFraction` as a percent).
  - In god mode, add the gizmo `DEV: finish regrowing part`, which sets the counter to `regrowTicks`.
  - Add strings for every key in Steps 2–5 in both languages.

- [ ] **Step 6: Build and check.** Build: 0 errors. Then in-game:
  - Make a pawn Orientis (dev action "Make Orientis"), injure them and take off a hand and an arm (dev "Damage" / "Remove body part").
  - Fill a cache. Right-click the pod with the pawn and choose heal. The pawn goes in and isn't drawn.
  - Injuries heal and the power bar drops. The arm regrows first; use the dev gizmo on it. A golden scar appears on the restored arm. The pawn comes out when done.
  - Empty the caches while the pawn is inside: they come out with the power message.
  - Deconstruct the pod with a patient inside: the patient lands on the map.
  - Load a save made before this branch that has a pod built: healing works on it.

- [ ] **Step 7: Commit.**
```bash
git add Source/Orientis Common/Defs/ThingDefs_Buildings/orientis/Buildings_Orientis.xml Common/Defs/JobDefs/Orientis.xml Languages Assemblies/BeyondOurReach.dll
git commit -m "Orientis meditation pod heals Orientis pawns: wounds heal five times faster and lost parts regrow golden-scarred, two days each, for 1200 meditation power a day; rebuilt assemblies"
```

### Task 2: Ordering and carrying patients, and meditation giving way

**Files:**
- Create: `Source/Orientis/OrientisPodWindow.cs`
- Modify: `Source/Orientis/OrientisPodHealing.cs`
- Modify: `Source/Orientis/MeditationPower.cs:219-247` (`WorkGiver_OrientisMeditate`)
- Modify: `Common/Defs/JobDefs/Orientis.xml` (add `BOR_CarryToOrientisPod`)
- Modify: `Source/Orientis/Orientis.cs` (`BOR_OrientisDefOf.BOR_CarryToOrientisPod`)
- Modify: both `BOR_Orientis.xml` Keyed files

**Interfaces:**
- Consumes: `CompOrientisPodHealing.CanAccept`, `TryAccept`, `Patient`, `Eject` (Task 1).
- Produces:
  - `string? CompOrientisPodHealing.Order(Pawn patient)`, which returns null when the order is placed, or the reason it was refused.
  - `bool CompOrientisPodHealing.Expecting`, true when a player pawn's current or queued job enters or carries someone to this pod.
  - `JobDriver_CarryToOrientisPod`, where A is the patient and B is the pod.
  - `Window_OrientisPod : BorWindow`, using the Orientis scheme.

- [ ] **Step 1: Carry job.** Add the `BOR_CarryToOrientisPod` JobDef ("carrying TargetA to TargetB."). The driver reserves the patient and the pod, picks the patient up, carries them to B's interaction cell, and calls `TryAccept`. Model it on vanilla `JobDriver_CarryToCryptosleepCasket`.

- [ ] **Step 2: `Order`.** Copy the walker and carrier choice from `Building_TenebralPod.Order` (`Source/Tenebral/TenebralPods.cs:168-215`), using these jobs:
  - A walker gets `BOR_EnterOrientisPod`.
  - A downed or non-walking pawn, or a prisoner, gets the nearest capable free colonist with `BOR_CarryToOrientisPod`.
  - Before the reservation check, end the current job of any pawn whose `CurJob` is `BOR_OrientisMeditate` targeting this pod, with `JobCondition.InterruptForced`.
  - The refusal strings are the existing `BOR_PodNobodyToCarry` and `BOR_PodOrderRefused`.

- [ ] **Step 3: Meditation gives way.** In `WorkGiver_OrientisMeditate.JobOnThing`, return null when the spot has a `CompOrientisPodHealing` with `Patient != null || Expecting`.

- [ ] **Step 4: Window and gizmos.**
  - `Window_OrientisPod` lists the player's spawned Orientis pawns: colonists, slaves and prisoners. Each row shows the name, injury count, missing-part count with an estimate of `parts * 2` days, and a Heal button. The button is greyed with the `CanAccept` reason, and pressing it calls `Order`. A reason `Order` returns becomes a reject-input message.
  - The comp's gizmos are a `BOR_OrientisPodHealGizmo` command that opens the window (disabled while there's a patient), and a `BOR_OrientisPodEject` command while there's a patient.
  - Add strings for both languages.

- [ ] **Step 5: Build and check.** Build: 0 errors. Then in-game:
  - Down an Orientis pawn. Open the window from the gizmo and press Heal: a colonist carries them in.
  - Let another Orientis pawn auto-meditate in the pod, then order a patient: the meditator stands up and the patient goes in.
  - While the pod holds a patient, no one starts meditating there and the shield is down.
  - Eject works.
  - With no free colonist to carry, the window shows the refusal message.

- [ ] **Step 6: Commit.**
```bash
git add Source/Orientis Common/Defs/JobDefs/Orientis.xml Languages Assemblies/BeyondOurReach.dll
git commit -m "Orientis pod healing is ordered from a window; downed pawns are carried in and meditators make way; rebuilt assemblies"
```

### Task 3: Harvest pacts

**Files:**
- Modify: `Source/Harvest/CompComponentHarvest.cs` (yield, gizmo description)
- Modify: `Source/Harvest/HarvestComponents.cs:180`
- Modify: `Common/Defs/ResearchDefs/ResearchProjectDefs.xml` (three projects after the altar-quality block; the `BOR_Research_Gate_IV` comment at line 946)

**Interfaces:**
- Produces:
  - `DefModExtension_HarvestYield`, with `int bonus = 5`.
  - `int CompComponentHarvest.Yield`, equal to `Props.componentCount` plus the `bonus` of each finished research that carries the extension. Keep the list of those researches in a static, built once.

- [ ] **Step 1: Research.** Add `BOR_Research_HarvestYield_I`, `_II` and `_III`. Each uses `ParentName="BOR_Research_Base_III_Pact"` and `techLevel` Archotech, and carries `<li Class="BeyondOurReach.DefModExtension_HarvestYield"><bonus>5</bonus></li>`.
  - Prerequisites: `BOR_Research_Analyzer_III`, then each one needs the one before.
  - Labels: "harvest yield I/II/III".
  - Descriptions name the new count: "...butchers every body into 15 crystalline joints instead of 10." Then 20 instead of 15, and 25 instead of 20.
  - Put them at `researchViewX` 16, 17 and 18, with `researchViewY` 5.00. Check in the research tab that nothing overlaps; if something does, move them down by 0.3 steps.
  - Add a block comment in the altar-quality style. In the `Gate_IV` comment, add the harvest pacts to "optional".

- [ ] **Step 2: Yield.** `HarvestComponents.cs:180` uses `comp?.Yield ?? 10`. The harvest gizmo's `BOR_Harvest_Desc` gets `Yield` in place of `Props.componentCount`.

- [ ] **Step 3: Build and check.** Build: 0 errors. Then in-game:
  - The three projects show in the mirror's Pacts tab and in the research tree.
  - Finish them one at a time with dev "Finish research". Each step updates the harvest button's description to 15, 20, 25, and a harvest gives that many Component III.
  - The umbral gate doesn't list them.

- [ ] **Step 4: Commit.**
```bash
git add Source/Harvest Common/Defs/ResearchDefs/ResearchProjectDefs.xml Assemblies/BeyondOurReach.dll
git commit -m "Three harvest yield pacts at the dark mirror raise component harvest from 10 to 15, 20 and 25; rebuilt assemblies"
```

### Task 4: Light-pact research and its rewards

**Files:**
- Create: `Source/Orientis/LightPact.cs`
- Create: `Common/Defs/ResearchDefs/LightPacts.xml`
- Modify: `Source/Orientis/MeditationPower.cs:84-148` (cache capacity)
- Modify: `Source/Orientis/OfferingsBench.cs:89` (quality)
- Modify: `Source/Buildings/ResearchBenchSubstitutes.cs:111-128` (bench requirement)

**Interfaces:**
- Produces:
  - `DefModExtension_LightPact`, with `float cacheBonus` and `QualityCategory offeringQuality = QualityCategory.Normal`.
  - `static class LightPacts`, with these members:
    - `List<ResearchProjectDef> All`, in DefDatabase order, for projects with the extension;
    - `float CacheBonus`, the sum over finished projects;
    - `QualityCategory OfferingQuality`, the highest over finished projects, with Normal as the floor;
    - `IEnumerable<Thing> BenchesOn(Map map)`, the player's blessing benches.
  - `float CompMeditationCache.Capacity`, equal to `Props.capacity + LightPacts.CacheBonus`.

- [ ] **Step 1: Research file.**
  - Add an abstract `BOR_Research_Base_LightPact` with `ParentName="BOR_Research_Base_II"`, `baseCost` 1E+15, and only `DefModExtension_InfiniteCostDisplay` in its modExtensions. Don't put the light extension on the parent: a child's extension would be appended after it, and `GetModExtension` would return the parent's empty one.
  - Children: `BOR_Research_LightCache_I`, `_II` and `_III`, each with `<cacheBonus>500</cacheBonus>`, in a chain.
  - `BOR_Research_LightQuality_Good`, `_Excellent`, `_Masterwork` and `_Legendary`, each with `<offeringQuality>`, in a chain.
  - Labels: "cache capacity I/II/III" and "offering quality: good/…". The descriptions say what the light grants and the new number or quality. For example: "The light widens every meditation cache. Each holds 1,500 instead of 1,000."
  - Place them in two new rows under the lowest current row (Y 9.10): caches at Y 9.80 and quality at Y 10.50, starting at X 9. Check in the tab that nothing overlaps.

- [ ] **Step 2: Rewards.**
  - Swap every read of `Props.capacity` in `CompMeditationCache` (`Full`, `Add`, the DEV Fill gizmo) and in `MapComponent_MeditationPower.Capacity` for `Capacity`.
  - In `CompOfferingsBench.Finish`, set `LightPacts.OfferingQuality`.
  - Extend `ResearchProjectDef_PlayerHasBench_Patch`: a project with `DefModExtension_LightPact` counts as having its bench while `LightPacts.BenchesOn(map)` finds one on any map.

- [ ] **Step 3: Build and check.** Build: 0 errors. Then in-game:
  - With a blessing bench built, the seven projects show in the tree with an infinite cost and no unmet-bench warning.
  - Finish the cache projects with dev: the meditation gizmo reads 1,500, then 2,000, then 2,500 per cache, and caches fill to the new size.
  - Finish quality Good and Excellent: the offerings bench's next weapon is excellent.
  - The dark mirror's Pacts tab doesn't list any light project.

- [ ] **Step 4: Commit.**
```bash
git add Source/Orientis Source/Buildings/ResearchBenchSubstitutes.cs Common/Defs/ResearchDefs/LightPacts.xml Assemblies/BeyondOurReach.dll
git commit -m "Light pact research: three cache capacity steps to 2500 and four offering quality steps to legendary; rebuilt assemblies"
```

### Task 5: Light pact quest, communion and failure beam

**Files:**
- Create: `Source/Orientis/LightPactQuest.cs`
- Modify: `Source/Orientis/LightPact.cs`
- Create: `Common/Defs/QuestScriptDefs/LightPact.xml`
- Modify: `Common/Defs/JobDefs/Orientis.xml` (add `BOR_LightPactCommune`), `Common/Defs/ThingDefs_Buildings/orientis/Buildings_Orientis.xml` (add `CompProperties_LightPact` to `BOR_Orientis_BlessingBench`)
- Create: `Common/Defs/ReservationLayerDefs/LightPact.xml`. First check how `BOR_DarkMirrorCommune` is defined (`grep -rn BOR_DarkMirrorCommune Common`) and copy it.
- Modify: both `BOR_Orientis.xml` Keyed files (or a new `BOR_LightPacts.xml` pair, if `BOR_Orientis.xml` grows past the size of `BOR_DarkPacts.xml`)

**Interfaces:**
- Consumes: `LightPacts.All`, `LightPacts.BenchesOn` (Task 4).
- Produces:
  - `enum LightPactObjective { TendEnemies, ReleasePrisoners, GiftFaction, TameAnimals, HealOutsiders, BuryDead, AidAlly, FreeSlave }`. Append-only, because it's saved.
  - `QuestNode_Root_LightPact`. Its tunables are fields, set in XML: `enemies 5`, `prisoners 2`, `giftValue 1500`, `animals 5`, `installs 2`, `burials 10`, `aidValue 1000`, `durationDays 15`, `maxSettlementDistance 25`.
  - `QuestPart_LightPact : QuestPartActivable`, with these members:
    - fields `research`, `touchPart` (`BodyPartRecord?`), `pactMaker`, `bench`, `objective`, `goal`, `progress`, `target` (the slave), `settlement`, `tended` (a `List<int>` of pawn ids);
    - `void Count(int n = 1)`, `void Succeed()`, `void Fail(string reason)`, `void EndQuietly(string reason)`;
    - `int TicksLeft`, `string StatusLine`;
    - `int Remaining` (what is still owed, 0 when not enabled) and `void AddProgress(int n)` (adds to the count and succeeds at the goal, only while enabled), the same pair `QuestPart_DarkPact` has for expeditions.
  - `LightPacts.Active` (`QuestPart_LightPact?`) and `LightPacts.Punish(Thing? bench)`.
  - `static Func<LightPactObjective, string?>? LightPacts.ExpeditionSite`. Null in the core. Task 8 sets it. It returns the label of an expedition site that can pay that deed right now, or null.
  - `CompLightPact`, with these members:
    - `string? BlockReason(ResearchProjectDef?)`, where null means the touch pact;
    - `string? PawnBlockReason(Pawn)`;
    - `void Order(Pawn pawn, ResearchProjectDef? research, BodyPartRecord? touchPart)`;
    - `void StartPact(Pawn pawn)`.
    - Saved pending fields: `pendingPawn`, `pendingResearch`, `pendingTouchPart`.
  - `JobDriver_LightPactCommune`, where A is the bench.

- [ ] **Step 1: Quest script.** Write `BOR_LightPact` in the style of `Common/Defs/QuestScriptDefs/DarkPact.xml`: `autoAccept`, letter def `PositiveEvent`, and the root with the numbers above.

- [ ] **Step 2: Root.** Model `RunInt` on `QuestNode_Root_DarkPact.RunInt`. It reads `research` or `touchPart` from the slate, along with `pawn` and `bench`, and builds a pool from the guards:
  - Always in the pool: tend enemies, tame animals, heal outsiders, bury the dead.
  - Release prisoners: if any home map has `PrisonersOfColonySpawned`.
  - Gift to a faction: if a visible, non-player, non-defeated humanlike faction is not hostile.
  - Aid an ally: if a non-hostile settlement is within `maxSettlementDistance` of a home map. Pick it the same way as `QuestNode_Root_DarkPact.PickSettlement`.
  - Free a slave: if `ModsConfig.IdeologyActive` and a slave of the colony is spawned on a home map. Pick one at random as `target`.
  - **Past the guard.** Release prisoners and free a slave also enter the pool when `LightPacts.ExpeditionSite?.Invoke(objective) != null`. A free-slave pact rolled that way with no slave at home has a null `target`, and its text is the generic `BOR_LightPact_Obj_FreeSlaveAny`.
  - **Expedition hint.** After the roll, if `ExpeditionSite` answers for the rolled objective, append `BOR_LightPact_ExpeditionHint` (with the site label) to the quest description, which is also the letter text.
  - Set the goal and the objective text. Name the quest `BOR_LightPact_QuestName`, using the research label or the touch label `BOR_LightPact_Touch`. The description gives the pawn, the reward, the objective and the duration.

- [ ] **Step 3: Quest part.** Copy the lifecycle from `QuestPart_DarkPact`: `TicksLeft`, `ExpiryInfoPart`, `DescriptionPart`, `QuestLookTargets`, `Cleanup`, `ExposeData`. Then add:
  - **`QuestPartTick`.** When time runs out, `Fail(BOR_LightPact_Reason_Expired)`. Then, on the long-tick interval, end quietly in these cases:
    - a touch pact whose `pactMaker` is dead, destroyed or no longer of the player's faction, whose `touchPart` is missing, or whose `pactMaker` already has the touch (`Blessings.HasTouch`, for example from an expedition);
    - a free-slave pact with a non-null `target` that is dead, destroyed, or no longer a slave of the colony without having been emancipated, but only when `LightPacts.ExpeditionSite?.Invoke(FreeSlave)` is null. If an expedition can still pay, the pact carries on.
    - These checks read the pawn's state and never whether it stands on a colony map: a pawn away on an expedition or in a caravan is not gone.
  - **`Succeed`.** Finish `research`, or add `Blessings.Touch` to `pactMaker` on `touchPart`. Send letter `BOR_LightPact_SuccessText`, then end the quest as a success.
  - **`Fail`.** Call `LightPacts.Punish(bench)`, send letter `BOR_LightPact_FailedText` (reward and reason) as a negative event, then end the quest as a fail.
  - **`EndQuietly`.** Send a neutral letter `BOR_LightPact_EndedText`, then end the quest with `QuestEndOutcome.Unknown`. No beam, no reward.

- [ ] **Step 4: Punish.** `LightPacts.Punish(Thing? bench)` picks the bench's map if the bench is spawned, and otherwise every home map. For each cache on those maps, add `new WeatherEvent_GoldenBeam(map, cache.parent.Position)` to `map.weatherManager.eventHandler` and empty the cache. Add `CompMeditationCache.Empty()`, which sets stored to 0. Nothing takes damage.

- [ ] **Step 5: Comp and communion.**
  - **`CompLightPact` block reasons.**
    - For a project: unfinished prerequisites.
    - For both projects and the touch pact: another light pact active (`BOR_LightPact_Active`; one light pact at a time, the touch included), or a pawn already communing at a bench (`BOR_LightPact_Communing`).
    - `PawnBlockReason`: not Orientis, downed, or no path. For the touch pact, also: already touched (`BOR_LightPact_AlreadyTouched`).
  - **`Order`.** Stores the pending fields and gives the pawn `BOR_LightPactCommune` (not casually interruptible). The driver copies `JobDriver_DarkMirrorPact`: 600 ticks, a progress bar, reserved on the new reservation layer so blessings aren't blocked, and failing when `BlockReason` turns non-null. Where the dark driver flashes a dark pulse, flash `FleckDefOf.LightningGlow` tinted gold, the color `HediffComp_ShieldExposure` uses.
  - **`StartPact`.** Generates the quest with the slate `research` / `touchPart` / `pawn` / `bench`, sends the quest-available letter, and clears the pending fields.
  - **Dev gizmos** (god mode only, on the bench):
    - `DEV: make light pact`: a float menu of the projects and "touch" (touch uses the first Orientis pawn and their first blessable part). It calls `Order` with the first free Orientis pawn. Task 7 replaces it with the tab, and Task 6's per-objective starters sit beside it.
    - `DEV: complete light pact`, `DEV: fail light pact`, `DEV: 100 ticks left`.

- [ ] **Step 6: Build and check.** Build: 0 errors. Start pacts from a dev float menu on the bench that lists the projects and "touch", then:
  - The quest shows in the quest tab with the deed and 15 days.
  - Dev complete on a cache pact raises the capacity. Dev complete on a touch pact touches the chosen part.
  - Dev fail: gold beams strike every cache on the map, the caches empty, and the letter names the reason.
  - Destroy the bench, then fail a pact: the caches on every home map are struck.
  - Kill the pact maker during a touch pact: the pact ends quietly, with no beam.

- [ ] **Step 7: Commit.**
```bash
git add Source/Orientis Common/Defs Languages Assemblies/BeyondOurReach.dll
git commit -m "Pacts of the light at the blessing bench: communion, a fifteen-day good deed, research or the touch of the holy as reward, and a golden beam that empties the caches when a pact fails; rebuilt assemblies"
```

### Task 6: Counting good deeds

**Files:**
- Modify: `Source/Orientis/LightPactQuest.cs` (Harmony patch classes at the end, patched through the existing assembly-wide `PatchAll`)

**Interfaces:**
- Consumes: `LightPacts.Active`, `QuestPart_LightPact.Count`, `Succeed`, `objective`, `tended`, `target`, `settlement` (Task 5).

- [ ] **Step 1: Hooks.** Each one only acts while `LightPacts.Active` has the matching objective, and counts only colony actors:

| Objective | Patch | Counts when |
|---|---|---|
| TendEnemies | `TendUtility.DoTend` postfix | the doctor is a player pawn, `patient.Faction?.HostileTo(Faction.OfPlayer) == true`, and the patient's id isn't in `tended` yet. Add it, then `Count()`. |
| ReleasePrisoners | `GenGuest.PrisonerRelease` postfix | always, while active. |
| GiftFaction | `FactionGiftUtility.GiveGift`, both the tradeables and the transporter overloads, postfix | `Count(n)`, where n is the summed market value of what was given. |
| TameAnimals | `InteractionWorker_RecruitAttempt.DoRecruit` prefix and postfix | the recruitee is an animal with no faction before, and the player's faction after. |
| HealOutsiders | `ApplyOnPawn` prefix and postfix on `Recipe_InstallArtificialBodyPart`, `Recipe_InstallNaturalBodyPart` and `Recipe_InstallImplant` | the billDoer is a player pawn, the patient isn't a colonist or a slave of the colony, and the recipe's `addsHediff` is on the part afterwards but wasn't before (so a botched surgery doesn't count). |
| BuryDead | `Building_Grave.Notify_CorpseBuried` postfix | the buried corpse's inner pawn is humanlike. |
| AidAlly | the tradeables `GiveGift` overload | `TradeSession.trader` is the pact's `settlement`. `Count(n)`, where n is the market value of the food (`IsNutritionGivingIngestible`) and medicine (`IsMedicine`) in the gift. |
| FreeSlave | `GenGuest.EmancipateSlave` postfix | the slave is `target`, or `target` is null (a pact rolled past its guard, see Task 5 Step 2) and the slave was the colony's. Count it, and the pact then succeeds. |

  - Value-counted objectives (gift, aid) keep `goal` as a silver value and show it in `StatusLine` as "x / y silver".

- [ ] **Step 2: Build and check.** Build: 0 errors. Force each objective with a debug action `DEV: start light pact (objective)` (one per enum value, on the bench), then do the deed:
  - Tend a captured raider: the count goes up. Tending them again doesn't add to it.
  - Release a prisoner.
  - Gift silver from the comms console.
  - Tame an animal.
  - Install a bionic on a prisoner. A botched surgery must not count.
  - Bury a corpse.
  - Send a caravan with meals to the chosen settlement and gift them.
  - Emancipate the named slave. Then kill a different slave during a second free-slave pact: no change. Then kill the named one: the pact ends quietly.

- [ ] **Step 3: Commit.**
```bash
git add Source/Orientis/LightPactQuest.cs Assemblies/BeyondOurReach.dll
git commit -m "Light pact deeds are counted: tending enemies, releasing prisoners, gifts, taming, installs on outsiders, burials, aid to an ally and freeing a slave; rebuilt assemblies"
```

### Task 7: Blessing bench Pacts tab

**Files:**
- Create: `Source/Orientis/ITab_LightPacts.cs`
- Modify: `Common/Defs/ThingDefs_Buildings/orientis/Buildings_Orientis.xml` (add `<inspectorTabs><li>BeyondOurReach.ITab_LightPacts</li></inspectorTabs>` to the bench)
- Modify: `Source/Orientis/LightPact.cs` (remove the `DEV: make light pact` gizmo from Task 5 Step 5, which the tab replaces; keep the other dev gizmos)
- Modify: both `BOR_Orientis.xml` Keyed files

**Interfaces:**
- Consumes: `CompLightPact.BlockReason`, `PawnBlockReason`, `Order`; `LightPacts.Active`, `LightPacts.All`; `QuestPart_LightPact.StatusLine`, `TicksLeft`; `Blessings.Blessable`, `Blessings.BenchParts`, `Blessings.HasTouch`.

- [ ] **Step 1: Tab.** `ITab_LightPacts : BorTab` with the Orientis UI scheme and label `BOR_TabLightPacts`, laid out like `ITab_DarkPacts`:
  - **The pact under way.** Its reward, `StatusLine`, the time left, and an Abandon button. Abandon asks for confirmation, then calls `Fail(BOR_LightPact_Reason_Abandoned)`.
  - **The touch row.** It's always listed. Its button opens a menu of Orientis pawns, with disabled entries carrying `PawnBlockReason`. Picking a pawn opens a menu of that pawn's `Blessings.Blessable(pawn, Blessings.BenchParts)`, then a confirmation (`BOR_LightPact_Confirm`), then `Order`.
  - **The research rows.** Ready ones first, each with an icon, label, description tooltip and its block reason. The button opens the pawn menu, then the confirmation, then `Order`.
  - Rebuild the rows twice a second in real time, as `ITab_DarkPacts` does.

- [ ] **Step 2: Build and check.** Build: 0 errors. Then in-game:
  - The tab shows only on a player-owned blessing bench.
  - With no Orientis pawn, every button explains why it can't be used.
  - Make a touch pact: while it runs, every other row, the touch included, is blocked with `BOR_LightPact_Active`. A dark pact at the mirror can still start.
  - Abandon fires the beam.
  - Check the tab with 0, 1 and 7 ready rows: there's always a row, and the list scrolls when long.

- [ ] **Step 3: Commit.**
```bash
git add Source/Orientis Common/Defs/ThingDefs_Buildings/orientis/Buildings_Orientis.xml Languages Assemblies/BeyondOurReach.dll
git commit -m "Blessing bench Pacts tab: the light pact under way, the touch of the holy and the light research; rebuilt assemblies"
```

### Task 8: Expedition sites that pay light pacts

**Files:**
- Modify: `Mods/Expeditions/Source/Gates.cs` (add `SiteGate_LightPactObjective`)
- Modify: `Mods/Expeditions/Source/Effects.cs` (add `OutcomeEffect_LightPactProgress`, `SettlementLinkWorker_LightPact`)
- Create: `Mods/Expeditions/Source/LightPactSites.cs` (the hook)
- Modify: `Mods/Expeditions/Defs/BOR_ExpeditionSites.xml` (eight sites, after the dark pact block)
- Modify: `Mods/Expeditions/Languages/English/Keyed/BOR_Expeditions.xml`, `Mods/Expeditions/Languages/Polish/Keyed/BOR_Expeditions.xml`, `Mods/Expeditions/Languages/Polish/DefInjected/Expeditions.ExpeditionSiteDef/BOR_ExpeditionSites.xml`
- Modify: `Languages/English/Keyed/BOR_Orientis.xml` and its Polish twin (`BOR_LightPact_ExpeditionHint`, `BOR_LightPact_Obj_FreeSlaveAny`, if Task 5 did not add them)

**Interfaces:**
- Consumes: `LightPacts.Active`, `LightPacts.ExpeditionSite`, `LightPactObjective`, `QuestPart_LightPact.objective`, `settlement`, `TicksLeft`, `Remaining`, `AddProgress` (Task 5).
- Produces: nothing the core uses beyond filling `LightPacts.ExpeditionSite`.

Build this assembly with `dotnet build Mods/Expeditions/Source/BORExpeditions.csproj -c Release`. It references `Assemblies/BeyondOurReach.dll`, so build the core first.

- [ ] **Step 1: Gate, payment, settlement link.** Copy the three dark classes and point them at the light pact:
  - `SiteGate_LightPactObjective` with `List<LightPactObjective> objectives`: open while `LightPacts.Active` has one of them; `DeadlineTick` is now plus `TicksLeft`; the same config error when the list is empty.
  - `OutcomeEffect_LightPactProgress` with `objectives`: on Success pay `Remaining`, on Partial pay `(Remaining + 1) / 2`, through `AddProgress`. If no light pact is active or its objective isn't listed, add the report line `BOR_Exp_LightPactGone` and pay nothing. A paid pact adds `BOR_Exp_LightPactPaid`.
  - `SettlementLinkWorker_LightPact`: `CanOffer` and `StillWanted` match only the settlement of an active `AidAlly` pact.

- [ ] **Step 2: The hook.** `LightPactSites` is a `[StaticConstructorOnStartup]` class that sets `LightPacts.ExpeditionSite`. For an objective it finds the `ExpeditionSiteDef` whose gates hold a `SiteGate_LightPactObjective` listing it (build that map once), then:
  - if the site has a `settlementLink`, return its label (the pact's own guard already proved a settlement is in reach);
  - otherwise return its label only if `OfferGenerator.TryMake(site, home.Tile, null)` returns an offer for `Find.AnyPlayerHomeMap`, and null if there's no home map or no offer.
  - Read `OfferGenerator.TryMake` in the Expeditions source first (`../Expeditions/Source/World/OfferGenerator.cs`) and confirm a discarded result leaves no state behind. If it does leave state, use the checks it runs (a tile in range, `needsFaction`) directly.

- [ ] **Step 3: Sites.** Add eight `Expeditions.ExpeditionSiteDef`s. All have `<immediate>true</immediate>`, `<findChanceBase>1</findChanceBase>`, `<color>(1, 0.8, 0.25)</color>`, a `SiteGate_LightPactObjective` gate, and an `OutcomeEffect_LightPactProgress` for the same objective. Copy `daysOnSite`, `squadSize`, risk parent and requirement numbers from the model named in each row:

| defName | label | Objective | Needs | Challenges (weight) | Supplies | Model |
|---|---|---|---|---|---|---|
| `BOR_Exp_LightMercy` | pact: mercy | TendEnemies | `needsFaction` Hostile | Exp_Endure 1.5, Exp_Stealth 1 | medicine 5 | the alms site in `Expeditions_Sites_Ideology.xml` |
| `BOR_Exp_LightLaborCamp` | pact: free the labor camp | ReleasePrisoners | Hostile | Exp_Fight 1.5, Exp_Stealth 1.5 | none | `Exp_HoldingCamp`, without `rescueOnly` |
| `BOR_Exp_LightLabor` | pact: labor for a neighbor | GiftFaction | Friendly | Exp_Haul 1, Exp_Build 1, Exp_Farm 1 | none | `Exp_FriendlyJob`, with no `silverReward` and `goodwillReward` 8 |
| `BOR_Exp_LightHerd` | pact: the gentle herd | TameAnimals | none | Exp_Tame 2, Exp_Endure 1 | none | `Exp_TamingGrounds`, without `tamedAnimals` |
| `BOR_Exp_LightHospital` | pact: field hospital | HealOutsiders | Friendly | Exp_Endure 1.5, Exp_Teach 0.5 | medicine 10 | the alms site |
| `BOR_Exp_LightBurial` | pact: bury the fallen | BuryDead | none | Exp_SearchDig 1, Exp_Endure 1 | none | `Exp_Dig`, without loot |
| `BOR_Exp_LightRelief` | pact: relief column | AidAlly | `settlementLink` with `SettlementLinkWorker_LightPact`, `need` Friendly, `onSuccess` and `onPartial` Nothing, `affectRelations` false | Exp_Haul 1.5, Exp_Endure 1 | nutrition 25, medicine 5 | `BOR_Exp_PactRaze` for the link shape |
| `BOR_Exp_LightSlaveCamp` | pact: liberate the slave camp | FreeSlave | Hostile | Exp_Fight 2, Exp_Stealth 1 | none | `BOR_Exp_PactSlaughter` |

  - No site has joiners or brings captives home: freed people go home.
  - Write a one- or two-sentence description for each in the voice of the dark pact sites, from the light's side. Add the Polish label and description for each in the Polish DefInjected file.

- [ ] **Step 4: Build and check.** Build the core, then the compat assembly: 0 errors each. With Expeditions loaded and the dev `DEV: start light pact (objective)` actions from Task 6:
  - For each of the eight objectives, the matching site is on the expeditions board at once, with the pact's time left as its deadline, and the pact letter names it.
  - A successful expedition completes the pact. A partial one leaves half owed.
  - With no prisoner and no slave in the colony, roll pacts until release prisoners or free a slave comes up (or force them): the pact starts, the site is offered, and the price reads "free a slave" with no name.
  - Without Expeditions loaded, the same colony never rolls those two prices, and no letter mentions an expedition.
  - Send the pact maker of a touch pact out with a squad: the pact keeps running.
  - Abandon a pact while a squad is out on its site: the report on return says the pact had ended, and a new pact with a different price is not paid.
  - The relief column is only offered for the pact's settlement, and the settlement's relations are unchanged after it.

- [ ] **Step 5: Commit.**
```bash
git add Mods/Expeditions Languages Source/Orientis Assemblies/BeyondOurReach.dll
git commit -m "Expeditions: every light pact deed has a site that pays it; release prisoners and free a slave can come up without prisoners or slaves when their camp is on offer, and the pact letter names the expedition; rebuilt assemblies"
```

### Task 9: Specs and player docs

**Files:**
- Modify: `openspec/expeditions-sites-design.md` (the eight light pact sites in the site table, the hook, the guard rule)
- Modify: `openspec/specs/orientis-faction/spec.md` (pod healing; light pacts with the reward, deed and failure tables)
- Modify: `openspec/specs/component-harvest/spec.md` (yield pacts)
- Modify: `openspec/specs/dark-pacts/spec.md` (the harvest pacts in the research list; light pacts are separate and never shown at the mirror)
- Modify: `site/content/orientis.md`, `site/content/medicine.md` (pod healing), `site/content/tenebral-road.md` (harvest pacts, if it lists the pact researches)
- Modify: `docs/superpowers/specs/2026-11-29-orientis-healing-harvest-pacts-light-pacts-design.md` (Status line; record the plan's pinned calls: the comp-held patient, the meditator interrupted by an order, deed hooks)

- [ ] **Step 1: Rewrite each section** to describe the shipped behavior, in the specs' existing SHALL style, with the numbers from Global Constraints. The site pages say it for players.

- [ ] **Step 2: Check.**
  - Run `python site/build.py`. It finishes without errors and the research table lists the ten new projects.
  - A grep for `componentCount\|10 crystalline` over `site/content` and `openspec` finds nothing stale.

- [ ] **Step 3: Commit.**
```bash
git add openspec/specs docs/superpowers site
git commit -m "Docs: Orientis pod healing, harvest pacts and pacts of the light"
```
