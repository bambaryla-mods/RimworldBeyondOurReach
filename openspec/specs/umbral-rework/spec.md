# Umbral Rework Specification

## Purpose
Umbral is a xenotype reached at the end of the Tenebral path (see `tenebral-rework`). Umbrals cannot take bionics from surgery. Instead they slowly transform over three phases, each step bought with an Umbral pact at the dark mirror (see `dark-pacts`), until their body is replaced by Umbral parts. Killing no longer transforms them. Umbral buildings are usable only by Umbral pawns.

## Requirements

### Requirement: Umbral xenotype
Umbral SHALL be a xenotype. Pawns with the Umbral xenotype SHALL carry genes that prevent them from receiving any body part through an operation, including artificial parts and replacement of a lost part. A lost body part SHALL NOT be recoverable by surgery.

### Requirement: Lost parts regrow in the dark mirror
In healing mode the dark mirror SHALL grow back an Umbral's missing parts, since nothing else can: one at a time, the largest first, one day each (`Building_TenebralPod.RegrowTicks`), while the injuries heal. A missing part is one entry as the health tab lists it: a lost arm is one part. Only Umbrals regrow parts; tenebral pawns get theirs by operation.

- A part the transformation replaces (the phase A list) SHALL come back as its Umbral part, whether the lost part was Umbral already or still natural. An Umbral can so gain such a part without a pact, by losing the natural one first.
- Any other part (a nose, a finger of a natural hand) SHALL come back as it was.
- The Umbral SHALL stay inside until nothing is left to heal or regrow. A part still growing when they come out (eject, power cut, another mode) SHALL be lost again and start over next time.
- While a part grows, the mirror SHALL show it with its progress and the time left, in the inspect text and as a gizmo with a progress bar, and SHALL say how many more parts wait. The pawn card in the pod window SHALL say how many lost parts healing would grow back and how long that takes. Each regrown part sends a message.
- A pact still replaces a missing phase A part, as before.

#### Scenario: An Umbral arm is shot off
- WHEN an Umbral who lost an Umbral arm and a nose is sent into the mirror in healing mode
- THEN the arm grows first and is an Umbral arm again a day later, the nose follows as an ordinary nose, and the mirror puts the Umbral out after the second day

### Requirement: Genes cannot be extracted
A gene extractor SHALL refuse Umbral and Orientis pawns. Umbral genes SHALL NOT appear in generated genepacks.

### Requirement: Psychosis resistance gene
The Umbral xenotype SHALL include a gene that makes the pawn resistant to tenebral psychosis.

### Requirement: Tenebrite-boosted transformation
Exposure to tenebrite SHALL increase the chance of the transformation hediff being triggered in an Umbral pawn. The size of the increase is to be decided during implementation.

### Requirement: Hidden Umbral faction
A hidden `BOR_Umbrals` faction SHALL exist in every new world, permanently hostile, with no settlements and no entry in the faction list. Its only pawn kind SHALL be `BOR_Umbral`. It SHALL NOT be chosen for random raids; only a raid that names the faction directly can use it.

### Requirement: Umbral ideoligion
With Ideology, the `BOR_Umbrals` faction SHALL hold a fixed ideoligion, "Umbrals", loaded as designed from `Mods/Ideology/Ideos/Umbrals.rid`, with one deity, Horax, and no roles. It SHALL stay out of the Ideoligions tab until a pawn holding it spawns. A player pawn that turns Umbral SHALL switch to it, and the rest of the colony SHALL keep theirs. Worlds created without the faction get no support.

### Requirement: Umbral research only
The Umbral ideoligion SHALL hold the precept `BOR_Research_UmbralOnly` in vanilla's research issue. Its followers SHALL do no research, not even when ordered, unless the project under way is umbral: one whose `requiredResearchBuilding` is the umbral spire (`BOR_Research_Unlocker_IV`), compat projects included. A follower at a bench SHALL stop at once when the project changes to any other. The rule follows the ideoligion, not the xenotype, and covers bench research only: dark pacts and the dark archotech commune stay open to Umbrals. Colonists of other ideoligions MAY still do umbral research. Random ideoligions SHALL never pick the precept; a player can.

When a save loads and the `BOR_Umbrals` faction's ideoligion still holds `Research_None`, that precept SHALL be replaced with this one. No other ideoligion is changed, and nothing happens in classic mode. Implemented in `Source/Umbral/UmbralResearch.cs`.

### Requirement: Umbrals feel nothing
Turning Umbral SHALL remove all of a pawn's traits and memories. An Umbral SHALL have one thought, `BOR_UmbralEmpty`, with no mood effect, and SHALL gain no other, social thoughts included. Its mood SHALL stay at 50% whatever the difficulty.

