# The war of light and dark

Status: approved, built, and merged into BOR on 2026-12-24 from the test mod `Mods/BeyondOurReachWar`. Not yet played through in the game (`docs/superpowers/plans/2026-12-15-war-stage-1.md`, `-2.md` and `-3.md`).

An optional late-game campaign. A colony that has chosen its path can join the war against the other side. The war takes about five years, runs through missions, and ends the game like any other RimWorld ending.

It replaces the Schism, an earlier design that was never built. The Schism's raids and champion become the enemy's side of this war.

In this document, **(call)** marks something the user did not decide. The main ones are listed again at the end.

## Intent

Umbrals and Orientis stand at opposite ends of good and evil, but today the choice between them leads nowhere: each path gives new tools and no goal. The war gives each path an enemy, a reason to go out and act in character, and an ending. It must stay optional, so a player who only wants the tools never sees it.

## Goals

- One war with two sides. Dark gathers wrath and brings the Dark Archotech into human space. Light holds wrath down, finds where that will happen, and stops it.
- Missions that fit the side playing them.
- Full play without Expeditions. With Expeditions, a squad can do any mission instead.
- "Long and arduous": about five years for a colony that is doing well.
- The story stays hidden until the player reaches it.
- BOR's first ending, with credits.
- Each side can gather its own allies for the final battle, and choose what each one does in it.
- Testers can play it as a separate mod, which is later merged into BOR without breaking their saves.

## Non-goals

- Changing the world map. The blast that burns the land and boils the sea is story text only.
- Peace with the enemy, switching sides, or leaving the war once it has started.
- Both sides in one save.
- Putting the crusaders or Umbrals on the world map as settlements.
- The Schism's countermeasures (Veil and Ward) and its repeating cycles.
- Keeping the test mod alive after the merge.

## Anti-goals

- A player who never accepts noticing any change: no wrath, raids, letters (beyond the one offer) or interface.
- A future chapter given away early by a label, tooltip, button, quest text or build menu.
- A war that can no longer be finished, such as a Light colony on the final timer with no way to reach the site in time.
- Five years of the same two missions.
- A finale that resolves as a report instead of a battle.
- A final battle that can't be won without allies. They make it easier, and change how it is fought.
- A tester's save that breaks when the war moves into the main mod.

## Approaches

| Approach | Trade-off | |
|---|---|---|
| 1. A war tracker, with each mission as its own quest | A failed or expired mission never touches the war itself. Balance changes reach wars already running. The war is not a single entry in the quest tab, so the war screen carries the overview. | **Chosen by the user** |
| 2. One long quest that spawns the missions | Familiar, and the quest tab tracks it. But much of a quest is fixed when it is created, so players would carry old numbers and bugs through a five-year war. It would still need a tracker for the daily wrath. | Not chosen |
| 3. Expeditions first, simple maps as a fallback | Least work. But the campaign would be thin without another mod, and the ending would depend on it. | Not chosen |

## 1. Joining

Decided: the offer comes once, at a certain point in the colony's progress. "Not yet" costs nothing, and the offer then waits at the dark mirror or the blessing bench. Accepting is final.

| Side | The offer arrives when |
|---|---|
| Dark | The path is Dark, the colony has at least one Umbral, and `BOR_Research_Gate_IV` (the ultimate pact) is finished |
| Light | The path is Light and three pacts of the light have been kept |

- Kept light pacts are counted from the quest history (root `BOR_LightPact`, ended in success), so old saves qualify without a new counter. The builder checks that the history keeps them. If it doesn't, finished light pact research and touches of the holy are counted instead.
- The letter says that the war lasts for years, that the enemy will attack until it is won, that winning ends the game, and that it can't be called off. It does not mention a spire or an upload.
- Saves that chose a path long ago get the offer as soon as they qualify.
- The crusader faction is created on acceptance if the world doesn't have it (`FactionGenerator.NewGeneratedFaction`, as `KwazaariLedger.cs` does). The same goes for `BOR_Umbrals`.

## 2. The tracker

`GameComponent_War`, in `Source/War/`, `BeyondOurReach` namespace. It saves: the side, the state (not offered, offered, running, upload, won, lost), wrath, intel, the chapter, the next mission roll, the next attack, the recent changes, the upload site's tile, and which champion is alive.

All numbers live in one def (`BOR_WarSettings`), so a balance update reaches running wars.

### Wrath, 0 to 100

