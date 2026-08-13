# Retro Level Kit

A text-map level builder for our grid shooter. You author levels as ASCII text, generate them as
editable objects, tweak whatever you want, then bake everything into merged meshes.

**Two stages:**

1. **Generate** — the text map becomes one GameObject per wall face / floor / ceiling. Fully
   editable: click any face and change its material, move it, delete it.
2. **Bake** — merges the **current scene state**, tweaks included, into one mesh per material.
   Sources are disabled rather than deleted, so **Unbake** brings them back with your edits intact.

The text file is the source of truth for Generate. The scene is the source of truth for Bake.

---

## What's in the kit

| File | Where it goes | Purpose |
|------|---------------|---------|
| `TilePalette.cs` | anywhere in the project | Maps map characters to materials/prefabs. |
| `LevelBuilder.cs` | anywhere in the project | Parses the map, generates and bakes the level. |
| `DoNotMerge.cs` | anywhere in the project | Marker component; excludes an object from baking. |
| `LevelBuilderEditor.cs` | inside a folder named **`Editor`** | Adds the inspector buttons + menu item. |
| `SampleLevel.txt` | anywhere | Example map showing every feature. |

> The Editor script **must** live in an `Editor/` folder or the project won't compile.

---

## One-time setup

### 1. Prepare textures
For the crisp pixel look, on each tile texture set **Filter Mode = Point**,
**Compression = None**. Wrap Mode is up to you (Clamp is fine for single tiles).

### 2. Make materials
One material per tile. Use an **Unlit** shader (URP/Unlit, or Unlit/Texture in Built-in) and
assign the tile texture. On URP, set **Render Face = Both** so walls are double-sided — this
avoids any "walls invisible from one side" issues. Materials are what Bake groups by, so each
distinct material becomes one draw call no matter how many cells use it.

### 3. Create a palette
`Assets ▸ Create ▸ Retro Shooter ▸ Tile Palette`, then fill it in (see **Palette reference**).

### 4. Add a builder to the scene
`GameObject ▸ Retro Shooter ▸ Level Builder`. Assign your **map text asset** and **palette**.
Leave **Cell Size** and **Wall Height** at `3` (matches our 3×3 m tiles).

---

## The workflow

### Step 1 — Generate
Press **Generate**. You get:

```
[Generated Level]
├── Walls/       one quad per exposed wall face   (W_r3_c7_North)
├── Floors/      one quad per open cell           (F_r3_c7)
├── Ceilings/    one quad per open cell           (C_r3_c7)
├── Colliders/   merged full-height boxes
└── Entities/    spawned prefabs
```

Object names encode their grid position, so `W_r3_c7_North` is the north face of the block at
row 3, column 7 — easy to find something you spotted in the Scene view.

### Step 2 — Tweak
Select faces and change anything. Common moves:

- **Swap a material** on a single face — scuffs, posters, a bloodstained panel.
- **Multi-select** a run of faces (drag-select in the Hierarchy) and change them together.
- **Delete** faces you don't want rendered.
- **Nudge** a face slightly for a recessed alcove look.
- **Add your own** meshes under the generated root — they get merged too, as long as they're
  active and use a material.
- Add a **`DoNotMerge`** component to anything that needs its own transform at runtime — sliding
  doors, pushwalls, animated panels, scrolling materials. Bake skips it and leaves it active.

If a tweak turns out to be a palette-wide decision, put it in the palette and re-generate instead.

### Step 3 — Bake
Press **Bake / Merge**. Everything active and mergeable collapses into one mesh per material
under `[Merged]`, and the source faces are **disabled, not destroyed**.

- **Unbake** deletes the merged output and re-enables the sources, tweaks intact. Round-trip as
  often as you like.
- **Strip Source Faces** permanently deletes the disabled sources. It's the final cleanup for a
  finished level — after this, the only way back is a fresh Generate from the text map.

**Re-Generate** rebuilds from the text map and **discards stage-1 tweaks** (you get a confirmation
prompt). So: get the layout right in text first, then do the per-face detail pass.

---

## Writing a map

A map is a plain `.txt` split into sections. Only `[WALLS]` is required.

