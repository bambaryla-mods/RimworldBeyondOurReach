# Skip Gate Mission, Stage 3 (The Win) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task (the user runs plans Native). Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Hacking the third console wins the mission: the complex blows up over a few seconds, the screen goes white, the team dies, the mechanoid faction is switched off for good, the credits roll, and the game returns to a colony that remembers it. The Skip Gate launch becomes a normal button, and the website gets its page.

**Architecture:**
- `GameComponent_SkipGateMission` gains two states. `Shutdown` is the timed sequence between the third hack and the end; `Won` is permanent and closes the launch.
- The sequence is driven by game ticks from one saved number (the tick it started), so pausing holds it and a save made in the middle carries on from the same moment. The white fade is set every frame from that number; it does not use the game's real-time fades.
- Where the explosions go and how white the screen is are a small static class, `MothershipShutdown`. The mission calls it.
- A win ends the mission through the same code as a loss (kill whoever is there, drop the flight, close the map), then does what only a win does: faction off, memory, credits, `Won`.

**Tech Stack:** C# (`Source/BeyondOurReach.csproj`, net10.0, builds to `Assemblies/`), Harmony, RimWorld 1.7 XML defs, Keyed and DefInjected strings, the site's Python build (`site/build.py`).

**Spec:** `docs/superpowers/specs/2026-12-21-skip-gate-ending-design.md` (section 7, the stage 3 parts of 8, and stage 3 of section 9). Earlier plans: `2026-12-21-skip-gate-stage-1.md` and `2026-12-21-skip-gate-stage-2.md` in this folder. Their code is in `Source/Ending/` and `Mods/SkipGate/`.

**Testing:** the in-game self-test, `Source/Ending/SkipGateSelfTest.cs` and `Source/Ending/SkipGateSelfTestStage2.cs`, compiled only in Debug.
- Test command: `SELFTEST_TIMEOUT=900 bash "C:/Users/mateusz/AppData/Local/Temp/claude/s/662710171650/scratchpad/verify.sh" rwtest_noodyssey:active` (Debug build; runs with all DLC and without Odyssey expecting the feature active, and without Ideology expecting it inactive; then a Release rebuild). `QUICK=1` without the extra pair runs only the first. If that folder is gone, rebuild it from the "automated run" paragraph in `TESTPLAN.md`.
- The harness has `Step`, `Until`, `Wait`, `Frames`, `Shot(name)`, `Reload(saveName)` and `StopPoint(name)`. `Reload` moves on to the next function in the `afterReload` array in `SkipGateSelfTestSteps.Add`. Static fields of the test survive a reload.
- While the harness waits in `Until` it sets the speed to ultrafast every frame. The shutdown sets it back to normal every tick, so the sequence takes about eight real seconds in a run.
- Do not edit source or XML while a run is in progress: its last step rebuilds Release from whatever is on disk.

**Game code facts**, read in the decompiled 1.7 game. Check each signature again before using it.
- `GameVictoryUtility.ShowCredits(string victoryText, SongDef endCreditsSong, bool exitToMainMenu = false, float songStartDelay = 5f)` adds a `Screen_Credits` window (`forcePause`, `wonGame` true), silences the music for 999 s when a song is given, and starts a 3 s real-time fade to clear. Esc closes the window after a 3 s fade.
- `Screen_Credits` keeps its entries in the private list `creds`; the victory text is `creds[2]`, a `CreditRecord_Text`.
- `GameVictoryUtility.PawnsLeftBehind(IList<Pawn> escaped)` returns one line per free colonist spawned on any map or in a player caravan, leaving out `escaped`; empty when there are none. `GameVictoryUtility.InMemoryOfSection()` returns the vanilla "in memory of" list.
- `ScreenFader.SetColor(Color)` sets the overlay at once and cancels a running fade. `ScreenFader.StartFade` runs on real time, so it keeps going while the game is paused.
- `Find.MusicManagerPlay.ForceFadeoutAndSilenceFor(float time, float fadeoutTime = 10f, bool preventDangerTransition = false)`; `NextSongTimer` is the seconds until the next song.
- `GenExplosion.DoExplosion(IntVec3 center, Map map, float radius, DamageDef damType, Thing instigator, ...)`. Each explosion is a thing of `ThingDefOf.Explosion` on the map while it spreads.
- Odyssey's `CompCerebrexCore.DeactivateCore` is the model: `Faction.OfMechanoids.deactivated = true`, a memory for every living pawn of the player's faction (`DestroyedMechhive`, +8 mood for 30 days; +14 for 60 days for the one who did it), then `ShowCredits(text, song, exitToMainMenu: false, 0f)`.
- `SongDefOf.EndCreditsSong` is in the base game.
- Stage 2's `Patch_MothershipNeverDeactivated` keeps mechanoids on the mothership map running while their faction is switched off.

