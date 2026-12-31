---
summary: The Path of Dark. Crystal, dark abilities, Umbral pacts and the Umbral body. Spoilers.
card: tex:BOR/Things/Factions/UmbralIcon
---
{{ emblem("BOR/Things/Factions/UmbralIcon", "Path of Dark", "Spoilers for the Tenebral road") }}

This page gives away the end of [the Tenebral road](tenebral-road.html). If you'd rather find out in game, turn back here.

## Tenebral psychosis

How pawns get tenebral psychosis is on [the Tenebral road](tenebral-road.html#tenebral-psychosis) page.

A psychotic pawn's berserk breaks are counted. An empty bloodlust always breaks into berserk. Other kinds of break don't count, and neither does a berserk caused by damage or a psycast. After the third, the colony gets [the choice](orientis.html#the-choice) between the Path of Light and the Path of Dark. Tenebral parts aren't needed for that: psychosis from tenebrite alone will do, but with no bloodlust to force the breaks, the pawn has to go berserk three times on its own.

Tenebral parts can't be taken out by surgery. No operation removes one, replaces it with another part, or removes the part it's attached to. Only the Path of Light, becoming an Umbral, or an injury takes one away.

## The crystal

Every kill by a psychotic pawn with at least one tenebral implant turns a little more of their brain to crystal, and the crystal dulls the mind by as much as it has taken. Once the brain is {{ value("HediffDef", "BOR_TenebralBreakCounter", "modExtensions/li[@Class='BeyondOurReach.DefModExtension_TenebralBreaks']/podThreshold", "pct") }} crystal, the dark mirror can transform the pawn into an Umbral. Getting there takes {{ value("HediffDef", "BOR_TenebralBreakCounter", "modExtensions/li[@Class='BeyondOurReach.DefModExtension_TenebralBreaks']/killsToPodThreshold") }} kills, minus {{ value("HediffDef", "BOR_TenebralBreakCounter", "modExtensions/li[@Class='BeyondOurReach.DefModExtension_TenebralBreaks']/killsSavedPerPart") }} for every tenebral part the pawn carries, and kills only count once they carry at least one. Parts count as they are now, so installing one moves the crystal on at once, and losing one takes it back.

The crystal can't be removed, and it never stops: a pawn who keeps killing past that point ends up unable to stay awake, then dead. A pawn who stops killing stops crystallizing.

## Dark abilities

Every 10% of crystal also rolls once for a dark ability, picking between the four below and {{ value("HediffDef", "BOR_DarkAbilityHits", "modExtensions/li[@Class='BeyondOurReach.DefModExtension_DarkAbilities']/crystallizationEmptyRolls") }} blanks, and every Umbral transformation step rolls again, with {{ value("HediffDef", "BOR_DarkAbilityHits", "modExtensions/li[@Class='BeyondOurReach.DefModExtension_DarkAbilities']/umbralEmptyRolls") }} blanks. The third time the same ability comes up, the pawn learns it. Rolls for an ability the pawn already has are wasted, and rolls carry over when a pawn becomes an Umbral.

A tenebral pawn pays {{ value("AbilityDef", "BOR_DarkWound", "comps/li[@Class='BeyondOurReach.CompProperties_AbilityBloodlustCost']/cost", "pct") }} of the bloodlust bar for every use and can't use one with less left. Kill sates the bloodlust like any other kill, after the cost is paid. Umbrals pay nothing.

{{ abilities("BOR_DarkWound", "BOR_DarkKill", "BOR_DarkThrall", "BOR_DarkBolt") }}

Without Ideology there are no slaves, so Thrall recruits the target instead, brain damage and all.

## Transformation

Set the dark mirror to transformation and put a half-crystal pawn inside. The pawn stays in for as long as their brain is still flesh: at 50% crystal that's half a year, and more crystal makes it shorter. Nothing gets them out early. If the mirror loses power, the pawn is put out still crystallized, not Umbral, and has to start over. If the colony takes the Path of Light meanwhile, the mirror is destroyed with the pawn inside.

## Umbrals

A pawn emerges as an Umbral stripped of every bionic, prosthetic and implant; the crystallized brain is already an Umbral brain.

- Umbrals take no surgery. A lost part grows back only in the dark mirror: in healing mode it regrows an Umbral's lost parts one at a time, the largest first, a day each, with a progress bar on the mirror. A part the transformation replaces comes back as its Umbral part; anything else comes back as it was. Their genes can't be extracted.
- Becoming an Umbral wipes out every trait and memory. An Umbral feels nothing, and its mood stays at half whatever happens. With Ideology it takes up the Umbrals' own faith.
- Umbrals no longer hunger for blood, and tenebral psychosis barely touches them. They can't work the dark archotech altar, and Umbral buildings make everything the altar does.
- Umbral buildings work only for Umbral pawns.

## Umbral pacts

Umbrals are the Dark Archotechs' instruments. Each one makes its own pacts in the dark mirror's Pacts tab, on top of any research pact, and every pact paid grows the next stage of its Umbral body:

1. Umbral parts, up to {{ value("HediffDef", "BOR_UmbralTransformation", "modExtensions/li[@Class='BeyondOurReach.DefModExtension_UmbralTransformation']/partsPerPact") }} per pact, until eyes, ears, jaw, brain, arms, legs, heart, liver, kidneys and lungs are all Umbral. Each part comes after a few days of transformation sickness.
2. The exoskeleton and the exoskull, both from one pact.
3. The utility pod.

An Umbral pact lasts {{ value("QuestScriptDef", "BOR_UmbralPact", "root/durationDays") }} days, and its price is one of:

- a Righteous Slaughter, by any Umbral;
- another colonist, at least half crystal, put into the mirror for transformation;
- {{ value("QuestScriptDef", "BOR_UmbralPact", "root/tenebrite") }} tenebrite and {{ value("QuestScriptDef", "BOR_UmbralPact", "root/joints") }} crystalline joints laid out by a dark mirror;
- the death of the Umbral's blood relative or lover (never another Umbral), by the Umbral's own hand;
- a vigil: the Umbral kills no one until the time is up.

One deed can pay several Umbrals' pacts at once. A pact fails if time runs out before it's paid (except a vigil, which time pays), or if its Umbral dies or leaves the colony, and a failure brings the same punishment as a failed [dark pact](research.html#dark-pacts).

## Umbral research

With Ideology, a colonist who turns Umbral takes up the Umbral ideoligion, which allows umbral research and no other. While the colony works on anything else, they leave the benches alone, even when ordered. Dark pacts are still open to them, and so is umbral research to everyone else.

## Righteous Slaughter

Once you have an Umbral, a butcher table offers the Righteous Slaughter. Pick an Umbral and a prisoner: the Umbral pins the prisoner down, carries them to the table and tears them apart alive. Only a skull named after the victim is left, and it counts as an execution. Everyone else is disturbed by it unless their ideoligion exalts it.

For ten days afterwards, every Umbral in the colony recovers its abilities at {{ value("HediffDef", "BOR_SlaughterBlessing", "modExtensions/li[@Class='BeyondOurReach.DefModExtension_RighteousSlaughter']/cooldownSpeed", "pct") }} speed and transforms at {{ value("HediffDef", "BOR_SlaughterBlessing", "modExtensions/li[@Class='BeyondOurReach.DefModExtension_RighteousSlaughter']/transformationSpeed", "pct") }}. A table can do it only once in that time, unless an Umbral pact asks for a slaughter.

## The exoskeleton

Late in the change, an Umbral grows an **exoskeleton**, a crystal shell that shifts between camo, utility and combat form. Every form draws on one shared charge of {{ value("HediffDef", "BOR_UmbralExoskeleton", "comps/li[@Class='BeyondOurReach.HediffCompProperties_UmbralModeApparel']/maxHours") }} hours, which refills while the shell rests in no form. Only combat form is heavy armor, so an Umbral caught out of it, or whose charge runs dry mid-fight, is badly exposed.

Camo makes the Umbral invisible and leaves it unable to use its hands. Utility makes it a fast worker, and starting a bill switches to it when it can. Combat is heavy armor and slows work down a lot.

The shell feeds the body, so an Umbral never eats, and once the exoskull grows it never sleeps either. In every form, and in none, the two make it immune to toxic buildup and, with Odyssey, to vacuum. No clothing fits over the shell, though a helmet can be worn until the exoskull grows.

The **utility pod** grows from the arm as a blade, a tool, a gun or a launcher. It needs no ammo, the hand holds nothing else, and while it changes shape the Umbral is unarmed for a moment.

If that's too risky for your taste, turn on **Alternative balance for Umbral** in BOR's mod settings. Every form then has the armor of legendary Tenebral power armor, combat form takes the next tier step on top of that, and in combat form the utility pod deals {{ value("HediffDef", "BOR_UmbralUtilityPod", "comps/li[@Class='BeyondOurReach.HediffCompProperties_UmbralUtilityPod']/alternativeCombatDamageFactor", "pct") }} of its damage. In return, utility and combat form drain the charge faster: a full charge lasts them {{ value("HediffDef", "BOR_UmbralExoskeleton", "comps/li[@Class='BeyondOurReach.HediffCompProperties_UmbralModeApparel']/alternativeFormHours/li[2]") }} hours, while camo still gets all of it. Each of your Umbrals also gets a combat reserve bar. Drag it to set how much of the charge utility form leaves alone, so a long crafting session never eats the charge you need for a fight.

## Umbral buildings

Umbral buildings include the two strongest [forges](materials.html#forges) and the umbral shield. Every pawn under the shield's dome slowly falls to tenebral psychosis, and Orientis pawns can't bear to be near it.

The umbral dissector makes analysis at a nearby forge three times as fast. It works with the Solar, Kwazaari and Umbral forges, one per forge.

{{ things("BOR_Forge_IV", "BOR_Forge_V", "BOR_ForgeDissector_IV", "BOR_UmbralShield") }}

## The war

A colony on the Path of Dark can later be offered [the war](war.html) between the two paths, which is one of [the mod's endings](endings.html).
