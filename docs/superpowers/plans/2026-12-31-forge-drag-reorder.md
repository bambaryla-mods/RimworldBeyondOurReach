# Forge drag-to-reorder Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task (Native execution, per the user's standing instruction: no subagent-driven execution). Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Let the player drag analyzed items between forge grid cells and drag pending-analysis rows to reorder the queue.

**Architecture:** Two state-move methods on `CompForge` (`SwapSlots`, `ReorderPendingAnalysis`), driven by press/threshold/drop drag tracking in `ITab_Forge`, following the tab's existing raw-event drag pattern (the overdrive lever).

**Tech Stack:** C# / .NET 10, RimWorld 1.7 mod (Verse/RimWorld/UnityEngine APIs), xunit test project without game references.

**Spec:** `docs/superpowers/specs/2026-12-31-forge-drag-reorder-design.md`

## Global Constraints

- RimWorld 1.7 only; everything in the single `BeyondOurReach` namespace; no sub-namespaces.
- The unit-test project (`Source/Tests`) has no game references, so `CompForge` and `ITab_Forge` cannot be tested there. Each code task verifies with `dotnet build Source/BeyondOurReach.csproj` (which also rebuilds `Assemblies/BeyondOurReach.dll`); Task 5 runs the full test suite.
- UI texts exist in English and Polish keyed files; both must be updated together.
- No AI attribution in the commit message; repo commit style is a plain descriptive sentence.
- A cell with `Progress(index) > 0` is mid-run and locked: never a drag source, never a drop target (a run is bound to its slot index — `JobDriver_ForgeProduce` and the robot assistant both re-read `Slots[slot]` at finish).

## Review Focus

- **Mid-run cell swap** would make an in-flight run produce the wrong def and zero the other item's progress. Pinned by the `Progress > 0` lock in Task 2 (capture and drop both check it; manual check in Task 5).
- **Mouse-up outside the tab window** never reaches `Contents`, so drag state could stick and a later click would drop an item unexpectedly. Pinned by the `Input.GetMouseButton(0)` cancel check in Task 2/3.
- **Click after a drag** must not also add to the queue: the drop handler consumes the `MouseUp` event before any `Widgets.ButtonInvisible` in the same pass. Pinned by event ordering in Task 2.
- **Drag during clear-column selection** (`selectingColumn`) would fight the column picker. Pinned by suppressing drag capture while it is active (Task 2).
- **Footer drop index vs. the formatting row**: the first footer row can be the format bar, not a pending row; a drop must map to the pending list's indices, not on-screen rows. Pinned by hit-testing row rects in list order (Task 3).

---

### Task 1: Reorder primitives on `CompForge`

**Files:**
- Modify: `Source/Forge/CompForge.cs` (near `RemoveQueued`/`Learn`)
- Modify: `Source/Forge/CompForge.Analysis.cs` (near `RemovePendingAnalysis`)

**Interfaces:**
- Produces: `public void SwapSlots(int a, int b)` and `public void ReorderPendingAnalysis(int from, int to)` — called by `ITab_Forge` in Tasks 2–3.

- [ ] **Step 1: Implement `SwapSlots`**

In `CompForge.cs`, next to `RemoveQueued`: call `EnsureSize()`; if `a == b` or either index is outside `[0, Capacity)`, return. Otherwise swap `slots`, `slotStuff`, `modes`, `queued` and `progress` entries between `a` and `b` (all five move together, per the spec).

- [ ] **Step 2: Implement `ReorderPendingAnalysis`**

In `CompForge.Analysis.cs`, next to `RemovePendingAnalysis`: touch `PendingAnalysis` first (its getter purges null/destroyed things), then if `from` or `to` is outside `[0, pendingAnalysis.Count)`, return. Remove the thing at `from`, insert it at `to` (clamp `to` to the new count). `AnalyzingThing` needs no handling: it is bound to the thing, not the row.

- [ ] **Step 3: Build**

Run: `dotnet build Source/BeyondOurReach.csproj`
Expected: build succeeds, `Assemblies/BeyondOurReach.dll` rebuilt.

### Task 2: Grid drag in `ITab_Forge`

**Files:**
- Modify: `Source/Forge/ITab_Forge.cs`

**Interfaces:**
- Consumes: `CompForge.SwapSlots(int, int)` (Task 1), `forge.Progress(int)`, `forge.Slots`, `forge.StuffOf(int)`.

- [ ] **Step 1: Add drag state and constants**

Fields on `ITab_Forge`: `private int pressSlot = -1;` (slot a press started on, -1 = none), `private bool draggingSlot;`, `private Vector2 pressPos;`. Constant `private const float DragThreshold = 6f;` (pixels before a press becomes a drag).

- [ ] **Step 2: Capture presses in the cell loop of `Contents`**

