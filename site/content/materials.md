---
summary: Sunsteel, kwazaari alloy and tenebrite, the clusters that install bionics, and neutronium, the volatile resource that feeds it all.
card: banner:neutronium
---
## Materials

Each tier has a metal and a fabric that outclass plasteel and hyperweave. Tenebral tech uses a single material for both.

{{ things("BOR_Sunsteel", "BOR_Sunweave", "BOR_QuasarAlloy", "BOR_QuasarAlloyWeave", "BOR_Tenebrite") }}

## Clusters

Clusters are containers of tiny machines that do the work when a bionic is installed. Each tier of bionics needs its own size of cluster, and attoclusters can't be crafted at all.

{{ things("BOR_Nanoclusters", "BOR_Picoclusters", "BOR_Femtoclusters", "BOR_Attoclusters") }}

## Neutronium

{{ banner("neutronium", "") }}

Neutronium lies in deep pockets that only a condenser can find. Connect a condenser to a tank, open its Neutro tab and press Detect. A colonist whose intellectual and mining skills add up to at least 10 runs the scan, and you sweep the radar with your cursor. The pockets are hidden: when the cursor passes over one, a ring appears, drifts and closes, and you have to keep the cursor inside it until it does. Better scanners get bigger rings. The ring tells you nothing about the pocket, which can hold anything from 250,000 to 500 million units. Miss, and the radar needs a few seconds to recalibrate; pause, and the pockets move.

{{ screenshot("neutronium-radar", "A colonist scanning for neutronium: the Neutro tab's radar with a ring closing over a hidden pocket") }}

A condenser drains one pocket at a time, and you can abandon it to gamble on a bigger one. Leave a condenser without power for an hour, or move it, and its pocket is gone.

Pipes carry the neutronium, and tanks store it. Tanks need power the whole time: an unpowered tank damages itself until it explodes, so a blackout gets you fireworks.

Neutronium is the explosive in BOR's shells and special Combat Extended ammo, a fuel for power plants, and the raw material of the forges.

{{ things("BOR_NeutroniumCondenser_TI", "BOR_NeutroniumCondenser_TII", "BOR_NeutroniumTank", "BOR_NeutroniumPipe", "BOR_NeutroniumTap", "BOR_NeutroniumDrain") }}

{{ screenshot("neutronium-net", "A neutronium net: condensers, pipes and tanks") }}

## Forges

Forges copy items. A colonist feeds an item to the forge to analyze, which destroys it. If the analysis works, the forge learns a schematic. A colonist's chance is their intellectual skill out of 25, and better forges add to it; a failed analysis loses the item for nothing. From then on the forge can make that item over and over from neutronium, without any of the usual ingredients. A healer mech serum, for example, needs nothing but neutronium.

Copies come out at normal quality, whatever the quality of the item you analyzed. Some things can't be copied at all: persona weapons, techprints, archotech body parts, psytrainers, psychic lances and pulsers, anima seeds and AI persona cores. Each forge also turns away items too complex for it.

Each schematic can run a set number of times, keep a stock topped up to a target, or run forever. Overdrive multiplies the output, at the cost of more power and wear. A colonist has to go to the forge to change its overdrive level. A forge's start threshold holds production until its net has at least that much neutronium stored, so a busy forge doesn't drain the tanks your shells and power plants need. To free up schematic cells, clear a column: it takes an hour of work for each schematic in it. Schematics can be dragged between cells, and the order of pending analyses changes the same way — except for a cell that is in the middle of a run, which stays put until it finishes.

{{ things("BOR_Forge_I", "BOR_Forge_II") }}

{{ screenshot("forge-tab", "The forge tab with schematics queued") }}
