---
summary: A second ending, for colonies that have reached the Solar tier. It is not the ship you know.
card: icon:BOR_SolarDropPod,BOR_Ship_SunsteelBeam
---
{% set s = "BeyondOurReach.SkipGateSettingsDef" %}
{% set d = "BOR_SkipGateSettings" %}
The Solar tier gives a colony a goal of its own: an ending you fight for, built on the vanilla ship. It starts at the solar fluid simulation array, which has more to say than its research suggests. Send a colonist to talk to it.

This ending needs the Ideology and Biotech DLCs. Without both, nothing on this page appears in the game. Odyssey is optional.

Two new ship parts belong to it. They unlock late, and only once the array has learned how:

{{ things("BOR_Ship_SunsteelBeam", "BOR_SolarDropPod") }}

The vanilla escape is untouched. You can still build a ship and leave the old way.

That's all this page says by default. The box below tells the whole thing, including how it ends.

<details class="spoiler tier-solar" markdown="1">
<summary>Spoilers: the Skip Gate mission, start to finish</summary>

### What the array wants

The array keeps a model of the mechanoids, and the model has three holes in it. Each is filled by studying the corpse of one of Biotech's three bosses at the array:

| Boss | What the array learns |
|---|---|
| Diabolus | how the mechanoids' drop pods work. This opens the research for the two parts above |
| War queen | where the mechanoid mothership is |
| Apocriton | the Skip Gate, the only way to reach it |

Carry each corpse to the array and have a colonist study it there for about {{ value(s, d, "analysisHours") }} hours. Studying doesn't use the corpse up, and if one is lost before that, you can call the boss again.

The research the diabolus opens is called solar drop pods. It costs {{ value("ResearchProjectDef", "BOR_Research_SolarDropPods", "baseCost") }} points and also needs nuclear metallurgy and vanilla's starflight basics. The other two findings need no research.

A mechanitor calls the bosses the usual way. If the mechanoids have already been shut down in your world, no boss can be called any more, and a set of findings that is still incomplete stays that way.

### The ship

The ship is the vanilla one, with a sunsteel docking beam somewhere in its structure and solar drop pods docked to that beam. The pods take the place of the sleepers. Whoever and whatever you load into them is what arrives. People and supplies share the same space, so every crate of shells is a colonist's worth of weight you chose not to send.

Each pod holds {{ value("ThingDef", "BOR_SolarDropPod", "comps/li[@Class='BeyondOurReach.CompProperties_SolarPodTransporter']/massCapacity") }} kg, three times a vanilla transport pod. It has to touch a sunsteel docking beam, on any side, and it needs no launcher or fuel. Colonists, prisoners, animals and your own mechanoids can all go.

Before the launch you need:

- a computer core, a reactor, three engines and a sensor cluster, all connected. The sunsteel beam counts as the structural beam
- the reactor warmed up. That is the vanilla 15 days, with the vanilla raids
- at least one docked pod, fully loaded, with a colonist aboard
- nobody in the ship's cryptosleep caskets, if you built any. This ending doesn't need them

With the mothership and the Skip Gate both found, the ship's computer core gets a second launch button. The confirmation tells you who is going, who has no protection against vacuum, and whether anyone aboard can hack.

Nobody who goes comes back. Choose the team knowing that.

### The flight

The ship rises, a skip opens above it, and it is gone. The flight takes {{ value(s, d, "flightDays") }} days. No time passes for the team or their cargo.

### The mothership

The team's pods come down along the southern edge of a barren hull, in front of a plasteel complex about {{ value(s, d, "complexBlockSize") }} tiles across. With Odyssey the whole place is in vacuum. The ship flies on and is lost.

Inside are three consoles, far apart, each guarded by one of the three bosses, and a garrison that does not care how rich your colony is. Its size follows the difficulty's threat scale and nothing else:

| Difficulty | Garrison (raid points) |
|---|---|
| Peaceful | {{ value(s, d, "garrisonPoints", scale=0.1) }}. The three bosses are worth more than that, so they come alone |
| Community builder | {{ value(s, d, "garrisonPoints", scale=0.3) }} |
| Adventure story | {{ value(s, d, "garrisonPoints", scale=0.6) }} |
| Strive to survive | {{ value(s, d, "garrisonPoints") }} |
| Blood and dust | {{ value(s, d, "garrisonPoints", scale=1.55) }} |
| Losing is fun | {{ value(s, d, "garrisonPoints", scale=2.2) }} |

There are mechanoid turrets as well, in the rooms and outside against the hull, and {{ value(s, d, "mortarCount") }} auto mortars deep inside that open fire {{ value(s, d, "mortarDelayHours") }} hour after you land.

The rooms hold generators, reactors and gestators. They give cover, but generators explode when they are destroyed.

Mech cluster buildings are scattered through the rooms on top of that. With Royalty there are capsules and drop beacons full of more mechanoids, each with a proximity alarm in the same room, birthers that keep making new ones, shield generators, and unstable power cells that are worth shooting while mechanoids stand beside them. Without Royalty you meet only mini-slugger turrets and mech nodes.

**The countdown.** For {{ value(s, d, "countdownHours") }} hours the mechanoids hold their rooms and fight only what comes to them. Every mechanoid that dies takes {{ value(s, d, "hoursPerKill") }} hour off that time, so you can't shell the place for a day at no cost. Destroyed turrets don't count. When the time runs out, everything aboard comes for the team and does not stop.

**The consoles.** A colonist hacks a console by standing at it, and it takes about twice as long as an ancient terminal. The consoles can't be destroyed. The first one hacked brings drop pods down beside it with {{ value(s, d, "dropShares/li[1]", "pct") }} of the garrison's strength again, and the second brings {{ value(s, d, "dropShares/li[2]", "pct") }}. The third is the last.

### If it goes wrong

The mission is lost when the last colonist there dies. A team that can no longer win can also give the mission up, from any colonist there or from the array at home. Either way the colony carries on, what the array learned stays learned, and you can build another ship and send another team. The next mothership is not the same one.

### The last console

Hacking the third console shuts the mothership down, and it does not shut down quietly. The complex tears itself apart around the team. Nobody there survives.

Across the galaxy the mechanoids stop. For your colony that means no more mechanoid raids, no mech clusters, no crashed ship parts, and no bosses to call. Your own mechanoids keep working.

The credits roll, and then the game hands the colony back to you. Whoever stayed home grieves for the team and remembers what it did (+{{ value("ThoughtDef", "BOR_SkipGate_MechSlayers", "stages/li[1]/baseMoodEffect") }} mood for {{ value("ThoughtDef", "BOR_SkipGate_MechSlayers", "durationDays") }} days), and the colony plays on in a world without its oldest enemy. The Skip Gate does not open a second time.

</details>