| | Dark | Light |
|---|---|---|
| Starts at | 0 | 10 |
| By itself | Nothing | +0.8 a day: an ignored war fills in about two years |
| Goes up from | Missions, pacts | Time, and missions left undone |
| Goes down from | Crusaders wrecking dark buildings or killing Umbrals at home | Missions, pacts, beating Umbral attacks |
| At 100 | The dark spire can be lit | The upload starts |

Every pact feeds the war, as decided: research pacts and Umbral pacts for Dark, pacts of the light for Light.

**The war pact.** Ordinary pacts run out, because each one buys something once. A repeatable war pact is added at the mirror and the bench. It asks for one of the existing deeds and pays only in wrath. It shares the one-pact-at-a-time limit with the ordinary pacts (call).

### Intel, 0 to 100, Light only

Earned from intel missions, with a little from other missions. At 100 the site is found.

### Chapters

| Chapter | Dark opens at wrath | Light opens at intel | What is new |
|---|---|---|---|
| 1. Whispers | 0 | 0 | War pact, seeding. Omens only. |
| 2. Hunters | 15 | 12 | The calling; Light: take one alive. Lone hunters. |
| 3. Open war | 35 | 35 | The harvest; Light: the broken mirror. Raids. |
| 4. Spires | 60 | 65 | Lesser spire; Light: follow the Harbinger. |
| 5. The upload | 100 | 100 | The finale. |

A chapter never closes again, even if wrath falls back (call). Earlier missions stay in rotation and get harder with each chapter. A good player spends about a year on each chapter.

### Starting numbers

All are for tuning.

| Event | Dark wrath | Light wrath | Light intel |
|---|---|---|---|
| Ordinary pact kept | +1 | -2 | |
| War pact kept | +2 | -4 | +1 |
| Seeding | +3 | -6 | +3 |
| The calling | +3 | -6 | +3 |
| The harvest | +4 | -9 | +3 |
| Lesser spire | +5 | -12 | +3 |
| Take one alive | | | +8 |
| The broken mirror | | | +10 |
| Follow the Harbinger | | | +12 |
| Hunter killed | | -2 | |
| Enemy raid beaten | | -4 | |
| Dark building wrecked or Umbral killed at home | -1 each, at most -5 an attack | | |
| A mission left undone | | half its value, upward | |

Example for Dark: 25 missions at about +3 and 12 pacts at about +2 make 99 wrath before losses.

## 3. Missions

Decided: the list below, with one set of Umbral activities played from both ends.

| Mission | Dark | Light |
|---|---|---|
| **Seeding** | Plant a tenebrite crystal by a town and guard it for two days | Destroy the crystal and its guards |
| **The calling** | Reach someone in psychosis and bring them to the mirror alive | Reach them first and bring them back from it |
| **The harvest** | Attack a convoy and bring captives home | Free the captives from a camp |
| **Lesser spire** | Build it at a remote site and hold it against crusaders | Assault it and tear it down |
| **Take one alive** | | Capture a Tenebral Vanquisher and question them at home |
| **The broken mirror** | | Raid a Vanquisher stronghold and recover its mirror |
| **Follow the Harbinger** | | Search an Umbral ship's landing site, then the place it came from |

### How they run

- A new mission comes about every 10 days. At most two are open at once (call). Each lasts 15 days.
- Each mission is a quest of its own (`BOR_War_*`) with its own root node and quest part, as the pacts are. It is accepted automatically and can be ignored.
- Each puts a quest `Site` on the world map, at most 25 tiles from home. That is about three days by caravan, and the limit the pacts already use. Enemies are sized by RimWorld's site threat points, the chapter, and wrath.
- The quest part reports to the tracker when it ends. The tracker never depends on a mission still existing.
- Light missions exclude dark loot. Dark missions exclude usable Orientis gear.
- The person brought back in the calling is offered to the colony as a recruit (call). For Dark they arrive already half crystal, ready for the mirror.

### With Expeditions

Expeditions already offers quest sites from the world map on its board: a site def has a `link` block that names the quest. So each mission gets an `ExpeditionSiteDef` in `Mods/Expeditions/Defs/` that links to its `BOR_War_*` quest. The core needs no new hook.

- A `SiteLinkWorker_War` in `Mods/Expeditions/Source/` reports the result to the tracker: full value on Success, half on Partial, undone on Failure.
- Guarding and holding missions use the Endure challenge.
- The finale has no site def, so it can't be sent to a squad.
- The existing umbral hunt site gets the wrath effect that is commented out in its def today: -3 wrath while a war runs.

### Gathering allies

Decided: each side gathers its own allies for the final battle. Light has the Outlanders, the Solar Republic, the Kwazaari and the Empire. Dark has pirates and tribals. No ally asks for payment: with life as they know it about to end, nobody haggles.

