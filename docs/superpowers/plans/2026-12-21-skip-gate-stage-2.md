# Skip Gate Mission, Stage 2 (Map and Assault) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task (the user runs plans Native). Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** When the flight ends, the team lands at the mechanoid mothership: a 250 by 250 pocket map with a plasteel complex, a garrison that holds for 24 hours and then attacks, three consoles whose hacking brings down reinforcements, and a mission that is lost when the team dies or gives up. The win itself is stage 3; until then the third console ends the mission with a placeholder letter.

**Architecture:**
- The mothership is a pocket map with no source map, made by BOR's own `MapGeneratorDef`. Ideology's complex generator builds the structure from BOR's own layout def; BOR places the consoles itself so they end up far apart.
- `GameComponent_SkipGateMission` gains two states, `Countdown` and `Frenzy`, and owns the countdown, the console count and the end of the mission. The map, the garrison and the landing are each a static helper class it calls.
- The garrison is ordinary mechanoid kinds plus the three Biotech bosses, one guarding each console, all of the mechanoid faction under BOR's own lord job, which holds posts until told to assault and reports every death to the mission.
- The complex also has the vanilla mechanoid turrets: charge and inferno turrets in the rooms, and auto mortars inside the complex under openings in the roof.
- The landing reuses the ship drawing from the launch. The crew stays in the flight world object until each pod is dropped, so the game keeps counting them as living colonists throughout.

**Tech Stack:** C# (`Source/BeyondOurReach.csproj`, net10.0, builds to `Assemblies/`), Harmony, RimWorld 1.7 XML defs and patches, Keyed and DefInjected strings.

**Spec:** `docs/superpowers/specs/2026-12-21-skip-gate-ending-design.md` (sections 4, 5, 6, the stage 2 parts of 3 and 8, and stage 2 of section 9). Stage 1's plan is `docs/superpowers/plans/2026-12-21-skip-gate-stage-1.md`; its code is in `Source/Ending/` and `Mods/SkipGate/`.

**Testing:** the mod has an in-game self-test, `Source/Ending/SkipGateSelfTest.cs`, compiled only in Debug. It runs scripted checks in the real game and writes one PASS or FAIL line per check, plus every red error the game logged.
- Every task starts by adding its checks there and watching them fail, then ends with the whole run green.
- Test command: `bash "C:/Users/mateusz/AppData/Local/Temp/claude/s/662710171650/scratchpad/verify.sh"` (Debug build, run with all DLC expecting the feature active and with Ideology off expecting it inactive, then a Release rebuild). `QUICK=1` runs only the first. Extra `config:expect` pairs may follow, e.g. `rwtest_noodyssey:active`.
- If that folder is gone, rebuild it from the "automated run" paragraph in `TESTPLAN.md`: one throwaway `-savedatafolder` per mod list, each with its own `Config/ModsConfig.xml` (all five DLC under `knownExpansions`) and `Config/Prefs.xml` (windowed, dev mode on, pause on load off).
- The harness has `Step`, `Until`, `Wait`, `Frames`, `Shot(name)` and `Reload(saveName)`; `Reload` moves to the next stage function. Screenshots land beside the result file and must be looked at when a task says so.
- `SkipGateDevTools.BuildTestShip(IntVec3 center, Map map)` builds a ship that lacks only a crew. Use it instead of building ships part by part in new checks.

