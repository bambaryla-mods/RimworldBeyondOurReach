---
summary: Tenebral bionics are the strongest parts in the mod, and they come at a price.
card: icon:BOR_Tenebrite,BOR_ComponentIII,BOR_Femtoclusters
---
Tenebral parts are self-forming organs and appendages, stronger than anything Solar or Kwazaari can build. They also come with a hunger.

## Bloodlust

Every tenebral implant feeds a need called bloodlust. It drains faster the more tenebral parts a pawn carries, and the only way to refill it is to kill people.

A pawn whose bloodlust runs dry is miserable. When they snap, they go berserk, whatever the break would have been. A berserk colonist with tenebral parts may not come back at all: the more parts they carry, the more likely they are to defect to an enemy faction.

{{ screenshot("tenebral-pawn", "A colonist with tenebral implants") }}

## Tenebral psychosis

{% set ps = "modExtensions/li[@Class='BeyondOurReach.DefModExtension_TenebralPsychosis']/" %}
Tenebral parts and tenebrite build up tenebral psychosis in a pawn, from 0 to 100%. Below {{ value("HediffDef", "BOR_TenebralPsychosis", "stages/li[2]/minSeverity", "pct") }} it is latent: it doesn't show and does nothing. Past that the pawn is psychotic, and each stage makes mental breaks come sooner:

| Stage | From | Mental break threshold |
|---|---|---|
| creeping | {{ value("HediffDef", "BOR_TenebralPsychosis", "stages/li[2]/minSeverity", "pct") }} | +{{ value("HediffDef", "BOR_TenebralPsychosis", "stages/li[2]/statOffsets/MentalBreakThreshold", "pct") }} |
| gripping | {{ value("HediffDef", "BOR_TenebralPsychosis", "stages/li[3]/minSeverity", "pct") }} | +{{ value("HediffDef", "BOR_TenebralPsychosis", "stages/li[3]/statOffsets/MentalBreakThreshold", "pct") }} |
| consuming | {{ value("HediffDef", "BOR_TenebralPsychosis", "stages/li[4]/minSeverity", "pct") }} | +{{ value("HediffDef", "BOR_TenebralPsychosis", "stages/li[4]/statOffsets/MentalBreakThreshold", "pct") }} |

Only a psychotic pawn can work the dark archotech altar. Psychosis comes from three places:

- Each tenebral part holds the pawn at {{ value("HediffDef", "BOR_TenebralPsychosis", ps ~ "floorPerImplant", "pct") }} psychosis or more, and psychosis climbs to that level at {{ value("HediffDef", "BOR_TenebralPsychosis", ps ~ "riseToFloorPerDay", "pct") }} a day. One part makes a pawn psychotic within half a day, four make them gripping and seven consuming. The parts' share never fades while they stay in.
- Every worn piece of apparel and held weapon made of tenebrite, or with tenebrite in its cost, counts as {{ value("HediffDef", "BOR_TenebralPsychosis", ps ~ "gearImplantRatio", "pct") }} of a part. One piece alone leaves a pawn latent; two make them psychotic. Once the gear comes off, its share fades.
- Tenebrite buildings and floors give it off like pollution to every pawn within {{ value("HediffDef", "BOR_TenebralPsychosis", ps ~ "emissionRadius") }} tiles. Each building made of tenebrite or with tenebrite in its cost counts {{ value("HediffDef", "BOR_TenebralPsychosis", ps ~ "buildingEmission") }}, walls and furniture included, and each floor tile counts {{ value("HediffDef", "BOR_TenebralPsychosis", ps ~ "floorEmission") }}, up to {{ value("HediffDef", "BOR_TenebralPsychosis", ps ~ "maxEmission") }} in all. Each point adds {{ value("HediffDef", "BOR_TenebralPsychosis", ps ~ "exposureGainPerDay", "pct") }} psychosis a day, on top of what parts and gear hold. A pawn next to one tenebrite wall or bench turns psychotic in about three days; at the cap it takes just over a day, and about eight to reach consuming. Tenebrite lying in a stockpile gives off nothing.

Parts and gear set a minimum, and only exposure pushes psychosis above it. Away from tenebrite, psychosis falls by {{ value("HediffDef", "BOR_TenebralPsychosis", ps ~ "decayPerDay", "pct") }} a day back to that minimum, or to nothing. Exposure works on every human on the map, so prisoners and guests kept near tenebrite get it too.

A psychotic colonist shows a psychosis bar. Drag it to set a work limit: once psychosis reaches the limit, the colonist stops working tenebrite benches, research benches, forges and the dark altar, and goes back once it falls below. At 100% there is no limit.

## The tenebral workshop

Tenebral technology has its own buildings:

- The **dark mirror** is where tenebral research is bargained for, through [dark pacts](research.html#dark-pacts). It is also the tenebral pod: once you have tenebral medicine, it heals tenebral pawns ten times faster than normal, holds them in stasis, and installs their parts.
- The **dark archotech altar** makes tenebral guns, apparel and parts, but only a pawn in tenebral psychosis can work it. Working it drains bloodlust, and the altar favors the far gone: the emptier a pawn's bloodlust, the deeper their psychosis and the more dark parts they carry, the faster they work. Their skills and work speed don't matter there, and neither does who works it: its weapons and apparel come out at normal quality. Four optional [dark pacts](research.html#dark-pacts), each needing the one before, raise that for every altar to good, excellent, masterwork and finally legendary.
- **Crystalline joints**, the component every tenebral recipe needs, are harvested at a butcher table from a fresh human corpse and a picocluster. Your colonists will not feel good about it. A body gives 10 joints, and three optional dark pacts raise that to 15, 20 and 25.

{{ things("BOR_ComponentIII") }}

## Where it leads

A colonist in tenebral psychosis is heading somewhere, and where depends on whether they feed the bloodlust. One who keeps breaking brings your colony a choice, once, and there is no going back. One who keeps killing is changing in another way.

That's all this page says by default. Open the box below only if you want to know what's on the other side.

<details class="spoiler tier-umbral" markdown="1">
<summary>Spoilers: the two paths</summary>

**The Path of Light** leads to Orientis. Choosing it purges every tenebral part and every Umbral from the colony, and the stripped pawns become the Orientis xenotype. Orientis has no bionics at all. Its pawns meditate to build up meditation power, which runs their automated buildings, and they gain their enhancements by meditating at the blessing bench. Orientis buildings aren't built from the Architect menu: they're placed with an ability. The [Orientis page](orientis.html) has everything else.

**The Path of Dark** follows the crystal. Every kill turns more of a psychotic pawn's brain to crystal and may bring dark abilities with it. Once the brain is half crystal, the dark mirror can remake the pawn as an Umbral, which grows a new body one pact at a time. The [Path of Dark page](path-of-dark.html) has everything else.

</details>
