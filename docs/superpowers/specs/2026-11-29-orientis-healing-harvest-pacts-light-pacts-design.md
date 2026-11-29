# Orientis pod healing, harvest pacts, pacts of the light

Status: built on branch `orientis-healing-harvest-light-pacts`. The in-game checks in the plan have not been run yet.

Three independent features and one compat layer, in build order:

1. A healing mode on the Orientis meditation pod.
2. Three dark pacts that raise the component harvest yield.
3. Pacts of the light: Orientis pacts made at the blessing bench, paid for with good deeds.
4. Expedition sites that pay light pacts, when the Expeditions mod is loaded.

## Intent

The light gets its own answers to what the dark already has. The tenebral pod heals tenebral pawns; the Orientis pod should heal Orientis pawns, and it does something the dark cannot: it regrows lost parts. The dark mirror trades bad deeds for power; the blessing bench trades good deeds for the light's favor. The harvest pacts give the dark side one more thing to bargain for.

## Goals

- Orientis pawns can be healed in the meditation pod, and their lost parts grow back golden-scarred.
- That healing costs a lot of meditation power, so it competes with the shield and the other Orientis buildings.
- Component harvest yield can be raised through dark pacts: 10, then 15, 20, 25.
- Orientis colonies have a pact system of their own, with deeds a normal colony can actually finish.

## Non-goals

- Regeneration in the tenebral pod. The user removed it: a lost umbral part already comes back through an Umbral pact (it counts as an untransformed slot), so a pod route would only be a cheaper copy. The tenebral pod does not change.
- Healing non-Orientis pawns in the Orientis pod.
- Healing permanent scars or diseases in the Orientis pod. It treats injuries and missing parts, like the tenebral pod treats injuries.
- Refactoring the dark or Umbral pact code into a shared base.
- Changing Righteous Slaughter's output.

## Anti-goals

- Light-pact deeds that wait on luck, or need DLC or setups the colony may not have, with no guard. A pact the player cannot finish is a failure of this design.
- A pod that pays for itself: a healing pawn makes no meditation power.
- Anything that touches how existing saves load their dark or Umbral pacts.

## Approaches

The pod mode and the harvest pacts each had one sensible way: copy the tenebral pod's order flow and healing tick, and copy the altar-quality pact chain. The choice was in how to build the light pacts:

| Approach | Trade-off | |
|---|---|---|
| 1. A light-pact quest of its own, beside the dark and Umbral ones | A third copy of the timer, letter and fail code, but the working dark pacts and their saves are not touched. Same path the Umbral pacts took. | **Chosen** |
| 2. Pull a shared pact base out of the dark pacts | Less duplication, cheaper future pact types, but rewrites working code and needs care loading old saves. | Not chosen |
| 3. Light pacts without quests, tracked by a component | Least code, but loses the quest entry, letter and expiry timer, and feels unlike the dark pacts. | Not chosen |

---

## 1. Orientis pod healing mode

Today the meditation pod (`BOR_Orientis_MeditationPod`, `Common/Defs/ThingDefs_Buildings/orientis/Buildings_Orientis.xml`) is a meditation spot. An Orientis pawn walks in on their own (`WorkGiver_OrientisMeditate`) and makes 200 power a day, hidden in the pod by the job. It can raise a shield for 400 a day while someone meditates (`CompMeditationShield`). It has no modes and does not hold patients.

### Decided with the user

- **One healing mode** that does both healing and regrowth.
- **Orientis pawns only.** Others are refused with a reason.
- **Ordered or carried in**, like the tenebral pod: the player picks a pawn from a window and they walk in, or a colonist carries them in when they are downed or cannot walk.
- **Injuries heal at 5× the natural rate.** The tenebral pod's healing is the template (`Building_TenebralPod.Heal`, `Source/Tenebral/TenebralPods.cs`), at 5 instead of its 10, scaled by the pawn's injury healing factor. Untended injuries get tended so they stop bleeding.
- **Missing parts regrow at about 2 days per part**, one after another, at the same time as the injuries heal.
- **Each regrown part gets a golden scar**: a permanent `BOR_GoldenScar` taking 25% of the part's health, the same scar the Path of Light leaves (`Orientis.AddScar`, `Source/Orientis/Orientis.cs`; the fraction is `OrientisPathSettingsDef.scarHealthFraction`).
- **It draws a lot of meditation power.**
- The pawn comes out when nothing is left to heal or regrow.

