---
summary: A war for colonies that have chosen their path, with an ending of its own. Spoilers for the Tenebral road.
card: tex:BOR/Things/Factions/OrientisIcon
---
{% set s = "BeyondOurReach.WarSettingsDef" %}
{% set d = "BOR_WarSettings" %}
This page gives away the choice at the end of [the Tenebral road](tenebral-road.html). If you'd rather find out in game, turn back here.

A colony that has taken the [Path of Dark](path-of-dark.html) or the Path of Light can join the war between the two. It is a campaign that takes years, and winning it is one of the game's endings.

You are asked once. The call comes when the colony has gone far enough down its path:

- **Dark**: you have at least one Umbral and the ultimate pact is done.
- **Light**: you have kept {{ value(s, d, "lightPactsNeeded") }} pacts of the light.

A colony that chose its path long ago gets the call as soon as it qualifies. "Not yet" costs nothing, and the offer then waits in the Pacts tab of the dark mirror or the blessing bench. If you never accept, nothing in your game changes.

A Dark colony follows the war at an umbral war console, which joins the build menu once you accept. Only an Umbral can build it. A Light colony does the same from the Pacts tab of its blessing bench.

{{ things("BOR_War_Console") }}

Accepting is final. The enemy will attack your colony again and again until the war is over, and it can't be called off.

No DLC is needed. Some of the allies and enemies come from Royalty and Anomaly and only appear with them. With the Expeditions mod, you can send a squad on any of the war's missions and stay home yourself. The last battle is always yours to fight.

That's all this page says by default. The box below tells the whole thing, including how it ends.

<details class="spoiler tier-orientis" markdown="1">
<summary>Spoilers: the war, start to finish</summary>

### Wrath and intel

Wrath runs from 0 to 100. The Dark gathers it, and the Light holds it down. For a Light colony it starts at {{ value(s, d, "lightStartWrath") }} and rises by {{ value(s, d, "lightWrathPerDay") }} a day on its own. A Light colony also gathers intel, from 0 to 100, to find out where all of it is heading.

| | Dark: wrath | Light: wrath | Light: intel |
|---|---|---|---|
| Pact kept | +{{ value(s, d, "darkPactWrath") }} | {{ value(s, d, "lightPactWrath") }} | |
| War pact kept | +{{ value(s, d, "darkWarPactWrath") }} | {{ value(s, d, "lightWarPactWrath") }} | +{{ value(s, d, "lightWarPactIntel") }} |
| Hunter killed | | {{ value(s, d, "lightHunterWrath") }} | |
| Raid beaten | | {{ value(s, d, "lightRaidWrath") }} | |
| Dark building wrecked, or Umbral of yours killed, in an attack | {{ value(s, d, "darkWreckedWrath") }} each, {{ value(s, d, "darkWreckedPerAttack") }} at most | | |

Missions move both numbers the most. The war pact is a new pact at the mirror or the bench. It pays only in the war, and it can be made again and again.

### The chapters

The war has five chapters. They open with wrath for the Dark and with intel for the Light, and an open chapter never closes again.

| Chapter | Dark | Light | The enemy |
|---|---|---|---|
| 1. Whispers | {{ value(s, d, "darkChapters/li[1]") }} | {{ value(s, d, "lightChapters/li[1]") }} | omens in the sky |
| 2. Hunters | {{ value(s, d, "darkChapters/li[2]") }} | {{ value(s, d, "lightChapters/li[2]") }} | a lone hunter who comes for one of your people |
| 3. Open war | {{ value(s, d, "darkChapters/li[3]") }} | {{ value(s, d, "lightChapters/li[3]") }} | raids |
| 4. Spires | {{ value(s, d, "darkChapters/li[4]") }} | {{ value(s, d, "lightChapters/li[4]") }} | larger raids, more often as wrath climbs |
| 5. The upload | {{ value(s, d, "darkChapters/li[5]") }} | {{ value(s, d, "lightChapters/li[5]") }} | the last battle |

