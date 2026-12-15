# Retro Shooter Level Kit — Project Notes & Roadmap

A handoff document summarizing the level-building toolkit built so far and the design plan for
procedural generation, room-based structure, keys/locks, and procedural texturing. Intended to be
opened in the repo (e.g. with Claude Code) to continue implementation with full repo context.

---

## 1. Context

Building a lightweight retro "boomer shooter" in **Unity 6 (6000.x)**. Aesthetic: billboarded
enemies, 16×16 pixel textures, grid-based geometry. Movement tuned more modern than Wolf3D. This
document covers the **level-building toolchain**.

Conventions that run through everything:
- Cell size **3 m**, wall height **3 m** (cubic cells) by default.
- Pixel look: textures at **Filter Mode = Point**, **Unlit** materials, **Render Face = Both**
  (double-sided) so face winding is a non-issue.
- **Data is the source of truth; geometry is derived.** Every tool fills a data model, then a
  build step turns it into merged meshes + colliders. This is the key architectural principle and
  everything below depends on it.

---

## 2. What exists today

Two independent, working workflows.

### 2a. Text-map tool (fast flat blockouts)
- `TilePalette` (ScriptableObject): maps map characters → wall/floor/ceiling materials and entity
  prefabs. Walls support per-face material overrides (N/E/S/W).
- `LevelBuilder` (MonoBehaviour) + `LevelBuilderEditor`: parses a layered ASCII map
  (`[WALLS] [FLOOR] [CEILING] [ENTITIES]`) into geometry.
- **Two-stage build:** Generate (one GameObject per exposed face — editable) → Bake (merge to one
  mesh per material; sources disabled, not destroyed; Unbake restores). `DoNotMerge` marks objects
  to keep separate (doors, animated panels). Row 0 = north; reads top-down same as the text.
- Files: `TilePalette.cs`, `LevelBuilder.cs`, `Editor/LevelBuilderEditor.cs`, `DoNotMerge.cs`,
  `SampleLevel.txt`.

### 2b. Voxel editor (vertical / non-flat levels) — the main tool going forward
- `BlockPalette` (ScriptableObject): block types (top/side/bottom + optional N/E/S/W overrides);
  plus a flat `faceMaterials` list of detail materials for face stamping.
- `VoxelLevel` (MonoBehaviour): stores blocks as `Dictionary<Vector3Int,int>` (+ serialized list
  via ISerializationCallbackReceiver). Also stores, per face, **material overrides** and
  **90° rotations**, and stores **ramps** (2-run / 1-rise wedges) keyed by low anchor cell + dir.
  - `RebuildSurface()` builds a live merged mesh per material (only faces exposed to empty).
  - `Bake()` adds colliders (greedy box runs for blocks; convex mesh colliders for ramps) + static
    flags. `Unbake()` returns to editing.
  - `ImportFromCharMap()` extrudes a `[WALLS]` text map into block columns (bridge from 2a).
- `VoxelPaintTool` (EditorTool): Scene-view painting with three modes (Block / Face / Ramp),
  plane-locked drag (prevents the "climb toward camera" bug), sticky erase, eyedropper, undo
  grouped per stroke.
- Files: `BlockPalette.cs`, `VoxelLevel.cs`, `Editor/VoxelPaintTool.cs`,
  `Editor/VoxelLevelEditor.cs`, plus `README.md` and `CONTROLS.md`.

### Known limitations to carry forward
- Ramps are independent geometry: they don't cull adjacent block faces (minor overdraw) and don't
  auto-snap to the ledge they serve. Player controller must allow ~27° slopes.
- Surface rebuilds fully on each edit — fine at room scale; needs chunking for very large levels.
- Blocks are cubes; only 2:1 ramps exist (no slabs/stairs/other slopes yet).
- Meshes are scene-embedded (not saved as assets) — large levels grow the scene file.

---

## 3. Goal: procedural prototyping loop

