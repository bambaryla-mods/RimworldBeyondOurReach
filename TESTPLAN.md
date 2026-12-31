# Test plan: neutronium scanning

Nothing in this list has been run yet. The code builds, but none of it has been played. Tick each box as you confirm it in the game.

- Design: `docs/superpowers/specs/2026-12-02-neutronium-scanning-design.md`
- Plan: `docs/superpowers/plans/2026-12-02-neutronium-scanning.md`

## Setup

- Turn on dev mode and god mode, and show dev gizmos.
- Keep a save from before this update that has neutronium deposits and at least one condenser built over one.
- Have colonists with low (0 to 2) and high (15 to 20) Intellectual and Mining.

Dev tools added for these tests:

| Where | Tool | What it does |
|---|---|---|
| Condenser | DEV: Deposit 1M | Gives the condenser a deposit of 1,000,000 |
| Condenser, with a deposit | DEV: Deposit 1k left | Leaves 1,000 in the deposit |
| Condenser | DEV: Unpowered 2499 ticks | Sets the unpowered counter one tick short of the hour |
| Debug actions, BOR | Neutro radar self-check | Checks the size range, ring sizes and a found and a lost ping; says "ok" |

## 1. Old deposits are gone

- [ ] Run the debug action **Neutro radar self-check**. It says "ok".
- [ ] Start a new colony. The deep resource overlay shows no neutronium anywhere.
- [ ] Load the old save. The overlay shows no neutronium, and one letter explains that the deposits collapsed.
- [ ] Save and load again. No second letter.
- [ ] A vanilla or BOR deepdrill on that map finds no neutronium.

## 2. Condensers

- [ ] The condensers in the old save load with no errors. They say "No deposit", and their console spot is on the south side.
- [ ] Place each of the three condensers. Each can be rotated and its picture stays upright. The console spot shows on the side you chose. Placement no longer needs a deposit under it.
- [ ] On a condenser next to a tank, press **DEV: Deposit 1M**. Neutronium flows in: the solar condenser makes about 48,000 a day, the kwazaari about 96,000 and the umbral about 187,000. The tank's per-day readout counts it.
- [ ] Take the tank away while it holds a deposit. Nothing drops on the ground; the condenser says it has no tank and waits, and the deposit doesn't go down.
- [ ] With every tank full, the condenser says it is waiting for storage and the deposit doesn't go down.
- [ ] Press **DEV: Deposit 1k left**. It runs dry, a message says so, and the tab offers Detect again.

## 3. Power and moving

- [ ] Switch off a condenser that holds a deposit. Its inspect text counts down to losing it.
- [ ] Switch it back on before the hour is up. It keeps the deposit, and the countdown resets.
- [ ] Press **DEV: Unpowered 2499 ticks**, then switch it off. A tick later the deposit is lost, with a message.
- [ ] Cut the power for under an hour. The deposit stays. (A solar flare outlasts the hour unless shields cover the condenser.)
- [ ] Minify a condenser that holds a deposit and place it again. It has no deposit.
- [ ] If you have Odyssey: fly a gravship with a condenser that holds a deposit. After landing, the deposit is gone.

## 4. Scanning

- [ ] Open the **Neutro** tab on a condenser with no tank on its network. Detect is greyed out, and its tooltip says to connect a tank.
- [ ] Connect a tank. Press **Detect**. Every free colonist is listed with their skills, those who can scan first and best first.
- [ ] Colonists who can't scan are greyed out with the reason: busy, can't do mining or intellectual work, skills adding up to under 10, can't reach the console, or someone else using the condenser.
- [ ] On an umbral condenser, colonists who aren't Umbral are greyed out as unable to use it.
- [ ] Pick a colonist. They walk to the console. The radar says it is waiting, then the sweep starts when they arrive.
- [ ] Close the tab while they walk over. They stop and do something else.
- [ ] Close the tab while they scan. They leave.
- [ ] Draft them, or let them get very tired or urgently hungry. They leave.
- [ ] Switch the condenser off while they scan. They stop, and the radar says there is no power.
- [ ] The radar shows no deposits, with or without dev gizmos. Sweep the cursor around until you pass over one. A moment later a ping sounds as a cyan ring appears, grows, then turns amber and drifts slowly as it shrinks.
- [ ] Keep the cursor inside the ring until it closes. A chime sounds, a message gives the size, the condenser starts extracting, and the colonist leaves.
- [ ] Hold the cursor still where the ping started. With a good scanner, the drifting ring usually leaves the cursor behind.
- [ ] Leave the ring while it shrinks. A buzz sounds, a red flash shows, and "Recalibrating..." fills the middle for 5 seconds with no pings. Afterwards the same spot gives no ping: that deposit is gone.
- [ ] Move the cursor off the radar while it shrinks. The deposit is lost.
- [ ] Pause during a ping. The ring disappears at once and the radar says it is paused. Unpause: no ring, and the spot it was on no longer pings, because every deposit has moved. No recalibration.
- [ ] Pause during recalibration. After unpausing, the recalibration finishes its 5 seconds.
- [ ] A dialog that pauses the game (a quest offer, say) pops up during a ping. The same happens as for a pause.
- [ ] Start a raid near the condenser while a colonist scans. They leave the console.
- [ ] Remember where a ping came from, close the tab and open it again. That spot no longer pings: the deposits are in new places.
- [ ] A colonist at 5 in both skills gets rings only a few pixels across. One at 20 in both gets rings about a quarter of the radar across, and every ring is the same size whatever the deposit.
- [ ] Catch a few deposits. Most are a few million or less, and big ones are rare.
- [ ] Press **Abandon deposit** and confirm. The deposit is gone, and Detect is back.
- [ ] The tab reads well in the UI theme you play with.

---

# Test plan: Orientis pod healing, harvest pacts, pacts of the light

Nothing in this list has been run yet. The code builds, but none of it has been played. Tick each box as you confirm it in the game.

- Design: `docs/superpowers/specs/2026-11-29-orientis-healing-harvest-pacts-light-pacts-design.md`
- Plan: `docs/superpowers/plans/2026-11-29-orientis-healing-harvest-pacts-light-pacts.md`

## Setup

- Turn on dev mode and god mode.
- Make a pawn Orientis: debug actions, Pawns, **Make Orientis**.
- Build a meditation pod, a meditation cache, a blessing bench and an offerings bench.
- Fill the cache: select it and press **DEV: Fill**.
- Hurt a pawn with the debug tools **Damage** and **Remove body part**.

Dev buttons added for these tests:

| Where | Button | What it does |
|---|---|---|
| Meditation pod, while a part regrows | DEV: finish regrowing part | Finishes the part now |
| Blessing bench, no pact running | DEV: next light pact deed | Picks the deed the next pact asks for |
| Blessing bench, pact running | DEV: complete light pact | Keeps the pact |
| Blessing bench, pact running | DEV: fail light pact | Breaks the pact |
| Blessing bench, pact running | DEV: 100 ticks left | Lets the pact expire |
| Pacts tab, dev gizmos shown | DEV: Complete pact / Expire pact | Same as above |

## Making an Orientis

- [ ] With empty caches the offerings bench's **Make an Orientis** is greyed out and says there is no meditation power.
- [ ] With some power, press it. Only pawns of the colony who are not Orientis can be picked: no Umbral, prisoner, guest or animal.
- [ ] A colonist with crafting work comes to the bench and works for an hour with a progress bar. The chosen pawn never does it themselves, and neither does a tenebral or Umbral pawn.
- [ ] Draft the worker halfway, then let them go. The work carries on from the same point. The same after a save and load.
- [ ] At the end a short golden beam strikes the chosen pawn with a deep impact and no thunder. They glow, are Orientis and have the manifest ability, and a letter says so. Every cache is empty.
- [ ] Do it to a pawn with a tenebral arm and tenebral armor. The arm is natural with a golden scar, and the armor is gone.
- [ ] Press **Cancel making an Orientis** partway. The pawn is unchanged and the caches keep their power.

## 1. Pod healing

- [ ] Load a save made before this update that already has a meditation pod. The pod has the **Heal** button and heals.
- [ ] Right-click the pod with a hurt Orientis pawn and choose to heal. The pawn walks in and is no longer drawn.
- [ ] Right-click with a pawn who is not Orientis. The option is greyed out and says only Orientis pawns can be healed.
- [ ] Right-click with a healthy Orientis pawn. The option is greyed out and says there is nothing to heal.
- [ ] With less than 50 meditation power stored, the option is greyed out and says how much is needed.
- [ ] While a pawn is inside, the stored power drops by about 1,200 a day and the pod's inspect text shows the patient.
- [ ] Wounds close much faster than outside the pod (5 times).
- [ ] A pawn with only wounds comes out on their own once they are healed. This is the bug fixed late: before the fix they would have stayed in forever.
- [ ] A pawn downed by blood loss stays in until the blood loss is gone, then comes out on their feet.
- [ ] Remove a hand and an arm. The arm regrows first. The inspect text shows the part and its progress.
- [ ] Press **DEV: finish regrowing part**. The part is back, with a permanent golden scar, and a message says so.
- [ ] Without the dev button, a part takes about 2 days.
- [ ] The pawn comes out when nothing is left to heal or regrow, with a message.
- [ ] Empty the caches while a pawn is inside. The pawn is put out with the power message.
- [ ] Press **Eject** while a pawn is inside. The pawn steps out.
- [ ] Deconstruct the pod with a pawn inside. The pawn lands on the map, alive.
- [ ] Destroy the pod with a pawn inside (debug **Destroy**). Same result.
- [ ] Uninstall the pod with a pawn inside. Same result.
- [ ] Old scars and diseases are not healed.