From chapter 3, each ally can be won over with one mission. The missions come on top of the normal rotation, stay open until done, and can be retried after 10 days if failed (call). An ally who has been won over is shown on the war screen. What they are needed for stays hidden until chapter 5.

How each is won over is a call:

| Side | Ally | Mission | Needs |
|---|---|---|---|
| Light | **Outlanders** | Defend one of their settlements from an Umbral attack | An outlander faction that isn't hostile |
| Light | **Solar Republic** | Recover a downed Harbinger's wreck and hand it over, so they learn to track them | `BOR_SolarRepublic` isn't hostile |
| Light | **Kwazaari** | Recover a stolen data core of theirs. What is on it frightens them enough to join, but they don't say why until chapter 5 | Contact through the comm console |
| Light | **Empire** | Save a noble's retinue from an Umbral attack | Royalty, and an Empire that isn't hostile |
| Dark | **Pirates** | Raid a settlement together with them, and let them keep the loot | A pirate band in the world |
| Dark | **Tribals** | Have an Umbral kill the beast that hunts their people, while they watch | A tribe in the world |

- **Hostility.** Light's allies must not be hostile. If one turns hostile or is destroyed, they are lost until relations are mended. Dark's allies can be hostile: RimWorld makes pirates and some tribes permanent enemies, and fear is reason enough to follow an Umbral.
- **A truce for Dark's allies.** A band or tribe won over stops raiding the colony while the war runs (call). The tracker remembers this and keeps the faction out of raids. Its goodwill doesn't change.
- **Which factions count.** Tribes are found by the game's `Tribal` category. Pirates have no such category, so the war settings list the pirate faction defs, including those of the DLCs. If several fit, the nearest one is asked.
- If no fitting faction is in the world, its mission never appears.
- With Expeditions, a squad can do the mission, as with the others.

## 4. The enemy

Decided: enemies attack on both paths, attacks grow with wrath, and each side has one champion, kept for the finale.

The chapter decides what kind of attack can come. Wrath decides how big and how often (call: this settles the two rules into one).

| From chapter | Attack | How often |
|---|---|---|
| 1 | **Omens:** a golden aurora or black rain for a day or two, with a small mood effect | Every 30 days or so |
| 2 | **A hunter:** one enemy comes for one colonist, as `UmbralHerald` does today | Every 20 to 25 days |
| 3 | **A raid** at storyteller points | Every 15 to 20 days |
| 4 | Larger raids | Down to every 10 days at high wrath |

- On a difficulty with no big threats, hunters and raids are skipped and the rest of the war runs (call).
- War raids never fall in the same two days as a normal raid, if that can be avoided (call).

### The crusaders

A new hidden, permanently hostile faction, `BOR_OrientisCrusade`, built like `BOR_Umbrals`: no settlements, and no random raids. Its pawns are Orientis, with the hediff fallback when Biotech is off.

BOR chooses by hand which pawn kind carries which gun, and the Orientis weapons have no owner today. So this table is a proposal for the user to change:

| Kind | Armor | Weapons |
|---|---|---|
| Crusader | Eversor | Power longsword, power axe |
| Marksman | Confractor | Laser crossbow, musket |
| Gunner | Confractor | Arquebus, blunderbuss, flintlock |
| Domitor | Domitor | Pole hammer, handcannon |
| Champion | Domitor, legendary | Pole hammer |

- The plasma crossbow and the power dagger stay player-only.
- Tags follow the existing pattern: `BOR_Kind_Orientis_<Role>`. The test mod adds them to the weapons with an XML patch. Combat Extended loadouts go in `Mods/CE`.
- When a crusader dies, their gear burns away in light and leaves a little gold (call). Dark colonies can't use it anyway.

Umbral attacks use the existing `BOR_Umbral` kind and its AI. The Umbral champion is a stronger version of it.

### Anomaly creatures

Decided: with Anomaly loaded, its creatures are part of the Umbral defenses a Light colony faces.

- They guard the final spire and the lesser spires (call: not the smaller missions, and not raids on the colony).
- They replace part of the Umbral force and don't add to it: about a third of the threat points at low wrath, up to half at high wrath (call).
- Kinds used: shamblers, gorehulks, fleshbeasts, devourers, noctols, chimeras. Metalhorrors are left out, because they would infect colonists long after the battle (call).
- **They must be spawned in the `BOR_Umbrals` faction.** The game's own `Entities` faction is hostile to everyone, so its creatures would attack the Umbrals. The builder tests each kind for this, and drops any kind that can't be made to hold its side.
- Orientis weapons already stun these creatures harder than others, so the gear fits the fight.
- It needs only the DLC. The colony doesn't have to have started the Anomaly story. Without Anomaly, Umbrals fill the whole force.