Desired workflow:
**generate procedurally → playtest → tweak in editor → finalize vetted levels.**

Guiding principle: **a generator is just "something that fills a `VoxelLevel`."** It writes the same
block/override/ramp data a human would, so hand-editing a generated level works with zero special
cases, and "finalize" = stop regenerating + Bake + commit the scene. Everything below is designed
to preserve that property.

---

## 4. Proposed architecture — rooms compiled to voxels

**First version built 2026-12-15** (`LevelGenerator`, `Room`, `LevelNav`): layout, connections, blocks and
contents. Rooms have layouts and heights. Still plans: per-room freeze, keys and locks. See "Level generator, rooms and
enemy movement" in `Assets/Scripts/PROJECT_NOTES.md`.

Generate an abstract **room graph**, then compile it down to voxel data in separable passes. Keeping
passes separate is what makes the result debuggable and re-rollable at each stage.

### Pass ordering (hand this to the implementer as the pipeline)
1. **Seed** — a level = (seed + parameters). Same seed ⇒ same level. Save good seeds.
2. **Layout** — coarse **room grid** (each cell ≈ one "small room"). Rules can **merge** adjacent
   cells (e.g. a 2×2 block → one big room). This is the "4 small → 1 big" hierarchy.
3. **Connectivity** — build a graph over rooms: spanning tree for guaranteed reachability, then add
   a few extra edges for loops. Each edge = a doorway.
4. **Lock & key placement** — see §6. Do this on the graph so solvability is guaranteed by
   construction.
5. **Realize to voxels** — stamp each room into the grid: carve floor/walls/ceiling, punch
   doorways, drop ramps where connected rooms differ in height.
6. **Autotile** — compute per-face materials from neighbor context (see §7), writing into the
   existing face-override store.
7. **Scatter detail** — weighted-random floor/wall detail variants (seeded).
8. **Populate** — place enemies (confined to rooms, §5), keys, pickups, player start, exit.
9. **Test → tweak → freeze** — playtest; hand-edit; mark vetted rooms frozen; regenerate reroutes
   around frozen rooms.
10. **Finalize** — freeze all, Bake, commit the scene.

### Data-model additions needed
- **Provenance / locking:** mark blocks or (better, to start) **whole rooms** as
  hand-edited/frozen so regeneration preserves them. Start with **per-room freeze**; per-cell locks
  can come later.
- **Room registry:** a `Room` concept owning an interior volume (set of cells), a type/tag, a
  theme, and references to its doorways. Rooms persist in the scene so tools and AI can query them.

---

## 5. Rooms & enemy confinement

Confining enemies to rooms (as requested) simplifies AI and prevents bunching. Falls out of the room
graph:
- Each `Room` owns its interior **volume**; enemy spawns are parented to the room and clamped to it.
- Give each room a **trigger volume**; enemies stay dormant/leashed until the player enters, and
  leash back if the player leaves. Keeps pathfinding local and encounters authorable.
- Encounter authoring becomes a **room tag** ("3-grunt ambush"), which survives regeneration if the
  room is frozen.

---

## 6. Keys & locks (Doom/Wolfenstein)

Treat as a **graph reachability** problem, resolved at the layout layer so levels are always
solvable:
- Tag some doorways as **locked** (red/blue/gold keycard).
- Place each key in a room that is reachable **without** that key: build reachability incrementally;
  when locking a door, its key must live in the region already reachable at that point. This
  guarantees solvability by construction.
- Enables keycard doors, mandatory backtracking, and gated progression as **graph constraints**
  rather than geometry hacks.
- Runtime: a locked doorway is a `DoNotMerge` object (door prefab) + a lock component checking the
  player's key inventory.

---

## 7. Procedural texturing (autotiling + scatter)

**Done 2026-12-15, differently from the plan below:** tiles are picked at rebuild time from a
`TileTheme` and are not written into the override store. See "Automatic room tiles" in
`Assets/Scripts/PROJECT_NOTES.md`.

