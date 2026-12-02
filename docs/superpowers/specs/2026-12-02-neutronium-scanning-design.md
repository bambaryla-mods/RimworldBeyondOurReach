# Neutronium scanning: design

Players find the deep neutronium deposits too small. This replaces them. Neutronium no longer exists in the map's deep resource grid. Each condenser instead finds its own deposit through a radar minigame, then drains it at today's rate.

## Changes after review (2026-12-02)

These replace the matching parts below:
- **Pause:** whenever the radar stops (paused, a pausing dialog, no power, the scanner gone), any ping is cancelled and every hidden deposit moves. The ring is never drawn while the radar is stopped.
- **Miss:** the radar recalibrates for 5 seconds after a miss, showing "Recalibrating..." in the middle, with no pings.
- **Ring size:** it depends on the scanner's skill alone, never on the deposit's size, so the ring tells you nothing about what you are catching. At most a quarter of the radar.
- **Drift:** the ring's centre drifts slowly while it shrinks, so even a specialist has to follow it.
- **Ping sound:** it plays when the ring appears, not when the cursor first passes over the deposit.
- **Skill floor:** a scanner's Intellectual and Mining must add up to at least 10.
- **Detect list:** every free colonist is listed; those who can't scan are greyed out with the reason.
- **Tanks:** Detect needs a neutronium tank on the condenser's network, and neutronium never drops on the ground. With no tank, extraction waits.
- **Solar flares:** they still count as power loss. Shields are the answer.
- **Letter:** one per save, however many maps had neutronium.

## Removing the old deposits

- `BOR_Neutronium` loses `deepCommonality`, `deepCountPerPortion`, `deepLumpSizeRange`, `deepCountPerCell` and its VEF `deepColor`. New maps get no neutronium in the deep grid.
- On loading a save, every map clears all neutronium from its deep resource grid, once. A save that had any gets one letter explaining the change.
- With no neutronium in the deep grid, vanilla and BOR deep drills can no longer mine it either.
- Condensers drop `PipeSystem.CompProperties_DeepExtractor`, `PlaceWorker_DeepExtractor` and the VEF `deepResourcesOnGUI` overlay.

## Condenser changes

- All three condensers (solar, kwazaari, umbral) get the scanner and the new extractor.
- Each gets an interaction cell just below its footprint. The building becomes rotatable but draws the same in every rotation. Condensers already built keep their rotation (south side), and if walls block that cell, that is the player's problem.

## The Neutro tab

- A tab titled **Neutro** on every condenser. It shows a round radar display and a **Detect** button.
- **Detect** lists the free colonists who can do both Mining and Intellectual work, with their skills. Picking one sends that pawn to the condenser's interaction cell. Pawns never start scanning on their own.
- The pawn stays as long as the tab stays open. They leave when the tab closes, or when normal work behaviour forces them to: drafted, mental break, downed, urgently hungry, very tired, danger.
- The radar works only while the pawn is at the console, the condenser has power and the game is not paused. Pausing freezes it, including any ping in progress.

## Hidden deposits

- A fresh field of hidden deposits is generated each time the tab is opened. Closing the tab discards it.
- The field always holds a few deposits. A deposit lost to a miss is replaced by a new one somewhere else, so there is always something to find. Tries are unlimited for as long as the pawn keeps working.
- Deposit size runs from 250,000 to 500,000,000. Small deposits are common and big ones are rare: the size is picked on a log scale, weighted towards the small end.

## The ping

1. The cursor passes near a hidden deposit.
2. After a short delay, a ring appears centred on the deposit and grows to full size.
3. The ring shrinks back down. The cursor must stay inside it the whole time it shrinks. All of this takes about 1 to 2 seconds.
4. If the cursor stays inside until the ring disappears, the deposit is found. If it leaves the ring at any point, the deposit is lost and replaced elsewhere.

The ring's full size grows with the scanning pawn's Intellectual and Mining skills, and shrinks with the deposit's size. A pawn with poor skills gets rings too small to follow. A great specialist gets rings that are comfortable. The biggest deposits give the smallest rings.

Feedback: a ping sound when a ring appears, a success sound when a deposit is found, a failure sound and a red flash when one is lost. The sounds are made for this feature.

## Found deposits

- A condenser holds at most one deposit. Finding one ends the scan, and the pawn leaves.
- While it holds a deposit, **Detect** is replaced by **Abandon deposit**, which asks for confirmation. Abandoning throws the deposit away so you can scan for a different one, which is a gamble.
- When a deposit runs dry, a message says so, and the condenser can scan again.

## Extraction

Unchanged from today:
- Each condenser extracts 200 per portion, every 250 ticks (solar), 125 (kwazaari) or 64 (umbral), while powered and switched on.
- Neutronium goes into the pipe network's storage. If the network has no storage at all, it drops on the ground next to the condenser.
- If the storage is full, extraction waits.

## Power loss

If the condenser is without power for one in-game hour in a row, it loses its deposit. Switching it off counts, because that is a risk the player takes. Power coming back within the hour keeps the deposit. Moving (minifying), deconstructing or destroying the condenser also loses the deposit.
