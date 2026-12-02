# Neutronium Scanning Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task (the user runs plans Native). Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Replace the deep neutronium deposits with a radar minigame on each condenser. A pawn scans, the player catches a deposit of 250k to 500M, and the condenser drains it at today's rate.

**Architecture:**
- Neutronium leaves the deep resource grid. A map component clears it from old saves once.
- Each condenser swaps PipeSystem's `CompDeepExtractor` for our own `CompNeutroCondenser : CompResource`. That comp holds one deposit, extracts it the way the old comp did, and loses it after an hour without power.
- The minigame logic is a plain class, `NeutroRadar`, with no drawing in it. `ITab_NeutroScan` draws it and feeds it the cursor. `JobDriver_NeutroScan` keeps a pawn at the console while the tab is open.

**Tech Stack:** C# (`Source/BeyondOurReach.csproj`, builds to `Assemblies/`), Harmony, PipeSystem (VEF), RimWorld 1.7 XML defs, Keyed strings. Python and numpy for generating the sounds.

**Spec:** `docs/superpowers/specs/2026-12-02-neutronium-scanning-design.md`

**Testing:** the mod has no unit test harness. Each task is checked in two ways:
- A clean build: `dotnet build Source/BeyondOurReach.csproj -c Release` with 0 errors.
- A short in-game check in dev mode, listed in the task. Keep the dev gizmos this plan adds, because the test plan relies on them.

PipeSystem facts used below come from decompiling the 1.7 `PipeSystem.dll`:
- `CompResource` exposes `PipeNet`, `StartSustainer()` and `EndSustainer()`.
- `PipeNet` exposes `storages`, `AvailableCapacity`, `DistributeAmongStorage(float, out float, List<CompResourceStorage>, bool)`, `map`, and the getter `ExtractorRawProduction`, which sums only `CompDeepExtractor`s.

## Global Constraints

- **Game version:** RimWorld 1.7 only.
- **Namespace and folders:** everything goes in the `BeyondOurReach` namespace. New code goes in `Source/Buildings/`.
- **Load folders:** new files must not share a relative path with a file in another load folder.
- **Text:** straight quotes only.
- **Translations:** every new Keyed string gets an English line and a Polish line, in `Languages/{English,Polish}/Keyed/BOR_Neutro.xml`. Def text that Polish DefInjected already covers (the condenser and neutronium descriptions) is updated there too.
- **Commits:** plain messages in the repo's style ("...; rebuilt assemblies"). No AI attribution and no `Co-Authored-By`. Commit `Assemblies/BeyondOurReach.dll` together with the source.
- **Save safety:** condensers keep their defNames. The new comp's saved fields are new names, so the old extractor's leftover nodes are ignored on load.

**Numbers fixed by the spec:**
- **Deposit size:** 250,000 to 500,000,000.
- **Extraction:** 200 per portion, every 250 ticks (`_TI`), 125 (`_TII`) or 64 (`_TIV`).
- **Power grace:** one in-game hour, 2,500 ticks. Switching off counts.
- **Ping:** about 1 to 2 seconds in all, after a short delay.

**Tuning constants this plan picks** (all live in `NeutroRadar`, so they can be tuned in one place):
- Radar coordinates are normalized, with radius 1.
- The field holds 6 deposits. Each sits within 0.9 of the centre and at least 0.25 from every other deposit.
- **Size:** `size = round(250000 × 2000^(u²))`, with `u` uniform in [0,1]. The median is about 1.7M, and 500M is rare.
- **Trigger:** the cursor within 0.10 of a deposit.
- **Ping timing:** a 0.35 s delay, then the ring grows from 0 to R over 0.25 s, then shrinks from R to 0.25·R over 1.25 s. That is 1.85 s in all.
- **Ring size:** `R = 0.5 × skillFactor × sizeFactor`, where:
  - `skillFactor = lerp(0.12, 1, s/20)`, and `s` is the average of the pawn's Intellectual and Mining levels.
  - `sizeFactor = 1 / (1 + log10(size / 250000))`.
- **Replacement:** a lost deposit is replaced at least 0.3 from the cursor, keeping the 0.25 spacing.

## Review Focus