### Requirement: Righteous Slaughter
The Righteous Slaughter SHALL follow the `component-harvest` rules for research, bench and operator, but use a live prisoner instead of a corpse, use no picocluster and give no components. It SHALL be hidden until the colony has an Umbral, and only an Umbral (by xenotype or `BOR_Umbral` hediff) SHALL be able to perform it. The operator SHALL pin the prisoner, carry them to the bench, tear off their limbs from the outside in and then kill them, and it SHALL count as a vanilla execution. If the job ends early, the prisoner SHALL be released, keeping any wounds already dealt. The body SHALL be destroyed, leaving a skull named after the victim. It SHALL spread blood, bile and feces further than a harvest and have a 10-day cooldown per bench, which SHALL NOT apply while any Umbral pact under way asks for a slaughter (the pact lasts as long as the cooldown). When it finishes, every Umbral of the player's faction SHALL recover abilities 50% faster (a cooldown lasts 1/1.5 as long) and transform 25% faster for 10 days. Another slaughter SHALL restart the blessing, not stack it. Cooldowns already running are not shortened.

### Requirement: Umbral-only buildings
Every Umbral building SHALL be buildable and usable only by pawns holding the Umbral xenotype.

### Requirement: Transformation gene
Umbral pawns SHALL carry a gene that makes them slowly transform. The transformation SHALL progress through three phases.

### Requirement: Transformation hediff
The Umbral transformation hediff SHALL behave like a flu-style disease: it progresses over a few days and slowly debilitates the pawn.

### Requirement: Phase A — body part replacement
- WHEN an Umbral pact is fulfilled in phase A, THEN the pawn SHALL gain the Umbral transformation hediff, and each completion SHALL start the next until up to 4 parts (fewer if fewer are pending) have been granted. A group SHALL NOT cross into the next phase.
- WHEN the transformation hediff reaches 100% severity, THEN the pawn SHALL NOT die. Instead the pawn SHALL receive a randomly selected Umbral body part and the hediff SHALL be cleared.
- Replaceable parts SHALL be: eyes, ears, jaw, brain, arms, legs, heart, liver, kidneys, and lungs.

#### Scenario: Pact triggers transformation
- WHEN an Umbral with 10 parts still pending fulfils its pact
- THEN it transforms four times in a row, gaining four Umbral parts

#### Scenario: Kills do nothing
- WHEN an Umbral kills a humanoid
- THEN no transformation hediff is gained

### Requirement: Phase B — exoskeleton and exoskull
- WHEN every replaceable body part has been replaced, THEN one fulfilled pact SHALL grant both the exoskeleton and the exoskull, one after the other.
- The first completion SHALL grant an Umbral exoskeleton (armor).
- A second completion SHALL grant an Umbral exoskull (helmet).
- The exoskeleton and exoskull SHALL be rendered as apparel.

#### Scenario: Exoskeleton
- WHEN the phase B transformation completes the first time
- THEN the pawn receives the Umbral exoskeleton, worn as apparel

### Requirement: Phase C — utility pod
- WHEN the exoskull phase is complete, THEN one fulfilled pact SHALL grant the utility pod.
- Completion SHALL produce the Umbral utility pod bionic.
- The utility pod SHALL be rendered as a weapon.

### Requirement: Tenebrite exposure
Tenebrite-made items SHALL affect Umbral pawns the same way as in `tenebral-rework` (Tenebrite exposure requirement), growing tenebral psychosis over a few days.

### Requirement: Exoskeleton modes
The Umbral exoskeleton SHALL be a special armor type. An exoskeleton-equipped pawn SHALL have a gizmo that switches between four modes. A new exoskeleton starts in no mode:

- **NO MODE:** light armor (+0.8 sharp, +0.4 blunt, +0.6 heat; under CE 45 sharp / 100 blunt on the body and 35 / 80 on the exoskull) and no bonuses. Camo and utility have the same light armor.
- **CAMO:** the pawn is invisible but cannot interact with anything (phaseshift).
- **UTILITY:** light armor, and all work-related stats are improved.
- **COMBAT:** very high armor, including the exoskull, and all work-related stats are reduced significantly.

Every form SHALL draw on one shared charge of 12 hours (`maxHours`), which drains in any form and refills hour for hour in no form. A form SHALL only start with at least half an hour of charge (`minChargeHours`). When the charge runs dry, the exoskeleton SHALL revert to no mode and stay locked, neither starting a form nor recharging, for 2 hours (`recoveryHours`). Umbrals the player does not control follow the same charge: they take combat form when an enemy comes near and drop back to no form once things are calm.

Switching mode SHALL change both the armor visual and the helmet visual. The pawn SHALL look as if it wears armor and a helmet in every mode, even though it has no real apparel.

The exoskeleton SHALL prevent the pawn from equipping any apparel and SHALL nullify the nudity hediff. Until the exoskull grows, the pawn SHALL still be able to wear headgear: anything the exoskull would replace that does not overlap the exoskeleton. The exoskull drops that headgear when it grows.

The exoskeleton SHALL remove the food need and the exoskull SHALL remove the rest need.

The exoskeleton and the exoskull SHALL each give 100% toxic resistance, toxic environment resistance and (with Odyssey) vacuum resistance, in every mode and under either balance.

When a player pawn starts a bill, the exoskeleton SHALL switch to utility form if it can start a form (once per bill job, so a form picked mid-bill stays).

