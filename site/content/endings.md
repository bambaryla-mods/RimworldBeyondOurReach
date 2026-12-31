---
summary: The ways to finish the game that BOR adds, what each one asks of your colony and where to start.
card: tex:BOR/Things/Factions/ModIcon
---
{% set w = "BeyondOurReach.WarSettingsDef" %}
{% set wd = "BOR_WarSettings" %}
{% set s = "BeyondOurReach.SkipGateSettingsDef" %}
{% set d = "BOR_SkipGateSettings" %}
Beyond Our Reach adds two endings of its own. The first is a mission for a colony on the Solar tier. The second is a war for a colony that has walked the Tenebral road to its end, and it plays out differently on each side.

| | The Skip Gate | The war |
|---|---|---|
| For | a colony on the Solar tier | a colony that has made the choice at the end of [the Tenebral road](tenebral-road.html) |
| Starts at | the solar fluid simulation array | an offer that comes to you once you qualify |
| Needs | the Ideology and Biotech DLCs, and a mechanitor | no DLC |
| How long | as fast as you can prepare, then one long battle | years, then one last battle |
| Who fights it | a team that leaves the colony | the whole colony |
| If you fail | build another ship and try again | depends on your side: see below |
| After the credits | the colony plays on | the colony plays on |

Both are optional, and the vanilla endings still work as they always did. The two are separate, so one colony can earn both.

## The Skip Gate

Build a solar fluid simulation array and send a colonist to talk to it. What it asks for leads to a ship, built from the vanilla parts and two new ones, and to a fight at the other end of the flight.

[The Skip Gate](skip-gate.html) has the full guide, with the story behind a spoiler box.

<details class="spoiler tier-solar" markdown="1">
<summary>Spoilers: every step, and how it ends</summary>

1. **Ask the array.** It needs the corpses of Biotech's three mechanoid bosses: the diabolus, the war queen and the apocriton. A mechanitor calls them.
2. **Study the three.** A colonist studies each corpse at the array. The diabolus opens the research for solar drop pods, the war queen gives away the mechanoid mothership, and the apocriton the Skip Gate that leads to it.
3. **Build the ship.** It is the vanilla ship with a sunsteel docking beam, and solar drop pods docked to the beam in place of sleepers.
4. **Load the pods.** Take fighters, someone who can hack, ammunition, medicine and food. With Odyssey, everyone needs protection from vacuum. Nobody who goes comes back.
5. **Launch from the computer core.** The flight takes {{ value(s, d, "flightDays") }} days.
6. **Use the quiet.** For up to {{ value(s, d, "countdownHours") }} hours the mechanoids hold their rooms. Then all of them attack.
7. **Hack the {{ value(s, d, "consoleCount") }} consoles.** The first two bring reinforcements down beside them. The last one wins.

The mothership tears itself apart with the team aboard, and mechanoids stop across the galaxy: no more mechanoid raids, mech clusters, crashed ship parts or bosses. Your own mechanoids keep working. The credits name everyone who flew and everyone who stayed, and those at home get +{{ value("ThoughtDef", "BOR_SkipGate_MechSlayers", "stages/li[1]/baseMoodEffect") }} mood for {{ value("ThoughtDef", "BOR_SkipGate_MechSlayers", "durationDays") }} days.

If the team dies first, the colony keeps what the array learned and can send another ship.

</details>

## The war

A colony on either path can be offered a war against the other. It takes years, and accepting it is final: the enemy keeps attacking until it is over. If you never accept, nothing in your game changes.

[The war](war.html) has the full guide. That page gives away the choice at the end of the Tenebral road.

<details class="spoiler tier-orientis" markdown="1">
<summary>Spoilers: every step on each side, and how it ends</summary>

| | Path of Dark | Path of Light |
|---|---|---|
| The offer comes when | you have at least one Umbral and the ultimate pact is done | you have kept {{ value(w, wd, "lightPactsNeeded") }} pacts of the light |
| You win by | building the dark spire, lighting it and holding it for {{ value(w, wd, "uploadHours") }} hours | finding the enemy's dark spire and tearing it down |
| Winning means | the Dark Archotechs come into this world | the Dark Archotechs lose their way into it |
| If it goes wrong | the spire falls, wrath drops to {{ value(w, wd, "fallenWrath") }}, and you can build another | a failed strike can be tried again. Once the wrath is full, you have {{ value(w, wd, "strikeDays") }} days left, and running out of time loses the war for good |

**On the Path of Dark**

1. Accept the offer. From then on you gather wrath, from 0 to {{ value(w, wd, "lightingWrath") }}, by keeping pacts and doing missions.
2. New chapters open as the wrath grows, and each brings stronger attacks from the Orientis crusade.
3. From chapter {{ value(w, wd, "allyChapter") }} on, win over the pirates and the tribes with a mission each.
4. At {{ value(w, wd, "lightingWrath") }} wrath, build the dark spire at home, give each ally a job, and have an Umbral light it.
5. Keep it standing. The crusade assaults it every {{ value(w, wd, "assaultHours") }} hours, and its champion leads the last assault.

**On the Path of Light**

1. Accept the offer. You gather intel, from 0 to 100, and hold down a wrath that rises by itself.
2. Pacts and most missions lower the wrath. Intel comes from missions and war pacts, and it opens the chapters.
3. From chapter {{ value(w, wd, "allyChapter") }} on, win over the outlanders, the Solar Republics, the Kwazaari and, with Royalty, the Empire.
4. At 100 intel you know where the dark spire stands. Strike when you are ready: the lower the wrath, the fewer defenders.
5. Bring the spire down. Enemy reinforcements arrive every {{ value(w, wd, "reinforceHours") }} hours until it falls.

Winning rolls the credits, which name your colonists. After that there are no more war missions or attacks.

</details>