- **The player closes the tab, selects another thing, or opens a different tab while the pawn walks over.** The pawn must stop walking and leave, not stand at the console forever. Covered by Task 5: the job's end condition reads the tab heartbeat from the moment the job starts, and check step 3 closes the tab mid-walk.
- **The game is paused in the middle of a ping.** The ring must freeze and resume. It must not run out in real time while paused, and the deposit must not be lost because the cursor drifted while paused. Covered by Task 5: the radar clock advances only on Repaint events while active, and check step 5 pauses mid-ping.
- **An old save with condensers built over existing deep neutronium.** The deep cells must be gone, the letter must arrive once, the condensers must load with no deposit and no errors, and their interaction cell is south. Covered by Task 1 check step 3 (item 2) and Task 2 check step 7 (item 2).
- **The power flickers: a short blackout, a solar flare, or switching off and on within the hour.** The deposit must survive anything shorter than 2,500 ticks and be lost at 2,500. Covered by Task 2: the unpowered counter resets on power, and check step 7 (item 5) uses the dev gizmo for 2,499 ticks.
- **A gravship carrying a condenser lifts off and lands.** The building despawns and respawns, so this counts as moving it. The deposit belongs to the ground and is lost. Covered by Task 2: `PostDeSpawn` clears the deposit, and check step 7 (item 6) minifies a condenser that holds a deposit.

---

### Task 1: Remove deep neutronium and clean old saves

**Files:**
- Modify: `Common/Defs/ThingDefs_Items/Tier1/Resources/neutronium.xml`: remove `deepCommonality`, `deepCountPerPortion`, `deepLumpSizeRange`, `deepCountPerCell` and the `VEF.Things.ThingDefExtension` (`deepColor`) entry. Rewrite the sentence in the description about "deep subsurface deposits ... once you have the means to find and extract it" to say condensers scan for deposits. Make the matching change to the Polish description in `Languages/Polish/DefInjected/ThingDef/BOR_Resources.xml`.
- Create: `Source/Buildings/NeutroniumCleanup.cs`
- Create: `Languages/English/Keyed/BOR_Neutro.xml`, `Languages/Polish/Keyed/BOR_Neutro.xml`

**Interfaces:**
- Produces: `MapComponent_NeutroniumCleanup : MapComponent`, with a saved `bool cleaned`. RimWorld adds it to every map on its own.
- Produces Keyed: `BOR_Neutro_CleanupLabel`, `BOR_Neutro_CleanupText`.

- [ ] **Step 1:** Edit the defs and the Polish description as listed above.
- [ ] **Step 2:** Implement `FinalizeInit()`. If `!cleaned`:
  - For every cell where `map.deepResourceGrid.ThingDefAt(c)` is `BOR_Neutronium`, call `SetAt(c, null, 0)` and count it.
  - Set `cleaned = true`.
  - If any cells were cleared, send one `LetterDefOf.NeutralEvent` letter. The text says that the deep neutronium has collapsed, and that condensers now find deposits through their Neutro tab.

  Look the def up with `DefDatabase<ThingDef>.GetNamedSilentFail("BOR_Neutronium")`. Save the flag as `Scribe_Values.Look(ref cleaned, "borNeutroniumCleaned")`.
- [ ] **Step 3:** Build, then check in game:
  1. A new colony: the deep resource overlay shows no neutronium.
  2. A save from before this change with neutronium deposits: after loading, the overlay shows none and one letter arrives.
  3. Save and reload: no second letter.
- [ ] **Step 4:** Commit "Deep neutronium removed: new maps have none and old saves clear it once, with a letter; rebuilt assemblies".

### Task 2: Condenser holds and drains one deposit

**Files:**
- Create: `Source/Buildings/NeutroCondenser.cs`
- Modify: `Source/Core/MapComponent_WorkBuildings.cs` (add `public readonly List<CompNeutroCondenser> condensers = new();`)
- Modify: `Common/Defs/ThingDefs_Buildings/NeutroniumNet.xml`, on all three condensers:
  - Replace the `PipeSystem.CompProperties_DeepExtractor` entry with `BeyondOurReach.CompProperties_NeutroCondenser`, keeping `pipeNet` and each condenser's own `ticksPerPortion`.
  - `rotatable` true, and `<drawRotated>false</drawRotated>` in `graphicData`.
  - `hasInteractionCell` true, with `interactionCellOffset` of (0,0,-4) for `_TI`, (0,0,-3) for `_TII` and (0,0,-2) for `_TIV`.
  - Replace `PipeSystem.PlaceWorker_DeepExtractor` with `PlaceWorker_PreventInteractionSpotOverlap`.
  - Remove the VEF `deepResourcesOnGUI` extension, but keep `DefModExtension_UmbralOnly` on `_TIV`.
  - Rewrite the descriptions in English and in `Languages/Polish/DefInjected/ThingDef/BOR_1.6_Expanded.xml` to say the condenser scans for a deposit and drains it.
