# AGENTS

## Scope Guardrails

- The mod targets RimWorld 1.7 only; there are no per-version folders.
- Content lives in `Common/` (core defs/patches), `Mods/<Name>/` (compat loaded via `LoadFolders.xml`) and `Source/` (C#, builds to `Assemblies/`).
- Do not add support for older game versions unless the user explicitly requests it.
- `site/` is the player website (GitHub Pages), not part of the mod. Its stats are generated from the defs; see `site/README.md`.
- Files in different load folders must not share a relative path (e.g. two `Patches/PawnKindGroups.xml`): when both folders load, RimWorld keeps only the one from the later folder.

## Content Guardrails

- Beam weapons exist only in `Mods/CE`: vanilla has no beam weapons, and BOR does not recreate them in the base game. Do not add or restore base-game beam weapons.
- They fire BOR's own laser shots, one set per faction: `Shot_BOR_SolarLaser*` and `Shot_BOR_KwazaariLaser*`, ending in `Low` (pistol), `Med` (rifle, shotgun, bullpup, DMR) or `High` (sniper, cannon). Keep them when editing or regenerating the CE patches; do not swap in vanilla charge sounds.

## Source Layout

- `Source/` is organized into feature folders (`Core`, `Buildings`, `Ending`, `Forge`, `Harvest`, `Kwazaari`, `Orientis`, `Signals`, `Tenebral`, `Umbral`, `War`). `Source/Tests` is a test project of its own, kept out of the mod's assembly: `dotnet test Source/Tests/BeyondOurReach.Tests.csproj`.
- Everything stays in the single `BeyondOurReach` namespace; XML references classes as `BeyondOurReach.<Class>`, so do not introduce sub-namespaces.

## Homepage update panel

- When this mod changes (features, balance, fixes, a new release), ask the author for a short one-line "latest update" text and its date for the Bambaryla Mods homepage before finishing. Do not invent update text: the author provides it.
- The homepage lives in `bambaryla-mods/homepage` (https://bambaryla-mods.github.io/homepage/). Find this mod's card in its `index.html`, uncomment the `<details class="update">` block under it, fill in the date and text, run `scripts/check.sh` there, then commit and push.