## 2. Ordering and carrying

- [ ] Press **Heal** on the pod. The window lists the Orientis pawns on the map, with their wounds and missing parts.
- [ ] Press **Heal** on a pawn who can walk. They walk in and the window closes.
- [ ] Down an Orientis pawn and order them in. A colonist carries them to the pod and lays them in it.
- [ ] With no colonist able to carry, the order is refused with a message.
- [ ] Let an Orientis pawn meditate in the pod, then order a patient in. The meditator stands up and the patient goes in.
- [ ] While the pod holds a patient, nobody starts meditating in it and its shield is down.
- [ ] After the patient leaves, pawns meditate in the pod again and the shield can be raised.
- [ ] Save and load with a patient inside, mid-regrowth. The patient is still inside and the progress is kept.

## 3. Harvest pacts

- [ ] The dark mirror's Pacts tab lists **harvest yield I**, **II** and **III**, with the crystalline joint as their icon.
- [ ] They show in the research tree and overlap nothing.
- [ ] **II** needs **I**, and **III** needs **II**.
- [ ] Without any of them, a harvest gives 10 crystalline joints.
- [ ] Finish **I** (debug **Finish research**). The harvest button's description says 15 and a harvest gives 15.
- [ ] Finish **II**, then **III**. 20, then 25.
- [ ] The umbral research gate does not list them as needed.
- [ ] Righteous Slaughter is unchanged.

## 4. Light research rewards

- [ ] The research tree shows three **cache capacity** and four **offering quality** projects, with "Pact of the Light" as their cost, overlapping nothing.
- [ ] With a blessing bench standing, they show no missing-bench warning.
- [ ] They do not show in the dark mirror's Pacts tab.
- [ ] Finish **cache capacity I**. Each cache holds 1,500. Then **II** and **III**: 2,000, then 2,500.
- [ ] A cache built before finishing them also grows.
- [ ] Finish **offering quality: good**. The offerings bench's next weapon is good quality. Check armor too.
- [ ] Finish up to **legendary**. The bench makes legendary items.

## 5. Making and ending a light pact

- [ ] The blessing bench has a **Pacts** tab. A bench that is not yours does not.
- [ ] With no pact running, the tab says so and lists **Touch of the holy** first, then the research.
- [ ] **Make pact** on a research opens a list of Orientis colonists. Downed or unreachable ones are greyed out with the reason.
- [ ] With no Orientis colonist on the map, the list says so.
- [ ] Confirm. The pawn walks to the bench and communes with gold flashes and a progress bar.
- [ ] A pawn can be blessed at the same bench while another communes.
- [ ] When the communion ends, a letter names the deed and the 15-day limit, and the quest shows in the quests tab.
- [ ] The tab now shows the pact, its deed, a progress bar, the time left and **Abandon pact**.
- [ ] While a pact runs, every other row is greyed out with "already under way".
- [ ] A dark pact at the mirror can run at the same time.
- [ ] Press **DEV: complete light pact** on a cache pact. The research finishes and a letter says so.
- [ ] **Touch of the holy**: pick a pawn, then one of their body parts. Complete the pact. That part has the lasting blessing.
- [ ] Ask for a second touch with the same pawn. The part already touched is not offered, the others are. Complete it: the pawn now has two touches.
- [ ] A pawn with every part touched is greyed out in the list.
- [ ] Press **DEV: fail light pact**. A golden beam strikes every cache on the map, each is emptied, nothing is damaged, and a letter names the reason.
- [ ] Press **DEV: 100 ticks left** and wait. The pact expires the same way.
- [ ] **Abandon pact** asks to confirm, then fires the beam.
- [ ] Destroy the blessing bench, then fail a pact. The caches on every home map are struck.
- [ ] Fail a pact with no cache built. The letter says there was no cache to strike.
- [ ] Kill the pawn of a touch pact. The pact ends quietly: no reward, no beam.
- [ ] Give the pawn of a touch pact a bionic over the chosen part. The pact ends quietly.
- [ ] Send the pawn of a touch pact away in a caravan. The pact keeps running.
- [ ] Save and load with a pact running. The pact, its progress and its time left are kept.

## 6. Counting the deeds

Pick each deed with **DEV: next light pact deed**, make a pact, then do the deed.

- [ ] **Tend enemies:** tend a captured raider. The count goes up by one. Tending the same raider again adds nothing. Five different enemies keep the pact.
- [ ] **Tend enemies:** tending a colonist or a friendly guest adds nothing.
- [ ] **Release prisoners:** release a prisoner. The count goes up. Two keep the pact.
- [ ] **Release prisoners:** arrest one of your own colonists and release them. Nothing is added.
- [ ] **Gift to a faction:** gift silver from the comms console or a caravan. The count rises by the value given. 1,500 keeps the pact.
- [ ] **Gift to a faction:** a gift by transport pod counts too.
- [ ] **Tame animals:** tame a wild animal. The count goes up. Recruiting a prisoner adds nothing.
- [ ] **Heal outsiders:** install a bionic on a prisoner. The count goes up.
- [ ] **Heal outsiders:** a failed surgery adds nothing.
- [ ] **Heal outsiders:** a peg leg over a prisoner's healthy leg adds nothing. An implant counts.
- [ ] **Heal outsiders:** a bionic on one of your own colonists adds nothing.
- [ ] **Bury the dead:** bury a human corpse in a grave. The count goes up. A sarcophagus counts too.
- [ ] **Bury the dead:** dig the same corpse up and bury it again. Nothing is added.
- [ ] **Bury the dead:** an animal corpse adds nothing.
- [ ] **Aid an ally:** the pact names a friendly settlement. Gift food and medicine there by caravan. The count rises by their value.
- [ ] **Aid an ally:** silver or weapons given there add nothing. Food given to a different settlement adds nothing.
- [ ] **Free a slave** (Ideology, with a slave): the pact names the slave. Emancipate them. The pact is kept.
- [ ] **Free a slave:** emancipating a different slave does nothing.
- [ ] **Free a slave:** kill the named slave. Without Expeditions, the pact ends quietly.
- [ ] With no prisoner in the colony and without Expeditions, **release prisoners** never comes up.
- [ ] Without Ideology or without a slave, and without Expeditions, **free a slave** never comes up.

## 7. Expeditions

Load the Expeditions mod for these.

- [ ] For each of the eight deeds, the matching "pact:" site is on the expeditions board the moment the pact opens, with the pact's time left as its deadline.
- [ ] The pact letter names that expedition.
- [ ] The site goes when the pact ends.
- [ ] A successful expedition keeps the pact.
- [ ] A partial success pays half of what is owed.
- [ ] For gift and aid pacts, the report line counts in silver.
- [ ] With no prisoner in the colony, **release prisoners** can come up, and the labor camp site is offered.
- [ ] With no slave, and even without Ideology, **free a slave** can come up. It reads "Free a slave" with no name, and the slave camp site is offered.
- [ ] With a slave named, kill them. The pact carries on as "Free a slave" and the camp still pays it.
- [ ] The relief column is only offered for the pact's named settlement, and that settlement's relations are unchanged afterwards.
- [ ] Nobody freed at the labor camp or slave camp joins the colony.
- [ ] Send the pawn of a touch pact out with a squad. The pact keeps running.
- [ ] Abandon a pact while a squad is out on its site. On return the report says the pact had ended, and nothing is paid.
- [ ] Do the same, then make a new pact with the same deed before the squad returns. The squad does not pay the new pact.
- [ ] A pawn who gets the touch from an expedition during their own touch pact: the pact ends quietly.
- [ ] Without the Expeditions mod, no letter mentions an expedition and the game loads with no errors.

## 8. Fixes from the code review

- [ ] **Gravship (Odyssey):** put a patient in a pod on a gravship and launch. The patient travels with the ship, still inside the pod, and healing carries on after landing.
- [ ] **Last colonist:** with one free colonist in the colony, put them in the pod. No "everyone is gone" letter arrives while they heal.
- [ ] **Order refused:** let a pawn meditate in the pod, then order in a patient who cannot get there. The meditator is not disturbed.

## 9. Things that must still work