- Modify: `Languages/{English,Polish}/Keyed/BOR_Neutro.xml`

**Interfaces:**
- Produces:
  - `CompProperties_NeutroCondenser : PipeSystem.CompProperties_Resource`, with `int ticksPerPortion = 250`, `int portionSize = 200`, `int graceTicks = 2500`.
  - `CompNeutroCondenser : PipeSystem.CompResource`, with these members:
    - `int DepositLeft`, `int DepositSize`, `bool HasDeposit => DepositLeft > 0`
    - `void SetDeposit(int size)`, which sets both fields
    - `void AbandonDeposit()`, which zeroes both fields
    - `bool Powered`, from the `CompPowerTrader` (false when switched off)
    - `float RawProductionPerDay`: `60000 / ticksPerPortion × portionSize` while it holds a deposit, is powered and has capacity, else 0
  - Saved fields: `borDepositLeft`, `borDepositSize`, `borUnpoweredTicks`, `borNextPortionTick`.
- Produces Keyed: `BOR_Neutro_DepositLeft` ({0} left of {1}), `BOR_Neutro_NoDeposit`, `BOR_Neutro_LosingDeposit` ({0} time left), `BOR_Neutro_DepositLost`, `BOR_Neutro_DepositExhausted`, `BOR_Neutro_StorageFull`.

- [ ] **Step 1:** Implement extraction in `CompTick`. Mirror `CompDeepExtractor`:
  - Every `ticksPerPortion` ticks, while spawned, powered and holding a deposit, take `min(portionSize, DepositLeft)`.
  - If `PipeNet.storages.Count > 0`: when `(int)PipeNet.AvailableCapacity <= 1`, wait and show `StorageFull`. Otherwise add `min(portion, capacity)` with `DistributeAmongStorage(amount, out _, null, true)`.
  - With no storage at all, place a `BOR_Neutronium` stack near the condenser with `GenPlace.TryPlaceThing(..., ThingPlaceMode.Near)`.
  - Subtract what was moved from `DepositLeft`. Call `StartSustainer()` while extracting and `EndSustainer()` otherwise.
  - When `DepositLeft` reaches 0, send a `DepositExhausted` message (`MessageTypeDefOf.NeutralEvent`, looking at the condenser).
- [ ] **Step 2:** Implement power grace in `CompTick`:
  - When not `Powered`, increment `borUnpoweredTicks`. When powered, reset it to 0.
  - When it reaches `graceTicks` while holding a deposit, call `AbandonDeposit()` and send a `DepositLost` message (`MessageTypeDefOf.NegativeEvent`).
- [ ] **Step 3:** In `PostDeSpawn`, call `AbandonDeposit()` with no message, and remove the comp from `MapComponent_WorkBuildings.condensers`. In `PostSpawnSetup`, add it to that list.
- [ ] **Step 4:** Implement `CompInspectStringExtra()`:
  - First the base string, then `DepositLeft` or `NoDeposit`.
  - While unpowered with a deposit, `LosingDeposit` with `(graceTicks - unpowered).ToStringTicksToPeriod()`.
  - While waiting for storage, `StorageFull`.
- [ ] **Step 5:** Add a Harmony postfix on the `PipeNet.ExtractorRawProduction` getter. It adds `RawProductionPerDay` for each condenser in `MapComponent_WorkBuildings.Of(__instance.map).condensers` whose `PipeNet == __instance`, so the network's "per day" readout still counts condensers.
- [ ] **Step 6:** Add dev gizmos, shown only with `DebugSettings.ShowDevGizmos`:
  - "DEV: Deposit 1M" calls `SetDeposit(1000000)`.
  - "DEV: Deposit 1k left" sets `DepositLeft = 1000`.
  - "DEV: Unpowered 2499 ticks" sets the counter to 2,499.