### Builder's calls (made in this design, open to the user)

- **Cost: 1,200 meditation power a day** for the whole stay, set on the def. For scale: one cache holds 1,000, the pod makes 200 a day, the shield costs 400.
- **Out of power:** the pawn is put out with a message. A pawn cannot be ordered in while the map has no stored power.
- **No meditation while healing:** the healing pawn makes no power. Nobody can meditate in that pod while it holds a patient, and its shield drops, since the shield only stands while someone meditates there.
- **What counts as one part:** one missing part as the health tab lists it. Vanilla lists only the topmost missing part, and restoring it restores everything below it. So a lost arm is one part and two days, and the scar goes on the restored top part.
- **Order of regrowth:** the part with the most max health first (an arm before a finger elsewhere).
- **Gate:** none. Orientis buildings come from the manifest ability with no research, and the pod already works without research.

### Left to the builder

- **How the pod holds a patient.** Meditating pawns stay spawned and are hidden by their job. A downed pawn cannot run that job, so the patient has to be held some other way: as contents, like a casket, or in a holder comp. Constraints: the pawn must be safe and not drawn while inside, must come out on eject, destruction and loss of power, and meditation and the shield must keep working when nobody is being healed. If the pod becomes a `Building_CryptosleepCasket` subclass, note that vanilla's "carry to cryptosleep casket" menu and `FindCryptosleepCasketFor` would offer it; `TenebralPodPatches.FindCryptosleepCasketFor_Patch` and `Building_TenebralCasket` (the despawn guard) already deal with that for the tenebral pod.
- The window. `Window_TenebralPod` is the model; this one only needs the Orientis pawns on the map, their state, and an order button. Orientis UI scheme.
- Stopping `WorkGiver_OrientisMeditate` from picking a pod that is holding or expecting a patient.
- Inspect string: mode, power draw, the part regrowing and its progress.

---

## 2. Harvest pacts

Today component harvest (`CompComponentHarvest`, `Source/Harvest/`) turns a fresh humanlike corpse and a picocluster into `componentCount` = 10 Component III (`HarvestComponents.cs`, around line 180).

### Decided with the user

- **Three dark pacts**, made at the dark mirror like the others.
- **Yield is 10, then 15, 20, 25:** +5 components per pact.

### Builder's calls

- **Built like the altar-quality pacts** (`BOR_Research_AltarQuality_*`, `Common/Defs/ResearchDefs/ResearchProjectDefs.xml`): three `BOR_Research_Base_III_Pact` projects in a chain, each needing the one before, the first needing `BOR_Research_Analyzer_III` (the research that unlocks harvesting). They appear in the mirror's Pacts tab on their own, since that tab lists every `DefModExtension_DarkPact` research.
- **The yield is read from a mod extension** on each project (for example `DefModExtension_HarvestYield` with a bonus of 5): yield = `componentCount` + the bonuses of the finished projects. That keeps the numbers in XML.
- **Price:** a random dark pact price, like every other research pact.
- **Optional, like altar quality:** the umbral gate (`BOR_Research_Gate_IV`) does not need them. Update the comment there that lists what it leaves out.
- **The harvest button's description shows the current yield**, not the base 10.
- Righteous Slaughter is not affected.

### Left to the builder