**Game code facts** used below come from decompiling the 1.7 `Assembly-CSharp.dll` with `ilspycmd`. Check each signature again before using it.
- `PocketMapUtility.GeneratePocketMap(IntVec3 size, MapGeneratorDef generatorDef, IEnumerable<GenStepWithParams> extraGenStepDefs, Map sourceMap)` makes the map and registers its `PocketMapParent` in `Find.World.pocketMaps`. `sourceMap` may be null. The biome comes from `generatorDef.pocketMapProperties.biome`, the temperature from `pocketMapProperties.temperature`. `PocketMapUtility.DestroyPocketMap(Map)` removes it.
- A pocket map's incident tags come from its world object def, and `PocketMap` has none, so the storyteller fires nothing there. `GameEnder` looks for free colonists on every map, pocket maps included. Pocket maps have no exit grid.
- `StorytellerUtility.DefaultThreatPointsNow(IIncidentTarget)` replaces a pocket map with `map.PocketMapParent.sourceMap` and then dereferences it, so it throws for a pocket map with no source. The only other code that dereferences `sourceMap` is transport ships sent to a pocket map (`ShipJob_Arrive`, `QuestGen_TransportShip`), which nothing sends here.
- `LayoutDef.Worker.GenerateStructureSketch(new StructureGenParams { size })` returns a `LayoutStructureSketch`; `Worker.Spawn(sketch, map, pos, threatPoints, allSpawnedThings, roofs, canReuseSketch, faction)` builds it with `pos` as the rect's minimum corner. `LayoutWorkerComplex.PostSpawnStructure` adds loot crates and an ancient comms console; `ComplexLayoutDef.threats` may be empty. `StructureLayoutDef` has `wallStuffDef`, `doorStuffDef`, `terrainDef`, `corridorDef`, `clearDoorFaction`, `canDisconnectRooms`, `areaPrunePercent`. The vanilla quest asks for 30 to 50 cells and its map step caps at 100.
- `sketch.structureLayout.Rooms` is a list of `LayoutRoom`, each with `rects` (moved to map cells by `Spawn`) and `TryGetRandomCellInRoom(ThingDef, Map, out IntVec3, ...)`.
- `CompHackable` copies `Props.defence` into its public `defence` field on first spawn, has `IsHacked` and `HackNow()`, and on completion calls `parent.BroadcastCompSignal("Hacked")`. `AncientTerminal` has defence 5000.
- `CompMechanoid.Deactivated` is true for every mechanoid of `Faction.OfMechanoids` while `Faction.OfMechanoids.deactivated` is set (Odyssey's cerebrex core), and its tick then puts the mechanoid to sleep.
- `PawnUtility.GetCombatPawnKindsForPoints(Func<PawnKindDef, bool> selector, float points, ...)` returns pawn kinds adding up to the points. Ancient complexes select `RaceProps.IsMechanoid && isFighter && allowInMechClusters && !isGoodBreacher`.
- The bosses are the pawn kinds `Mech_Diabolus` (combat power 500), `Mech_Warqueen` (600) and `Mech_Apocriton` (600), all `isBoss` and not allowed in mech clusters.
- The mechanoid turrets are core defs: `Turret_AutoChargeBlaster` (combat power 150), `Turret_AutoInferno` (190) and `Turret_AutoMortar` (220), each 2 by 2, needing no power. They are awake unless made dormant. Their dormancy comp is a `CompMechanoid`, so a switched-off mechanoid faction puts them to sleep as it does the pawns.
- A mortar does not fire from a roofed cell (`Building_TurretGun` checks its own position). The auto mortar has a `CompInitiatable`, and stays silent until `initiationDelayTicksOverride` ticks have passed. Its range is 29.9 to 500 cells and it needs no line of sight.
- `LordJob.Notify_PawnLost(Pawn p, PawnLostCondition condition)` is virtual. `Lord.ReceiveMemo(string)` with `Trigger_Memo` moves a lord between toils. `LordToil_AssaultColony` and `DutyDefOf.Defend` (focus and radius) exist in the base game.
- `DropPodUtility.MakeDropPodAt(IntVec3 c, Map map, ActiveTransporterInfo info, Faction faction = null)` lands one loaded pod. `DropPodUtility.DropThingsNear(IntVec3 dropCenter, Map map, IEnumerable<Thing> things, int openDelay, bool canInstaDropDuringInit, bool leaveSlag, bool canRoofPunch, bool forbid, bool allowFogged, Faction faction)` lands things in pods and can punch through thin roofs.
- `AlertsReadout` creates one instance of every leaf subclass of `Alert` by itself.
- `BiomeDef.inVacuum` is read in several places without checking for Odyssey, so it must be set only when Odyssey is loaded.

## Global Constraints

- **Game version:** RimWorld 1.7 only.
- **DLC:** Ideology and Biotech required, Odyssey optional and only adds the vacuum. All XML lives in `Mods/SkipGate`. Nothing in `Common/` may reference it.
- **Dead code without the DLCs:** every C# entry point (patches, comps, alerts, the game component's tick) returns at once when `SkipGateSettings.Def == null`. No `[DefOf]` for these defs; look them up with `DefDatabase<T>.GetNamedSilentFail`.
- **Namespace and folders:** everything goes in the `BeyondOurReach` namespace, in `Source/Ending/`.
- **Load folders:** new files must not share a relative path with a file in another load folder. Every new def and patch file name starts with `SkipGate_`.
- **Text:** straight quotes only, and no colon directly before a clause (the game capitalises the next word). Every Keyed string gets an English and a Polish line in `Mods/SkipGate/Languages/{English,Polish}/Keyed/BOR_SkipGate.xml`. Def labels and descriptions get Polish DefInjected. The text is a draft for the user to review.
- **Not released yet:** `SkipGateUtility.EndingBuilt` stays `false`. The launch button still shows only in dev mode.
- **Art:** no new textures. The console is the vanilla ancient terminal's texture, the complex is vanilla walls and doors in plasteel, the flyover draws the ship's own parts.
- **Combat Extended:** the garrison and drops are vanilla mechanoid pawn kinds and the turrets are the vanilla mechanoid turret defs, unchanged. Nothing here adds weapons, turret defs or pawn kinds.
- **No wealth scaling:** nothing reads the colony's or the team's wealth. Garrison and turret strength are the settings numbers times `Find.Storyteller.difficulty.threatScale`.
- **Commits:** plain messages in the repo's style ("...; rebuilt assemblies"). No AI attribution and no `Co-Authored-By`. Commit `Assemblies/BeyondOurReach.dll` together with the source.
- **Save safety:** all saved fields are new names. `SkipGateState` values are only appended. A save made on stage 1 with a ship in flight must load and arrive at the mothership.

**Numbers fixed by the spec:** map 250 by 250; complex about 130 on a side; 3 consoles; garrison 10,000 points times the difficulty's threat scale; countdown 24 hours; 1 hour off per mechanoid death; console drops of a quarter and 40% of the garrison; consoles take about twice an ancient terminal to hack.

**Numbers this plan picks** (new fields of `SkipGateSettingsDef`, set in `Mods/SkipGate/Defs/SkipGate_Settings.xml`):

| Field | Value | Why |
|---|---|---|
| `mapSize` | 250 | spec |
| `complexBlocksPerSide`, `complexBlockSize`, `complexBlockGap` | 1, 130, 0 | spec; Task 1 may change them to 2, 60, 10 (the four-block fallback) |
| `consoleCount` | 3 | spec |
| `consoleHackDefence` | 10000 | twice `AncientTerminal`'s 5000 |
| `consoleMinSpacing`, `consoleWallMargin` | 45, 12 | a third of the complex apart, and a room's depth in from the outer wall |
| `garrisonPoints` | 10000 | spec; the most a vanilla raid can have, here multiplied by the difficulty's threat scale with no cap |
| `garrisonBosses` | `Mech_Diabolus`, `Mech_Warqueen`, `Mech_Apocriton` | the user's decision: one of each, paid for out of `garrisonPoints` |
| `garrisonPostRadius` | 9 | about one room |
| `turretPoints` | 2500 | a quarter of the garrison, on top of it; about 15 turrets at threat scale 1 |
| `turretDefs` | `Turret_AutoChargeBlaster`, `Turret_AutoInferno` | the vanilla close-range mechanoid turrets |
| `mortarDef`, `mortarCount` | `Turret_AutoMortar`, 4 | one per quarter of the complex, not scaled by difficulty |
| `mortarDelayHours` | 1 | time to unpack the pods before the first shell |
| `countdownHours`, `hoursPerKill` | 24, 1 | spec |
| `dropShares` | 0.25, 0.4 | spec |
| `flyoverTicks`, `flyoverInset`, `flyoverScale` | 600, 14, 0.5 | ten seconds across the map, a drop line clear of the edge, half size for height |

Not in the settings def:
- The map's temperature is 10 °C in the generator def, so cold is not a second enemy.
- The landing edge is the south edge.
- The ground is the vanilla `Slate_Rough` terrain. The game generates that def from the slate rock, so it is in no XML file; look it up by name.
- The complex floor is the vanilla `MetalTile`.
- Only a mechanoid's death shortens the countdown. A destroyed turret does not.
- The console drops are ordinary kinds only. The bosses stay at three.
- The mission does not save a count of hacked consoles. It counts the hacked consoles on the map, which the map's own save keeps.

## Review Focus

- **Saving and loading at the mothership:** during the flyover with pods still aboard, during the countdown, and during the frenzy. The remaining pods must still drop, the countdown must carry on from the same time, hacked consoles must stay hacked and counted, and mechanoids must keep their posts or their attack. Covered by Task 3 Step 1 (check 6), Task 4 Step 1 (check 10) and Task 5 Step 1 (check 5).
- **The home colony is gone** when the ship arrives, or is abandoned while the team is at the mothership. The mission must run and end without errors, and a loss with no colony left must leave the game in its normal "no colonists" state. Covered by Task 3 Step 1 (check 7) and Task 6 Step 1 (check 5).
- **Nobody aboard can hack.** The launch confirmation must say so before the ship leaves, and such a team must still be able to end the mission by giving up. Covered by Task 2 Step 1 (check 6) and Task 6 Step 1 (check 3).
- **The mechanoid faction was switched off by Odyssey's cerebrex core before the launch.** The garrison, the turrets and the console drops must be awake and fight. Covered by Task 4 Step 1 (check 9) and Task 5 Step 1 (check 4).
- **A second attempt after a loss.** It must get a new map and a full countdown, with nothing carried over: no old map, no hacked consoles, no leftover lords or alerts. Covered by Task 6 Step 1 (check 6).

---

### Task 1: The mothership map, and the size test

**Files:**
- Modify: `Source/Ending/SkipGateSettings.cs`, `Mods/SkipGate/Defs/SkipGate_Settings.xml` (all fields in the table above)
- Create: `Mods/SkipGate/Defs/SkipGate_Mothership.xml` (`BiomeDef` `BOR_Mothership`; `MapGeneratorDef` `BOR_Mothership`; `GenStepDef`s `BOR_MothershipGround` order 10 and `BOR_MothershipComplex` order 200; `ComplexLayoutDef` `BOR_MothershipComplex`; `LayoutRoomDef` `BOR_MothershipHall`)
- Create: `Mods/SkipGate/Patches/SkipGate_MothershipVacuum.xml`
- Create: `Source/Ending/Mothership.cs`
- Modify: `Source/Ending/SkipGateDevTools.cs`, `Source/Ending/SkipGateSelfTest.cs`
- Create: Polish DefInjected for the biome and the map generator labels

**Interfaces:**
- Consumes: `SkipGateSettings.Def`, `SkipGateSettings.Active` (stage 1).
- Produces:
  - `static class SkipGateMothership` with `Map? GenerateMap()`, `bool IsMothership(Map? map)` (true when `map.generatorDef.defName == "BOR_Mothership"`), `CellRect ComplexRect(Map map)` (the square holding all blocks, centred on the map), `List<CellRect> Blocks(Map map)`, `List<LayoutRoom> Rooms(Map map)` (from `map.layoutStructureSketches`).
  - `class GenStep_MothershipGround : GenStep`, `class GenStep_MothershipComplex : GenStep`, `class LayoutWorker_MothershipComplex : LayoutWorkerComplex`.
  - Debug action, category `BOR`: "Skip Gate: generate mothership map (no crew)". It calls `GenerateMap()` and jumps the camera there.

- [ ] **Step 1: Write the failing checks.** Add a stage-0 function `Mothership` to the self-test, run after `Ship`. With the feature inactive it checks only that `BOR_Mothership` map generator and biome defs are absent. With it active:
  1. "the mothership map is made": time `SkipGateMothership.GenerateMap()` with a `Stopwatch`; the map is not null, is 250 by 250, `IsPocketMap`, `IsMothership`, its `Biome.defName` is `BOR_Mothership`, and the time is under 20 seconds. Write the seconds into the PASS detail line.
  2. "nothing lives there": no plants and no animals on the map, `Biome.plantDensity == 0`, no weather other than `Clear`, and `map.IncidentTargetTags()` is empty.
  3. "the ground is barren rock and the complex stands in the middle": every cell outside `ComplexRect` is `Slate_Rough` and unroofed; `ComplexRect` is centred within 2 cells and its side is `blocksPerSide * blockSize + (blocksPerSide - 1) * blockGap`.
  4. "the complex is plasteel, roofed and big enough": at least 12 rooms; every wall and door in `ComplexRect` is stuff `Plasteel`; every door belongs to `Faction.OfMechanoids`; every room cell is roofed; the rooms' cells cover at least 60% of `ComplexRect`.
  5. "every room can be reached": from a cell on the south edge, every room has a cell reachable with `TraverseParms.For(TraverseMode.PassDoors)`.
  6. "the inside is hidden": at least 90% of room cells are fogged; the south edge is not.
  7. "nothing of value is inside": no thing in `ComplexRect` has the `Item` category, and no `AncientCommsConsole` exists.
  8. "vacuum only with Odyssey": `Biome.inVacuum == ModsConfig.OdysseyActive`.
  9. "asking for threat points at the mothership does not throw": `StorytellerUtility.DefaultThreatPointsNow(map)` returns a number.
  10. A `Shot("mothership-map")` with the camera zoomed out over the complex, then `PocketMapUtility.DestroyPocketMap(map)` and a check that no mothership map remains.
- [ ] **Step 2:** Add an empty `SkipGateMothership` with `GenerateMap()` returning null, run `QUICK=1` on the test command. Expected: FAIL "the mothership map is made".
- [ ] **Step 3: Write the defs.**
  - Biome: `generatesNaturally` false, `animalDensity` 0, `plantDensity` 0, `wildAnimalsCanWanderInto` false, `canAutoChoose` false, weather `Clear` only, no diseases.
  - Vacuum patch: a `PatchOperationFindMod` for `Odyssey` whose match adds `<inVacuum>true</inVacuum>` to the biome.
  - Map generator: `pocketMapProperties` with the biome, `temperature` 10 and `destroyOnParentMapAbandoned` false; `disableCallAid` true; `ignoreAreaRevealedLetter` true; gen steps `BOR_MothershipGround`, `BOR_MothershipComplex` and the vanilla `Fog`.
  - Layout: `workerClass` `BeyondOurReach.LayoutWorker_MothershipComplex`, `wallStuffDef` and `doorStuffDef` `Plasteel`, `terrainDef` `MetalTile`, `corridorDef` `ComplexCorridor`, `clearDoorFaction` false, `canDisconnectRooms` false, `areaPrunePercent` 0.1, `minRoomWidth` and `minRoomHeight` 9, one room def `BOR_MothershipHall` (the default contents worker, so the rooms are empty), no `threats`, no `rewardThingSetMakerDef`.
- [ ] **Step 4: Implement `Mothership.cs`.**
  - `GenStep_MothershipGround`: sets every cell to `Slate_Rough`, clears roofs, and sets `MapGenerator.PlayerStartSpot` to the middle of the south edge.
  - `GenStep_MothershipComplex`: for each block rect, generate a sketch of the block's size, add it to `map.layoutStructureSketches`, and `Spawn` it at the rect's minimum corner with `faction: Faction.OfMechanoids` and no threat points. With more than one block, the gaps between them stay open ground.
  - `LayoutWorker_MothershipComplex`: overrides `PostSpawnStructure` to do nothing.
  - `GenerateMap()`: returns null when the feature is inactive, otherwise `PocketMapUtility.GeneratePocketMap` with `sourceMap` null.
  - A Harmony prefix on `StorytellerUtility.DefaultThreatPointsNow`: for a map where `IsMothership` and the pocket map's `sourceMap` is null, set the result to `garrisonPoints` and skip the original. Nothing else is touched.
- [ ] **Step 5: The size test.** Run the test command. If checks 1, 4 and 5 pass at 130, keep it. If the generator errors, takes over 20 seconds, covers under 60% or leaves rooms unreachable, change the settings to `complexBlocksPerSide` 2, `complexBlockSize` 60, `complexBlockGap` 10 and run again. Look at `mothership-map.png` either way. Record which layout was kept and the measured seconds in the ledger as a ruling.
- [ ] **Step 6:** Run the full test command. Expected: all PASS in both configurations.
- [ ] **Step 7:** Commit "Mothership map: a barren 250 pocket map with a generated plasteel complex, vacuum with Odyssey; rebuilt assemblies".

### Task 2: The consoles

**Files:**
- Create: `Mods/SkipGate/Defs/SkipGate_MothershipThings.xml` (`ThingDef` `BOR_MothershipConsole`)
- Create: `Source/Ending/MothershipConsole.cs`
- Modify: `Source/Ending/Mothership.cs` (the complex gen step places the consoles), `Source/Ending/SkipGateMission.cs`, `Source/Ending/SkipGateShip.cs` (confirmation text), `Source/Ending/SkipGateDevTools.cs`, `Source/Ending/SkipGateSelfTest.cs`
- Modify: both Keyed files; Polish DefInjected `ThingDef`

**Interfaces:**
- Consumes: `SkipGateMothership.Rooms(map)`, `ComplexRect(map)` (Task 1).
- Produces:
  - `class CompProperties_MothershipConsole : CompProperties`, `class CompMothershipConsole : ThingComp`.
  - `SkipGateMothership.Consoles(Map map)` returning `List<Thing>`, and `SkipGateMothership.PlaceConsoles(Map map)` called by the complex gen step.
  - `GameComponent_SkipGateMission.Notify_ConsoleHacked(Thing console)` and `int ConsolesHacked` (the number of hacked consoles on the mothership map, 0 with no map). In this task `Notify_ConsoleHacked` only sends the message `BOR_SkipGate_ConsoleHacked` with the count; Task 5 adds the drops and the last console.
  - `SkipGateShipUtility.CanAnyoneHack(IEnumerable<Pawn> crew)`.
  - Debug action "Skip Gate: hack next console".
  - Keys: `BOR_SkipGate_ConsoleHacked` ({0} hacked, {1} total), `BOR_SkipGate_Confirm_NoHacker`.

- [ ] **Step 1: Write the failing checks**, in the `Mothership` function before the map is destroyed:
  1. "three consoles stand in the complex": `Consoles(map).Count == 3`, each inside `ComplexRect`, each at least `consoleWallMargin` cells from the rect's edge.
  2. "the consoles are far apart": every pair at least `consoleMinSpacing` cells apart, and no two in the same room.
  3. "a console cannot be destroyed": `useHitPoints` is false, `destroyable` is false, and a 10,000-damage bomb `DamageInfo` applied with `TakeDamage` leaves it spawned.
  4. "a console takes twice an ancient terminal to hack": its `CompHackable.defence == 10000`, and `CanHackNow(colonist)` accepts a colonist who can do intellectual work.
  5. "a hacked console is counted once": `ConsolesHacked` goes 0, 1 after `HackNow()` on one console, and stays 1 after `HackNow()` again on the same one.
  6. In `Ship`, beside the confirmation checks: "the confirmation warns when nobody aboard can hack": with a crew whose only colonist has intellectual work disabled (pick or generate one), `ConfirmText` contains the `Confirm_NoHacker` line; with an able colonist added, it does not.
- [ ] **Step 2:** Run `QUICK=1`. Expected: FAIL "three consoles stand in the complex" and FAIL "the confirmation warns when nobody aboard can hack".
- [ ] **Step 3: Write the def.** `ParentName="AncientTerminalBase"` (Ideology), tinted towards plasteel in `graphicData/color`, `useHitPoints` false, `destroyable` false, `building/claimable` false, comps `CompProperties_Hackable` (defence 10000, `effectHacking` `HackingTerminal`) and `BeyondOurReach.CompProperties_MothershipConsole`. Label "mothership console".
- [ ] **Step 4: Implement.**
  - `CompMothershipConsole.PostSpawnSetup`: on first spawn, set the hackable comp's `defence` from `consoleHackDefence`. `ReceiveCompSignal("Hacked")` calls `Notify_ConsoleHacked(parent)`.
  - `PlaceConsoles`: candidates are rooms that are not corridors and whose every rect lies `consoleWallMargin` inside `ComplexRect`. Take a random first room, then repeatedly the candidate whose smallest distance to the rooms already taken is largest. If fewer than `consoleCount` rooms are `consoleMinSpacing` apart, halve the spacing and try again, down to one room apart. Place with `TryGetRandomCellInRoom`, faction none.
  - `CanAnyoneHack`: any colonist in the crew for whom `StatDefOf.HackingSpeed` is not disabled. `ConfirmText` adds the `Confirm_NoHacker` line when it is false.
- [ ] **Step 5:** Run the full test command. Expected: all PASS.
- [ ] **Step 6:** Commit "Mothership consoles: three indestructible hackable consoles placed far apart; the launch warns when nobody aboard can hack; rebuilt assemblies".

### Task 3: Arrival and landing

**Files:**
- Create: `Source/Ending/SkipGateShipDrawing.cs` (moved out of `SkipGateLaunch.cs`), `Source/Ending/SkipGateArrival.cs`
- Modify: `Source/Ending/SkipGateLaunch.cs`, `Source/Ending/SkipGateMission.cs`, `Source/Ending/SkipGateFlight.cs`, `Source/Ending/Mainframe.cs`, `Source/Ending/SkipGateDevTools.cs`, `Source/Ending/SkipGateSelfTest.cs`
- Modify: `Mods/SkipGate/Defs/SkipGate_Things.xml` (`ThingDef` `BOR_SkipGateShipFlyover`, modelled on `BOR_SkipGateShipLeaving`), both Keyed files, Polish DefInjected `ThingDef`

**Interfaces:**
- Consumes: `SkipGateMothership.GenerateMap()` (Task 1); `WorldObject_SkipGateFlight.Pods`, `SkipGateShipPart`, `GameComponent_SkipGateMission.ShipParts` and `Crew` (stage 1).
- Produces:
  - `enum SkipGateState { None, Launching, InFlight, Countdown, Frenzy }`.
  - `static class SkipGateShipDrawer` with `void Draw(List<SkipGateShipPart> parts, Vector3 centerOnGround, float height, float scale)` and `Vector2 Footprint(List<SkipGateShipPart> parts)`. `SkipGateShipLeaving` uses it and looks the same as before.
  - `class SkipGateShipFlyover : Thing` with `List<SkipGateShipPart> parts`, `int ticksDone`, `int podsDropped` (saved as `borParts`, `borTicksDone`, `borPodsDropped`).
  - On the mission: `Map? MothershipMap` (saved by reference as `borSkipGateMap`), `int CountdownTicksLeft` (from `countdownEndTick`, saved as `borSkipGateCountdownEnd`), `void ReturnHome(WorldObject_SkipGateFlight flight)` (the stage 1 landing at the colony), `void Notify_FlyoverDone()`.
  - Keys: `BOR_SkipGate_Arrived_Label/Text` ({0} the countdown as a period), `BOR_SkipGate_ShipLost_Label/Text`, `BOR_SkipGate_TurnedBack_Label/Text` (replacing `Stage1Return_*`), `BOR_SkipGate_AtMothership` (mainframe line; {0} time left), `BOR_SkipGate_Generating`.
  - Debug action "Skip Gate: arrive now", doing what the array's dev button does.

- [ ] **Step 1: Write the failing checks.** The stage 1 checks that end the flight at the colony are rewritten, since a flight now ends at the mothership:
  1. "the flight ends at the mothership": after `DebugArriveNow`, within 3000 ticks the state is `Countdown`, `MothershipMap` is a mothership map, it is the current map, the game is paused, and the `Arrived` letter is in the stack.
  2. "the crew is still counted while the pods are aboard": right after arrival the flight still exists with `PodsHaveAnyFreeColonist`, a `SkipGateShipFlyover` is on the map, and `GameWouldEndWithNobodyHome()` is false.
  3. "the pods come down in a line along the south edge": within `flyoverTicks + 600` ticks every crew member is spawned on the mothership map, within `flyoverInset + 6` cells of the south edge, and the crew's x coordinates span at least 20 cells when there are four pods or more.
  4. "the crew and cargo arrive as they left": food, rest and the meal's rot progress are within the same tolerances stage 1 used.
  5. "the ship is gone": the flyover thing is destroyed, the flight world object is gone, and the `ShipLost` letter arrived. `Shot("flyover")` is taken mid-pass, zoomed out, before this.
  6. "a save made mid-flyover loads and the rest of the pods still land": `Reload` when `podsDropped` is at least 1 and under the pod count; afterwards the state is `Countdown`, the flyover carries on from its `ticksDone`, and check 3 still completes.
  7. "arrival works with no colony left": a new function `NoColony`, run as the very last part of the whole self-test because it removes the colony. Build a test ship, board a colonist, launch, and while the ship is in flight remove the home map (`Current.Game.DeinitAndRemoveMap(home, notifyPlayer: false)`, then destroy its settlement world object). Assert `GameWouldEndWithNobodyHome()` is false, then arrive: the mothership map is made, the state is `Countdown`, the crew lands, and no error is logged.
  8. "with no mothership to go to, the pods return home": `ReturnHome(flight)` on a flight lands the crew at the colony with the `TurnedBack` letter and the mission in state `None`.
  9. "the mainframe says where the team is": `Window_Mainframe` drawn in state `Countdown` shows the `AtMothership` line (assert on the text helper, as stage 1 does for the launch line).
- [ ] **Step 2:** Add the two enum values and empty members, run `QUICK=1`. Expected: FAIL "the flight ends at the mothership: state None".
- [ ] **Step 3: Move the ship drawing** into `SkipGateShipDrawer` and make `SkipGateShipLeaving` call it. Run `QUICK=1` and compare `launch-rising.png` and `launch-gate.png` with the look described in `TESTPLAN.md` section 6.
- [ ] **Step 4: Implement the arrival** in `Notify_FlightArrived`:
  - If `Faction.OfMechanoids == null`, or `GenerateMap()` returns null, call `ReturnHome` and stop.
  - Otherwise, inside `LongEventHandler.QueueLongEvent` with the `Generating` text: make the map, set `MothershipMap`, set `countdownEndTick` to now plus `countdownHours * 2500`, set the state to `Countdown`, spawn the flyover at the south edge with the ship parts, make the map current and jump the camera to the middle of the drop line, pause, and send the `Arrived` letter.
  - The flight is not destroyed here. Its `TickInterval` must do nothing once the mission is past `InFlight`.
- [ ] **Step 5: Implement `SkipGateShipFlyover`.**
  - It crosses from beyond the west edge to beyond the east edge in `flyoverTicks`, `flyoverInset` cells in from the south edge, drawn at `flyoverScale` with a shadow on the ground, trailing `FleckMaker.ThrowSmoke`.
  - The pods are released at even intervals while it is over the map. Each release takes the next `ActiveTransporterInfo` out of the flight (clearing `parent` and `savePawnsWithReferenceMode` as `ReturnHome` does) and calls `DropPodUtility.MakeDropPodAt` on a standable cell under the ship. When the last pod is out, destroy the flight.
  - At the end: `FleckMaker.Static` with `FleckDefOf.ExplosionFlash` at scale 24 on the east edge, the `Explosion_Bomb` sound on camera if the def exists, a camera shake, the `ShipLost` letter, `Notify_FlyoverDone()`, and destroy itself.
  - Flecks, sound and shake only when its map is the one being looked at. The pods drop on time either way.
- [ ] **Step 6: Update `FinalizeInit` and the mainframe.** A mission in `Launching` or `InFlight` with no flight resets as before; one in `Countdown` or `Frenzy` with no `MothershipMap` resets with the same warning. The mainframe window shows the `AtMothership` line in both new states.
- [ ] **Step 7:** Run the full test command with `rwtest_noodyssey:active` added. Expected: all PASS. Look at `flyover.png`: the ship is small, in its built shape, with pods falling behind it.
- [ ] **Step 8:** Commit "Skip Gate arrival: the flight ends at the mothership, the ship crosses the south edge dropping its pods and is lost beyond the map; rebuilt assemblies".

### Task 4: The garrison, the turrets and the countdown

**Files:**
- Create: `Source/Ending/MothershipAssault.cs`
- Modify: `Source/Ending/SkipGateSettings.cs` and `Mods/SkipGate/Defs/SkipGate_Settings.xml` (only if Task 1 left out the garrison and turret fields), `Source/Ending/SkipGateMission.cs`, `Source/Ending/SkipGateDevTools.cs`, `Source/Ending/SkipGateSelfTest.cs`, both Keyed files

**Interfaces:**
- Consumes: `MothershipMap`, `CountdownTicksLeft`, `SkipGateState.Countdown` (Task 3); `SkipGateMothership.Rooms`, `Consoles`, `ComplexRect`, `Blocks` (Tasks 1 and 2).
- Produces:
  - `static class MothershipAssault` with:
    - `List<Pawn> SpawnGarrison(Map map)`: the bosses and the ordinary mechanoids, in one lord.
    - `List<Thing> SpawnTurrets(Map map)`: the close-range turrets and the mortars.
    - `List<Pawn> MakeMechanoids(float points)` and `bool KindAllowed(PawnKindDef kind)`: ordinary kinds only.
    - `List<Thing> Turrets(Map map)` and `List<Thing> Mortars(Map map)`.
  - `class LordJob_MothershipGarrison : LordJob` with a constructor taking `bool assaultNow`, the memo `"BOR_Frenzy"`, and `class LordToil_HoldPosts : LordToil`.
  - `class Alert_SkipGateCountdown : Alert`.
  - On the mission: `void Notify_MechanoidDied(Pawn mech)`. Only mechanoids in a `LordJob_MothershipGarrison` lord report here, so the team's own mechanoids never shorten the countdown.
  - Keys: `BOR_SkipGate_Alert_Countdown` ({0} time left), `BOR_SkipGate_Alert_Countdown_Desc` ({0} hacked, {1} total, {2} hours per kill).
  - Debug action "Skip Gate: end countdown" (sets one tick left).

- [ ] **Step 1: Write the failing checks**, on the mothership map after the landing:
  1. "the garrison is at full strength, bosses included": the hostile mechanoids on the map are all of `Faction.OfMechanoids`; every kind passes `KindAllowed` or is one of `garrisonBosses`; their `combatPower`, bosses included, adds up to between 90% and 100% of `garrisonPoints * threatScale`. Then halve `Find.Storyteller.difficulty.threatScale` and assert a fresh `MakeMechanoids(garrisonPoints * threatScale)` halves too.
  2. "each boss guards a console": exactly one diabolus, one war queen and one apocriton are on the map, each in the room of a different console.
  3. "they start inside, awake, in many rooms": every garrison mechanoid is inside `ComplexRect`, none is asleep or dormant, and they stand in at least a third of the rooms.
  4. "during the countdown they hold their posts": after 2,000 ticks with the team outside, no mechanoid is more than `garrisonPostRadius + 2` cells from where it started and none is outside `ComplexRect`.
  5. "charge and inferno turrets stand in the rooms": every thing in `Turrets(map)` is of `turretDefs`, of `Faction.OfMechanoids`, awake, and inside a room; both defs are present; their `building.combatPower` adds up to between 85% and 100% of `turretPoints * threatScale`; every console room has at least one; no room has more than two; none touches a door.
  6. "four mortars stand under open sky, one in each quarter": `Mortars(map).Count == mortarCount`; each is inside `ComplexRect`, in a different quarter of it, in a room with no console; its own cells and the cells around them are unroofed; every room is still reachable (Task 1 check 5 again).
  7. "the mortars hold their fire for the first hour, then shell the team": at landing no mortar is `Initiated`; `mortarDelayHours * 2500` ticks later every mortar is, and within 600 more ticks at least one has a valid `CurrentTarget` that is a crew member or a crew pod.
  8. "each mechanoid that dies takes an hour off, and a turret does not": killing a mechanoid with `Kill` lowers `CountdownTicksLeft` by 2,500 (within 5); so does one that dies of `HediffDefOf.BloodLoss` at severity 1, and so does a boss. Destroying a turret takes nothing off. A mechanoid of the player's faction dying on the map takes nothing off.
  9. "the garrison and the turrets are awake even after the mechanoid faction was switched off": set `Faction.OfMechanoids.deactivated = true`, tick 300, assert no garrison mechanoid is asleep and every turret and mortar's `CompCanBeDormant.Awake` is true, while a home-map mechanoid of the same faction, spawned for the check, is deactivated; then restore the flag.
  10. "a save made during the countdown loads with the same time left and the posts kept": `Reload`; afterwards `CountdownTicksLeft` is within 600 of the saved value, the state is `Countdown`, the turret and mortar counts are unchanged, and check 4 holds again.
  11. "the countdown is on screen": `Alert_SkipGateCountdown.GetReport().active` is true in `Countdown`, false in `None`, and its label contains the time left.
  12. A `Shot("garrison")` with god mode's fog off, zoomed out over the complex.
- [ ] **Step 2:** Add empty members, run `QUICK=1`. Expected: FAIL "the garrison is at full strength, bosses included".
- [ ] **Step 3: Implement the garrison.**
  - `KindAllowed`: `RaceProps.IsMechanoid && isFighter && allowInMechClusters && !isBoss`.
  - `MakeMechanoids(points)`: `PawnUtility.GetCombatPawnKindsForPoints(KindAllowed, points)`, each generated with `PawnGenerator.GeneratePawn(kind, Faction.OfMechanoids)`.
  - `SpawnGarrison`:
    - One of each kind in `garrisonBosses`, each in a different console's room. They are always there, whatever the difficulty.
    - Ordinary mechanoids worth `garrisonPoints * threatScale` minus the bosses' combat power (none if that is below zero), spread over the rooms in proportion to room area, each on a standable room cell.
    - All of them in one lord with `LordJob_MothershipGarrison(assaultNow: false)`.
  - `LordToil_HoldPosts.UpdateAllDuties`: a pawn that has no `Defend` duty yet gets one focused on its own position with radius `garrisonPostRadius`; a pawn that has one keeps it.
  - `LordJob_MothershipGarrison.CreateGraph`: `LordToil_HoldPosts`, then `LordToil_AssaultColony` on the memo; with `assaultNow`, the assault toil is the start. There is no other transition, so they never flee or give up. `Notify_PawnLost` calls `Notify_MechanoidDied` when the condition is `Killed`, which the game reports for every death whatever caused it.
  - A Harmony postfix on `CompMechanoid.Deactivated` (the getter): when the result is true and `SkipGateMothership.IsMothership(parent.MapHeld)`, make it false. The turrets use the same comp, so this covers them.
- [ ] **Step 4: Implement the turrets** in `SpawnTurrets`, all of `Faction.OfMechanoids`, spawned with `GenSpawn.Spawn`.
  - Mortars first, so the turrets go around them. Split `ComplexRect` into quarters (with four blocks, each block is a quarter). Deal `mortarCount` mortars round the quarters; each goes in the room with no console whose centre is nearest its quarter's centre, on a cell where its 2 by 2 footprint fits and touches no door. Remove the roof over the footprint and one cell around it. Set its `CompInitiatable.initiationDelayTicksOverride` to `mortarDelayHours * 2500`.
  - Close-range turrets: buy from `turretDefs` at random until `turretPoints * threatScale` is spent, counting `building.combatPower`. The first go one to each console room, the rest to random other rooms with no mortar, at most two to a room, each on a cell where the footprint fits and touches no door.
  - Called from the arrival's long event, before `SpawnGarrison`, so mechanoids are not placed on turret cells.
- [ ] **Step 5: Implement the countdown.**
  - `Notify_MechanoidDied`: in state `Countdown`, take `hoursPerKill * 2500` ticks off `countdownEndTick`.
  - The game component's tick, in `Countdown`: when no time is left, set the state to `Frenzy`. The attack itself is Task 5.
  - `Alert_SkipGateCountdown`: active in `Countdown`, pointing at the mothership map, critical priority, label from `Alert_Countdown`.
- [ ] **Step 6:** Run the full test command. Expected: all PASS. Look at `garrison.png`: turrets in the rooms, four mortars under openings, a boss beside each console.
- [ ] **Step 7:** Commit "Mothership garrison: 10,000 points times the threat scale, with the three bosses at the consoles, charge and inferno turrets and four auto mortars, holding for a 24-hour countdown that every kill shortens; rebuilt assemblies".

### Task 5: The frenzy and the console drops

**Files:**
- Modify: `Source/Ending/MothershipAssault.cs`, `Source/Ending/SkipGateMission.cs`, `Source/Ending/SkipGateSelfTest.cs`, both Keyed files

**Interfaces:**
- Consumes: `LordJob_MothershipGarrison`, `MakeMechanoids`, `Notify_ConsoleHacked`, `ConsolesHacked`, `Alert_SkipGateCountdown` (Tasks 2 and 4).
- Produces:
  - `MothershipAssault.Frenzy(Map map)` and `MothershipAssault.DropReinforcements(Map map, Thing console, float share)` returning `List<Pawn>`.
  - On the mission: `void StartFrenzy()` and `void Notify_AllConsolesHacked()`. In this stage `Notify_AllConsolesHacked` calls `EndMission(SkipGateEnd.ShutdownPlaceholder)`, which Task 6 defines; until Task 6 it only sends the `Stage2End` letter.
  - Keys: `BOR_SkipGate_Frenzy_Label/Text`, `BOR_SkipGate_Alert_Frenzy`, `BOR_SkipGate_Drop_Label/Text` ({0} hacked, {1} total), `BOR_SkipGate_Stage2End_Label/Text`.

- [ ] **Step 1: Write the failing checks:**
  1. "the first console brings a quarter of the garrison down beside it": after `HackNow()` on one console during the countdown, within 600 ticks new mechanoids worth 22% to 25% of the garrison's points are on the map, each within 20 cells of that console, none of them a boss, with the `Drop` letter.
  2. "the drop attacks at once and its deaths shorten the countdown": the new mechanoids' lord is in its assault toil while the garrison's is still holding posts; killing one of them takes an hour off.
  3. "when the countdown ends every mechanoid attacks": after "end countdown", within 120 ticks the state is `Frenzy`, the `Frenzy` letter arrived, every hostile mechanoid's lord is in the assault toil, and within 3,000 ticks at least one garrison mechanoid has left `ComplexRect`. The alert's label is the `Alert_Frenzy` text.
  4. "the second console brings 40%, awake, after the mechanoid faction was switched off": with `deactivated` set as in Task 4, hack the second console in `Frenzy`; mechanoids worth 36% to 40% arrive, none asleep, all assaulting. Restore the flag.
  5. "a save made during the frenzy loads still attacking": `Reload`; the state is `Frenzy`, `ConsolesHacked` is 2, and every mechanoid's lord is in the assault toil.
  6. "the third console brings nothing down and ends the stage": after `HackNow()` on the last console, no new mechanoids arrive within 600 ticks and the `Stage2End` letter is in the stack.
- [ ] **Step 2:** Run `QUICK=1`. Expected: FAIL "the first console brings a quarter of the garrison down beside it".
- [ ] **Step 3: Implement.**
  - `DropReinforcements`: `MakeMechanoids(garrisonPoints * threatScale * share)`, landed with `DropPodUtility.DropThingsNear` on the console's position (roof punching on, fogged cells allowed, faction mechanoids), in a new lord with `LordJob_MothershipGarrison(assaultNow: true)`.
  - `Notify_ConsoleHacked`: with fewer hacked than `consoleCount`, drop `dropShares[ConsolesHacked - 1]` and send the `Drop` letter; with all hacked, `Notify_AllConsolesHacked()`.
  - `Frenzy(map)`: send the memo to every `LordJob_MothershipGarrison` lord on the map, and put every hostile mechanoid that has no lord into a new assaulting one.
  - `StartFrenzy()`: sets the state, calls `Frenzy`, sends the `Frenzy` letter. The tick calls it when the countdown runs out. The alert stays active in `Frenzy` with the `Alert_Frenzy` label.
- [ ] **Step 4:** Run the full test command. Expected: all PASS.
- [ ] **Step 5:** Commit "Mothership assault: the garrison attacks when the countdown ends, and each hacked console brings reinforcements down beside it; rebuilt assemblies".

### Task 6: Losing and giving up

**Files:**
- Modify: `Source/Ending/SkipGateMission.cs`, `Source/Ending/Mainframe.cs`, `Source/Ending/SkipGateDevTools.cs`, `Source/Ending/SkipGateSelfTest.cs`, both Keyed files

**Interfaces:**
- Consumes: everything above.
- Produces:
  - `enum SkipGateEnd { TeamLost, GivenUp, ShutdownPlaceholder }` and `void EndMission(SkipGateEnd how)` on the mission. Stage 3 replaces the `ShutdownPlaceholder` branch with the win.
  - `bool TeamAlive` on the mission.
  - A "give up the mission" button in `Window_Mainframe`, shown in `Countdown` and `Frenzy`, with a confirmation.
  - Keys: `BOR_SkipGate_Lost_Label/Text` ({0} the names of the dead), `BOR_SkipGate_GiveUp_Label`, `BOR_SkipGate_GiveUp_Confirm` ({0} the names of those still alive), `BOR_SkipGate_GivenUp_Label/Text`.
  - Debug action "Skip Gate: lose mission".

- [ ] **Step 1: Write the failing checks:**
  1. "a downed team is not a lost team": with every crew colonist downed and none dead, after 600 ticks the state is unchanged and the map exists.
  2. "when the last colonist there dies the mission is lost": after killing the crew's colonists, within 300 ticks the state is `None`, no mothership map exists, `Find.World.pocketMaps` has no mothership entry, the `Lost` letter arrived naming them, each is `Dead`, and no "pawns lost because the map closed" letter was sent.
  3. "a team can give the mission up": on a second mission, with the crew alive, the give-up action after its confirmation kills everyone the colony has on the map, closes the map, sends the `GivenUp` letter and leaves the state `None`. The crew's animals and prisoners, if any, are dead too.
  4. "closing the map while looking at it is clean": the losses above happen with the mothership as the current map; afterwards the current map is the colony and no error is logged.
  5. "losing with no colony left is clean": at the end of `NoColony` (Task 3 check 7), kill the crew. Within 300 ticks the state is `None`, `Find.Maps` is empty, the `Lost` letter arrived, no error is logged, and `GameWouldEndWithNobodyHome()` is true.
  6. "a second attempt starts clean": after a loss, `BuildTestShip`, board a colonist, launch and arrive again; the new map is a different `Map`, `ConsolesHacked` is 0, `CountdownTicksLeft` is the full `countdownHours * 2500` (within 600), there is exactly one garrison lord, and the garrison is at full points.
  7. "the placeholder ending closes the mission the same way": hacking all three consoles ends with the `Stage2End` letter, the map closed and the state `None`.
- [ ] **Step 2:** Run `QUICK=1`. Expected: FAIL "when the last colonist there dies the mission is lost".
- [ ] **Step 3: Implement.**
  - `TeamAlive`: any pawn in `Crew` that is a colonist and not dead.
  - The tick, in `Countdown` and `Frenzy`: every 60 ticks, `EndMission(TeamLost)` when `TeamAlive` is false.
  - `EndMission`: collect the names first; kill every player-faction pawn still on the map or in a pod on it; destroy the flyover and the flight if they still exist; `PocketMapUtility.DestroyPocketMap`; send the letter for `how` with no look target when there is no colony; `Reset()`. `Reset` also clears `MothershipMap` and the countdown.
  - The give-up button: a `Dialog_MessageBox` confirmation with the `GiveUp_Confirm` text, then `EndMission(GivenUp)`.
- [ ] **Step 4:** Run the full test command. Expected: all PASS.
- [ ] **Step 5:** Commit "Skip Gate mission can be lost or given up: the team dies, the mothership map closes and another ship can be sent; rebuilt assemblies".

### Task 7: Test plan and final pass

**Files:**
- Modify: `TESTPLAN.md` (add "Skip Gate mission, stage 2" in the shape of the stage 1 part; change the stage 1 lines that say the pods come back)

- [ ] **Step 1:** Write the test plan part. Setup lists the debug actions from Tasks 1 to 6. Sections: the map, the consoles, arrival and landing, the garrison, the bosses and the turrets, the countdown, the frenzy and the drops, losing and giving up, and "things that must still work" (stage 1's launch checks, the vanilla ship ending, ordinary transport pods, Anomaly's pocket maps if Anomaly is loaded). Mark what the self-test covers as *(auto)* and tick nothing.
- [ ] **Step 2:** Run the test command with `rwtest_noodyssey:active` added, and once with Biotech off expecting inactive. Expected: all PASS; with Biotech off, only the six known errors about the subcore encoding coprocessor recipes, if they are still on `main`.
- [ ] **Step 3:** Look at every screenshot the run made. Read every new English and Polish string once in the Keyed files for straight quotes, placeholders that match, and no colon before a clause.
- [ ] **Step 4:** Commit "Test plan for the Skip Gate mission's second stage".