- [ ] Dark pacts: make one, complete one, fail one. The mirror's Pacts tab looks the same apart from the three new rows.
- [ ] Umbral pacts still work.
- [ ] Blessings at the blessing bench still work.
- [ ] Meditating, the meditation shield, the holy forge and the offerings bench still work.
- [ ] The dark pact expedition sites still appear and pay.
- [ ] The game loads with no red errors, with and without Ideology, Biotech and Expeditions.

## 10. One thing to check in the tenebral pod

- [ ] Put a hurt tenebral pawn in the dark mirror's pod in healing mode and wait for the wounds to heal. The pawn should be put out on their own. *(auto)*

The tenebral pod did have the bug that was fixed in the Orientis pod: a pawn inside a pod doesn't clear healed wounds on their own, so the pod never saw them as healed and kept them inside. It was fixed on 2026-12-30; see "Test plan: dark mirror healing and Umbral regrowth" at the end.

# Test plan: Skip Gate mission, stage 1 (findings and ship)

This is the first of three stages: the findings, the ship and the launch. Three days after the launch the ship arrives at the mothership, which is the second stage (its test plan follows this one).

Nothing in this list has been played by hand. Items marked *(auto)* were checked by an automated run inside the game (see the end of Setup), on a fresh quick-test colony. Tick each box as you confirm it in the game.

- Design: `docs/superpowers/specs/2026-12-21-skip-gate-ending-design.md`
- Plan: `docs/superpowers/plans/2026-12-21-skip-gate-stage-1.md`

## Setup

- Mods: Ideology and Biotech on. Odyssey is optional; run sections 4 and 5 once with it and once without.
- Turn on dev mode and god mode.
- Build and power a solar fluid simulation array.
- Spawn the three bosses' corpses: debug actions, **Spawn pawn**, a diabolus, a war queen and an apocriton, then kill each. Their corpses start forbidden; allow them.
- The **Launch through the Skip Gate** button is an ordinary button. It does not need dev mode.

Dev buttons added for these tests:

| Where | Button | What it does |
|---|---|---|
| Solar array | DEV: Grant finding DropPods / Mothership / SkipGate | Records that finding as if the corpse had been analyzed |
| Solar array | DEV: Forget findings | Clears all three findings and the first talk |
| Solar array, ship in flight | DEV: Arrive now | Ends the three days at once |
| Solar array, mission running | DEV: Reset mission (crew in flight is lost) | Ends the mission and destroys the flight with everyone in it |
| Ship computer core, dev gizmos shown | DEV: Skip Gate launch, no checks | Launches without any of the checks |
| Debug actions, BOR | Skip Gate: build test ship (clears 29x29) | Click a spot at least 16 cells from the map edge. Clears a square there and builds a complete ship with a sunsteel beam and six solar drop pods, reactor running, all three findings and the pod research granted, supplies beside it. Only a crew is missing |

The automated run: build the Debug configuration (`dotnet build Source/BeyondOurReach.csproj -c Debug`) and start the game with `-quicktest -borselftest -borselftestexpect=active -borselftestout=<result file> -savedatafolder=<an empty folder with its own Config>`. It writes one PASS or FAIL line per check, every red error the game logged, and closes the game. Use `-borselftestexpect=inactive` with Ideology or Biotech off. Rebuild Release afterwards; the run is compiled out of it.

## 1. Findings and research

- [ ] Select a boss corpse. It has an **Analyze...** button. A centipede corpse does not. *(auto)*
- [ ] With no solar array the order is refused with the reason shown. *(auto)* The same with an unpowered one.
- [ ] A forbidden corpse cannot be ordered. Allow it and the order works.
- [ ] A colonist carries the corpse to the array and works on it. With Intellectual 10 this takes about four hours. *(auto)*
- [ ] When they finish, a letter arrives, named after the boss ("Diabolus analyzed"), and the corpse is still there. *(auto)*
- [ ] The same corpse cannot be analyzed again. *(auto)* A second corpse of the same boss cannot either.
- [ ] **Solar drop pods** research is locked until the diabolus is analyzed. *(auto)* The research screen says why.
- [ ] The war queen gives the mothership finding and the apocriton gives the Skip Gate finding. *(auto)*
- [ ] The colonist doing the analysis does not need to be a mechanitor.
- [ ] Read the three letters in Polish.

## 2. The mainframe

- [ ] The powered array has a **Talk to the mainframe** button. Unpowered, it is greyed out with the reason. *(auto)*
- [ ] Pick a colonist. They walk to the array and a window opens. *(auto)*
- [ ] The first talk opens with a longer introduction that names the colonist and the three bosses. *(auto, with a screenshot)* Later talks open with the short one.
- [ ] With nothing found, all three rows say what is still needed. *(auto, with a screenshot)*
- [ ] Each finding turns its row into what was learned. *(auto, with a screenshot)*
- [ ] With the mothership and the Skip Gate found, the window says the launch is possible. With one missing, it names which.
- [ ] With dev mode off the ship's computer core still has the Skip Gate button. *(auto)*
- [ ] Deactivate the mechanoids (Odyssey: finish the mechhive, or remove the mechanoid faction in a test world) with a finding still missing. The window says the trail has gone cold, and the button is still there. *(auto)*
- [ ] While a ship is in flight, the window says so and how long is left.
- [ ] The window uses the Solar look and fits the screen at 1280×720.

## 3. Sunsteel docking beam and solar drop pods

- [ ] After **Solar drop pods** research, the Ship category has the sunsteel docking beam and the solar drop pod.
- [ ] The beam looks exactly like the vanilla structural beam (it has no texture or tint of its own yet). A ship built with it instead of the vanilla beam is not told a beam is missing. *(auto)*
- [ ] A solar drop pod can only be placed touching a sunsteel docking beam, on any of its sides. Against a vanilla beam or in the open it is refused with the reason. *(auto)*
- [ ] It cannot be placed under a roof.
- [ ] A pod has **Load** and no launch button, and needs no pod launcher. *(auto)*
- [ ] One pod holds 450 kg. Select four and load them as a group: one dialog, 1800 kg. *(auto)*
- [ ] Colonists haul the cargo and the chosen colonists board. Cancelling the load puts everything back out. *(auto)*
- [ ] Deconstruct the beam a loaded pod is docked to. The pod stays, with its contents.
- [ ] Read the beam's and the pod's names and descriptions in Polish.

## 4. Launch checks

- [ ] The ship's computer core shows **Launch through the Skip Gate** only once the mothership and the Skip Gate are both found. *(auto)*
- [ ] The button is greyed out, with every reason listed, when: a ship part is missing, the reactor is cold or still warming up, no solar drop pod is docked, a pod is still being loaded, no colonist is aboard, or someone is in one of the ship's cryptosleep caskets. *(auto)*
- [ ] It never asks for a cryptosleep casket. *(auto)*
- [ ] Cargo alone is not a crew: a pod with only items does not make the button live. *(auto)*
- [ ] Press the button. The confirmation lists who is aboard and the cargo mass, and warns that nobody comes back. **Go back** changes nothing. *(auto)*
- [ ] With Odyssey, the confirmation names anyone aboard who is not protected against vacuum. Without Odyssey that line is absent.
- [ ] With a ship already in flight, a second ship's button says a mission is running. *(auto)*
- [ ] Select pods of the ship together with a pod that is not on it and load them as one group. While anything for that group is still on its way, the launch is refused. *(auto)*

## 5. Launch and flight

- [ ] Confirm the launch. The ship, its docked pods and everything in them leave the map. Nothing else does: a pod docked to another ship, or to no ship, stays. *(auto)*
- [ ] The crew is gone from the colonist bar's map group and the colony does not count them as lost or dead. No "died" thoughts or letters.
- [ ] Put every colonist aboard and launch. The game does not show its "everyone is gone" letter during the three days. *(auto, by taking everyone who stayed off the map for one check; not by waiting three days)*
- [ ] A letter says the ship has passed the gate and when it arrives (three days). *(auto)*
- [ ] Nothing shows on the world map for the flight.
- [ ] During the flight, send ordinary transport pods or a shuttle from another map to the home colony, zoomed in close on the world map. The colony can be picked as the destination. *(auto: the colony is what the game finds under the cursor)*
- [ ] Save during the flight and load. The mission, the crew and the time left are unchanged. *(auto)*
- [ ] After three days (or **DEV: Arrive now**), the ship arrives at the mothership (stage 2, section 3). *(auto)*
- [ ] In a world with no mechanoid faction the gate leads nowhere: the pods land near the colony's drop spot with the crew and cargo, a letter explains, and the mission is over. *(auto)*
- [ ] No time passed aboard: hunger and rest are what they were at launch, and food has not spoiled further. *(auto)*
- [ ] Abandon the colony map while the ship is in flight. The ship still arrives at the mothership. *(auto)* In a world with no mechanoid faction, the pods land at another colony if one stands, and with no colony at all the arrival waits.
- [ ] Once a mission is over, a new ship can be launched. *(auto)*