## 5. The finale

### Dark: hold the spire

1. At 100 wrath, chapter 5 opens and the war screen offers the **dark spire**: a new, very large building, separate from the umbral spire research bench. It is placed from the war screen and never listed in the Architect menu.
2. Before it can be lit, the battle plan window opens: the player gives each ally won over a job.
3. An Umbral activates it. The spire pulses and lets out a blast: a red shockwave across the map, and a letter that tells of burning land and boiling seas. The colony is not harmed.
4. The upload runs for three days. Crusaders assault about every 10 hours. Their champion leads the last assault.
5. If the spire stands at the end, the credits roll.
6. If it falls, wrath drops to 60 and the player can gather, rebuild and try again. Chapters stay open. Dark can be set back, but never loses the war for good.

| Ally | One job (call) | Or the other (call) |
|---|---|---|
| **Pirates** | **Ambush the road:** every assault arrives a third smaller | **Raiding party:** ten pirates under the player's command |
| **Tribals** | **Warband:** tribal warriors meet every assault at the edge of the map | **Blood rite:** their shamans feed the spire, and the upload ends half a day sooner |

### Light: stop the upload

**By choice.** At 100 intel the site appears on the map, at most 25 tiles from a home map. The colony can strike whenever it wants. Wrath sets the number of defenders, and the Umbral champion guards the spire. Destroying the spire wins.

**Reinforcements.** Until the spire falls, more enemies arrive about every two hours, in turn by road (on foot from the map edge) and by Harbinger. Wrath sets their size. They are what makes the choice of allies matter (call).