## Global Constraints

- **Game version:** RimWorld 1.7 only.
- **DLC:** Ideology and Biotech required, Odyssey optional. All XML lives in `Mods/SkipGate`. Nothing in `Common/` may reference it.
- **Dead code without the DLCs:** every C# entry point returns at once when `SkipGateSettings.Def == null`. No `[DefOf]` for these defs; look them up with `DefDatabase<T>.GetNamedSilentFail`.
- **Namespace and folders:** everything goes in the `BeyondOurReach` namespace, in `Source/Ending/`.
- **Load folders:** new files must not share a relative path with a file in another load folder. Every new def file name starts with `SkipGate_`.
- **Text:** straight quotes only, and no colon directly before a clause. Every Keyed string gets an English and a Polish line in `Mods/SkipGate/Languages/{English,Polish}/Keyed/BOR_SkipGate.xml`. Def labels and descriptions get Polish DefInjected. The text below is a draft for the user to review.
- **Released in Task 3, not before:** `SkipGateUtility.EndingBuilt` stays `false` through Tasks 1 and 2.
- **Art:** no new textures or sounds. Explosions, the fade, the credits and the song are the game's own.
- **Combat Extended:** nothing here adds weapons, turrets or pawn kinds. The explosions use the base game's `Bomb` damage.
- **Commits:** plain messages in the repo's style ("...; rebuilt assemblies"). No AI attribution and no `Co-Authored-By`. Commit `Assemblies/BeyondOurReach.dll` together with the source. Never stage `Mods/AdaptiveStorageFramework/Defs/StorageBuildings/Bauxes/Bauxes_ThingDef.xml`, `.vscode/` or `docs/weapon_sounds.csv`.
- **Save safety:** all saved fields are new names. `SkipGateState` values are only appended. A save made on stage 2 with a team at the mothership must load and be winnable.

**Fixed by the spec:** the order of the win (normal speed and silence, explosions over a few seconds, white, deaths, faction off, credits without leaving to the main menu, map closed, back at the colony); the credits name the faction, everyone who flew, then those who stayed, then the vanilla "in memory of" list; "mech slayers" is text only; the colony's own mechanoids keep working; the vanilla escape stays.

**Numbers this plan picks** (new fields of `SkipGateSettingsDef`, set in `Mods/SkipGate/Defs/SkipGate_Settings.xml`):

| Field | Value | Why |
|---|---|---|
| `shutdownTicks` | 480 | eight seconds at normal speed: "a few seconds", long enough to see several blasts |
| `shutdownFadeTicks` | 180 | the last three seconds go white, as long as the vanilla ship's fade |
| `shutdownBlastInterval` | 30 | a blast every half second, 16 in all |
| `shutdownBlastRadius` | 7.9 | "large": between a high-explosive shell (2.9) and an antigrain warhead (14.9) |

Not in the settings def:
- The memory is `BOR_SkipGate_MechSlayers`, +12 mood for 60 days, one per pawn. Odyssey gives +8 for 30 days for the same deed without the loss of a team.
- The credits song is the base game's `EndCreditsSong`, with the game's default five-second delay.
- Blasts alternate: even ones (the first included) 6 to 18 cells from a living team member, so the player sees the complex going up around the team; odd ones in a random room. With no team member left alive, all are in random rooms.
- During the shutdown the team cannot give up and cannot lose: the win is already theirs.
- The self-test's "no colony left" part now ends in a win instead of a loss. Both go through the same ending code, and the loss with a colony is still tested.