### Requirement: Alternative Umbral balance
A mod setting, **Alternative balance for Umbral** (`BOR_UmbralAlternativeBalance`, default off), SHALL change the exoskeleton for Umbrals of every faction, at once and without a restart:

- No form, camo and utility SHALL have the armor of legendary Tenebral power armor (6.08 sharp / 2.7 blunt / 3.24 heat; under CE 187 / 420 on the body and 149 / 336 on the exoskull, 3.15 heat).
- Combat SHALL have that armor times 1.8, the step power armor takes from Tier 2 to Tier 3 (10.94 / 4.86 / 5.83; under CE 337 / 756 body, 268 / 605 / 5.2 exoskull, 5.67 heat).
- In combat form, every hit of a utility pod form SHALL deal 1.22 times its damage: the pod takes the full rifle step into Tier 3 (x1.52) over the tenebral rifle instead of x1.25.
- Utility and combat SHALL drain the 12-hour charge three times as fast, so a full charge lasts 4 hours; camo SHALL drain it at the normal rate. The charge readout SHALL show the time left in the current form.
- Each player exoskeleton SHALL get a combat reserve slider (dragged like the psycast heat limit, half-hour steps, default 0). Utility form SHALL NOT start, by the player or a bill, unless the charge is at least the reserve plus the half hour a form needs, and SHALL drop to no form, without the recovery lock, when the charge falls to the reserve. Combat and camo SHALL ignore the reserve. The readout in utility form SHALL count down to the reserve.

The alternative forms are hediff stages at severity 4 (none), 5 (camo), 6 (utility) and 7 (combat), after the normal ones. Under CE, where armor sits on the form apparel, a stat part swaps in the apparel's `DefModExtension_UmbralAlternative` values while the setting is on.

### Requirement: Utility pod weapon modes
The Umbral utility pod SHALL provide a gizmo that switches the pawn's displayed weapon between four types:

- a melee weapon
- a melee tool
- a gun
- a launcher

The utility weapons SHALL use no ammo and SHALL render similarly to a normal weapon. A utility pod SHALL prevent the pawn from equipping any other weapon.

### Requirement: Umbral Harbinger needs no fuel
With Odyssey, the player-built Umbral Harbinger SHALL fly as an Odyssey shuttle that never uses fuel. It SHALL be full from the moment it is built, launching from the map or from a caravan SHALL NOT use any fuel, and it SHALL NOT show a fuel readout, fuel gizmos or the shuttle's "refuel from cargo" command. Its range SHALL come only from its fixed launch distance. Without Odyssey but with Vehicle Framework, it SHALL be a Vehicle Framework aircraft with no fuel at all. The herald's Harbinger is covered by the Orientis spec ("The Dark Archotech's answer").

## Open questions
- Rendering rules for the exoskeleton, exoskull, and utility pod (to be specified later).
- Whether phases B and C use the same transformation hediff as phase A, or a separate one. To be decided during implementation.
- Size of the armor, work-stat, and phaseshift effects for each exoskeleton mode.
- Stats (damage, range, cooldown) for each utility weapon type.
- Whether the exoskull's helmet visual follows the same mode switch as the exoskeleton, or is tied to it separately.

## Implementation decisions
Implemented in `Umbral.cs`. Tunables live on `BOR_UmbralTransformation` and the exoskeleton hediff stages.

- Phases A, B and C share one transformation hediff. Its comp carries `stepsLeft`, the steps of the pact's group still to come; an illness saved before pacts loads with 0 and grants one step. `partsPerPact` (4) on `BOR_UmbralTransformation` sets the phase A group size.
- Without Biotech, the `BOR_Umbral` hediff stands in for the xenotype and its genes.
- Utility mode adds 250% global work speed, 960% mining, construction and plant work, 150% research and tending, 2250% cooking and 180% bionic crafting. These are the Tier 3 implant and Tier 4 Adreamoline numbers times 1.5. No mode has placeholder art, using the utility textures.
- The exoskeleton, exoskull and utility pod are hediffs. Their visuals are locked, destroy-on-drop apparel and weapons, swapped for each mode. The exoskull follows the exoskeleton's mode.
- Camo: invisible, Manipulation capped at 0. Utility: no armor, work speed x1.5 (mining, construction and plants x1.3). Combat: +2.5 sharp, +1.2 blunt and +1.8 heat armor, work speed x0.4.
- Utility pod forms: blade, tool (work-speed bonuses), gun (Tier 3 rifle bullet), launcher (explosive).
- A pod form change, by the player or the AI, takes `morphSeconds` (2.5s, the exoskeleton's shed plus grow). The weapon goes at once and the pawn is unarmed until the end. Meanwhile the crystal morphs like a slide transition: one outline slides from the old texture's visible bounds to the new one's, both textures stretch to fit it, and the new fades in as the old fades out (all four forms share one grip angle, so it does not turn). Each shape's pose comes from the real weapon renderer, mods that move weapons (SQUISHY) included, and the morph slides between the two poses, so the new weapon appears exactly where it ends. It is drawn in the hand wherever vanilla would show the weapon. The gizmo is disabled mid-morph.