- [ ] **Step 7:** Build, then check in game:
  1. Place all three condensers. Each rotates and draws upright. The interaction spot shows below it, and placement no longer needs a deposit.
  2. Load an old save with condensers. They load with no errors and show "No deposit".
  3. Press "DEV: Deposit 1M" next to a tank. Neutronium flows at the old rate: solar about 48k a day, umbral about 187k a day. The tank readout counts it.
  4. Do it again with no tank on the network. Stacks drop next to the condenser.
  5. Press "DEV: Unpowered 2499 ticks" and switch the condenser off. One tick later the deposit is lost, with a message. Repeat, switching it back on before the hour runs out: the deposit stays.
  6. Minify a condenser that holds a deposit and place it again. It has no deposit.
  7. Press "DEV: Deposit 1k left". It runs dry and the exhausted message shows.
- [ ] **Step 8:** Commit "Neutronium condensers drain one found deposit at the old rate, lose it after an hour unpowered or when moved, and get an interaction spot; rebuilt assemblies".

### Task 3: Radar logic

**Files:**
- Create: `Source/Buildings/NeutroRadar.cs`

**Interfaces:**
- Produces:
  - `public enum RadarEvent { None, PingStarted, Found, Lost }`
  - `public sealed class NeutroRadar`, with these members:
    - `NeutroRadar(float skillLevel)`, which generates the field at once
    - `float SkillLevel { get; set; }`, the average of Intellectual and Mining
    - `IReadOnlyList<NeutroRadar.Deposit> Deposits`, where `Deposit` has `Vector2 pos` and `int size`. It is drawn only by the dev overlay.
    - `RadarEvent Update(float dt, Vector2? cursor)`. Here `cursor` is in normalized radar coordinates, null when outside the disc. `dt` is real seconds, and the caller passes 0 whenever the radar is inactive.
    - `bool Pinging`, `Vector2 PingCenter`, `float CurrentRingRadius` (0 while in the delay), `float PingPhase` (0..1 across the shrink)
    - `int LastFoundSize`, `Vector2? LastLostPos` and `float SinceLost`, for the red flash
    - `static float RingRadius(float skillLevel, int size)` and `static int RollSize()`
- Constants: as listed under Global Constraints.

- [ ] **Step 1:** Implement the field, `RollSize` and `RingRadius` with the constants above. Place deposits by rejection sampling, with up to 50 tries per deposit, then accept whatever position comes next.
- [ ] **Step 2:** Implement `Update` as a state machine: Idle → Delay → Grow → Shrink.
  - **Idle:** the cursor within the trigger radius of a deposit starts Delay on that deposit and returns `PingStarted`.
  - **Delay and Grow:** the cursor is not checked.
  - **Shrink:** the cursor must stay within `CurrentRingRadius` of the centre. If it is null or outside, the deposit is replaced and the call returns `Lost`.
  - **End of Shrink:** the deposit is removed, `LastFoundSize` is set, and the call returns `Found`.
- [ ] **Step 3:** Add a dev-only self-check: `public static string SelfCheck()`. It runs `RollSize` 10,000 times and asserts every result is in [250000, 500000000]. It also asserts that `RingRadius(20, 250000) ≈ 0.5`, that `RingRadius(0, 250000) ≈ 0.06`, and that `RingRadius(20, 500000000) < RingRadius(20, 250000) / 4`. It returns "ok" or the first failure. Expose it as a `[DebugAction("BOR", "Neutro radar self-check")]` that shows the result as a message.
- [ ] **Step 4:** Build, then run the debug action. Expected: "ok".
- [ ] **Step 5:** Commit "Neutronium radar logic: hidden field, ping state machine, skill and size scaled rings; rebuilt assemblies".

### Task 4: Sounds

**Files:**
- Create: `Scripts/neutro_sounds.py`, which writes `Sounds/BOR_NeutroPing.wav`, `Sounds/BOR_NeutroFound.wav` and `Sounds/BOR_NeutroLost.wav` (mono, 44.1 kHz, 16-bit)
- Modify: `Common/Defs/SoundDefs/BOR_Sounds.xml` (three `onCamera` UI sounds: `BOR_NeutroPing`, `BOR_NeutroFound`, `BOR_NeutroLost`)
- Modify: `Sounds/soundcredit.txt` (one line: generated by `Scripts/neutro_sounds.py`)