A **decoration pass over finished voxel data** — so it benefits hand-built levels too, not just
generated ones. Two separate mechanisms:

### 7a. Autotiling / 9-slice by neighbor context
- For each exposed floor (and wall) face, inspect its neighbors and pick the correct sprite:
  interior / edge / outer corner / inner corner (the classic 9-slice; can grow to the 16- or
  47-tile "blob" set).
- Implementation fit: **autotile computes face-material overrides** and writes them into the
  **existing per-face override store**. So results are visible in the live surface, bake normally,
  and can be hand-overridden afterward. (Autotile = "compute overrides" instead of "click them.")
- Make the tileset a **data asset**: `FloorRuleSet` / `WallRuleSet` mapping neighbor-context bitmask
  → material(s). Different themes = different rule assets; a room carries a **theme** tag.

### 7b. Weighted random detail scatter
- For interior faces, occasionally swap in a detail variant (crack, grate, stain) by **seeded**
  weighted random. Separate rule/layer from autotiling so density is tunable and re-rollable without
  disturbing the base tiling.

---

## 8. Determinism & the tweak loop
- **Seed everything.** Reproducible generation; save/share seeds; fast param iteration.
- **Lock + regenerate.** Frozen (vetted) rooms are preserved; regeneration reroutes around them.
- **Finalize** = freeze all → Bake → commit. No new machinery; it's the existing bake path.

---

## 9. Open questions to decide before building

1. **Vertical scope:** mostly single-floor with local height (ledges/ramps), or true multi-storey
   (rooms stacked in Y)? This decides whether the room grid is 2D or 3D and strongly affects both
   the generator and key/lock reachability. *(Recommend: start single-floor + local height.)*
2. **Room-grid granularity:** fixed small-room size with merges, or fully variable room rectangles?
   *(Recommend: fixed size + merge rules first — far easier to get correct.)*
3. **Hand-edit preservation:** per-cell locks, per-room freeze, or "regenerate is destructive, rely
   on seeds"? *(Recommend: per-room freeze to start.)*
4. **Autotile tile set size:** simple 9-slice/16-tile first, or go straight to 47-tile blob?
   *(Recommend: 16-tile first, structure the rule asset so it can grow.)*
5. **Theming:** how many themes/biomes at launch, and are they per-room or per-region?

---

## 10. Suggested first implementation steps (for the Claude Code session)
1. Add a `Room` type + room registry to the scene, and a per-room **freeze** flag. Refactor nothing
   else yet — just make rooms first-class and queryable.
2. Add a `LevelGenerator` (seeded) that does **Layout → Connectivity → Realize** only (no keys, no
   texturing) and fills a `VoxelLevel`. Get generate → bake → walk working end to end.
3. Add **enemy confinement** (room volumes + leashing) with a couple of placeholder enemies.
4. Add **lock & key** placement on the graph + a door prefab + key inventory.
5. Add **autotiling** as an override-writing pass + a `FloorRuleSet`/`WallRuleSet` asset; then
   **scatter**.
6. Wire the **freeze + regenerate** loop and a "finalize" (freeze-all → bake) button.

Keep each pass independently runnable from the editor for debugging (Regenerate Layout, Re-Autotile,
Re-Scatter, Repopulate).

---

## 11. File inventory (current)
- `TilePalette.cs`, `LevelBuilder.cs`, `Editor/LevelBuilderEditor.cs`, `DoNotMerge.cs`,
  `SampleLevel.txt` — text-map tool.
- `BlockPalette.cs`, `VoxelLevel.cs`, `Editor/VoxelPaintTool.cs`, `Editor/VoxelLevelEditor.cs` —
  voxel editor.
- `README.md`, `CONTROLS.md`, and this `PROJECT_NOTES.md`.

Editor scripts must live in an `Editor/` folder. Runtime scripts anywhere else.
