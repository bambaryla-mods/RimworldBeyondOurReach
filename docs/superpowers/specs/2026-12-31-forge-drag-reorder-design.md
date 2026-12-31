# Forge: drag analyzed items to reorder them

## Intent and why

The forge tab's grid shows one analyzed item per cell, and the footer lists items
waiting to be analyzed. Both have an order the player cares about (what sits where,
what gets analyzed first), but nothing can be moved: clicks only add or remove queue
counts. The player wants to drag items around to rearrange them.

## Goals

- Drag a filled grid cell onto another cell to reorder the grid.
- Drag a pending-analysis row onto another row to reorder the analysis queue.

## Non-goals

- No changes to what analysis or production do; reordering only moves existing state.
- No save-format change: the same lists are saved, just reordered.

## Behavior

**Grid cells.** Press the left button on a filled cell (away from the mode bar) and
move the mouse a few pixels to start a drag; the item's icon follows the cursor. Drop
it on another cell to swap the two slots; an empty cell is a valid drop target, so the
item simply moves there. Dropping outside the grid cancels. While a drag is in
progress, the cell click (add to queue) is suppressed. A press that never passes the
drag threshold stays a normal click, and right-click removal is unchanged.

**What moves with a slot.** The def, its stuff, the mode, the queued count and the
production progress all move together. A cell with a run in progress (a pawn or the
robot assistant is working it; its progress bar is not empty) is locked: it cannot be
picked up and cannot receive a drop, because a run is bound to its slot index and
would finish producing the wrong item. Locked cells show no drag feedback.

**Pending analysis rows.** Press on a row's progress bar (the X button stays
cancel-only) and drag to another row: the item is removed from its position and
inserted at the target row. The item currently being analyzed keeps its progress,
because analysis state is bound to the thing, not to the row.

## Approaches

1. **Raw mouse-event handling in `ITab_Forge` (chosen).** The tab already does this
   for the overdrive lever (`draggingLever`), so press/threshold/drop follows an
   existing pattern, and we control click-vs-drag exactly. The grid is not a standard
   RimWorld list, so a generic helper would fight the layout.
2. **RimWorld's `Widgets.Draggable`.** Rejected: it is built for draggable gizmos,
   gives no control over per-cell hit rects, and the codebase doesn't use it.
3. **Up/down buttons or arrows on each cell.** Rejected: the user asked for dragging,
   and buttons would clutter the small cells.

## How it gets made

- `CompForge` gains `SwapSlots(int a, int b)` (swaps def, stuff, mode, queued,
  progress) and `ReorderPendingAnalysis(int from, int to)` (moves a thing in the
  pending list). Both live next to the lists they touch.
- `ITab_Forge` tracks the pressed cell/row and the drag state, draws the icon or
  row label at the cursor while dragging, and calls the two methods on drop.
- Tooltips mention the drag on the cell tip and the pending row (English and Polish).
- One sentence added to the forge section of the player website's materials page.
- No new save data; no test-project coverage (it has no game references). Verified in
  game: drag two idle cells, try to drag a cell mid-run (locked), drag a pending row,
  click and right-click still work.

## Left to the builder

- Exact drag threshold and cursor visuals, following how the lever feels in game.