**Interfaces:**
- Produces: the SoundDefs `BOR_NeutroPing`, `BOR_NeutroFound` and `BOR_NeutroLost`, used through `SoundDef.Named(...)` in Task 5.

- [ ] **Step 1:** Write the script with numpy and `wave`. The three sounds:
  - **Ping:** a sonar blip. A 1,400 Hz sine with a 5 ms attack and exponential decay (τ = 0.12 s), plus two quieter echoes at +0.18 s and +0.36 s. 0.7 s long.
  - **Found:** a rising two-note chime, 880 Hz then 1,320 Hz, each 0.18 s, with a soft decay and a little 2nd harmonic. 0.5 s long.
  - **Lost:** a falling buzz from 300 Hz to 140 Hz, a square wave softened by a low-pass, 0.35 s long with a 30 ms fade-out.

  Normalize each sound to a −3 dBFS peak.
- [ ] **Step 2:** Run `python Scripts/neutro_sounds.py`. Expected: three WAV files of roughly 30 to 60 KB.
- [ ] **Step 3:** Add the SoundDefs. Each has one subsound with `<onCamera>true</onCamera>`, one `AudioGrain_Clip` with the clip path `BOR_NeutroPing` (and so on), and a volume of 0.6 to 0.8.
- [ ] **Step 4:** Commit "Generated sounds for the neutronium radar".

### Task 5: Scan job and the Neutro tab

**Files:**
- Create: `Source/Buildings/JobDriver_NeutroScan.cs`
- Create: `Source/Buildings/ITab_NeutroScan.cs`
- Create: `Common/Defs/JobDefs/NeutroScan.xml` (`BOR_NeutroScan`, `driverClass` `BeyondOurReach.JobDriver_NeutroScan`, `reportString` "scanning for neutronium.")
- Modify: `Source/Buildings/NeutroCondenser.cs` (tab heartbeat and scanner state)
- Modify: `Common/Defs/ThingDefs_Buildings/NeutroniumNet.xml` (`<inspectorTabs><li>BeyondOurReach.ITab_NeutroScan</li></inspectorTabs>` on all three)
- Modify: `Languages/{English,Polish}/Keyed/BOR_Neutro.xml`

**Interfaces:**
- Consumes: `CompNeutroCondenser` (Task 2), `NeutroRadar` and `RadarEvent` (Task 3), and the SoundDefs (Task 4).
- Produces, on `CompNeutroCondenser`:
  - `void TabHeartbeat()`. If the tab was not drawn in the last 0.5 real seconds, it first sets `Radar = null` (the field is regenerated on open). Then it stamps `Time.realtimeSinceStartup`.
  - `bool TabOpen` is true when the last stamp is less than 0.5 s ago.
  - `void NotifyScanning(Pawn pawn)` stamps the tick and the pawn, and creates `Radar` with the pawn's skill level if it is null.
  - `bool ScannerAtConsole` is true when the last scanning tick is within 1 tick of now.
  - `Pawn? Scanner` and `NeutroRadar? Radar`, neither saved.
- Produces Keyed: `BOR_TabNeutro` ("Neutro"), `BOR_Neutro_Detect`, `BOR_Neutro_NoScanners`, `BOR_Neutro_Abandon`, `BOR_Neutro_AbandonConfirm`, `BOR_Neutro_Found` ({0} size), `BOR_Neutro_WaitingForPawn`, `BOR_Neutro_Unpowered`, `BOR_Neutro_Paused`, `BOR_Neutro_ScannerOption` ({0} name, {1} Intellectual, {2} Mining).

- [ ] **Step 1:** Write `JobDriver_NeutroScan`:
  - `TryMakePreToilReservations` reserves the condenser.
  - `FailOnDespawnedNullOrForbidden(TargetIndex.A)`.
  - Global end conditions:
    - `!comp.TabOpen` or `comp.HasDeposit` ends the job as Succeeded.
    - `!comp.Powered` ends it as Incompletable.
    - Food at `HungerCategory.UrgentlyHungry` or worse, or rest at `RestCategory.VeryTired` or worse, ends it as Succeeded.
  - Toils: go to the interaction cell, then a scan toil with `defaultCompleteMode = Never`. Its `tickAction` calls `comp.NotifyScanning(pawn)` and faces the condenser.