**The battle plan.** Decided: the player chooses what to use each ally for. Before the colony enters the site, a window shows the allies won over, and the player gives each one a job. Each ally can do one of two (the first job of the first three is the user's; the rest are calls):

| Ally | One job | Or the other |
|---|---|---|
| **Outlanders** | **Hold the road:** no reinforcements come on foot | **Supply run:** drops medicine and food, and carries the badly wounded home |
| **Solar Republic** | **Intercept Harbingers:** no reinforcements come by air | **Orbital fire:** three strikes the player aims |
| **Kwazaari** | **Ground troops:** eight elite soldiers under the player's command | **Sabotage:** the spire starts the battle with a quarter of its health gone (once in a war) |
| **Empire** | **Shuttle assault:** the colony's squad lands inside the outer defenses | **Cataphract guard:** four cataphracts under the player's command |

- Troops, on both sides, build on the Kwazaari loan that exists today: lent soldiers join the colony for the battle and leave after it. That is also how fighters from a hostile faction can stand beside the player. Nobody is charged for the fallen.
- The strikes build on the existing bombardment favor.
- After a failed strike, allies need five days before they can help again (call).
- In the forced version the same window opens, with whatever allies the colony has.

**Forced.** At 100 wrath the upload starts, whatever the chapter, and chapter 5 opens at once. If the site is still unknown, the blast gives it away. The colony has **10 days** to destroy the spire, at full strength. That time waits for the first day of a strike (call). If the colony has moved, the site is picked again within reach at that moment.

**Warning.** Decided: the bar only says "Nobody knows what happens when it fills." A letter at 80 wrath says something huge is close.

**Retreat.** A failed strike can be repeated. The spire keeps its damage, and the defenders return in part (call).

**Losing.** If the 10 days run out, the war is lost for good. The colony lives on, the attacks stop, and this ending is closed (call).

### Winning

`GameVictoryUtility.ShowCredits`, as the ship ending does, with text for each side that names the colonists. The save can be played on afterwards, as with the ship (call). The war is then over: no more missions or attacks.

## 6. Interface

Mockups: https://claude.ai/artifact/85zX76gH7ChNyTGJm2wHkU (private to the user). Approved, with the rule that later phases stay hidden until discovered.

**War screen.** A `BorWindow`, using the Tenebral scheme for Dark and the Orientis scheme for Light. The Light opens it at the blessing bench. The Dark opens it at the umbral war console, a building only Umbrals can build, in the build menu once the war is accepted; while there is none, the mirror asks for one. War letters open it too, for the Dark only while a console stands. It shows:

- the chapters reached, then one "?" for whatever comes next;
- wrath, and for Light also intel, which is renamed "Upload site" once found;
- marks on the bars for thresholds already passed, never for coming ones;
- open missions with days left, what they give, and "Show on map", plus "Send expedition" when Expeditions is loaded;
- the enemy's current kind of attack, and roughly when the next one comes;
- the last changes to wrath and intel;
- the war pact button, and "Build the dark spire" or "Strike the site" once they exist.

**Battle plan.** For Light it opens from "Strike the site", and again when the caravan reaches the site. For Dark it opens before the spire is activated. One row per ally with its two jobs, what each job does, and the enemy's strength at the current wrath. Allies who weren't won over are listed as absent.

**Last battle bar.** On screen during the finale only: the upload or the time left, the spire's health, and the next assault or the champion.

**Offer letter.** Cannot be right-clicked away, like the path letter. Its two choices are "Accept the war" and "Not yet".

**Hiding the story.** Later quests, buildings and letters are not named anywhere in the game before their chapter. The website puts them under a spoiler box, as it does for the paths.

## 7. Build order

Each stage can be played and tested on its own.

1. **The war.** The test mod itself, tracker, offer, war pact, pact hooks, crusader faction and kinds, omens, hunters, raids, war screen.
2. **The missions.** The seven missions (eleven quests, since four are played from both sides) and their sites, the six ally missions, then the Expeditions links.
3. **The finale.** Dark spire, defence, strike, reinforcements, battle plan, Anomaly creatures, timer, champions, battle bar, credits.
4. **The merge** into BOR, once testing is done: section 8, the website pages, and removal of the Schism spec and the mentions of it.

Testers can get each stage as it is finished. Until stage 3, the offer letter says that the ending isn't built yet. The main mod gets the war only at stage 4, with its ending in place.

Each stage gets its own plan. Dev actions are needed from the start: start a war, set wrath and intel, jump to a chapter, force a mission or attack, win an ally, start the finale.

## 8. The test mod

History: the war has been merged, and the test mod is retired.

Decided: the war is built as a separate mod that testers can install, and is rolled back into the main mod afterwards.

- **Where:** a sibling folder, `Mods/BeyondOurReachWar`, with its own git repo like the other mods. Package id `bambaryla.bor.war`, name "Beyond Our Reach: War (test)" (call). It depends on BOR and loads after it.
- **The main mod doesn't change until the merge.** Testers can run it with the released BOR. The test mod hooks in from outside: Harmony patches on the pacts' public `Succeed` methods, on the Pacts tabs for the war buttons, and an XML patch for the umbral hunt site.
- **It is laid out like BOR,** so merging is moving files: `Common/`, `Mods/Expeditions`, `Mods/Anomaly`, `Mods/CE`, `Source/War/`, `Languages/`.
- **Saves survive the merge.** RimWorld stores class names and def names, not which mod they came from. So the test mod uses the `BeyondOurReach` namespace from the start, every def is named `BOR_War_*` or as given in this document, and no name changes at the merge.
- **File names** carry "War", so none shares a relative path with a BOR file after the merge.
- **At the merge:** files move over, the patches on BOR's own code become direct calls, and BOR lists the test mod under `incompatibleWith` so nobody runs both.
- One check before the first release to testers, and again at the merge: save with the test mod, move the files into a copy of BOR, load, and confirm that the war carries on.

## Constraints

- RimWorld 1.7 only. No DLC required: Royalty, Biotech, Ideology and Anomaly content needs its fallbacks, as elsewhere in BOR.
- The war's own assembly never references Expeditions.
- Text in English and Polish, as the pacts have.
- Files in different load folders must not share a relative path.
- New art: the dark spire, the lesser spire, the planted crystal, a crusader faction icon. Placeholders until it exists.

## Left to the builder

- Map layouts for the mission sites, and how much of RimWorld's own camp generation can be reused.
- The spire's size, cost and hit points. Its cost follows the mod's tier steps.
- The champions' stats and names.
- All letter and quest text, in the tone of the existing pacts.

## Calls to check

These were not decided in conversation. The ones most worth a look:

1. The crusader gear table, including which weapons stay player-only.
2. The forced final strike: 10 days, with the site at most three days away.
3. If Light runs out of time, the ending is gone for that save.
4. Dark can always rebuild the spire, so it can't lose for good.
5. Undone missions raise wrath for Light. For Dark they only cost the gain.
6. The save can be played on after the credits.
7. Testers can start the war before its ending exists. Players of the main mod can't.
8. How each ally is won over, and the jobs the user didn't name.
9. Enemy reinforcements about every two hours during the strike, by road and by Harbinger.
10. Anomaly creatures guard the spires only, and replace part of the Umbral force.
11. Pirates and tribes won over by Dark stop raiding the colony while the war runs.