A Dark colony fights Orientis crusaders in golden armor, with body parts touched by the holy: arms and legs on a melee crusader, eyes and arms on those with guns, more on a domitor, and everything that can be blessed on the champion. Their gear burns away when they fall. A Light colony fights Umbrals. Crusaders come in large numbers. Umbrals come in small ones, but each is far stronger than a crusader.

### Missions

A new mission comes about every ten days, with at most {{ value(s, d, "missionsAtOnce") }} open at once, and waits {{ value(s, d, "missionLastsDays") }} days for someone to come. Both sides fight over the same things: tenebrite crystals planted near towns, people on the edge of psychosis, captives, and lesser spires. A Light colony also hunts for intel. A mission left undone costs the Dark nothing, but against the Light it raises the wrath by half of what the mission would have taken off.

| Mission | Chapter | Dark | Light |
|---|---|---|---|
| The seeding | {{ value("BeyondOurReach.WarMissionDef", "BOR_War_DarkSeeding", "chapter") }} | plant a tenebrite crystal and guard it for two days against three waves: +{{ value("BeyondOurReach.WarMissionDef", "BOR_War_DarkSeeding", "wrath") }} wrath | destroy the crystal and its guards: {{ value("BeyondOurReach.WarMissionDef", "BOR_War_LightSeeding", "wrath") }} wrath, +{{ value("BeyondOurReach.WarMissionDef", "BOR_War_LightSeeding", "intel") }} intel |
| The calling | {{ value("BeyondOurReach.WarMissionDef", "BOR_War_DarkCalling", "chapter") }} | find someone in a trance and bring them home alive, half crystal already: +{{ value("BeyondOurReach.WarMissionDef", "BOR_War_DarkCalling", "wrath") }} wrath | reach them before the Umbrals do and bring them home, where the voices leave them: {{ value("BeyondOurReach.WarMissionDef", "BOR_War_LightCalling", "wrath") }} wrath, +{{ value("BeyondOurReach.WarMissionDef", "BOR_War_LightCalling", "intel") }} intel |
| The harvest | {{ value("BeyondOurReach.WarMissionDef", "BOR_War_DarkHarvest", "chapter") }} | break a crusader escort and bring home at least three of five pilgrims: +{{ value("BeyondOurReach.WarMissionDef", "BOR_War_DarkHarvest", "wrath") }} wrath | free at least three of four captives from an Umbral camp: {{ value("BeyondOurReach.WarMissionDef", "BOR_War_LightHarvest", "wrath") }} wrath, +{{ value("BeyondOurReach.WarMissionDef", "BOR_War_LightHarvest", "intel") }} intel |
| A lesser spire | {{ value("BeyondOurReach.WarMissionDef", "BOR_War_DarkLesserSpire", "chapter") }} | raise a spire and guard it for two days against three waves: +{{ value("BeyondOurReach.WarMissionDef", "BOR_War_DarkLesserSpire", "wrath") }} wrath | fight your way in and tear it down: {{ value("BeyondOurReach.WarMissionDef", "BOR_War_LightLesserSpire", "wrath") }} wrath, +{{ value("BeyondOurReach.WarMissionDef", "BOR_War_LightLesserSpire", "intel") }} intel |

Three more are for the Light alone, and they are the fastest way to intel:

| Mission | Chapter | What to do | Intel |
|---|---|---|---|
| Take one alive | {{ value("BeyondOurReach.WarMissionDef", "BOR_War_TakeAlive", "chapter") }} | capture a Tenebral Vanquisher and question them at home. One you already hold will do | +{{ value("BeyondOurReach.WarMissionDef", "BOR_War_TakeAlive", "intel") }} |
| The broken mirror | {{ value("BeyondOurReach.WarMissionDef", "BOR_War_BrokenMirror", "chapter") }} | raid a Vanquisher stronghold and bring its cracked mirror home | +{{ value("BeyondOurReach.WarMissionDef", "BOR_War_BrokenMirror", "intel") }} |
| Follow the harbinger | {{ value("BeyondOurReach.WarMissionDef", "BOR_War_FollowHarbinger", "chapter") }} | search an Umbral landing site, then the place it leads to | +{{ value("BeyondOurReach.WarMissionDef", "BOR_War_FollowHarbinger", "intel") }} |