## 6. The launch sequence

- [ ] The take-off sound plays and the camera moves to the ship's climb.
- [ ] The whole ship lifts off in the shape it was built, its shadow shrinking. *(auto, with a screenshot)*
- [ ] It leaves the way its engines push it: an engine pushes the way it faces, so a ship with its engines facing north climbs north, and the gate opens ahead of it. *(auto: all four ways)*
- [ ] Each engine burns two flames, one over each of its two nozzles (the grilles at its back end), on top of the engine and not under it. *(auto: the place; the look by screenshot)*
- [ ] Build a ship with its engines facing east and launch it. It leaves to the east, flames at the west end of the engines. With engines facing different ways it goes the way most of them face.
- [ ] The solar pods keep their pale tint as the ship rises. *(auto, with a screenshot)*
- [ ] Build a ship in an odd shape: an L, pods on both sides of a beam, beams turned both ways. It rises in exactly that shape.
- [ ] The air ripples around the ship, more often as it climbs. Then the gate opens ahead of it as a skip, like the skip psycast but as large as the ship: a flash, the skip's sound, a dark hole with the air bent around it. The ship shrinks into the hole, the hole closes after it, and the ship is gone. Then the letter. *(auto: the gate stays open until the ship is through; the look by screenshot)*
- [ ] At speed 3, the game drops to normal speed when the launch starts. Pausing freezes the ship in the air.
- [ ] Switch to the world map during the launch. No errors, and the letter still arrives. *(auto)*
- [ ] Save while the ship is halfway up and load. It carries on from the same height and finishes. *(auto)*
- [ ] Launch a ship close to the north edge of the map. No errors.

## 7. Things that must still work

- [ ] The vanilla ship ending: a ship with caskets and a vanilla structural beam launches and ends the game as before. A ship with no beam at all is still told it lacks one. *(auto for the report and the button, not for the ending)*
- [ ] A vanilla ship that also has a sunsteel beam and solar pods can still use the vanilla launch.
- [ ] Ordinary transport pods load and launch from a pod launcher as before. *(auto: their parts are unchanged)*
- [ ] The strange-signals button on the solar array still works.
- [ ] Data drive analysis at the solar array still works.
- [ ] With Ideology off, the game loads with no red errors, the array has only its old buttons and a ship's computer core has only the vanilla ones. *(auto: no red errors, no mainframe on the array, no beam, pod or research)*
- [ ] With Biotech off, the same. *(auto: nothing from this feature loads. The game does log six red errors about the solar and quasar subcore encoding coprocessor recipes, which come from the implant defs, were there before this work, and are not part of it.)*
- [ ] Load a save from before this update. No errors, and the mission starts idle.

# Test plan: Skip Gate mission, stage 2 (the mothership)

This is the second of three stages: the arrival at the mothership, its garrison, the countdown, the three consoles, and how a mission is lost. Hacking the third console wins it; that is the third stage, whose test plan follows this one.

Nothing in this list has been played by hand. Items marked *(auto)* were checked by the automated run described in stage 1's Setup, on a fresh quick-test colony at threat scale 1. Tick each box as you confirm it in the game.

- Design: `docs/superpowers/specs/2026-12-21-skip-gate-ending-design.md`
- Plan: `docs/superpowers/plans/2026-12-21-skip-gate-stage-2.md`

## Setup

- Mods: Ideology and Biotech on. Odyssey is optional. With it the mothership is in vacuum; run sections 3 and 4 once with it and once without.
- Turn on dev mode. Use a save you do not mind losing: a mission kills its team.
- The quick way to a mission: debug action **Skip Gate: build test ship**, load colonists and supplies into its solar drop pods, press **Launch through the Skip Gate** on the computer core, then **Skip Gate: arrive now**. Send at least one colonist who can hack, and with Odyssey put everyone in vacsuits.
- The garrison follows the difficulty's threat scale. Check the numbers on at least two difficulties:

| Difficulty | Threat scale | Garrison points (bosses included) | Turret points |
|---|---|---|---|
| Peaceful | 0.10 | 1,000, but the three bosses are always there: the garrison is the three of them alone, worth 1,700 | 250: one turret, in a console's room |
| Community builder | 0.30 | 3,000 | 750 |
| Adventure story | 0.60 | 6,000 | 1,500 |
| Strive to survive | 1.00 | 10,000 | 2,500 |
| Blood and dust | 1.55 | 15,500 | 3,875 |
| Losing is fun | 2.20 | 22,000 | 5,500 |

Dev buttons added for these tests (debug actions, category BOR, unless another place is named):

| Button | What it does |
|---|---|
| Skip Gate: arrive now | Ends the three-day flight at once |
| Skip Gate: generate mothership map (no crew) | Makes a mothership map with its consoles and shows it. It has no garrison, no turrets and no mission, and a console hacked there only shows a short message. The map stays in the save; a mission flown later gets a map of its own and is not disturbed by it *(auto)* |
| Skip Gate: hack next console | Hacks the next unhacked console at once: on the mission's map, or with no mission on a map made with the button above |
| Skip Gate: end countdown | The countdown runs out at the next tick |
| Skip Gate: lose mission | Ends the mission as lost: everyone the colony has at the mothership dies and the map closes |
| Solar array: DEV: Reset mission | Now also closes the mothership map. Whoever is there is left to the game, which reports them lost |

Screenshots from the automated run: `mothership-map`, `flyover`, `garrison`, `mainframe-give-up`.

## 1. The map