**Text drafts** (`{0}` is the player faction's name):

| Key | English | Polish |
|---|---|---|
| `BOR_SkipGate_AtMothership_Shutdown` | The last console is hacked. The mothership is tearing itself apart around the team. | Ostatnia konsola została zhakowana. Statek-matka rozpada się wokół drużyny. |
| `BOR_SkipGate_Credits_Intro` | The last console went dark, and the mothership tore itself apart around the ones who had silenced it.\n\nAcross the galaxy the mechanoids are shutting down. Hives stop building. War machines stand where they stood and do not move again.\n\n{0} will forever be known as the mech slayers. | Ostatnia konsola zgasła, a statek-matka rozpadł się wokół tych, którzy go uciszyli.\n\nW całej galaktyce mechanoidy się wyłączają. Ule przestają budować. Machiny wojenne stoją tam, gdzie stały, i już się nie poruszą.\n\nFrakcję {0} już zawsze będzie się nazywać pogromcami mechanoidów. |
| `BOR_SkipGate_Credits_Team` | They went through the Skip Gate and did not come back | Przeszli przez Wrota Skoku i nie wrócili |
| `BOR_SkipGate_Credits_Stayed` | They stayed, and live on in the world this made | Zostali i żyją dalej w świecie, który z tego powstał |
| `BOR_SkipGate_Closing` | The mainframe hears nothing. Every mechanoid signal it ever tracked has stopped, at the mothership and everywhere else.\n\nThe Skip Gate closed behind the team and will not open again. {0} will be remembered as the mech slayers. | Komputer główny niczego nie słyszy. Każdy sygnał mechanoidów, jaki kiedykolwiek śledził, ucichł, na statku-matce i wszędzie indziej.\n\nWrota Skoku zamknęły się za drużyną i już się nie otworzą. Frakcja {0} zostanie zapamiętana jako pogromcy mechanoidów. |
| thought label | mech slayers | pogromcy mechanoidów |
| thought description | Our people went through the Skip Gate and shut the mechanoids down, everywhere and for good. They did not come back. Nobody here will forget what they did. | Nasi przeszli przez Wrota Skoku i wyłączyli mechanoidy, wszędzie i na dobre. Nie wrócili. Nikt tutaj nie zapomni, co zrobili. |

## Review Focus

- **Saving and loading during the shutdown and after the win.** A save made between blasts must carry on from the same tick and still end in the win; a save made after it must load as won, with the launch still gone. Covered by Task 1 Step 1 (check 6) and Task 2 Step 1 (check 7).
- **The whole team dies during the shutdown,** from a blast or a mechanoid, before the screen is white. The mission must still be won, not lost. Covered by Task 1 Step 1 (check 4).
- **The player pauses during the fade.** The white must hold where it is and not finish on its own while nothing else moves. Covered by Task 1 Step 1 (check 7).
- **Nobody stayed home.** The win must run with no colony map left: no error, no "stayed" heading in the credits, no map afterwards, and the game free to end the normal way. Covered by Task 2 Step 1 (check 8).
- **The mechanoids were already switched off by Odyssey's cerebrex core.** The win must still roll its credits and give its memory, and the faction stays off. Covered by Task 2 Step 1 (check 8).

---

### Task 1: The shutdown

**Files:**
- Create: `Source/Ending/MothershipShutdown.cs`
- Modify: `Source/Ending/SkipGateSettings.cs`, `Mods/SkipGate/Defs/SkipGate_Settings.xml` (the four fields above)
- Modify: `Source/Ending/SkipGateMission.cs`, `Source/Ending/Mainframe.cs` (`MissionStatusText`), `Source/Ending/SkipGateDevTools.cs`
- Modify: `Source/Ending/SkipGateSelfTest.cs` (the `afterReload` array), `Source/Ending/SkipGateSelfTestStage2.cs`
- Modify: both Keyed files (`BOR_SkipGate_AtMothership_Shutdown`)

**Interfaces:**
- Consumes: `GameComponent_SkipGateMission` (`State`, `Crew`, `MothershipMap`, `ConsolesHacked`, `EndMission`), `SkipGateMothership.Rooms(map)`, `SkipGateUtility.CanGiveUp`, `Alert_SkipGateCountdown` (stage 2).
- Produces:
  - `SkipGateState.Shutdown`, appended after `Frenzy`.
  - `SkipGateEnd.Won` in place of `ShutdownPlaceholder`. In this task it still ends the mission the old way, with the placeholder letter; Task 2 makes it the win.
  - `GameComponent_SkipGateMission.StartShutdown()` (public; does nothing unless the state is `Countdown` or `Frenzy`), `int ShutdownTicksDone` (0 outside `Shutdown`), saved field `borSkipGateShutdownStart`.
  - `static class MothershipShutdown` with `IntVec3 BlastCell(Map map, int index, List<Pawn> team)`, `void Blast(Map map, IntVec3 cell)` and `float FadeAlpha(int ticksDone, SkipGateSettingsDef settings)` (0 until `shutdownTicks - shutdownFadeTicks`, then rising evenly to 1 at `shutdownTicks`).
  - Debug action, category `BOR`: "Skip Gate: win mission". It calls `StartShutdown()`, or shows the same refusal message as "lose mission" when no team is at the mothership.

- [ ] **Step 1: Write the failing checks.** In `AfterFrenzyReload`, replace everything from the unnamed step that hacks the last console down to (not including) `AfterMission(t)`. Add a new function `AfterShutdownReload` to the end of the `afterReload` array and move the `AfterMission(t)` call to its end.
  1. "the third console starts the shutdown, at normal speed, with no drop": in one step, note the team and the number of drop letters, set the speed to ultrafast, hack the last console with `HackNow()`, then require `Mission.State == SkipGateState.Shutdown`, `Find.TickManager.CurTimeSpeed == TimeSpeed.Normal`, `Find.MusicManagerPlay.NextSongTimer >= 30f` and no new `BOR_SkipGate_Drop_Label` letter.
  2. "while it shuts down nobody can give up, no alert counts down and the mainframe says so": `!SkipGateUtility.CanGiveUp`, a new `Alert_SkipGateCountdown().GetReport().active` is false, no team member's gizmos hold the give-up command, and `SkipGateUtility.MissionStatusText()` equals the translated `BOR_SkipGate_AtMothership_Shutdown` and does not contain "BOR_SkipGate".
  3. "the complex blows up around the team first": an `Until` of 60 ticks for a thing of `ThingDefOf.Explosion` on the mothership map within 20 cells of a living team member.
  4. "the team dying now does not lose the mission": kill every team member, `Wait(70)`, then the state is still `Shutdown`, no `BOR_SkipGate_Lost_Label` letter exists, and a new explosion has appeared since (in a room, with nobody left to be near).
  5. `Shot("shutdown")`, then remember `Mission.ShutdownTicksDone` in a static field and `Reload("borselftest-shutdown")`.
  6. In `AfterShutdownReload`, "a save made during the shutdown carries on from the same moment": state `Shutdown`, and `ShutdownTicksDone` within 10 of the remembered value.
  7. "the screen goes white at the end, and holds while the game is paused": wait until `ShutdownTicksDone` is past `shutdownTicks - shutdownFadeTicks / 2`; read `ScreenFader`'s current colour with `HarmonyLib.Traverse` and require white with alpha strictly between 0 and 1; pause, `Frames(30)`, and require the same alpha and the same `ShutdownTicksDone`; unpause.
  8. "when the sequence ends, so does the mission": an `Until` of `shutdownTicks + 120` ticks for `Mission.State == SkipGateState.None`, recording the highest alpha seen; then require that alpha to have reached 0.9, `MotherMap == null`, the current map to be the colony, and `MothershipShutdown.FadeAlpha(0, settings) == 0f`. Keep the old check that the placeholder letter arrived, as its last line.
- [ ] **Step 2:** Add `SkipGateState.Shutdown`, `SkipGateEnd.Won`, an empty `StartShutdown()`, `ShutdownTicksDone` returning 0, and `MothershipShutdown` with `FadeAlpha` returning 0. Run `QUICK=1` on the test command. Expected: FAIL "the third console starts the shutdown, at normal speed, with no drop".
- [ ] **Step 3: Implement `MothershipShutdown`.** `Blast` is a `Bomb` explosion of `shutdownBlastRadius` with no instigator, plus a camera shake when that map is on screen. `BlastCell` follows the alternation rule above and always returns a cell inside the map.
- [ ] **Step 4: Implement the sequence in the mission.**
  - `StartShutdown()`: state `Shutdown`, remember the tick, set normal speed, `ForceFadeoutAndSilenceFor(60f, 2f, true)`, jump the camera to the mothership map.
  - `Notify_ConsoleHacked` calls it when the last console is hacked, and so does the tick's existing "all consoles hacked" check (that is what finds a hack again after a load). Remove `Notify_AllConsolesHacked`. Nothing explodes inside the hacker's own job: the first blast is on the next tick.
  - Tick, while `Shutdown`: hold the speed at normal or below; a blast when `(ShutdownTicksDone - 1) % shutdownBlastInterval == 0`; once `ShutdownTicksDone >= shutdownTicks`, set `pendingEnd = SkipGateEnd.Won` (it is not saved, so a save made on the last tick finds it again).
  - `GameComponentUpdate`, while `Shutdown`: `ScreenFader.SetColor` white at `FadeAlpha`. When the mission ends, start a 3 s fade back to clear (Task 2's credits start that fade themselves). `DebugReset` sets the overlay clear at once if it interrupts a shutdown; `Reset` does not touch it.
  - The loss check and the 250-tick upkeep (late mechanoids joining the frenzy, the replacement ship overhead) keep running only where they do now; the frenzy upkeep also runs during `Shutdown`.
  - `EndMission` accepts `Shutdown` for `Won` only, and `Countdown` or `Frenzy` for the other two.
  - `FinalizeInit` treats `Shutdown` as "at the mothership". `Reset` clears the start tick. `ExposeData` saves it.
- [ ] **Step 5:** `MissionStatusText` returns the new line for `Shutdown`. Add the key in both languages. Add the debug action.
- [ ] **Step 6:** Run the full test command. Expected: "SELF-TEST: all passed; Release assembly rebuilt". Look at `shutdown.png` in the `rwtest` folder: at least one explosion is in view on the mothership map.
- [ ] **Step 7:** Commit "Skip Gate mission: the third console starts the shutdown, with explosions across the complex and a fade to white before the mission ends; rebuilt assemblies".

### Task 2: The win

**Files:**
- Create: `Mods/SkipGate/Defs/SkipGate_Thoughts.xml` (`ThoughtDef` `BOR_SkipGate_MechSlayers`), `Mods/SkipGate/Languages/Polish/DefInjected/ThoughtDef/SkipGate_Thoughts.xml`
- Modify: `Source/Ending/SkipGateMission.cs`, `Source/Ending/Mainframe.cs`, `Source/Ending/SkipGateShip.cs` (the launch gizmo)
- Modify: `Source/Ending/SkipGateSelfTest.cs` (the `afterReload` array), `Source/Ending/SkipGateSelfTestStage2.cs`
- Modify: both Keyed files (add the three credits keys and `BOR_SkipGate_Closing`; remove `BOR_SkipGate_Stage2End_Label` and `BOR_SkipGate_Stage2End_Text`)

**Interfaces:**
- Consumes: `SkipGateEnd.Won`, `SkipGateState.Shutdown`, `StartShutdown()` (Task 1); `SkipGateDevTools.BuildTestShip(IntVec3 center, Map map)` and the test's `LaunchButton()` helper (stage 1).
- Produces:
  - `SkipGateState.Won`, appended after `Shutdown`.
  - `SkipGateUtility.VictoryCredits(GameComponent_SkipGateMission mission)` returning the credits text: the intro with the faction's name, a blank line, the team heading and one indented line per human of the player's faction in `mission.Crew` (living or dead, `LabelCap`), then, only when `PawnsLeftBehind(mission.Crew)` is not empty, the stayed heading and those lines, then `InMemoryOfSection()`.
  - `MissionStatusText()` returns the translated `BOR_SkipGate_Closing` with the faction's name for `Won`.

- [ ] **Step 1: Write the failing checks.** Two changes to Task 1's checks first. In `AfterFrenzyReload`, the step that hacks the last console kills one team member before the hack if more than one is alive, so the team has a member who fell before the last console. In `AfterShutdownReload`, check 8 waits for `SkipGateState.Won` and loses its placeholder-letter line. Then, in `AfterShutdownReload`, in place of the direct `AfterMission(t)` call:
  1. "the win: the team is dead, the mothership is gone and the game is back at the colony": every team member dead, `MotherMap == null`, no `WorldObject_SkipGateFlight` in the world, the current map is the colony, and none of the letters `BOR_SkipGate_Lost_Label`, `BOR_SkipGate_GivenUp_Label` exists.
  2. "the mechanoids are switched off, and the colony's own keep working": `Faction.OfMechanoids.deactivated`; a `Mech_Lifter` made for the player's faction and spawned at the colony does not report `CompMechanoid.Deactivated`. Destroy it afterwards.
  3. "the credits roll over the game and name the faction, the whole team and those who stayed": a `Screen_Credits` window is open with `wonGame` true, `exitToMainMenu` false and `EndCreditsSong`; its victory text (read with `Traverse`) contains the player faction's name, the `LabelCap` of every team member including the one who fell first, the `LabelCap` of a free colonist at the colony, and the team heading before the stayed heading; it does not contain "BOR_SkipGate".
  4. `Shot("credits")`, then close the credits window.
  5. "those at home remember it": a free colonist at the colony has the memory `BOR_SkipGate_MechSlayers`.
  6. "the mainframe has its closing line and the Skip Gate launch is gone": `MissionStatusText()` equals the translated `BOR_SkipGate_Closing` with the faction's name; build a test ship at the colony with `BuildTestShip` and require `LaunchButton()` to be null while both findings are known and the vanilla launch command is still on the core.
  7. `Reload("borselftest-won")`. New function `AfterWonReload`, appended to the `afterReload` array: "a save made after the win loads still won": state `Won`, `Faction.OfMechanoids.deactivated`, the closing line, no launch button. Then an unnamed step sets `Faction.OfMechanoids.deactivated = false` and calls `Mission.DebugReset()`, a check "the dev reset clears the win" requires state `None`, and `AfterMission(t)` follows.
  8. In `NoColony`, replace everything from the unnamed step that kills the last colonist to the end: set `Faction.OfMechanoids.deactivated = true`, call `Mission.StartShutdown()`, wait `shutdownTicks + 120` ticks for `Won`, then "winning with no colony left and the mechanoids already off: no map is left, the credits name nobody as staying, and the game may end": `Find.Maps.Count == 0`, the credits window is open, its text has the team heading and the colonist's name and no stayed heading, the colonist (alive until the end of the sequence here) is dead, the faction is still off, and `GameWouldEndWithNobodyHome()`. Close the credits window.
- [ ] **Step 2:** Add `SkipGateState.Won` and a `VictoryCredits` that returns an empty string. Run `QUICK=1`. Expected: FAIL at the `Until` for `Won`.
- [ ] **Step 3: The defs and text.** The thought as described above, with its Polish file keyed the way BOR's other Polish `ThoughtDef` files key a stage. The four Keyed strings from the drafts table, in both languages; remove the two `Stage2End` keys from both.
- [ ] **Step 4: The win in `EndMission`.** For `Won`, in this order: build the credits text while the crew list and the map still exist; kill whoever the colony has there, drop the flight and close the map as a loss does; `Reset()`; state `Won`; switch the mechanoid faction off if there is one; give the memory to every living pawn of the player's faction that has a mood; `GameVictoryUtility.ShowCredits(text, SongDefOf.EndCreditsSong, exitToMainMenu: false)`. No letter. The `default` branch with the placeholder letter goes.
- [ ] **Step 5: After the win.** `FinalizeInit` leaves `Won` alone (it has no flight and no map to look for). The launch gizmo is not offered when the state is `Won`. In `Window_Mainframe` the trail-cold paragraph is not shown when the state is `Won`.
- [ ] **Step 6:** Run the full test command. Expected: "SELF-TEST: all passed; Release assembly rebuilt". Look at `credits.png`: the credits text is readable over the colony, starting with the intro.
- [ ] **Step 7:** Commit "Skip Gate mission can be won: the team dies with the mothership, the mechanoids shut down for good, the credits roll and the colony remembers; rebuilt assemblies".

### Task 3: Release, and the written record

**Files:**
- Modify: `Source/Ending/Mainframe.cs`, `Source/Ending/SkipGateShip.cs`, `Source/Ending/SkipGateSelfTest.cs`
- Modify: both Keyed files (remove `BOR_SkipGate_LaunchNotYet`)
- Modify: `TESTPLAN.md`, `docs/superpowers/specs/2026-12-21-skip-gate-ending-design.md`

**Interfaces:**
- Consumes: the launch gizmo's `Won` condition (Task 2).
- Produces: nothing later tasks use. `SkipGateUtility.EndingBuilt`, `LaunchOffered` and `LaunchReadyText()` no longer exist.

- [ ] **Step 1: Write the failing check.** In `SkipGateSelfTest.cs`, replace the step "while the ending is unfinished and dev mode is off, there is no launch button and the mainframe does not promise one" with "with dev mode off the launch button is still there": with `Prefs.DevMode` false (restored in a `finally`), `LaunchButton()` is not null.
- [ ] **Step 2:** Run `QUICK=1`. Expected: FAIL "with dev mode off the launch button is still there".
- [ ] **Step 3:** Remove `EndingBuilt`, `LaunchOffered` and `LaunchReadyText()`. The gizmo's condition is both findings and not `Won`; the mainframe window shows `BOR_SkipGate_LaunchReady` in the good tone. Remove `BOR_SkipGate_LaunchNotYet` from both languages.
- [ ] **Step 4: Text check.** Run a one-off comparison of the key names in the English and Polish `BOR_SkipGate.xml`. Expected: the same set in both, and no `Stage2End` or `LaunchNotYet` key in either. Read every string this plan added once more, in both languages, against the text rules.
- [ ] **Step 5: `TESTPLAN.md`.**
  - Stage 1: the Setup line and the two list items that say the launch button needs dev mode now say it is a normal button.
  - Stage 2: the introduction no longer says there is no win.
  - A new part, "Test plan: Skip Gate mission, stage 3 (the win)", in the form of stage 2's: setup, the new dev button, the screenshots `shutdown` and `credits`, and a checklist with *(auto)* on what the run checks. By hand: the look and sound of the blasts, the silence, the white, the credits song, the grief and the memory on colonists at home, a save and load in the middle, a win with nobody at home, a win after Odyssey's core was destroyed, and that mechanoid raids, clusters and boss calls no longer come while the colony's own mechanoids work.
- [ ] **Step 6: The spec.** Change the status line to say all three stages are built. In section 7, add one sentence on how the explosions are staged, with the four numbers. Strike the dev-only launch from section 9 and from call 17.
- [ ] **Step 7:** Run the full test command. Expected: "SELF-TEST: all passed; Release assembly rebuilt".
- [ ] **Step 8:** Commit "Skip Gate launch is a normal button now that the mission can be won; test plan and design updated; rebuilt assemblies".

### Task 4: The website page

**Files:**
- Create: `site/content/skip-gate.md`
- Modify: `site/build.py` (`NAV`: in the `Tech` group, after `buildings`, add `("skip-gate", "The Skip Gate")`)

**Interfaces:**
- Consumes: the def names `BOR_Ship_SunsteelBeam`, `BOR_SolarDropPod`, `BOR_Research_SolarDropPods`; the page helpers `things(...)` and the `<details class="spoiler tier-solar" markdown="1">` form used in `site/content/tenebral-road.md`.
- Produces: the page `skip-gate.html` and its card on the home page.

- [ ] **Step 1:** Run `python site/build.py --strict`. Expected: exit code 0 and no problems listed. This is the state to return to.
- [ ] **Step 2: Write the page.** Front matter: a one-sentence `summary` that gives nothing away beyond "a second ending for Solar colonies", and `card: icon:BOR_SolarDropPod,BOR_Ship_SunsteelBeam`.
  - Outside the spoiler box: what it is in two or three sentences, that it needs Ideology and Biotech (Odyssey optional), that it starts at the solar fluid simulation array, and `things("BOR_Ship_SunsteelBeam", "BOR_SolarDropPod")`. Then one line saying the rest is spoilers.
  - Inside the box, under short headings: the three findings and which boss gives which; the ship and what the pods carry; the three-day flight; the mothership (the 24-hour countdown and the hour each kill takes off it, the three consoles and what the first two bring down, the garrison's points per difficulty as stage 2's test plan lists them); what winning costs and what it changes; that a lost team can be followed by another ship.
  - Every number on the page is one the settings def holds today. Write for players, in the voice of the other pages in `site/content/`.
- [ ] **Step 3:** Run `python site/build.py --strict`. Expected: exit code 0, no problems listed, and the build output holds `skip-gate.html` with one `<details class="spoiler tier-solar">` and both item cards.
- [ ] **Step 4:** Commit "Site: the Skip Gate page, with the mission behind a spoiler box".