### Allies

From chapter {{ value(s, d, "allyChapter") }} on, others can be won over with a mission each. The Light can win the outlanders, the Solar Republics, the Kwazaari and the Empire, the Dark pirates and tribes. These missions wait until you do them, and a failed one can be tried again after {{ value(s, d, "allyRetryDays") }} days.

| Ally | Side | How to win them |
|---|---|---|
| Outlanders | Light | stand with one of their towns against three waves of Umbrals |
| Solar Republics | Light | secure the wreck of a fallen harbinger for them |
| Kwazaari | Light | take back a stolen data core and bring it home |
| Empire | Light | save a noble's retinue from three waves of Umbrals. Needs Royalty |
| Pirates | Dark | take a camp together with them and let them keep the loot |
| Tribes | Dark | have one of your Umbrals strike the last blow on the beast that hunts them |

The Light's allies can't be hostile to you. The Dark's can, and once won over they stop raiding you while the war runs. 
Before the last battle you give each ally one of two jobs:

| Ally | One job | Or the other |
|---|---|---|
| Outlanders | no reinforcements on foot | medicine and food, and the badly wounded taken home |
| Solar Republics | no reinforcements by air | {{ value(s, d, "orbitalStrikes") }} orbital strikes you aim |
| Kwazaari | eight elite soldiers under your command | the spire starts with {{ value(s, d, "sabotage", "pct") }} of its health gone, once in a war |
| Empire | your squad lands inside the outer defenses | four cataphracts under your command |
| Pirates | every assault a third smaller | ten pirates under your command |
| Tribes | warriors who meet every assault at the edge of the map | the upload ends {{ value(s, d, "bloodRiteHours") }} hours sooner |

### The last battle: Dark

At full wrath your colony can build the dark spire. You place it from the war console's screen, not the Architect menu. It costs {{ value("ThingDef", "BOR_War_DarkSpire", "costList/BOR_Tenebrite") }} tenebrite and {{ value("ThingDef", "BOR_War_DarkSpire", "costList/BOR_ComponentIII") }} crystalline joints, and needs heavy ground and a builder with construction {{ value("ThingDef", "BOR_War_DarkSpire", "constructionSkillPrerequisite") }}. An Umbral lights it, and then it has to stand for {{ value(s, d, "uploadHours") }} hours. The crusade assaults it every {{ value(s, d, "assaultHours") }} hours, each time larger: the first has {{ value(s, d, "assaultFirst", "pct") }} of the strength of an ordinary raid on your colony, the last {{ value(s, d, "assaultLast", "pct") }}. The champion leads the last one. No assault starts in the final {{ value(s, d, "assaultFreeHours") }} hours.

If the spire falls, wrath drops to {{ value(s, d, "fallenWrath") }} and you can build another. The Dark can be set back but never loses the war for good.

### The last battle: Light

At full intel you know where the dark spire stands, and you can strike it whenever you like. The higher the wrath, the more defenders it has. The Umbral champion guards it, and with Anomaly some of the defenders are that DLC's creatures. More enemies come every {{ value(s, d, "reinforceHours") }} hours until the spire falls, in turn by road and by harbinger. A strike that fails can be tried again. The spire keeps its damage, about half of the fallen defenders are replaced, and your allies need {{ value(s, d, "allyRestDays") }} days before they can fight again.

If the wrath fills first, the spire is lit whether you are ready or not, and you have {{ value(s, d, "strikeDays") }} days to bring it down. Run out of time and the war is lost for good. The colony lives on and the attacks stop, but this ending is closed.

### The end

Hold the spire, or bring it down, and the credits roll. Then the game hands the colony back to you, with the war over.

</details>