```
[WALLS]        <- required; defines the grid size
[FLOOR]        <- optional; per-cell floor tiles
[CEILING]      <- optional; per-cell ceiling tiles
[ENTITIES]     <- optional; player start / enemies / props
```

Rules:

- **One character = one cell.** `.` (or a space) means *open / nothing here*.
- **Row 0 is the top of the text = north (+Z).** The map reads the same top-down in the Scene
  view as it does in the file.
- `[WALLS]` sets the width and height. Other layers are padded/trimmed to match, so they don't
  have to be perfectly sized — but keeping them aligned makes editing sane.
- Lines starting with `//` or `;` are comments. **Blank lines are ignored**, so always use `.`
  for open cells, never invisible spaces.
- The outer border should be walls. Anything off the edge of the map is treated as solid.
- A **doorway** is just an open cell punched into a wall line.

### The four layers

- **`[WALLS]`** — each character is a wall symbol (solid, full height) or `.` (open). Open
  cells automatically get a floor and ceiling.
- **`[FLOOR]` / `[CEILING]`** — override the surface tile for a cell. `.` uses the palette's
  Default Floor / Default Ceiling. Both layers draw from the same **Surface Tiles** list.
- **`[ENTITIES]`** — each mapped character spawns a prefab at that cell's center.

---

## Palette reference

**Wall Tiles** — solid blocks used in `[WALLS]`.
- `Symbol` — the character in the map.
- `Material` — default texture for **every** face.
- `North / East / South / West` — optional per-face overrides; empty falls back to `Material`.
  Directions are world-space and read off the map: **North = the face pointing toward the cell
  drawn above** this block, South = below, East = right, West = left.
  A face only exists where it borders an open cell, so an override on a buried side is unused.

**Surface Tiles** — used in `[FLOOR]` and `[CEILING]`.
- `Symbol` → `Material`.

**Entities** — used in `[ENTITIES]`.
- `Symbol` → `Prefab`, plus `Y Offset` (height of the prefab pivot above the floor).

**Defaults**
- `Default Floor` / `Default Ceiling` — material for any open cell whose floor/ceiling layer
  cell is blank.

---

## Builder settings

| Setting | Meaning |
|---------|---------|
| Cell Size / Wall Height | Metres. Default 3×3. |
| Generate Floors / Ceilings | Toggle those surfaces off entirely. |
| Merge Wall Colliders | Combines runs of wall cells in a row into single box colliders (leave on). |
| Merge Entity Meshes | Off by default. When off, Bake leaves prefabs under `Entities/` alone. |
| Generated Root Name | Name of the child object all output is parented under. |

---

## Troubleshooting

| Symptom | Fix |
|---------|-----|
| Nothing generates | Map or palette not assigned; check the Console. |
| Walls invisible from one side | Single-sided material — set **Render Face = Both** (URP). |
| Floor or ceiling missing | No Default Floor/Ceiling assigned and no surface tile for that cell. |
| A per-face texture doesn't show | That face isn't exposed — it's buried against another wall. |
| An entity doesn't spawn | Its symbol isn't in the Entities list, or the prefab slot is empty. |
| "Found nothing to merge" | Everything is already baked, disabled, or marked DoNotMerge. |
| A door got merged into the walls | It needed a `DoNotMerge` component. Unbake, add it, re-bake. |
| Lost my tweaks | You pressed Re-Generate (rebuilds from text) or Strip Source Faces. Undo may recover it. |
| Level looks mirrored/rotated | Remember row 0 = north; you may just be reading it upside down. |
| Textures look blurry | Set the texture's Filter Mode to **Point**. |

---

## Notes

- **Commit the map file and the palette.** The generated and baked geometry is disposable output —
  but note that stage-1 tweaks live only in the scene, so commit the scene once you've done a
  detail pass.
- Generated and merged meshes are stored in the scene file, not as project assets. Large levels
  will grow the scene file; **Strip Source Faces** after a final bake keeps that in check.
- All output is parented under the builder, so moving the builder moves the whole level.

## Coordinate reference

- `x` increases eastward with the column: cell `c` spans `c*cellSize .. (c+1)*cellSize`.
- `z` increases northward; **row 0 is the northernmost** row.
- `y = 0` is the floor, `y = Wall Height` is the ceiling.