- [ ] The mothership is a 250×250 map of bare rough slate with nothing growing or living on it, and a plasteel complex about 130 cells across in the middle. *(auto, with a screenshot)*
- [ ] Making it takes several seconds behind a loading screen that says "Coming out of the Skip Gate...". *(auto: about 7 seconds)*
- [ ] Every room of the complex can be reached through its doors, and the doors belong to the mechanoids. *(auto)*
- [ ] There is no loot inside: no crates, no shelves, nothing to carry off. *(auto)*
- [ ] The rooms are furnished, a different kind from room to room: rechargers along the walls, rows of chemfuel generators with power cells, a ship reactor in a large room, comms consoles with sensor clusters, mech gestators with subcore encoders and band nodes. About a quarter of the rooms and all the corridors are bare. *(auto: that the machinery is there, the mechanoids' own, and blocks no door; the look by screenshot)*
- [ ] None of the machinery can be used: selecting a comms console or a gestator there offers the team nothing.
- [ ] Shoot a chemfuel generator until it is destroyed. It explodes, and others beside it may follow.
- [ ] A row of ship engines stands outside along the west face of the hull, each against the wall with its nozzle end pointing away, none in front of a door. *(auto, with a screenshot)*
- [ ] The inside is hidden until the team sees into it. *(auto)*
- [ ] With Odyssey the whole map is in vacuum. Without it there is air. *(auto)*
- [ ] Spend a day there. No raid, trader, visitor or weather event arrives.
- [ ] The mothership does not show on the world map, and the colonist bar shows the team in a group of its own.

## 2. The consoles

- [ ] There are three consoles, each in a room of its own, far apart and away from the outer wall. *(auto)*
- [ ] A console cannot be damaged, destroyed, claimed or deconstructed. *(auto: damage and the claim setting)*
- [ ] Hacking one takes twice as long as an ancient terminal. *(auto)*
- [ ] A colonist who is able to hack can start on it. *(auto)* One with Intellectual disabled cannot.
- [ ] The launch confirmation warns when nobody aboard can hack. *(auto)*
- [ ] A hacker who walks away and comes back carries on from where they stopped.
- [ ] A hacked console is counted once and cannot be hacked again. *(auto)*
- [ ] Read the console's name and description in Polish.

## 3. Arrival and landing

- [ ] When the flight ends, the loading screen shows, then the mothership is on screen with the game paused and a letter, "The mothership", that gives the time left and the number of consoles. *(auto)*
- [ ] The ship crosses the map along the south edge from west to east, small, in the shape it was built, trailing smoke, and lets its pods go one after another. *(auto, with a screenshot)*
- [ ] It is turned so that it flies the way its engines push it, engines at the back with their flames, whichever way it was built. *(auto: the turn; the look by screenshot)*
- [ ] If the ship overhead is lost before the pods are out (dev: destroy it), another takes its place within a few seconds, lets everyone go, and one letter says the ship is gone. *(auto)*
- [ ] The pods come down in a line along the south edge, and everyone and everything aboard is out. *(auto)*
- [ ] Hunger, rest and food freshness are what they were at launch. *(auto)*
- [ ] The ship flies on past the east edge and is gone with a flash and a distant explosion that can be heard wherever on that map the camera is, and a letter says there is no way back. *(auto: the letter, the sound and that the ship is gone)*
- [ ] Save while the ship is crossing and load. It carries on and the rest of the pods come down. *(auto)*
- [ ] With every colonist aboard, the game does not call the colony lost, in flight or at the mothership. *(auto)*
- [ ] The mainframe's window says the team is at the mothership and how long the mechanoids will hold. *(auto)*
- [ ] With Odyssey, a colonist without a vacsuit starts taking vacuum burns at once and is down within the hour. One in a vacsuit is fine.
- [ ] Read the two arrival letters in Polish.

## 4. The garrison, the bosses and the turrets

- [ ] The garrison is worth the points in the table above for the difficulty, bosses included. *(auto at threat scale 1)*
- [ ] One diabolus, one war queen and one apocriton each stand in a different console's room. *(auto)*
- [ ] The ordinary mechanoids are spread over many rooms, awake, and none is outside the complex at the landing. *(auto, with a screenshot)*
- [ ] While the team stays out of sight they keep to their posts and do not come out to the landing site. *(auto, over 2,000 ticks and again after a load)*
- [ ] Walk into a room. Its mechanoids fight: the ones with guns stay near their posts, the ones without charge.
- [ ] Charge and inferno turrets are worth the turret points in the table, inside and outside together. In the rooms: at least one in each console's room, at most two in a room, none against a door, and every console can still be walked up to. *(auto)*
- [ ] About 30% of those points stand outside: turrets in the open two or three cells from the hull, spread round it, none in front of a door. They are visible from the landing. *(auto)*
- [ ] Walk the team towards the complex. The outside turrets open fire when it comes into their range, not before.
- [ ] Four auto mortars stand inside the complex, one in each quarter, each under a hole in the roof and none in a console's room. *(auto)*
- [ ] Mech cluster buildings are scattered through the rooms, none in a corridor, in a console's room or against a wall. At threat scale 1: two birthers, two capsules, two drop beacons, three low-shields, two high-shields, eight unstable power cells, eight mini-slugger turrets and 24 mech nodes. *(auto)*
- [ ] Without Royalty only the mini-slugger turrets and the mech nodes are there, and nothing about the rest shows in the log. *(auto)*
- [ ] Each capsule and beacon has a proximity alarm in its room. Walk a colonist up to one: the capsules and beacons within 40 cells wake, and their mechanoids hold posts like the garrison. *(auto)* Killing one takes an hour off the countdown. *(auto)*
- [ ] A birther's mechanoid joins the garrison. *(auto)* Capsules, beacons and birthers still work when Odyssey's cerebrex core was destroyed before the mission. *(auto)*
- [ ] Once the countdown has run out, set off a capsule. Its mechanoids attack at once.
- [ ] Shoot an unstable power cell beside mechanoids. The blast hurts them, and the way to the consoles stays open.
- [ ] The mortars are silent for the first hour after the landing. Then they shell the team, wherever it is. *(auto)*
- [ ] With Odyssey, destroy the cerebrex core so the mechanoids shut down, then fly a mission. At the mothership the garrison, the turrets and every later drop are awake, while mechanoids at the colony stay shut down. *(auto, by switching the faction off during the mission)*
- [ ] In that same game, let the war queen see a colonist. She releases war urchins, and no red error appears. *(auto: the release itself)*
- [ ] On Losing is fun the map still runs at a playable speed.

## 5. The countdown

- [ ] From the landing a critical alert shows "Mechanoid assault in" and the time left, starting at 24 hours. Clicking it shows the mothership. *(auto)*
- [ ] Hovering over it shows how many consoles are hacked and what each kill costs. *(auto)*
- [ ] Each mechanoid that dies takes one hour off, whether an ordinary one or a boss. *(auto)*
- [ ] Kill mechanoids near the apocriton. It walks over and brings some back; each one holds a post again where it rose and does not come after the team, and killing it again takes another hour off. *(auto: by bringing one back directly)*
- [ ] A destroyed turret takes nothing off, and neither does one of the colony's own mechanoids dying there. *(auto)*
- [ ] With Odyssey, switch off one of the garrison with a cerebrex node's "deactivate mechanoid". It stays off, and killing it later still takes an hour off. *(auto: by switching it off directly)*
- [ ] Save during the countdown and load. The time left, the posts and the turrets are unchanged. *(auto)*
- [ ] Read the alert in Polish.

## 6. The frenzy and the drops

- [ ] When the countdown runs out (or **Skip Gate: end countdown**), a letter, "Mechanoid assault", arrives, every mechanoid leaves its post and attacks, and the alert changes to "All mechanoids attacking". *(auto)*
- [ ] They come out of the complex after the team wherever it is. *(auto)*
- [ ] They do not fall back, however many of them die.
- [ ] A mechanoid the apocriton brings back during the frenzy attacks with the rest. *(auto)*
- [ ] The mainframe's window says every mechanoid is attacking. *(auto)*
- [ ] Hack the first console during the countdown. A letter, "Reinforcements", arrives and pods come down within 20 cells of that console through holes that open in the roof. No roof falls on anyone. *(auto)*
- [ ] That drop is worth a quarter of the garrison's points and has no boss in it. *(auto)*
- [ ] The dropped mechanoids attack at once while the garrison still holds its posts, and their deaths shorten the countdown too. *(auto)*
- [ ] The second console brings a drop worth 40% of the garrison's points. *(auto)*
- [ ] The third console brings nothing down. It starts the mothership's end instead (stage 3). *(auto)*
- [ ] Save during the frenzy and load. Everything is still attacking and the hacked consoles are still counted. *(auto)*
- [ ] Hack a console with a colonist and not with the dev button. The drop comes when the hack finishes.
- [ ] Read the frenzy and reinforcement letters in Polish.

## 7. Losing and giving up

- [ ] With the whole team downed and nobody dead, the mission goes on. *(auto)*
- [ ] When the last colonist there dies, within a second a letter, "The team is lost", names the dead, the map closes and the view goes back to the colony. The game's own "pawns lost" letter does not appear. *(auto)*
- [ ] Select the solar array at the colony during a mission. It has a **Give up the mission** command that needs no colonist. *(auto)* The mainframe's window has the same button. *(auto, with a screenshot)*
- [ ] Every colonist at the mothership, standing or downed, has the same **Give up the mission** command. Colonists at the colony do not. It is there with the colony abandoned and no array left. *(auto)*
- [ ] The confirmation names who is still alive there. **Go back** changes nothing. *(auto: the names)*
- [ ] Confirm. Everyone the colony has at the mothership dies, animals and prisoners included, the map closes and a letter, "Mission given up", arrives. *(auto)*
- [ ] With no mission at the mothership the command is not there. *(auto)*
- [ ] During the countdown, destroy the mothership's map with the dev tool (Destroy map), once with the team on the ground and once right after arriving, with them still aboard the ship. Within a second the mission ends as given up, with the "Mission given up" letter, and nothing is left in flight. *(auto: with the team aboard)*
- [ ] After a loss the three findings are still known and a new ship can be built and sent. *(auto)*
- [ ] The second mission's mothership is a new one: no console hacked, the full countdown, the full garrison. *(auto)*
- [ ] Abandon the colony during the flight and then lose the team. The mission ends, no map is left, and the game shows its usual ending for a colony with nobody left. *(the automated run now wins the mission at this point instead; see stage 3, section 4)*
- [ ] The colonists who died there get the usual death letters, and colonists at home the usual thoughts.
- [ ] Read the loss letters and the confirmation in Polish.

## 8. Things that must still work

- [ ] Everything in stage 1's sections 4 to 6: the launch checks, the launch, the launch sequence. *(auto)*
- [ ] The vanilla ship ending. *(auto for the report and the button, not for the ending)*
- [ ] Ordinary transport pods load and launch as before. *(auto: their parts are unchanged)*
- [ ] An ancient complex from an Ideology quest still generates with its loot, its shelves and its own doors.
- [ ] With Anomaly loaded, a pocket map of its own (a pit gate's undercave, the labyrinth) still generates, can be left, and raids sized from it are as before.
- [ ] With Odyssey, mechanoids anywhere but the mothership still shut down when the cerebrex core is destroyed. *(auto)*
- [ ] With Ideology off, the game loads with no red errors and has no countdown alert, no mothership and none of the debug actions doing anything. *(auto: no red errors and nothing from the feature loaded)*
- [ ] With Biotech off, the same. *(auto, with the six known red errors about the subcore encoding coprocessor recipes)*
- [ ] Load a stage 1 save with a ship in flight. It arrives at the mothership.

# Test plan: Skip Gate mission, stage 3 (the win)

This is the last of three stages: what happens when the third console is hacked. The mothership comes apart, the team dies with it, the mechanoids shut down for good, the credits roll, and the colony plays on.

Nothing in this list has been played by hand. Items marked *(auto)* were checked by the automated run described in stage 1's Setup, on a fresh quick-test colony. Tick each box as you confirm it in the game.

- Design: `docs/superpowers/specs/2026-12-21-skip-gate-ending-design.md`
- Plan: `docs/superpowers/plans/2026-12-21-skip-gate-stage-3.md`

## Setup

- Mods: Ideology and Biotech on. Odyssey is optional; run section 4's Odyssey item with it.
- Use a save you do not mind losing, and keep a copy from before the last console: a win cannot be undone, and it switches the mechanoids off for the rest of the save.
- The quick way there is stage 2's: build a test ship, load a team, launch, **Skip Gate: arrive now**, then **Skip Gate: hack next console** three times, or the button below.
- Leave at least two colonists at home, and have one of the team die before the last console, so the credits and the thoughts can be checked.

Dev button added for these tests (debug actions, category BOR):

| Button | What it does |
|---|---|
| Skip Gate: win mission | Starts the mothership's end at once, as the third console does, with a team at the mothership |
| Solar array: DEV: Reset mission | Now also clears a win, so another ship can be sent. It does not switch the mechanoids back on |

Screenshots from the automated run: `shutdown`, `credits`.

## 1. The shutdown

- [ ] Hack the third console at triple speed. The game drops to normal speed, the music fades out within two seconds, and no reinforcements come down. *(auto: the speed, the silence being asked for and no drop)*
- [ ] Explosions go off about twice a second for eight seconds: first beside the team, then alternately beside the team and in rooms across the complex. The camera shakes with each. *(auto: the first one beside the team, the places chosen, a screenshot)*
- [ ] Triple speed cannot be switched back on while it lasts. Pausing works.
- [ ] The **Give up the mission** command is gone from the team, the array and the mainframe's window, and the countdown alert is gone. *(auto)*
- [ ] The mainframe says the last console is hacked and the mothership is tearing itself apart. *(auto)*
- [ ] If the whole team dies in these seconds, from a blast or a mechanoid, no "The team is lost" letter comes and the win still follows. *(auto)*
- [ ] In the last three seconds the screen goes white. Pause in the middle of it: the white stays where it is. *(auto)*
- [ ] Save during the explosions and load. They carry on from the same moment, the music stays silent, and the win follows. *(auto)*
- [ ] Watching the colony's map or the world map when the third console is hacked (use the dev button), the view jumps to the mothership. *(auto, from the world map)*
- [ ] Pause in the middle of the white and quit to the main menu. The menu is not white. *(auto: the white is taken off when the menu starts)*
- [ ] How it looks and sounds: are the blasts big enough, is eight seconds the right length?

## 2. The win

- [ ] At the end everyone the colony has at the mothership is dead, animals and prisoners included, the map is closed and the view is back at the colony. No "The team is lost" or "Mission given up" letter comes, and the game's own "pawns lost" letter does not appear. *(auto, but for the game's own letter)*
- [ ] The credits roll on a black screen, the white clears from over them, and the credits song starts after about five seconds. Esc closes them and the game goes on; it does not go to the main menu. *(auto: the credits, the song chosen and no main menu, with a screenshot)*
- [ ] The credits text names the player's faction as the mech slayers, lists everyone of the colony who flew, among them whoever died before the last console, then those who stayed, then the game's own "in memory of" list without the team in it. Nobody is named twice. *(auto)*
- [ ] A colonist of the colony at the mothership who did not fly (born there, or a joiner) is named with the team, not with those who stayed. *(auto)*
- [ ] Have one of the team die, save, load, and then win. The credits still name them. The same goes for a loss: "The team is lost" names the dead after a load. *(auto: the credits)*
- [ ] Read the credits text in Polish, with a faction name that has several words.
- [ ] Colonists at home have the memory "mech slayers" (+12 mood, 60 days), next to the usual grief for the dead. *(auto: the memory)*
- [ ] The dead count as dead colonists in the history and the colonist bar, and get the usual death letters.

## 3. Afterwards

- [ ] The mechanoid faction is switched off: no mechanoid raids, no mech clusters, no crashed ship parts, and a mechanitor's boss calls are refused. Play at least a quadrum on. *(auto: the faction is off, and the storyteller may no longer send a cluster or a ship part)*
- [ ] The colony's own mechanoids keep working. *(auto: a new one of the colony's is not switched off)*
- [ ] Mechanoids already on the colony's map from an earlier raid or cluster stop.
- [ ] The mainframe's window ends with the closing line and names the faction. It offers no launch and does not say the trail has gone cold. *(auto: the line)*
- [ ] A ship's computer core has no **Launch through the Skip Gate** button any more, with the vanilla launch still on it. *(auto)*
- [ ] Save after the win and load: all of the above still holds. *(auto: the state, the faction, the line and the button)*
- [ ] The vanilla ship ending can still be played to its end in the same save.

