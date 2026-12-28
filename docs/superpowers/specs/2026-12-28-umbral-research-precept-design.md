# Umbral research precept: short design

Items marked (call) are the builder's choices, not decided by the user.

## Intent

Followers of the Umbral ideoligion may research only umbral projects. Ordinary research is forbidden to them.

Today the ideoligion holds vanilla's `Research_None`, which forbids all research, umbral projects included. The new precept replaces it, so for Umbrals this loosens the rule.

## Behaviour

- A new precept, `BOR_Research_UmbralOnly`, sits in vanilla's `Research` issue, so an ideoligion holds it instead of another research precept. Label "umbral only", high impact. (call)
- A project is umbral when its `requiredResearchBuilding` is the umbral spire (`BOR_Research_Unlocker_IV`). That covers tiers IV and V, the tier V gate, and mod compat projects made for the spire (harbinger, vaccines).
- While the active project is not umbral, a follower does no research and takes other work. Ordering them to the bench by hand is refused too.
- If the active project changes to an ordinary one while a follower is researching, they stop at once.
- The rule follows the ideoligion, not the xenotype. Colonists of other ideoligions can still research everything, umbral projects included.
- Random ideoligions never roll it. A player can pick it in the ideoligion editor, like the technology trade precepts. (call)
- In existing saves, the Umbral faction's ideoligion swaps `Research_None` for the new precept on load. Other ideoligions are left alone.

## Non-goals

- Dark pacts: Umbrals can still make them for tenebral research and for the umbral gate (decided by the user).
- The dark archotech commune, Umbral pacts and pacts of the light: unchanged.
- No mood or opinion effects: Umbrals feel nothing. (call)
- Nothing changes without Ideology.

## Approaches

1. **A precept rule of its own. Picked by the user.** A subclass of vanilla's `PreceptComp_UnwillingToDo` allows the act when the active project is umbral. The game already asks this wherever it enforces `Research_None`. It asks only when the job starts, so a small patch on `JobDriver_Research` covers a project switched midway.
2. **An allow-list on the precept, enforced by patching the research job.** Reusable for other ideoligions, but needs more code and patches, and nothing else would use it yet.

Tying the rule to the Umbral xenotype was ruled out: the request was for a precept.

## What it touches

- `Mods/Ideology/Defs/`: the precept def, with vanilla's research issue icon. (call)
- `Mods/Ideology/Ideos/Umbrals.rid`: `Research_None` becomes `BOR_Research_UmbralOnly`.
- `Source/Umbral/`: the precept comp, the job patch and the swap on load; rebuilt assembly.
- English text in the def, Polish in `Languages/Polish`.
- `openspec/specs/umbral-rework/spec.md`, `TESTPLAN.md`, and the website's Path of Dark page.

## Done when

- With an umbral project active, an Umbral researches it; with an ordinary one, they refuse, also when ordered.
- Switching from an umbral to an ordinary project stops an Umbral at the bench, and a colonist of another ideoligion keeps working.
- An Umbral can still commune for a tenebral pact.
- A save made before the change loads with the new precept in place and no errors, and loading it again changes nothing.
- The game starts without errors with Ideology off.
