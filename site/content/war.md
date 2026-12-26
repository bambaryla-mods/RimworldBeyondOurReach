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

A new mission comes about every ten days, with at most {{ value(s, d, "missionsAtOnce") }} open at once, and waits {{ value(s, d, "missionLastsDays") }} days for someone to come. Both sides fight over the same things: tenebrite crystals planted near towns, people on the edge of psychosis, captives, and lesser spires. A Light colony also hunts for intel. A mission left undone costs the Dark nothing, but it raises the wrath against the Light.

### Allies

From chapter {{ value(s, d, "allyChapter") }} on, others can be won over with a mission each. The Light can win the outlanders, the Solar Republics, the Kwazaari and the Empire, the Dark pirates and tribes. Before the last battle you give each ally one of two jobs:

| Ally | One job | Or the other |
|---|---|---|
| Outlanders | no reinforcements on foot | medicine and food, and the badly wounded taken home |
| Solar Republics | no reinforcements by air | {{ value(s, d, "orbitalStrikes") }} orbital strikes you aim |
| Kwazaari | eight elite soldiers under your command | the spire starts with {{ value(s, d, "sabotage", "pct") }} of its health gone, once in a war |
| Empire | your squad lands inside the outer defenses | four cataphracts under your command |
| Pirates | every assault a third smaller | ten pirates under your command |
| Tribes | warriors who meet every assault at the edge of the map | the upload ends {{ value(s, d, "bloodRiteHours") }} hours sooner |

### The last battle: Dark

At full wrath your colony can build the dark spire. An Umbral lights it, and then it has to stand for {{ value(s, d, "uploadHours") }} hours. The crusade assaults it every {{ value(s, d, "assaultHours") }} hours, each time larger, and its champion leads the last assault.

If the spire falls, wrath drops to {{ value(s, d, "fallenWrath") }} and you can build another. The Dark can be set back but never loses the war for good.

### The last battle: Light

At full intel you know where the dark spire stands, and you can strike it whenever you like. The higher the wrath, the more defenders it has. The Umbral champion guards it, and with Anomaly some of the defenders are that DLC's creatures. More enemies come every {{ value(s, d, "reinforceHours") }} hours until the spire falls. A strike that fails can be tried again, and the spire keeps its damage.

If the wrath fills first, the spire is lit whether you are ready or not, and you have {{ value(s, d, "strikeDays") }} days to bring it down. Run out of time and the war is lost for good. The colony lives on and the attacks stop, but this ending is closed.

### The end

Hold the spire, or bring it down, and the credits roll. Then the game hands the colony back to you, with the war over.

</details>