## 4. Unusual games

- [ ] Send the whole colony, or abandon the colony during the flight, then win. The credits name the team and have no "stayed" heading, no map is left, and the game shows its usual ending for a colony with nobody left. *(auto, up to the game deciding it may end)*
- [ ] With Odyssey, destroy the cerebrex core first, then win. The garrison still fights, the credits and the memory still come, and the mechanoids stay off. *(auto, with the faction switched off by hand in place of the core)*
- [ ] Win with pods still aboard the ship overhead (the dev button, right after arriving). Those aboard die with the rest and nothing is left in flight.
- [ ] With Odyssey's gravship scenario (the one with pursuing mechanoids), win while the grav engine is still there. The "mechanoid threat" warnings and their raids stop. *(auto: the pursuit is called off)*
- [ ] During the explosions, destroy the mothership's map with the dev tool (Destroy map). The mission still ends in the win and the screen does not stay white. *(auto)*
- [ ] In the middle of the white, press **DEV: Reset mission** on the solar array. The mothership closes and the white is gone at once. *(auto)*
- [ ] Win the war ending in the same save, before or after. Neither gets in the other's way.
- [ ] Load a stage 2 save with a team at the mothership and win it.
- [ ] Remove Ideology or Biotech from a save that was won. It loads without red errors from this mod.

# Test plan: the war of light and dark

What the automated tests (`dotnet test Source/Tests/BeyondOurReach.Tests.csproj`) can't reach. None of it has been played by hand yet. Turn dev mode on. The dev actions are under
**BOR War** in the debug menu; **Log the war** prints the state, the clocks and the attacks under way.

## 1. The offer

1. Old save, path chosen long ago (Dark with an Umbral and the ultimate pact done, or Light with three kept pacts).
   Load it: within an hour of game time the offer letter arrives. It can't be right-clicked away. Opened, it is a window
   in the game's own look, or with UI Rethemed in the side's scheme (Tenebral or Orientis).
2. Old save where no path was ever chosen: nothing arrives, and **Log the war** says `NotOffered`.
3. Pick **Not yet**. The Pacts tab of the mirror (or bench) shows **The call to war**; it opens the same letter.
   Once the offer is accepted, the bench's button opens the war screen and shows the chapter. The mirror's asks for an
   umbral war console, until one stands.
4. Pick **Accept the war**. A chapter 1 letter arrives. As the Light it has **Open the war screen**, and the tab button becomes **The war**.
   Accepting is final: there is no way to leave the war, and the offer is never sent again.
5. As the Dark, the **umbral war console** is in the Architect menu only once the war is accepted *(auto)*. Only an Umbral
   builds it. Selected, it has **The war**, which opens the screen *(auto)*, and letters have **Open the war screen** while
   it stands. Take it down with the screen open: the screen closes *(auto)*.
6. Load a save with a Dark war from before the console: the mirror's Pacts tab asks for one, and a click puts it under
   the cursor.

*(auto)*: checked in the running game on 2026-12-31 with the Skip Gate self-test and `-borselftestonly=warconsole`.

## 2. War pacts

1. From the war screen, **Make a war pact**. Pick a pawn; they walk to the nearest mirror or bench and commune.
2. The quest that follows is an ordinary pact quest with the war's reward. Keeping it raises wrath (Dark +2) or lowers it
   (Light -4, +1 intel), and the change is listed on the screen.
3. Let one fail, abandon one, and end one some other way: none of them changes wrath or intel.
4. An ordinary pact kept during the war changes wrath too (Dark +1, Light -2).
5. The reward research never appears in the research tab.

## 3. Crusaders

1. Dark war, **Send a hunter**: a golden beam, one crusader in gold gear with an Orientis weapon, going for one person.
   In their health tab both arms and both legs are touched by the holy.
2. Down them: their weapon and armour are destroyed as they fall. Kill one: a golden beam, and 3 to 8 gold. Nothing of
   theirs can be worn or sold.
3. When their target dies they leave in a beam. Capture one: they stop hunting.

## 4. Attacks

1. **Jump to chapter…** 1: an omen comes with **Omen now** (golden aurora for Dark, black rain for Light) on home maps
   only, never on a space map, with a -4 mood thought and a letter. No attacks are announced on the screen.