In the `for` loop that computes each `cell` rect: on `EventType.MouseDown`, button 0, `Mouse.IsOver(cell)` (and not over that cell's mode bar rect), `forge.Slots[i] != null`, `forge.Progress(i) <= 0f`, and `!selectingColumn` → set `pressSlot = i`, `pressPos = Event.current.mousePosition`. Do not consume the event — the normal click path still needs it if no drag follows.

- [ ] **Step 3: Handle drag movement, drop and stuck-state cancel**

At the top of `Contents` (after the null-forge early return, which also resets `pressSlot`/`draggingSlot`):
- If `pressSlot >= 0` and `Event.current.type == EventType.MouseDrag` and `(mousePosition - pressPos).magnitude > DragThreshold` → `draggingSlot = true`.
- If `draggingSlot` and `Event.current.type == EventType.MouseUp`: hit-test every cell rect; if the mouse is over cell `j`, `j != pressSlot`, `forge.Progress(j) <= 0f` and `forge.Progress(pressSlot) <= 0f` → `forge.SwapSlots(pressSlot, j)` and play `SoundDefOf.Tick_High`. Consume the event either way; reset `pressSlot = -1`, `draggingSlot = false`.
- If `draggingSlot` and `!UnityEngine.Input.GetMouseButton(0)` (release happened outside the window): cancel silently, reset both fields.

- [ ] **Step 4: Draw the dragged icon and guard the click path**

- After the cell loop in `Contents`: while `draggingSlot`, draw `Widgets.DefIcon` of `forge.Slots[pressSlot]` (with `forge.StuffOf(pressSlot)`) in a 32×32 rect centered on `Event.current.mousePosition`.
- In `DrawCell`: while `draggingSlot`, skip the left-click `Widgets.ButtonInvisible` queue-add (the drop handler consumes the event first anyway; the guard is belt and braces). Right-click removal and the mode bar are untouched.

- [ ] **Step 5: Build and commit checkpoint**

Run: `dotnet build Source/BeyondOurReach.csproj`
Expected: build succeeds.

### Task 3: Pending-row drag in `ITab_Forge`

**Files:**
- Modify: `Source/Forge/ITab_Forge.cs` (`DrawFooter`)

**Interfaces:**
- Consumes: `CompForge.ReorderPendingAnalysis(int, int)` (Task 1), `forge.PendingAnalysis`, `forge.AnalyzingThing`.

- [ ] **Step 1: Add footer drag state**

Fields: `private int pressPending = -1;`, `private bool draggingPending;` (reuse `pressPos` — only one drag can be active at a time; when a footer press starts, clear `pressSlot` and vice versa).

- [ ] **Step 2: Capture, move, drop, cancel**

In `DrawFooter`'s row loop (row `i` is the index into `pending`, offset by the optional format bar):
- Capture: `MouseDown`, button 0, mouse over the row's `bar` rect (the progress bar; the X button stays cancel-only), `pressPending = i`, `pressPos` = mouse, do not consume.
- Start dragging on `MouseDrag` beyond `DragThreshold` (same rule as Task 2), handled before the rows are drawn.
- Drop on `MouseUp` while `draggingPending`: hit-test the row rects in list order (a mouse above the first row maps to index 0, below the last to the last index, since the footer is short); call `forge.ReorderPendingAnalysis(pressPending, target)`, play `Tick_High`, consume, reset `pressPending = -1`, `draggingPending = false`.
- `!Input.GetMouseButton(0)` while `draggingPending` → cancel silently. The null-forge early return resets the footer fields too.
- The row for `forge.AnalyzingThing` may be dragged: analysis is bound to the thing, so the working pawn is unaffected.

- [ ] **Step 3: Draw the dragged label**

While `draggingPending`, draw `Widgets.Label` with `"BOR_Forge_Analyzing".Translate(pending[pressPending].LabelNoCount).Resolve()` in a small rect at the cursor, after the rows.

- [ ] **Step 4: Build**

Run: `dotnet build Source/BeyondOurReach.csproj`
Expected: build succeeds.

### Task 4: Tooltips (English and Polish) and website

**Files:**
- Modify: `Languages/English/Keyed/BOR_Forge.xml`
- Modify: `Languages/Polish/Keyed/BOR_Forge.xml`
- Modify: `site/content/materials.md` (forge paragraph, around line 41)

- [ ] **Step 1: Add the strings**

English: append to `BOR_Forge_CellTip` the line `Drag it onto another cell to move it.` (keep `{0}`/`{1}` intact). Add new key `BOR_Forge_PendingTip`: `Drag to change the order of analysis.` Polish: matching sentences in the same keys (`Przeciągnij na inną komórkę, aby ją przenieść.` / `Przeciągnij, aby zmienić kolejność analizowania.`). Keep XML escaping valid.

- [ ] **Step 2: Wire the pending-row tooltip**

In `DrawFooter`, add `TooltipHandler.TipRegion` with `BOR_Forge_PendingTip` on each pending row's bar rect.

- [ ] **Step 3: Website sentence**

In the forge paragraph of `site/content/materials.md`, add one sentence noting that schematics can be dragged between cells and pending analyses reordered by dragging.

- [ ] **Step 4: Run the test suite**

Run: `dotnet test Source/Tests/BeyondOurReach.Tests.csproj`
Expected: all tests pass (they include file checks of the mod's XML).

### Task 5: Full verification and commit

**Files:**
- All files from Tasks 1–4.

- [ ] **Step 1: Rebuild and re-run everything**

Run: `dotnet build Source/BeyondOurReach.csproj && dotnet test Source/Tests/BeyondOurReach.Tests.csproj`
Expected: build succeeds, all tests pass.

- [ ] **Step 2: Re-read the full diff against the spec**

Check every behavior line of the spec against the diff: swap moves def/stuff/mode/queued/progress; mid-run cells locked both as source and target; empty cell is a valid target; plain click still adds to the queue; right-click removal unchanged; mode bar untouched; pending rows reorder with the X button cancel-only; analysis of a dragged item continues.

- [ ] **Step 3: Commit**

Single commit for the feature (repo style: one plain-sentence commit per feature, no AI attribution), including the spec and this plan:

```bash
git add -A
git commit -m "Forges: analyzed items can be dragged between grid cells and pending analyses reordered by dragging their rows"
```

- [ ] **Step 4: In-game checklist (for the human)**

Start a game with a forge: drag two idle cells (contents swap, icon follows the cursor), drop onto an empty cell (move), try dragging a cell mid-run (nothing picks up), drag a pending row, drag the row being analyzed (pawn keeps working), click a cell (adds to queue), right-click (removes), confirm tooltips in English and Polish.