- Def names, labels, descriptions, research-tree positions (near the altar-quality row), and a Pacts tab icon (`DarkPacts.IconDefFor` falls back to the mirror for projects that unlock no def; the harvest table's icon would read better).
- Regenerating the site's stats if they read research (`site/README.md`).

---

## 3. Pacts of the light

Nothing exists yet. The pieces to build on:

- The dark pacts: `CompDarkPact` and `JobDriver_DarkMirrorPact` (`Source/Tenebral/DarkPact.cs`), the quest root and part (`QuestNode_Root_DarkPact`, `QuestPart_DarkPact`, `Source/Tenebral/DarkPactQuest.cs`), the quest script (`Common/Defs/QuestScriptDefs/DarkPact.xml`, which tunes the counts), and the tab (`ITab_DarkPacts`).
- The Umbral pacts (`Source/Umbral/UmbralPact.cs`): the precedent for a second pact type with its own quest root and part.
- The blessing bench (`BOR_Orientis_BlessingBench`, `CompBlessingBench`, `Source/Orientis/Blessing.cs`), the meditation caches (`CompMeditationCache`, `MapComponent_MeditationPower`, `Source/Orientis/MeditationPower.cs`), and the offerings bench (`CompOfferingsBench`, `Source/Orientis/OfferingsBench.cs`).
- The touch of the holy (`BOR_TouchOfTheHoly`, `Common/Defs/HediffDefs/Hediffs_Orientis.xml`; `Blessings.Touch`): a permanent +220% part blessing from an Orientis expedition, one per pawn.
- The golden beam (`WeatherEvent_GoldenBeam`, used by the Path of Light in `Source/Orientis/OrientisPath.cs`).

### Decided with the user

- **Made at the blessing bench**, by an Orientis pawn.
- **Paid with good deeds**, the opposite of the dark pacts' bad deeds, and **they must be achievable.**
- **Rewards:**
  - the touch of the holy;
  - a bigger cache capacity;
  - better quality for Orientis weapons.
- **Deeds:**
  - **Tend enemies:** tend pawns of a faction hostile to the colony.
  - **Free a slave**, with a guard: it only comes up as a price when a slave is available.
  - **Release prisoners**, **gift goods or silver to another faction**, **tame wild animals**, **heal outsiders** (including installing parts in them), **bury the dead**, **send food or medicine to an ally**. These were proposed and left standing.
- **Failure or abandoning:** a golden beam strikes the meditation caches and empties them.
- **Built as its own quest** (approach 1).

### How a pact is made (builder's calls)

- The blessing bench gets a **Pacts tab** in the Orientis UI scheme: the pact under way, then the pacts on offer, ready ones first, each with its block reason. It mirrors `ITab_DarkPacts`.
- The player picks a pact and an Orientis pawn (Orientis only, not downed, can reach the bench). The pawn meditates at the bench for a short communion, like `JobDriver_DarkMirrorPact`, on its own reservation layer so it does not block blessings. Then the light names its price and the quest starts with a letter.
- **One light pact at a time**, separate from the dark pacts: each side runs on its own clock.
- **Duration: 15 days** (dark pacts run 7). Generous, since several deeds depend on visitors or raids turning up.
- The communion costs nothing. The deed is the price.

### Rewards (builder's calls on the numbers)

- **Touch of the holy.** It goes to the pawn who made the pact, on a part the player picks when making it, from the parts the blessing bench can bless (`Blessings.Blessable` over `Blessings.BenchParts`). Not offered to a pawn who already has the touch (`Blessings.HasTouch`). It can be made again for other pawns. If the pact maker dies or loses the part before the deed is done, the pact ends without a reward and without the beam.
- **Cache capacity:** a chain of three pacts taking every cache from 1,000 to 1,500, then 2,000, then 2,500. Applied as a bonus on top of `CompProperties_MeditationCache.capacity`, so caches built before and after both grow. The meditation power gizmo shows the new capacity.
- **Offerings bench quality:** a chain of four pacts raising what the bench makes from normal to good, then excellent, masterwork, legendary. That covers Orientis weapons and armor (the bench makes both; the altar-quality chain also covers apparel). `CompOfferingsBench.Finish` sets the current quality instead of Normal. The model is `AltarQuality` (`Source/Tenebral/DarkAltar.cs`).
- The cache and quality chains are **pact-only research**, like the dark pacts: a light-pact mod extension on infinite-cost projects, finished by the pact.
- **They show in the research tree for every colony**, like the dark pact research. The user decided against hiding them: hiding research is fragile, and the dark side's research isn't hidden either.

### Deeds (builder's calls on counts and guards)

Counts live on the quest root in a new `BOR_LightPact` quest script, so they can be tuned in XML. Each price is rolled from the deeds whose guard passes when the pact is made. With the Expeditions mod loaded, a guard can also pass because an expedition can pay the price: see section 4.

| Deed | Count | Guard (rolls only if...) | Counts when... |
|---|---|---|---|
| Tend enemies | 5 different pawns | always | a colonist tends a pawn of a faction hostile to the colony. Prisoners count: they keep their hostile faction. |
| Release prisoners | 2 | the colony holds at least one prisoner | a prisoner is released to their faction. |
| Gift to a faction | 1,500 silver of market value | a non-hostile, non-player humanlike faction exists | goods or silver are gifted to a faction, by any route the game allows. |
| Tame wild animals | 5 | always | a colonist tames a wild animal. |
| Heal outsiders | 2 | always | a colonist installs a part (organ, prosthetic, bionic) in a pawn that is not a colony member: a guest or prisoner. |
| Bury the dead | 10 | always | a humanlike corpse goes into a grave or sarcophagus. |
| Aid an ally | 1,000 silver of food and medicine | a non-hostile settlement within reach (same range rule as `PickSettlement`, 25 tiles) | a caravan gifts food or medicine to that settlement. |
| Free a slave | 1, a named slave | Ideology is active and a slave of the colony is on a home map | that slave is emancipated. If the slave dies or leaves first, the pact ends without the beam. |

### Failure (builder's calls)

- Any failure, including expiry and abandoning, except the "ends quietly" cases above: a golden beam strikes every meditation cache on the blessing bench's map and each is emptied. The beam damages nothing. If the bench or its map is gone, every cache on every home map is struck.
- A letter names the pact and why it failed, in the style of `BOR_DarkPact_FailedText`.

### Left to the builder

- Detecting each deed: tending, prisoner release, gifts, taming, burial, installs on outsiders, caravan gifts, emancipation. Use vanilla notify points or Harmony patches, matching how `DarkPactQuest.cs` patches damage and organ removal.
- Def names, labels, letters, quest name and description, and keyed strings in a new `Languages/English/Keyed/BOR_LightPacts.xml`.
- Save safety: everything new is new classes and fields. No existing dark or Umbral pact class changes shape.

---

## 4. Light pacts and Expeditions

Added after the first approval. BOR already ties dark pacts to the Expeditions mod (`bambaryla.expeditions`) in the `Mods/Expeditions` load folder, which has its own assembly (`Mods/Expeditions/Source/`, `BORExpeditions.dll`):

- `SiteGate_PactObjective` (`Gates.cs`) puts a "pact:" site on the board the moment a dark pact opens with a matching price, and takes it off when the pact ends.
- `OutcomeEffect_PactProgress` (`Effects.cs`) pays the pact: everything still owed on a success, half on a partial success.
- `SettlementLinkWorker_Pact` ties the raze site to the pact's named settlement.
- The sites are in `Mods/Expeditions/Defs/BOR_ExpeditionSites.xml`. The design that introduced them is `openspec/expeditions-sites-design.md`.

### Decided with the user

- **Every light-pact deed gets an expedition site**, built on the dark pact pattern.
  - **Release prisoners:** a site where the squad frees a labor camp.
  - **Gift to a faction:** a site where the squad works unpaid for a faction. The labor is the gift.
  - **Free a slave:** a site where the squad liberates a slave camp.
  - The other five follow the proposal: tend the wounded of a hostile camp, tame a herd, treat the sick of a friendly camp, bury the fallen, and carry relief to the pact's named settlement.
- **Past the guard, the expedition is guaranteed.** With Expeditions loaded, "release prisoners" and "free a slave" can come up even when the colony holds no prisoner and no slave. When that happens, the matching expedition must be on offer.
- **The pact letter says so**: when an expedition can pay the price, the letter names it.

### Builder's calls

- **How the core knows.** The core assembly cannot reference Expeditions. It exposes one hook, set by the compat assembly at startup: for a deed, the label of the expedition site that can pay it right now, or nothing. The quest root uses it twice: a guarded deed enters the pool when its home guard passes or the hook answers, and the letter gets a line naming the site when the hook answers.
- **What "can pay it right now" means.** The compat finds the site gated on that deed and tests whether Expeditions could make an offer for it from a home map today (a tile in range, the faction the site needs). For the relief site, which is tied to a settlement the pact has not picked yet, the deed's own guard (a friendly settlement within reach) already answers that. So a price is only ever rolled past its guard when the site can really be offered.
- **A pact rolled past the guard has no named slave.** Its price reads "free a slave" and the camp pays it. When the colony does have a slave, one is named as before and either way pays.
- **Quiet endings change with it.** A free-slave pact whose named slave is lost ends quietly only when no expedition can pay instead. Otherwise it carries on with the camp as the way to pay.
- **Payment** follows the dark sites: success pays everything owed, partial success pays half, rounded up. For the two deeds counted in silver (gift, aid) that is the silver still owed. A squad that comes home after the pact ended pays nothing, and the report says so.
- **Freed captives and slaves do not join.** They go home; the sites are not a recruiting route.
- **No medical challenge is added to Expeditions.** The tend and heal sites use its existing challenges (endurance, stealth, teaching) and require medicine as supplies.
- **Pawns away on an expedition are not "gone".** A pact maker or named slave who is away with a squad is alive and still the colony's. The quiet-end checks read the pawn's state (dead, destroyed, no longer of the colony, no longer a slave), never whether it stands on a colony map.
- **The touch from an expedition.** Three Light sites can already grant the touch of the holy. If the pact maker receives it that way during a touch pact, the pact ends quietly: one touch per pawn.

### The sites (builder's calls on the numbers)

All are immediate, always found, gold-colored like the Orientis shield, and gated on the light pact's deed.

| Deed | Site | Needs | Challenges | Supplies |
|---|---|---|---|---|
| Tend enemies | pact: mercy | a hostile faction | endurance, stealth | medicine |
| Release prisoners | pact: free the labor camp | a hostile faction | fight, stealth (as the holding camp) | none |
| Gift to a faction | pact: labor for a neighbor | a friendly faction | haul, build, farm | none |
| Tame animals | pact: the gentle herd | nothing | tame, endurance (as the taming grounds) | none |
| Heal outsiders | pact: field hospital | a friendly faction | endurance, teaching | medicine |
| Bury the dead | pact: bury the fallen | nothing | digging, endurance | none |
| Aid an ally | pact: relief column | the pact's settlement | haul, endurance | food and medicine |
| Free a slave | pact: liberate the slave camp | a hostile faction | fight, stealth | none |

### Left to the builder

- Requirements, days on site, squad sizes and risk tables, modeled on the nearest existing site.
- Site descriptions, report lines, and the Polish texts (`Mods/Expeditions/Languages/`).

## Calls made while building

- **The pod holds its patient in a comp** (`CompOrientisPodHealing`, with its own enter and carry jobs), not by changing the pod's thing class, so pods in existing saves gain healing on load.
- **An order beats meditation:** ordering a patient in stands up whoever is meditating in that pod.
- **The light research names the blessing bench** as its research building, and its cost reads "Pact of the Light".
- **Harvest yield pacts** show the crystalline joint as their icon in the mirror's Pacts tab.
- **Gifts by transport pod count** for gift and aid pacts, as well as gifts in a trade window.
- **A transplanted natural organ counts** as healing an outsider only when the part was missing or artificial before.
- **Burials** are counted when a corpse is accepted by a grave or sarcophagus of the colony.
- **The expedition hook takes the pact's settlement**, because Expeditions only offers a settlement site within its own range setting, which can be shorter than the 25 tiles the pact picks by.
- **The relief column** gives no raid credit and shows no threat line.

From the whole-branch review:

- **A gravship keeps the pod's patient inside.** The pod only puts its patient out when it is really removed, not when a gravship lifts it.
- **A patient counts as a colonist of the map**, so a colony whose only free colonist is healing does not get the game-over letter.
- **A squad pays only the pact it left for**, matched by the pact's end tick, not a later pact with the same deed.
- **A free-slave pact with no slave named ends quietly** when its camp is withdrawn and Ideology is not active.

From the minor findings, fixed afterwards:

- **The pod does the pawn's health upkeep itself.** A patient does not tick inside the pod, so the comp clears healed injuries and brings lost blood back at 5 times the natural rate. Without the first, a patient would never have come out on their own.
- **A pawn needs an hour of healing in stored power (50) to be let in.**
- **An order that would be refused leaves meditators alone**, and a carrier who cannot get the pod is skipped for the next.
- **Each of the dead counts once** toward a burial pact; **a colony's own arrested colonist** does not count as a released prisoner; **a prosthetic no better than nature over a healthy part** does not count as healing an outsider.
- **The expedition hint** stays silent while a squad is still out on that site from an earlier pact.
- **The golden scar's description** covers regrown parts.

## Open questions

None. Builder's calls above stay open to the user.
