---
summary: The ways to finish the game that BOR adds, what each one asks of your colony and where to start.
card: tex:BOR/Things/Factions/ModIcon
---
{% set w = "BeyondOurReach.WarSettingsDef" %}
{% set wd = "BOR_WarSettings" %}
Beyond Our Reach adds two endings of its own. The first is a mission for a colony on the Solar tier. The second is a war for a colony that has walked the Tenebral road to its end, and it plays out differently on each side.

| | The Skip Gate | The war |
|---|---|---|
| For | a colony on the Solar tier | a colony that has made the choice at the end of [the Tenebral road](tenebral-road.html) |
| Starts at | the solar fluid simulation array | an offer that comes to you once you qualify |
| Needs | the Ideology and Biotech DLCs | no DLC |
| If you fail | build another ship and try again | depends on your side: see below |
| After the credits | the colony plays on | the colony plays on |

Both are optional, and the vanilla endings still work as they always did.

## The Skip Gate

Build a solar fluid simulation array and send a colonist to talk to it. What it asks for leads to a ship, built from the vanilla parts and two new ones, and to a fight at the other end of the flight.

[The Skip Gate](skip-gate.html) has the full guide, with the story behind a spoiler box.

<details class="spoiler tier-solar" markdown="1">
<summary>Spoilers: how it ends</summary>

Your team goes through the Skip Gate to the mechanoid mothership and shuts it down by hacking three consoles. Nobody who goes comes back. Mechanoids stop across the galaxy: no more mechanoid raids, mech clusters, crashed ship parts or bosses. Your own mechanoids keep working.

</details>

## The war

A colony on either path can be offered a war against the other. It takes years, and accepting it is final: the enemy keeps attacking until it is over. If you never accept, nothing in your game changes.

[The war](war.html) has the full guide. That page gives away the choice at the end of the Tenebral road.

<details class="spoiler tier-orientis" markdown="1">
<summary>Spoilers: how it starts and ends on each side</summary>

| | Path of Dark | Path of Light |
|---|---|---|
| The offer comes when | you have at least one Umbral and the ultimate pact is done | you have kept {{ value(w, wd, "lightPactsNeeded") }} pacts of the light |
| You win by | building the dark spire, lighting it and holding it for {{ value(w, wd, "uploadHours") }} hours | finding the enemy's dark spire and tearing it down |
| Winning means | the Dark Archotechs come into this world | the Dark Archotechs lose their way into it |
| If it goes wrong | the spire falls, wrath drops to {{ value(w, wd, "fallenWrath") }}, and you can build another | a failed strike can be tried again. Once the wrath is full, you have {{ value(w, wd, "strikeDays") }} days left, and running out of time loses the war for good |

</details>
