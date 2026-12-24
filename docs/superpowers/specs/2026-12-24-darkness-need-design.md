# The need for more darkness

Status: approved.

**(call)** marks something the user did not decide.

## Intent

A tenebral pawn should not be able to stop halfway. After a while the pawn wants another tenebral part. Without one, the old psyche surfaces and rejects the archotech, and it gets worse the longer it goes on. Bloodlust runs beside it, so a pawn who neither kills nor changes ends up with extreme debuffs.

## Behavior

A new need, "darkness" **(call: name)**, sits beside bloodlust. It is full when a tenebral part goes in and runs out over 15 days, however many parts the pawn has. The clock keeps counting past empty.

| Days since the last part | Stage | Mood | Pain |
|---|---|---|---|
| 0-15 | satisfied | none | none |
| 15 | wanting | -5 | +5% |
| 30 | craving | -15 | +15% |
| 45 | rejecting | -30 | +35% |
| 60 and on | psyche resurfacing | -50 | +50% |

- Any new tenebral part, on any body part, puts the pawn back at day 0 and clears the debuffs at once. Losing a part changes nothing.
- Same pawns as bloodlust: adult colonists with at least one tenebral part. When the need goes, its debuffs go with it.
- The need goes away once the pawn is crystallized: at 50% brain crystallization, where the transformation pod accepts them **(call: the 50%)**. Below that it stays, since the first kill already starts crystallization. If crystallization falls back under 50%, the need returns at day 0 **(call)**.
- Umbrals and Orientis are free of it. Both transformations already take out every tenebral part, which removes the need.
- The mood loss adds to bloodlust's -50. The two needs do not otherwise touch each other.
- A pawn with no slot left gets no special treatment. By then they are crystallized or on the way to Orientis.
- The clock stops while the pawn's needs are frozen, as in cryptosleep **(call)**.
- Pawns in existing saves start at day 0 after the update.
- The need's tooltip gives the days since the last part **(call)**.

## Warnings

Pawns incapable of violence can never fill bloodlust, and Wimps are downed by the pain from day 45. The dark mirror's window says so in red on the pawn's card, and asks for confirmation before the first tenebral part **(call: where and when)**. The pain warning goes by the pain the pawn can take, not by the trait **(call)**.

## Non-goals

- New mental breaks, defection or letters. More breaks come from the lower mood alone.
- Changes to bloodlust, psychosis or crystallization.
- A setting to turn it off.

## Anti-goals

- Debuffs that arrive without warning. The bar shows them coming.
- A healthy pawn downed by this pain alone. Wimps are the exception, and the player is warned.

## Approaches

- **A. Need, health condition and thought (picked).** The need holds the clock and shows the bar, the condition carries the pain, the thought carries the mood. It reuses the bloodlust code that notices a new part and decides who has the need. Three pieces have to stay in step.
- **B. Health condition and thought only.** Fewer pieces, but no warning before day 15 and its own rules for who gets it.
- Folding it into bloodlust was ruled out: a kill and a new part would refill the same bar, and the two could not stack.

## How it is built

- The need is the only clock. The condition's stage and the thought's stage are both read from it, so they cannot drift apart.
- Stage days, mood and pain are set in XML.
- The condition is not curable by items or tending.
- Texts in English and Polish.
- The stage rule (days to stage) is covered by unit tests. The game behavior goes in `TESTPLAN.md`, with a dev action to move a pawn's clock forward.
- The website's tenebral road page gets a section on it.

Left to the builder: class and def names, exact wording, and where in `Source/Tenebral` it goes.