- [ ] **Step 2:** Write `ITab_NeutroScan : BorTab`. Its size is 420 × 520 plus `TitleHeight`, it is visible when the selected thing has a `CompNeutroCondenser`, and `Contents(Rect)` does the following:
  - Call `comp.TabHeartbeat()` first.
  - Draw a radar disc 360 px across: dark fill, three range rings, a crosshair, and a sweep line turning once every 3 real seconds.
  - **When it holds a deposit:** show `Found`/`DepositLeft` text and an **Abandon deposit** button. The button opens `Dialog_MessageBox.CreateConfirmation(BOR_Neutro_AbandonConfirm, comp.AbandonDeposit, destructive: true)`.
  - **When it holds none:** show a **Detect** button. It opens a `FloatMenu` of free colonists spawned on the map who:
    - are not downed or drafted,
    - have both the Mining and Intellectual skills enabled (not `TotallyDisabled`),
    - for whom the condenser is not `IsForbidden`,
    - and who can reach the interaction cell.

    Sort them by skill level, best first, and label each with `ScannerOption`. Choosing one calls `pawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(BOR_NeutroScan, parent), JobTag.Misc)`. If no one qualifies, show `NoScanners` as a disabled option.
  - The radar is active when `comp.ScannerAtConsole && comp.Powered && !Find.TickManager.Paused`. Otherwise it shows the reason (`WaitingForPawn`, `Unpowered` or `Paused`) over the disc and passes `dt = 0`.
  - On `EventType.Repaint` only, call `Radar.Update(active ? Time.unscaledDeltaTime : 0, cursor)`. Normalize the cursor from `Event.current.mousePosition`, and pass null when it is outside the disc.
  - On `PingStarted`, play `BOR_NeutroPing`. On `Lost`, play `BOR_NeutroLost`. On `Found`, play `BOR_NeutroFound`, call `comp.SetDeposit(Radar.LastFoundSize)` and send the `Found` message (`MessageTypeDefOf.PositiveEvent`).
  - Draw the ring (`Widgets.DrawCircle`-style line circle, or a circle texture) at `PingCenter` with radius `CurrentRingRadius`. Use cyan while it grows and amber while it shrinks. Draw a red flash at `LastLostPos` while `SinceLost < 0.4`.
  - With `DebugSettings.ShowDevGizmos` on, draw the hidden deposits as small dots with their sizes.
- [ ] **Step 3:** Build, then check in game:
  1. Select a condenser and open Neutro. Press Detect, then pick a pawn. The pawn walks to the spot below the condenser.
  2. The disc says it is waiting until the pawn arrives, then the sweep runs.
  3. Close the tab while the pawn walks over. The pawn turns away and does something else.
  4. With dev gizmos on, move the cursor over a dot. A beep plays, then a ring grows and shrinks. Stay inside it: a chime plays, the condenser gets the deposit and starts extracting, and the pawn leaves.
  5. Pause in the middle of a ping. The ring freezes. Unpause: it carries on from where it was.
  6. Leave the ring. A buzz plays, the dot moves elsewhere and the flash shows.
  7. A pawn with Intellectual and Mining both at 0–2 gets rings a few pixels across. A pawn at 15–20 gets rings tens of pixels across on small deposits.
  8. Switch the condenser off mid-scan. The pawn stops and the disc says unpowered.
  9. Press Abandon deposit and confirm. The deposit is gone and Detect is back.
  10. On an umbral condenser, a non-Umbral pawn does not appear in the Detect list.
- [ ] **Step 4:** Commit "Neutro tab: a pawn scans while the tab is open and the player catches deposits on the radar; abandon to scan again; rebuilt assemblies".

### Task 6: Player-facing text and test plan

**Files:**
- Modify: `site/content/materials.md:21`. Neutronium no longer "sits deep underground, like deepchem". Say that condensers scan for a deposit and drain it, and that losing power for an hour loses it.
- Modify: `TESTPLAN.md`. Replace its contents with a test plan for this feature, using the same format as the current file: a setup section, a table of the dev buttons, and checkbox sections. Build it from the in-game checks in Tasks 1, 2 and 5, plus the Review Focus cases.

- [ ] **Step 1:** Edit both files.
- [ ] **Step 2:** Run `python site/build.py`. Expected: it builds with no errors. Check the materials page text.
- [ ] **Step 3:** Commit "Site and test plan for neutronium scanning".