2. Chapter 2: **Next attack now** sends a hunter (Light: an Umbral by Harbinger, or a red bolt where it can't land).
   Stopping it lowers Light's wrath by 2.
3. Chapter 3: raids. Beat one (half the raiders killed, downed or caught) and Light's wrath drops by 4. As Dark, every
   dark building wrecked and every Umbral of yours killed during a raid costs 1 wrath, at most 5 a raid.
4. Nobody at home: send every colonist away in a caravan, then **Next attack now**. Nothing happens and nothing errors;
   **Log the war** shows the attack moved a day. Bring them back and it comes.
5. Save in the middle of an attack (a hunter still in its Harbinger, a raid half dead) and load. The attack still ends
   once and counts once.
6. Switch major threats off in the storyteller settings: omens keep coming, the screen says the enemy holds back, and
   no attack comes. Switch them on again and the overdue attack follows. A scenario without raids gets hunters only.
7. Chapter 4: raids come larger, and more often as the wrath climbs.

## 5. The screen

1. Only the chapters reached are named, then one "?" while more are to come. The bar that opens chapters (wrath for the
   Dark, intel for the Light) has a mark for each chapter passed and none for the ones to come. Recent changes list the
   newest first.
2. The next attack is given roughly ("within days"), never as an exact time.
3. The war pact button is greyed out with its reason while someone is communing, or with no mirror or bench. While a war
   pact is under way it becomes **Show the quest**. **Go to the mirror** (or bench) selects it.
4. Both languages: switch to Polish and look over every letter and the screen.
5. Start a new colony without the war: the research screen looks exactly as without the war, nodes in the same places,
   and no "need a research project" alert once everything else is researched.
6. During an attack a pulsing alarm stands above the enemy's panel, and its **Show** button jumps to an attacker.
7. For the Light, **What you know** shows the last two things learned, and nothing about chapters that haven't opened.
8. Turn the UI scale up until the window no longer fits: it scrolls and nothing is cut off.
9. Check the screen, the offer and the tab button both without UI Rethemed and with it.
10. Letters about attacks open in the same style, with **Jump to location** and **Open the war screen**.

## 6. Missions

**Force a mission…** starts one at once, **Next missions now** rolls the next ones, **Finish open missions…** ends them.
Each is a quest with a site on the world map, at most 25 tiles from home. In every one, check that the arrival letter says
what to do, that the war screen shows how it stands, and that the end comes once, with one letter and one line of change.

1. **The seeding** (chapter 1). Dark: right-click the marked ground, plant, hold two days through three waves. The attackers
   go for the crystal. Light: destroy the crystal; its guards are Umbrals.
2. **The calling** (2). Wake the person in a trance; they join and can be taken along. The other side's party comes about
   three hours after arrival. At home the mission ends and a letter asks whether they stay. Dark: they arrive half crystal.
   Light: their psychosis is gone. Try both answers.
3. **The harvest** (3). Dark: bind pilgrims, then reform the caravan; once off the site they can walk, and three have to
   reach home. Light: free three of four in a walled camp; they leave by themselves.
4. **A lesser spire** (4). Dark: six hours to raise, then as the seeding, against crusaders. Light: tear it down while two
   more groups come.
5. **Take one alive** (Light, 2). Vanquishers who go down don't die of it. Capture one, bring them home, right-click them
   there. A Vanquisher caught in a raid counts too.
6. **The broken mirror** (Light, 3). Carry the mirror out of the camp. It is used up on reaching home.
7. **Follow the harbinger** (Light, 4). Searching the engine makes a second site with its own 15 days. The quest goes on.
8. **Allies** (from 3, one asked every five days or so): outlanders and the Empire are defended through three waves; the
   Solar Republic wants a wreck searched; the Kwazaari (only with a powered comm console with the uplink) want a data core
   brought home; pirates send fighters who obey you and leave afterwards; tribals want the beast killed by an Umbral. Won
   allies are listed on the war screen, and nothing says what for. Pirates and tribals won over send no more raids.
9. Not reaching a site in 15 days: Dark loses nothing, Light gains half the mission's worth in wrath. Allies wait.

In the middle of each:

10. Leave by caravan before it is done. Undone, once. Nothing of the mission is left in the colony, and no borrowed
    fighter either. Nobody stays bound or in a trance once the mission is over.
11. Save and load on the site, on the way home, and with the second site open.
12. End the quest from its own tab or with the dev tools: the war goes on and the next mission still comes.
13. An ally's mission open when they turn hostile: it goes away without a word and is offered again once you are at peace.
    An ally already won is shown as turned against you until then.
14. A world without Vanquishers, pirates, tribes or the Empire: missions that need them never come, and nothing errors.
15. A war started with stage 1 gets its first mission within a few days of loading.

## 7. Missions with Expeditions

1. Every open mission is on the board while it is within the range set there, and the war screen has **Send expedition**.
2. Success is worth all of it, Partial half, Failure nothing (for the Light, half its worth in wrath). Allies need a Success.
   The site goes and one letter comes.
3. The beast needs an Umbral in the squad.
4. Go there in person while a squad is on its way: the squad turns back, and the mission is yours.
5. The umbral hunt gives -3 wrath while a Light war runs, and works as before without a war.
6. Without Expeditions: no errors, and no such button.

## 8. The finale, Dark

**Start the finale** opens chapter 5 with the wrath full. **Win an ally…** adds pirates and tribals. **Log the war** has a
line about the last battle.

1. Before chapter 5: nothing on the war screen, in the Architect menu or in any letter speaks of an upload, a dark spire or
   what allies are for (the dev menu does). The dark spire isn't listed under Beyond Our Reach's buildings.
2. Chapter 5 opens with its letter. The war screen shows what to do and a button that puts the spire under the cursor. It
   can't be placed twice, in space, on a gravship, or on ground too soft for it, and no deck can be laid under it later.
   While it is being built the button leads to it.
3. Take the unlit spire down, and burn its frame: nothing is lost but the work, and it can be placed again.
4. Selected, the spire has **Light the spire**. Try it with the wrath under 100, with no Umbral, and with the only Umbral
   downed: greyed out with its reason. Otherwise the battle plan opens. Choose the jobs; an Umbral walks over and lights
   it. Draft them away on the way there: nothing begins, and it can be asked for again.
5. Lit: the sky flares red on every map, a letter, and the bar at the top of the screen. Drag the bar, close it, and bring
   it back from the war screen. Esc and Enter do nothing to it. The spire can't be taken apart any more.
6. An assault comes every 10 hours, seven in all (five with the blood rite), each larger, and none in the last two hours.
   The last brings a champion who takes half the damage others would. Ordinary attacks and omens stay away meanwhile.
7. **Ambush the road**: assaults a third smaller. **Raiding party**: ten pirates who obey you. **Warband**: tribal
   warriors near the edge fight the crusaders and leave your people alone, also while the tribe is hostile to you; they
   leave when the assault is beaten. **Blood rite**: 60 hours in place of 72.
8. Let the spire fall: one letter, wrath down to 60, the allies' fighters walk home, and ordinary attacks come back. Build
   another and light it once the wrath is full again.
9. Hold it to the end (**Skip to the last hour**): the screen goes white, the credits name the colonists, and the game can
   be played on. The war screen says the war is won, no more attacks or missions come, and borrowed fighters go home.

## 9. The finale, Light

1. **Start the finale**: the letter, and a site on the world map. The war screen shows how hard a strike would be today
   and who holds the place. Raise and lower the wrath with **Set wrath…**: the number of defenders follows, and it stays
   still while nothing changes.
2. With Anomaly, part of the defenders are its creatures, on the Umbrals' side. They must not fight each other. Without
   Anomaly there are only Umbrals.
3. Travel there. With allies won over, the battle plan opens by itself and the game waits for it; with none, the strike
   begins at once.
4. Each job once. **Hold the road** and **Intercept harbingers**: that half of the reinforcements never comes; with both,
   none do. **Orbital fire**: three strikes from the bar, aimed at a place you can see. **Supply run**: medicine and
   meals, and anyone downed for an hour is taken home. **Ground troops** and **Cataphract guard**: a shuttle lands, they
   get out and obey you. **Sabotage**: the spire starts with a quarter less health, once in a war; the plan says so the
   next time. **Shuttle assault**: the whole squad stands near the spire at once.
5. Reinforcements come every two hours, by road and by air in turn, about twice as many at full wrath as at none. A
   harbinger lands, lets its Umbrals out and leaves.
6. Leave before the spire falls: one letter with the spire's health. Go back: the spire is as damaged as you left it, half
   of the fallen defenders are back, a dead champion stays dead, and the allies who fought are resting for five days.
7. Lose everyone there: the same as leaving. Leave only people downed or in a shelter on the map: the strike goes on.
8. Destroy the spire: white screen, credits, the creatures fall apart (also those that came out of others) and the Umbrals
   scatter. Prisoners stay yours. The people there can go home by caravan as from any other site.
9. **Set wrath…** 100 in any chapter from 1 to 5 (or **Start the upload now**): the upload starts by itself, with 10 days
   to stop it. The clock waits for a strike under way, but only for its first day; then a message says it runs again. If
   it runs out, the war is lost: one letter, no credits, and the colony lives on without further attacks. **Skip to the
   last hour** shortens it.
10. Move the colony far away (gravship, or a new settlement): the site is found again within reach, with a message.

Both sides:

11. Save and load: in the middle of an assault, while a shuttle is landing, with borrowed fighters on the map, between two
    strikes, and during the white screen. The battle goes on and everything above still counts once.
12. Take a borrowed fighter away in a caravan or a shuttle: they go home to their own people.
13. Close the bar with its X, then load a save with a battle in it: the bar is back.
14. Change the battle plan during a battle: not possible. Make an ally hostile during one: their help stops, nothing
    errors.
15. A save from stage 2 whose war stands at chapter 4: chapter 5 opens when its bar is full.
16. The scenario editor's list of buildings to forbid doesn't name the dark spire.

## 10. The merge

1. With the test mod on, and a Beyond Our Reach from before the merge, save a game with a war running and an attack under way.
2. Update Beyond Our Reach and turn the test mod off.
3. Load the save: no errors apart from the missing mod's warning, and the war is where it was.
4. Turn the test mod on as well: the mod list says the two are incompatible.

# Test plan: the need for more darkness

Nobody has gone through this list by hand yet. The automated run covers most of it: start the stage 1 self-test of the Skip Gate mission with `-borselftestonly=darkness` added. It passed on 2026-12-24 with all DLCs but Anomaly in English, and with no DLCs in Polish. It leaves out hovering in the real window, working the mirror to the end of an operation, and prisoners.

The debug action **Pawns > Advance darkness 15 days** moves a pawn's clock.

- Design: `docs/superpowers/specs/2026-12-24-darkness-need-design.md`
- Plan: `docs/superpowers/plans/2026-12-24-darkness-need.md`

- [ ] Load a save from before this update with tenebral colonists. Each adult one below 50% crystallization has a full darkness bar beside bloodlust, with no pain or mood loss from it.
- [ ] Give a colonist without tenebral parts their first one. Both needs appear.
- [ ] Hover over the bar. It gives the days since the last part.
- [ ] Advance 15 days four times. The bar empties, then the health tab shows **rejecting the darkness** and the mood list a darkness thought: -5 and +5% pain, -15 and +15%, -30 and +35%, -50 and +50%. A fifth time changes nothing. A healthy pawn stays on their feet.
- [ ] Save and load at the last stage. The stage and the days are the same.
- [ ] Install another tenebral part in the dark mirror. The pain and the thought go at once and the bar is full.
- [ ] At a late stage, use **Add tenebral kill** until the brain is 50% crystallized. The need, the pain and the thought all go. Bloodlust stays.
- [ ] At a late stage, make a pawn Orientis at the offerings bench, and another Umbral. Neither keeps the pain.
- [ ] At a late stage, destroy a pawn's only tenebral part with damage. Bloodlust, darkness, the pain and the thought all go at once.
- [ ] A prisoner or a child with a tenebral part doesn't have the need.
- [ ] In the dark mirror's window, hover over a colonist incapable of violence and over a Wimp. Each card has a red warning, for bloodlust and for pain (30%, 45 days). A pawn who is both has two. An ordinary colonist has none.
- [ ] Order the first tenebral part for one of them. A confirmation repeats the warning; going back orders nothing, and confirming sends them in. Their second part asks nothing, and neither does healing or stasis.

# Test plan: Umbral research precept

Nobody has gone through this list by hand yet. Items marked *(auto)* were checked in the running game on 2026-12-28, with and without Ideology: start the stage 1 self-test of the Skip Gate mission with `-borselftestonly=umbralresearch` added. It leaves out how the precept looks in the ideoligion window and a real save from before the change (it puts the old precept back and reloads instead).

- Design: `docs/superpowers/specs/2026-12-28-umbral-research-precept-design.md`
- Plan: `docs/superpowers/plans/2026-12-28-umbral-research-precept.md`

- [ ] Load a save from before this update with an Umbral. The Umbral ideoligion has the precept **research: umbral only** instead of **research: not allowed**, with no errors. Save and load again: nothing changes. *(auto, except for the real save)*
- [ ] An ideoligion of your own with **research: not allowed** keeps it. *(auto)*
- [ ] With an umbral project active, an Umbral researches it at the umbral spire. *(auto)*
- [ ] With any other project active, an Umbral does no research. Ordering them to a bench by right-click is refused with a reason. *(auto, except for the menu)*
- [ ] Switch from an umbral project to another while an Umbral is at the spire. They leave at once. *(auto)*
- [ ] A colonist of another ideoligion keeps researching through a switch. *(auto)*
- [ ] An Umbral can still make a dark pact at the dark mirror for tenebral research.
- [ ] Hover over the precept: its card lists research that isn't umbral as forbidden. In Polish it is translated.
- [ ] In the ideoligion editor the precept can be picked by hand under research.

# Test plan: dark mirror healing and Umbral regrowth

Nobody has gone through this list by hand yet. Items marked *(auto)* were checked in the running game on 2026-12-30, with all DLCs but Anomaly, in English: start the stage 1 self-test of the Skip Gate mission with `-borselftestonly=mirror` added. The game's window must not be minimized, or the run stands still. A control run with the wound fix taken out failed at the second item, as it should. The run leaves out a real save from before the change, saving in the middle of regrowth, the pawn card and the Polish texts.

- Spec: `openspec/specs/umbral-rework/spec.md` ("Lost parts regrow in the dark mirror") and `openspec/specs/tenebral-rework/spec.md` ("Healing mode")

| Where | Button | What it does |
|---|---|---|
| Dark mirror, while a part regrows, god mode on | DEV: finish regrowing part | The part is back on the next healing step, within a second |

- [ ] Load a save from before this update with a pawn stuck in the dark mirror in healing mode. They come out within a second, healed.
- [ ] Put a hurt tenebral pawn in the mirror in healing mode. They are put out when the wounds have closed, and the mirror has no mode again. *(auto)*
- [ ] Do the same with a tenebral pawn who also just lost a nose or an ear. They are put out when the wounds have closed, not held for the lost part, and the stump no longer bleeds. The part stays lost. *(auto)*
- [ ] Take an Umbral arm and the nose off an Umbral (dev mode: **Damage > Destroy part**). In the mirror's window, hover over them: the card says healing grows back 2 lost parts, in about 2 days.
- [ ] Send them in for healing. The arm grows first. With the mirror selected, a gizmo reads **Regrowing: Left shoulder** with a bar, the percent and the time left; the inspect text has the same and says one more part waits. *(auto, except for the waiting line)*
- [ ] Half a day later the bar is at half and the arm is still missing. A day after they went in, the arm is back as an Umbral arm, with a message. *(auto)*
- [ ] The nose is next and the Umbral stays inside. Press **DEV: finish regrowing part**: the nose is back as an ordinary nose, and the mirror puts the Umbral out with nothing missing or bleeding. *(auto)*
- [ ] Take a natural ear off an Umbral who has not grown Umbral ears yet. In the mirror it comes back as an Umbral ear, and the Pacts tab counts it as grown.
- [ ] While a part grows, press **Eject sleeper**, then send the Umbral in again. The part starts from 0%.
- [ ] While a part grows, cut the mirror's power. The Umbral is put out and the part is still missing.
- [ ] Save and load while a part grows. The same part is still growing, from where it was.
- [ ] In Polish, the gizmo, its tooltip, the inspect text, the message and the card line are translated.

# Test plan: linkable buildings

Nobody has gone through this list by hand yet. Items marked *(auto)* were checked in the running game on 2026-12-31, with Combat Extended and Even More Linkables and without either: start the stage 1 self-test of the Skip Gate mission with `-borselftestonly=linkables` added.

- [ ] Build five neutronium recyclers around an epsilon-class reactor. Four link, and the reactor's fuel use is 40%, also in the time left. They link to nothing else. *(auto)*
- [ ] Load a save from before this update with a fuelled epsilon-class reactor. It keeps its fuel.
- [ ] An umbral dissector near a sunforge, a Kwazaari forge or an umbral forge cuts the analysis time to a third. A second one doesn't link, and benches take none. *(auto)*
- [ ] Analyze an item at a forge with a dissector: the job runs to the end and the forge learns the item.
- [ ] Five umbral manufacturers raise a bench's work speed by 337.5%. A sixth doesn't link. *(auto)*
- [ ] With Even More Linkables, all three BOR tool cabinets and that mod's robot assistant link to a BOR bench. *(auto)*
- [ ] With Even More Linkables, craft something at a bench with a holotool cabinet. Its quality is one level higher than the pawn made it.
- [ ] With Even More Linkables, power a tool kwaazbinet near an unfinished item in Work mode. The work left drops by 225 every 2000 ticks. In Boost mode the bench is faster instead.
- [ ] With Combat Extended, the solar ammo assembler links to the loading bench and to no other. *(auto)*
