using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A 3D voxel level. Blocks live at integer (x,y,z) cells; the data is the source of truth.
/// Paint blocks with the Voxel Paint editor tool, watch the live surface update, then Bake to
/// add colliders and freeze it.
///
///   Surface : one merged mesh per material, showing only faces exposed to empty space.
///   Bake    : Surface + colliders + static flags. Unbake removes colliders and resumes editing.
///
/// Individual faces can override their material (see the Face paint mode) - handy for a poster or
/// switch on one wall without making a whole new block type.
///
/// CELL SPACE: block (x,y,z) occupies local box [x..x+1, y..y+1, z..z+1] * cellSize.
///   +x = east, +z = north, +y = up. Keep this transform at identity scale/rotation.
/// </summary>
[SelectionBase]
public class VoxelLevel : MonoBehaviour, ISerializationCallbackReceiver
{
    [Header("Setup")]
    public BlockPalette palette;
    public float cellSize = 3f;

    [Header("Painting (used by the Voxel Paint tool)")]
    public int currentBlock = 0;
    public int currentFaceMaterial = 0;
    public int currentLayer = 0;

    [Header("Automatic tiles (from each block's Tile Theme)")]
    [Tooltip("Change this for a different arrangement of floor edges and patches.")]
    public int lookSeed = 1;

    [Header("Bake")]
    [Tooltip("Merge runs of blocks along X into single box colliders.")]
    public bool mergeColliders = true;

    [Header("Import from a 2D text map")]
    public TextAsset importMap;
    [Tooltip("Room height in blocks. 2 blocks (6 m) leaves space for a full jump.")]
    public int importHeight = 2;
    public int importWallBlock = 0;
    [Tooltip("Block index for a floor slab under every cell at y = -1. Set to -1 for no floor.")]
    public int importFloorBlock = -1;
    [Tooltip("Block index for a ceiling slab above the walls. Set to -1 for no ceiling.")]
    public int importCeilingBlock = -1;

    // ---- serialized stores ----
    [Serializable] private struct Voxel { public Vector3Int pos; public int block; }
    [Serializable] private struct FaceOverride { public Vector3Int cell; public int face; public Material material; }
    [Serializable] private struct FaceRot { public Vector3Int cell; public int face; public int rot; }
    [Serializable] private struct RampCell { public Vector3Int cell; public int block; public int dir; }
    [SerializeField, HideInInspector] private List<Voxel> saved = new List<Voxel>();
    [SerializeField, HideInInspector] private List<FaceOverride> savedOverrides = new List<FaceOverride>();
    [SerializeField, HideInInspector] private List<FaceRot> savedRotations = new List<FaceRot>();
    [Serializable] private struct PaintedWall { public Vector3Int cell; public int face; public int row; }
    [SerializeField, HideInInspector] private List<PaintedWall> savedWalls = new List<PaintedWall>();
    [Serializable] private struct WallStyleArea { public RectInt cells; public int style; public Vector3Int windowsFace; }
    [SerializeField, HideInInspector] private List<WallStyleArea> wallStyleAreas = new List<WallStyleArea>();
    [SerializeField, HideInInspector] private int surfaceSheetRows; // TileTheme.SheetRows when the surface was built
    [SerializeField, HideInInspector] private List<RampCell> savedRamps = new List<RampCell>();

    // ---- working stores ----
    private Dictionary<Vector3Int, int> map = new Dictionary<Vector3Int, int>();
    private Dictionary<(Vector3Int, int), Material> overrides = new Dictionary<(Vector3Int, int), Material>();
    private Dictionary<(Vector3Int, int), int> rotations = new Dictionary<(Vector3Int, int), int>();
    private Dictionary<(Vector3Int, int), int> paintedWalls = new Dictionary<(Vector3Int, int), int>(); // wall sheet rows
    private Dictionary<Vector3Int, (int block, int dir)> ramps = new Dictionary<Vector3Int, (int block, int dir)>();

    public const string SurfaceName = "[Surface]";
    public const string CollidersName = "[Colliders]";

    // Face order used everywhere: 0=+X 1=-X 2=+Y 3=-Y 4=+Z 5=-Z
    public static readonly Vector3Int[] Dirs =
    {
        new Vector3Int( 1, 0, 0), new Vector3Int(-1, 0, 0),
        new Vector3Int( 0, 1, 0), new Vector3Int( 0,-1, 0),
        new Vector3Int( 0, 0, 1), new Vector3Int( 0, 0,-1)
    };

    // Ramp climb directions: 0=+X 1=+Z 2=-X 3=-Z
    public static readonly Vector3Int[] RampDirs =
    {
        new Vector3Int(1, 0, 0), new Vector3Int(0, 0, 1),
        new Vector3Int(-1, 0, 0), new Vector3Int(0, 0, -1)
    };

    public static int FaceIndex(Vector3Int n)
    {
        for (int i = 0; i < Dirs.Length; i++) if (Dirs[i] == n) return i;
        return -1;
    }

    public int BlockCount => map.Count;
    public int OverrideCount => overrides.Count;
    public int RotationCount => rotations.Count;
    public int PaintedWallCount => paintedWalls.Count;
    public int RampCount => ramps.Count;
    public bool IsBaked => transform.Find(CollidersName) != null;

    public void OnBeforeSerialize()
    {
        saved.Clear();
        foreach (var kv in map) saved.Add(new Voxel { pos = kv.Key, block = kv.Value });

        savedOverrides.Clear();
        foreach (var kv in overrides)
            savedOverrides.Add(new FaceOverride { cell = kv.Key.Item1, face = kv.Key.Item2, material = kv.Value });

        savedRotations.Clear();
        foreach (var kv in rotations)
            savedRotations.Add(new FaceRot { cell = kv.Key.Item1, face = kv.Key.Item2, rot = kv.Value });

        savedWalls.Clear();
        foreach (var kv in paintedWalls)
            savedWalls.Add(new PaintedWall { cell = kv.Key.Item1, face = kv.Key.Item2, row = kv.Value });

        savedRamps.Clear();
        foreach (var kv in ramps)
            savedRamps.Add(new RampCell { cell = kv.Key, block = kv.Value.block, dir = kv.Value.dir });
    }

    public void OnAfterDeserialize()
    {
        map = new Dictionary<Vector3Int, int>(saved.Count);
        foreach (var v in saved) map[v.pos] = v.block;

        overrides = new Dictionary<(Vector3Int, int), Material>(savedOverrides.Count);
        foreach (var o in savedOverrides) overrides[(o.cell, o.face)] = o.material;

        rotations = new Dictionary<(Vector3Int, int), int>(savedRotations.Count);
        foreach (var o in savedRotations) rotations[(o.cell, o.face)] = o.rot;

        paintedWalls = new Dictionary<(Vector3Int, int), int>(savedWalls.Count);
        foreach (var o in savedWalls) paintedWalls[(o.cell, o.face)] = o.row;

        ramps = new Dictionary<Vector3Int, (int block, int dir)>(savedRamps.Count);
        foreach (var o in savedRamps) ramps[o.cell] = (o.block, o.dir);
    }

    // =====================================================================
    //  Block edits
    // =====================================================================

    public IEnumerable<Vector3Int> Cells => map.Keys;
    public IEnumerable<Vector3Int> RampAnchors => ramps.Keys;
    public bool IsRampCell(Vector3Int p) => RampFills(p, out _, out _);
    public bool Has(Vector3Int p) => map.ContainsKey(p);
    public int GetBlock(Vector3Int p) => map.TryGetValue(p, out var b) ? b : -1;
    public bool IsLava(Vector3Int p) => LavaAt(p) != null;
    private LavaSettings LavaAt(Vector3Int p) => palette != null && map.TryGetValue(p, out var b) ? palette.Get(b)?.lava : null;
    private bool IceAt(Vector3Int p) => palette != null && map.TryGetValue(p, out var b) && palette.Get(b) is { ice: true };

    public bool SetBlock(Vector3Int p, int block)
    {
        if (block < 0) return RemoveBlock(p);
        if (map.TryGetValue(p, out var cur) && cur == block) return false;
        map[p] = block;
        return true;
    }

    public bool RemoveBlock(Vector3Int p)
    {
        if (!map.Remove(p)) return false;
        for (int f = 0; f < 6; f++) { overrides.Remove((p, f)); rotations.Remove((p, f)); paintedWalls.Remove((p, f)); } // prune this cell's face data
        return true;
    }

    public void ClearBlocks() { map.Clear(); overrides.Clear(); rotations.Clear(); ramps.Clear(); wallStyleAreas.Clear(); paintedWalls.Clear(); }

    // =====================================================================
    //  Face-material overrides
    // =====================================================================

    public Material CurrentFaceMaterial() => palette != null ? palette.FaceMaterial(currentFaceMaterial) : null;

    public bool SetFaceOverride(Vector3Int cell, int face, Material mat)
    {
        if (mat == null) return ClearFaceOverride(cell, face);
        if (!map.ContainsKey(cell)) return false; // only paint faces of real blocks
        var key = (cell, face);
        if (overrides.TryGetValue(key, out var cur) && cur == mat) return false;
        overrides[key] = mat;
        return true;
    }

    public bool ClearFaceOverride(Vector3Int cell, int face) => overrides.Remove((cell, face));

    public int GetFaceRotation(Vector3Int cell, int face) => rotations.TryGetValue((cell, face), out var r) ? r : 0;

    public bool SetFaceRotation(Vector3Int cell, int face, int rot)
    {
        if (!map.ContainsKey(cell)) return false;
        rot = ((rot % 4) + 4) % 4;
        var key = (cell, face);
        int cur = rotations.TryGetValue(key, out var r) ? r : 0;
        if (rot == cur) return false;
        if (rot == 0) rotations.Remove(key); else rotations[key] = rot;
        return true;
    }

    // Advance a face by one quarter turn (90 degrees).
    public bool RotateFace(Vector3Int cell, int face) => SetFaceRotation(cell, face, GetFaceRotation(cell, face) + 1);

    // ---- painted wall pieces ----
    // Each painted face keeps the row of the wall sheet it shows, without the brick version. Row 0 is plain
    // brick, which is how an automatic window or pillar is erased.

    /// <summary>True for an exposed wall whose art comes from a wall sheet.</summary>
    public bool CanPaintWall(Vector3Int p, int face)
    {
        if (face < 0 || Dirs[face].y != 0 || palette == null || !map.TryGetValue(p, out var b) || map.ContainsKey(p + Dirs[face])) return false;
        TileTheme theme = palette.Get(b)?.theme;
        return theme != null && theme.wallSheet != null;
    }

    /// <summary>The blocks a piece would cover if it were put on this one. Empty if it doesn't fit.</summary>
    public List<Vector3Int> WallPieceCells(Vector3Int p, int face, int blocksHigh)
    {
        var cells = new List<Vector3Int>();
        if (!CanPaintWall(p, face)) return cells;
        if (blocksHigh == 2)
        {
            if (!CanPaintWall(p + Vector3Int.up, face)) p += Vector3Int.down; // at the top of the wall
            if (!CanPaintWall(p, face)) return cells;
        }
        for (int i = 0; i < blocksHigh; i++) cells.Add(p + Vector3Int.up * i);
        return cells;
    }

    /// <summary>
    /// The nearest place for a small piece to a point on a wall: in the middle of a block, or centred on
    /// the line between two. Changes the piece to its between-blocks version, and the block to the lower
    /// of the two, when that's nearer.
    /// </summary>
    /// <param name="height">How far up the wall the point is, in blocks.</param>
    public void SnapWallPiece(ref Vector3Int p, int face, ref TileTheme.WallPiece piece, float height)
    {
        TileTheme.WallPiece between = TileTheme.BetweenBlocks(piece);
        if (between == TileTheme.WallPiece.None) return;
        float inBlock = height - p.y;
        Vector3Int lower = inBlock < 0.25f ? p + Vector3Int.down : p;
        if ((inBlock >= 0.25f && inBlock < 0.75f) || !CanPaintWall(lower, face) || !CanPaintWall(lower + Vector3Int.up, face)) return;
        p = lower;
        piece = between;
    }

    /// <summary>The whole height of wall at this block, for a pillar.</summary>
    public List<Vector3Int> WallColumn(Vector3Int p, int face)
    {
        var cells = new List<Vector3Int>();
        if (!CanPaintWall(p, face)) return cells;
        while (CanPaintWall(p + Vector3Int.down, face)) p += Vector3Int.down;
        for (; CanPaintWall(p, face); p += Vector3Int.up) cells.Add(p);
        return cells;
    }

    /// <summary>The blocks of whatever is on this wall now, so that a window is erased whole.</summary>
    public List<Vector3Int> WallPieceOn(Vector3Int p, int face)
    {
        var cells = new List<Vector3Int>();
        if (!CanPaintWall(p, face)) return cells;
        int row = WallRow(p, face);
        if (TileTheme.IsPillarRow(row))
            return WallColumn(p, face).FindAll(c => TileTheme.IsPillarRow(WallRow(c, face)));
        cells.Add(p);
        if (TileTheme.IsTwoBlockRow(row, out int part))
        {
            Vector3Int other = p + (part == 0 ? Vector3Int.up : Vector3Int.down);
            if (CanPaintWall(other, face) && WallRow(other, face) == row + (part == 0 ? TileTheme.BrickCycle : -TileTheme.BrickCycle)) cells.Add(other);
        }
        return cells;
    }

    /// <summary>Puts a piece on a wall, replacing what was there. WallPiece.None leaves plain brick.</summary>
    public bool PaintWall(Vector3Int p, int face, TileTheme.WallPiece piece)
    {
        List<Vector3Int> cells = piece == TileTheme.WallPiece.None ? WallPieceOn(p, face) : WallPieceCells(p, face, TileTheme.BlocksHigh(piece));
        for (int i = 0; i < cells.Count; i++)
        {
            foreach (var old in WallPieceOn(cells[i], face)) PaintWallRow(old, face, 0);
        }
        for (int i = 0; i < cells.Count && piece != TileTheme.WallPiece.None; i++)
            PaintWallRow(cells[i], face, (int)piece + i * TileTheme.BrickCycle);
        return cells.Count > 0;
    }

    public bool PaintPillar(Vector3Int p, int face)
    {
        List<Vector3Int> cells = WallColumn(p, face);
        for (int i = 0; i < cells.Count; i++) PaintWallRow(cells[i], face, TileTheme.PillarRow(i, cells.Count));
        return cells.Count > 0;
    }

    /// <summary>Takes the paint off a wall, so it goes back to what the rules put there.</summary>
    public bool ResetWall(Vector3Int p, int face)
    {
        List<Vector3Int> cells = WallPieceOn(p, face);
        bool changed = false;
        foreach (var c in cells) changed |= paintedWalls.Remove((c, face));
        // Whatever comes back has to come back whole.
        foreach (var c in cells)
        {
            if (TileTheme.IsTwoBlockRow(WallRow(c, face), out int part))
                changed |= paintedWalls.Remove((c + (part == 0 ? Vector3Int.up : Vector3Int.down), face));
            else if (TileTheme.IsPillarRow(WallRow(c, face)))
                foreach (var other in WallColumn(c, face)) changed |= paintedWalls.Remove((other, face));
        }
        return changed;
    }

    private void PaintWallRow(Vector3Int p, int face, int row)
    {
        overrides.Remove((p, face)); // a painted material would hide it
        rotations.Remove((p, face));
        paintedWalls[(p, face)] = row;
    }

    // The sheet row a wall shows now, painted or automatic, without the brick version.
    private int WallRow(Vector3Int p, int face)
        => paintedWalls.TryGetValue((p, face), out int row) ? row
            : AutoWallRow(palette.Get(map[p]).theme, p, Dirs[face]) - TileTheme.BrickVersion(p.y);

    // ---- ramps (wedge, 2-cell run / 1-cell rise) keyed by their low anchor cell ----
    public bool HasRamp(Vector3Int a) => ramps.ContainsKey(a);
    public int RampDirOf(Vector3Int a) => ramps.TryGetValue(a, out var r) ? r.dir : -1;

    public bool SetRamp(Vector3Int a, int block, int dir)
    {
        dir = ((dir % 4) + 4) % 4;
        if (ramps.TryGetValue(a, out var cur) && cur.block == block && cur.dir == dir) return false;
        ramps[a] = (block, dir);
        return true;
    }

    public bool RemoveRamp(Vector3Int a) => ramps.Remove(a);

    // World-space wedge corners for editor preview. Order: L0,L1,B0,B1,T0,T1.
    public Vector3[] RampCornersWorld(Vector3Int a, int dir)
    {
        GetRampCorners(a, dir, out var l0, out var l1, out var b0, out var b1, out var t0, out var t1);
        return new[]
        {
            transform.TransformPoint(l0), transform.TransformPoint(l1),
            transform.TransformPoint(b0), transform.TransformPoint(b1),
            transform.TransformPoint(t0), transform.TransformPoint(t1)
        };
    }

    // =====================================================================
    //  Surface build (live preview / edit view)
    // =====================================================================

    /// <summary>
    /// True if the wall sheet has changed size since the surface was built, which makes every wall show
    /// the wrong tile until it's rebuilt.
    /// </summary>
    public bool SurfaceIsOutdated()
    {
        Transform surface = transform.Find(SurfaceName);
        if (surface == null || palette == null || surfaceSheetRows == TileTheme.SheetRows) return false;
        foreach (var r in surface.GetComponentsInChildren<MeshRenderer>(true))
            for (int i = 0; i < palette.Count; i++)
            {
                TileTheme theme = palette.Get(i)?.theme;
                if (theme != null && theme.wallSheet != null && r.sharedMaterial == theme.wallSheet) return true;
            }
        return false;
    }

    public void RebuildSurface()
    {
        var parent = GetOrClear(SurfaceName);
        surfaceSheetRows = TileTheme.SheetRows;
        if (palette == null) return;

        var batches = new Dictionary<Material, MeshBatch>();
        MeshBatch B(Material m)
        {
            if (!batches.TryGetValue(m, out var b)) { b = new MeshBatch(); batches[m] = b; }
            return b;
        }

        foreach (var kv in map)
        {
            var bt = palette.Get(kv.Value);
            if (bt == null) continue;
            Vector3Int p = kv.Key;
            if (bt.lava != null) { AddLavaFaces(p, bt.lava, B); continue; }
            for (int fi = 0; fi < Dirs.Length; fi++)
            {
                Vector3Int d = Dirs[fi];
                if (map.ContainsKey(p + d)) continue;   // neighbour solid -> face hidden
                if (fi == 2 && RampFills(p + d, out _, out _)) continue; // floor under a ramp

                Material mat;
                Rect uv = FullTile;
                if (!overrides.TryGetValue((p, fi), out mat) || mat == null)
                {
                    mat = null;
                    if (bt.theme != null && fi == 2) mat = AutoFloor(bt.theme, p);
                    else if (bt.theme != null && fi == 3) mat = bt.theme.ceiling;
                    else if (bt.theme != null && bt.theme.wallSheet != null)
                    {
                        mat = bt.theme.wallSheet;
                        int row = paintedWalls.TryGetValue((p, fi), out int painted)
                            ? painted + TileTheme.BrickVersion(p.y) : AutoWallRow(bt.theme, p, d);
                        uv = new Rect(0f, row / (float)TileTheme.SheetRows + UvInset, 1f, 1f / TileTheme.SheetRows - 2f * UvInset);
                    }
                    if (mat == null) mat = FaceMaterial(bt, d);
                }
                else if (bt.theme != null && bt.theme.wallPaint.Contains(mat))
                {
                    uv = new Rect(0f, TileTheme.BrickVersion(p.y) * BrickTile + UvInset, 1f, BrickTile - 2f * UvInset);
                }
                if (mat != null)
                {
                    int rot = rotations.TryGetValue((p, fi), out var rr) ? rr : 0;
                    AddFace(B(mat), p, d, rot, uv);
                    if (d.y == 0 && bt.theme != null && bt.theme.wallSheet != null) AddWallOutline(B(bt.theme.wallSheet), p, d);
                }
                if (fi == 2 && bt.theme != null && !overrides.ContainsKey((p, fi))) AddBorderJoins(bt.theme, p, B);
            }
        }

        foreach (var kv in ramps)
        {
            var rbt = palette.Get(kv.Value.block);
            if (rbt != null) AddRampFaces(kv.Key, kv.Value.dir, rbt, B);
        }

        BuildChildren(parent, batches);
        AddLavaLights(parent);
    }

    private static readonly Rect FullTile = new Rect(0f, 0f, 1f, 1f);
    private const float BrickTile = 1f / TileTheme.BrickCycle; // one tile of a texture that covers the cycle
    // Stay off the tiles above and below in a shared texture, by a sliver of a texel. It was 0.0002, which in
    // the 2048-tall wall sheet is 0.4 px at each edge: walls drew 15.2 of their 16 rows over a block, 5% taller
    // than the ramp side, so brick lines drifted apart where they met (Alex, 2026-12-30).
    private const float UvInset = 0.00002f;

    // ---- lava ----

    /// <summary>How far the lava's surface is below the top of its block, in blocks.</summary>
    public const float LavaDepth = 0.25f;

    private void AddLavaFaces(Vector3Int p, LavaSettings lava, Func<Material, MeshBatch> B)
    {
        if (lava.surface == null) return;
        float s = cellSize, top = (p.y + 1 - LavaDepth) * s;
        bool covered = map.ContainsKey(p + Vector3Int.up);
        if (!covered)
            B(lava.surface).AddQuad(new Vector3((p.x + 1) * s, top, p.z * s), new Vector3(p.x * s, top, p.z * s),
                new Vector3(p.x * s, top, (p.z + 1) * s), new Vector3((p.x + 1) * s, top, (p.z + 1) * s), Vector3.up, 0, FullTile);

        foreach (var d in Dirs)
        {
            if (d.y != 0) continue;
            Vector3Int q = p + d;
            Vector3 middle = new Vector3((p.x + 0.5f) * s, p.y * s, (p.z + 0.5f) * s) + (Vector3)d * (s * 0.5f);
            Vector3 right = Vector3.Cross(Vector3.up, d) * (s * 0.5f);
            if (!map.TryGetValue(q, out int beside))
            {
                // Open at the side, so the lava itself shows.
                Vector3 high = Vector3.up * (covered ? s : s * (1f - LavaDepth));
                B(lava.surface).AddQuad(middle - right, middle + right, middle + right + high, middle - right + high, d, 0, FullTile);
                continue;
            }
            var bt = palette.Get(beside);
            if (covered || bt == null || bt.lava != null) continue;

            // The strip of wall between the lava and the top of the block beside it, facing the lava.
            bool sheet = bt.theme != null && bt.theme.wallSheet != null;
            Material mat = sheet ? bt.theme.wallSheet : bt.Side(BlockPalette.Facing.North);
            if (mat == null) continue;
            const float tile = 1f / TileTheme.SheetRows;
            Rect uv = sheet
                ? new Rect(0f, (TileTheme.BrickVersion(p.y) + 1 - LavaDepth) * tile, 1f, LavaDepth * tile - UvInset)
                : new Rect(0f, 1f - LavaDepth, 1f, LavaDepth);
            Vector3 low = Vector3.up * (s * (1f - LavaDepth)), full = Vector3.up * s;
            B(mat).AddQuad(middle + right + low, middle - right + low, middle - right + full, middle + right + full, -d, 0, uv);
            if (sheet) AddWallOutline(B(mat), q, -d);
        }
    }

    // One light in the middle of each pool. It's just above the floor so that it reaches the floor too.
    private void AddLavaLights(Transform parent)
    {
        var seen = new HashSet<Vector3Int>();
        var pool = new List<Vector3Int>();
        foreach (var start in map.Keys)
        {
            LavaSettings lava = LavaAt(start);
            if (lava == null || lava.glowStrength <= 0f || map.ContainsKey(start + Vector3Int.up) || !seen.Add(start)) continue;
            pool.Clear();
            pool.Add(start);
            var bounds = new Bounds(CellToLocalCenter(start), Vector3.one * cellSize);
            for (int i = 0; i < pool.Count; i++)
                foreach (var d in Dirs)
                {
                    Vector3Int n = pool[i] + d;
                    if (d.y != 0 || LavaAt(n) != lava || map.ContainsKey(n + Vector3Int.up) || !seen.Add(n)) continue;
                    pool.Add(n);
                    bounds.Encapsulate(new Bounds(CellToLocalCenter(n), Vector3.one * cellSize));
                }

            var go = new GameObject("Lava Light");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(bounds.center.x, bounds.max.y + 0.5f, bounds.center.z);
            float reach = new Vector2(bounds.extents.x, bounds.extents.z).magnitude + lava.glowReach;
            go.AddComponent<GlowSource>().Configure(lava.glowColor, reach, lava.glowStrength);
        }
    }

    // ---- automatic floor ----

    private Material AutoFloor(TileTheme theme, Vector3Int p)
    {
        int mask = FloorEdgeMask(p);
        if (mask != 0)
        {
            bool northSouth = (mask & (TileTheme.N | TileTheme.S)) != 0;
            // y is folded in so stacked floors don't repeat each other.
            int line = (northSouth ? p.z : p.x) + p.y * 1000;
            return theme.FloorEdge(mask, mask, line, northSouth ? p.x : p.z, lookSeed);
        }

        // A corner patch is drawn by the four tiles around a point, so each tile checks its corners.
        int corner = 0;
        if (PatchAt(theme, new Vector3Int(p.x + 1, p.y, p.z + 1))) corner = TileTheme.N | TileTheme.E;
        else if (PatchAt(theme, new Vector3Int(p.x, p.y, p.z + 1))) corner = TileTheme.N | TileTheme.W;
        else if (PatchAt(theme, new Vector3Int(p.x + 1, p.y, p.z))) corner = TileTheme.S | TileTheme.E;
        else if (PatchAt(theme, p)) corner = TileTheme.S | TileTheme.W;
        if (corner != 0)
        {
            int set = (int)(TileTheme.Roll(p, lookSeed, 4) * theme.cornerPatches.Count);
            return theme.cornerPatches[set].Get(corner);
        }

        return IsPicked(p, theme.centerPatchDensity, 5, q => IsOpenFloor(q) && !PatchNear(theme, q))
            ? theme.CenterPatch(TileTheme.Roll(p, lookSeed, 6))
            : null;
    }

    // A tile that only touches a wall or drop diagonally has no edge of its own, so the border lines
    // on either side of it would stop one pixel short of meeting. Draw that pixel just above the
    // tile, whatever the tile is. It is cut from the matching corner piece, so it needs no new art.
    private void AddBorderJoins(TileTheme theme, Vector3Int p, Func<Material, MeshBatch> B)
    {
        const float px = 1f / 16f, inset = px * 0.1f, lift = 0.003f;
        int mask = FloorEdgeMask(p);
        for (int sz = -1; sz <= 1; sz += 2)
            for (int sx = -1; sx <= 1; sx += 2)
            {
                int ns = sz > 0 ? TileTheme.N : TileTheme.S, ew = sx > 0 ? TileTheme.E : TileTheme.W;
                if ((mask & (ns | ew)) != 0) continue;
                if (!HasVisibleEdge(p + new Vector3Int(0, 0, sz), ew) || !HasVisibleEdge(p + new Vector3Int(sx, 0, 0), ns)) continue;
                Material mat = theme.edgeCorners.Get(ns | ew);
                if (mat == null) continue;

                // Floor textures run east to west and south to north, as in AddFace.
                float x0 = sx > 0 ? 1f - px : 0f, z0 = sz > 0 ? 1f - px : 0f;
                Vector3 Corner(float x, float z)
                    => new Vector3((p.x + x) * cellSize, (p.y + 1) * cellSize + lift, (p.z + z) * cellSize);
                var uv = new Rect(1f - px - x0 + inset, z0 + inset, px - 2f * inset, px - 2f * inset);
                B(mat).AddQuad(Corner(x0 + px, z0), Corner(x0, z0), Corner(x0, z0 + px), Corner(x0 + px, z0 + px),
                    Vector3.up, 0, uv);
            }
    }

    private bool HasVisibleEdge(Vector3Int p, int side)
        => map.ContainsKey(p) && !IsLava(p) && !map.ContainsKey(p + Vector3Int.up) && !RampFills(p + Vector3Int.up, out _, out _)
           && (FloorEdgeMask(p) & side) != 0;

    // v is the point at the south-west corner of cell v. All four tiles around it must be open floor.
    private bool PatchAt(TileTheme theme, Vector3Int v)
        => theme.cornerPatches.Count > 0 && IsPicked(v, theme.patchDensity, 3, IsOpenPoint);

    private bool IsOpenPoint(Vector3Int v)
        => IsOpenFloor(v) && IsOpenFloor(v + Vector3Int.left) && IsOpenFloor(v + new Vector3Int(0, 0, -1))
           && IsOpenFloor(v + new Vector3Int(-1, 0, -1));

    private bool PatchNear(TileTheme theme, Vector3Int p)
    {
        for (int x = 0; x <= 1; x++)
            for (int z = 0; z <= 1; z++)
                if (PatchAt(theme, new Vector3Int(p.x + x, p.y, p.z + z))) return true;
        return false;
    }

    // Picks cells that roll under density, lowest roll first, skipping any that touch a picked one.
    // The recursion only ever steps to a lower roll, so it ends quickly.
    private bool IsPicked(Vector3Int c, float density, int salt, Func<Vector3Int, bool> allowed)
    {
        float roll = TileTheme.Roll(c, lookSeed, salt);
        if (roll >= density || !allowed(c)) return false;
        for (int x = -1; x <= 1; x++)
            for (int z = -1; z <= 1; z++)
            {
                var other = new Vector3Int(c.x + x, c.y, c.z + z);
                if ((x != 0 || z != 0) && TileTheme.Roll(other, lookSeed, salt) < roll
                    && IsPicked(other, density, salt, allowed)) return false;
            }
        return true;
    }

    private bool IsOpenFloor(Vector3Int p)
        => map.ContainsKey(p) && !map.ContainsKey(p + Vector3Int.up) && FloorEdgeMask(p) == 0
           && !RampFills(p + Vector3Int.up, out _, out _);

    // ---- automatic walls ----

    // Which row of the wall sheet the rules pick.
    private int AutoWallRow(TileTheme theme, Vector3Int p, Vector3Int d)
    {
        // Same "right" as AddFace uses for the texture.
        Vector3Int right = Vector3Int.RoundToInt(Vector3.Cross(Vector3.up, d));
        int row = CountFaces(p, d, Vector3Int.down);
        int height = row + 1 + CountFaces(p, d, Vector3Int.up);
        Vector3Int foot = p + Vector3Int.down * row;
        var feature = WallFeatureAt(theme, foot, height, d, right);
        var piece = WallPieceAt(theme, p, d, height, out int pieceRow);        return theme.WallTile(feature, piece, pieceRow, p.y, row, height);
    }

    // Worked out along the bottom of the wall, so every block in a column agrees even where the room
    // changes height.
    private TileTheme.WallFeature WallFeatureAt(TileTheme theme, Vector3Int foot, int height, Vector3Int d, Vector3Int right)
    {
        if (!map.ContainsKey(foot + Vector3Int.down)) return TileTheme.WallFeature.Bricks; // over a doorway

        for (int y = 0; y < height; y++) // a ramp would cut a pillar or window in half
            if (RampFills(foot + Vector3Int.up * y + d, out _, out _)) return TileTheme.WallFeature.Bricks;

        int before = CountColumns(foot, d, -right), after = CountColumns(foot, d, right), length = before + 1 + after;
        if (height == 1 && !map.ContainsKey(foot + Vector3Int.up)) return TileTheme.WallFeature.Bricks; // a low ledge

        // No block past the end means a doorway or outside corner, not a room corner.
        bool openStart = !map.ContainsKey(foot - right * (before + 1));
        bool openEnd = !map.ContainsKey(foot + right * (after + 1));
        var feature = theme.Feature(before, length, openStart, openEnd);
        return height == 1 && feature == TileTheme.WallFeature.Pillar ? TileTheme.WallFeature.Bricks : feature;
    }

    // How many more wall columns continue from this one with their feet at the same height.
    private int CountColumns(Vector3Int foot, Vector3Int d, Vector3Int step)
    {
        int block = map[foot], n = 0;
        for (Vector3Int q = foot + step; map.TryGetValue(q, out var b) && b == block && !map.ContainsKey(q + d); q += step, n++)
        {
            Vector3Int below = q + Vector3Int.down;
            if (!map.TryGetValue(below, out var under) || (under == block && !map.ContainsKey(below + d))) break;
        }
        return n;
    }

    /// <summary>
    /// True if the wall standing on block p's floor, seen from the open cell d away, has a window or gate
    /// where a torch would go.
    /// </summary>
    public bool HasLowWallPiece(Vector3Int p, Vector3Int d)
    {
        TileTheme theme = palette != null && map.TryGetValue(p, out var b) ? palette.Get(b)?.theme : null;
        if (theme == null || d.y != 0 || map.ContainsKey(p + d) || CountFaces(p, d, Vector3Int.down) != 0) return false;
        int height = 1 + CountFaces(p, d, Vector3Int.up);
        return WallPieceAt(theme, p, d, height, out int row) != TileTheme.WallPiece.None && row == 0
            && WallFeatureAt(theme, p, height, d, Vector3Int.RoundToInt(Vector3.Cross(Vector3.up, d))) == TileTheme.WallFeature.Centre;
    }

    /// <summary>
    /// Gives a rectangle of open cells one of the theme's wall styles. Windows go on the outer wall that
    /// faces the given way, and gates or drains on the one opposite.
    /// </summary>
    public void SetWallStyle(RectInt cells, int style, Vector3Int windowsFace)
        => wallStyleAreas.Add(new WallStyleArea { cells = cells, style = style, windowsFace = windowsFace });

    // What the room's style puts in the middle of each bay of this wall, and which row it starts on.
    private TileTheme.WallPiece WallPieceAt(TileTheme theme, Vector3Int p, Vector3Int d, int height, out int row)
    {
        row = 0;
        Vector3Int open = p + d;
        foreach (var area in wallStyleAreas)
        {
            if (!area.cells.Contains(new Vector2Int(open.x, open.z))) continue;
            // Only the room's outer walls, not pillars or corners standing inside it.
            if (area.style >= theme.wallStyles.Count || area.cells.Contains(new Vector2Int(p.x, p.z))) break;
            TileTheme.WallStyle style = theme.wallStyles[area.style];
            if (d == -area.windowsFace) return style.atFloor;
            if (d != area.windowsFace || height < TileTheme.BlocksHigh(style.window)) break;
            if (style.highWindows) row = height - TileTheme.BlocksHigh(style.window);
            return style.window;
        }
        return TileTheme.WallPiece.None;
    }

    // Black lines where a wall ends: along its top and down its corners, but never across the middle.
    // The line along the bottom is part of the tiles.
    private void AddWallOutline(MeshBatch b, Vector3Int p, Vector3Int d)
    {
        Vector3Int right = Vector3Int.RoundToInt(Vector3.Cross(Vector3.up, d));
        AddLineIfWallEnds(b, p, d, right, Vector3Int.up);
        AddLineIfWallEnds(b, p, d, -right, Vector3Int.up);
        AddLineIfWallEnds(b, p, d, Vector3Int.up, right);
    }

    private void AddLineIfWallEnds(MeshBatch b, Vector3Int p, Vector3Int d, Vector3Int side, Vector3Int along)
    {
        Vector3Int next = p + side;
        if (map.ContainsKey(next) && !IsLava(next) && (!map.ContainsKey(next + d) || IsLava(next + d))) return; // the wall carries on
        if (RampSideCarriesOn(p, d, side, along)) return;
        const float px = 1f / 16f, lift = 0.003f;
        var black = new Rect(0.25f, 1f - 0.75f / TileTheme.SheetRows, 0.5f, 0.5f / TileTheme.SheetRows);
        Vector3 middle = CellToLocalCenter(p) + (Vector3)d * (cellSize * 0.5f + lift)
            + (Vector3)side * (cellSize * (0.5f - px * 0.5f));
        // AddQuad wants its corners in the same order as the wall face behind it.
        Vector3 u = (Vector3)Vector3Int.RoundToInt(Vector3.Cross(Vector3.up, d)), v = Vector3.up;
        u *= cellSize * 0.5f * (along.y == 0 ? 1f : px);
        v *= cellSize * 0.5f * (along.y == 0 ? px : 1f);
        // Reach out as far as the line is lifted, so the lines on two sides of a corner meet exactly.
        u += u.normalized * lift;
        v += v.normalized * lift;
        b.AddQuad(middle - u - v, middle + u - v, middle + u + v, middle - u + v, d, 0, black);
    }

    // A ramp's side carries the wall on at full height where the ramp's high end meets it, in the same
    // plane, so no end line there: the bricks run straight on.
    private bool RampSideCarriesOn(Vector3Int p, Vector3Int d, Vector3Int side, Vector3Int along)
    {
        if (along != Vector3Int.up) return false;
        Vector3Int next = p + side;
        if (!RampFills(next, out var anchor, out var climb)) return false;
        if (next != anchor + climb || side != -climb) return false; // only beyond the high end
        if (map.ContainsKey(next + d) || RampFills(next + d, out _, out _)) return false; // that side isn't exposed
        return true;
    }

    // How many more exposed wall faces continue from p in one direction. Floor and ceiling slabs
    // are other block types, so they end the wall.
    private int CountFaces(Vector3Int p, Vector3Int d, Vector3Int step)
    {
        int block = map[p], n = 0;
        for (Vector3Int q = p + step; map.TryGetValue(q, out var b) && b == block && !map.ContainsKey(q + d); q += step) n++;
        return n;
    }

    // Which sides of the floor on top of block p end at a wall or a drop.
    private int FloorEdgeMask(Vector3Int p)
    {
        int mask = 0;
        if (IsFloorEdge(p, new Vector3Int(0, 0, 1))) mask |= TileTheme.N;
        if (IsFloorEdge(p, new Vector3Int(1, 0, 0))) mask |= TileTheme.E;
        if (IsFloorEdge(p, new Vector3Int(0, 0, -1))) mask |= TileTheme.S;
        if (IsFloorEdge(p, new Vector3Int(-1, 0, 0))) mask |= TileTheme.W;
        return mask;
    }

    private bool IsFloorEdge(Vector3Int p, Vector3Int d)
    {
        Vector3Int beside = p + d, above = beside + Vector3Int.up;
        if (map.ContainsKey(above)) return true; // wall
        // Side or back of a ramp standing on this floor. Its low end is where you walk on.
        if (RampFills(above, out var anchor, out var climb)) return !(anchor == above && climb == d);
        // A ramp climbing straight up to this block joins the floor, so it isn't a drop.
        if (map.ContainsKey(beside)) return IsLava(beside);
        return !(RampFills(beside, out anchor, out climb) && anchor != beside && climb == -d);
    }

    private static Material FaceMaterial(BlockPalette.BlockType bt, Vector3Int d)
    {
        if (d.y > 0) return bt.Top;
        if (d.y < 0) return bt.Bottom;
        if (d.z > 0) return bt.Side(BlockPalette.Facing.North);
        if (d.z < 0) return bt.Side(BlockPalette.Facing.South);
        if (d.x > 0) return bt.Side(BlockPalette.Facing.East);
        return bt.Side(BlockPalette.Facing.West);
    }

    public Vector3 CellToLocalCenter(Vector3Int p)
        => new Vector3(p.x + 0.5f, p.y + 0.5f, p.z + 0.5f) * cellSize;

    private void AddFace(MeshBatch b, Vector3Int p, Vector3Int d, int rot, Rect uv)
    {
        Vector3 n = ((Vector3)d).normalized;
        Vector3 center = CellToLocalCenter(p) + n * (cellSize * 0.5f);
        Vector3 refUp = Mathf.Abs(d.y) == 1 ? Vector3.forward : Vector3.up;
        Vector3 right = Vector3.Cross(refUp, n).normalized;
        Vector3 up = Vector3.Cross(n, right).normalized;
        float h = cellSize * 0.5f;
        b.AddQuad(
            center - right * h - up * h,
            center + right * h - up * h,
            center + right * h + up * h,
            center - right * h + up * h,
            n, rot, uv);
    }

    private void GetRampCorners(Vector3Int a, int dir, out Vector3 l0, out Vector3 l1,
        out Vector3 b0, out Vector3 b1, out Vector3 t0, out Vector3 t1)
    {
        float cs = cellSize;
        Vector3 fwd = (Vector3)RampDirs[((dir % 4) + 4) % 4];
        Vector3 side = new Vector3(-fwd.z, 0f, fwd.x);
        Vector3 hs = side * (0.5f * cs);
        Vector3 up = new Vector3(0f, cs, 0f);
        Vector3 lowCenter = new Vector3((a.x + 0.5f) * cs, a.y * cs, (a.z + 0.5f) * cs) - fwd * (0.5f * cs);
        Vector3 farBottom = lowCenter + fwd * (2f * cs);
        l0 = lowCenter - hs; l1 = lowCenter + hs;
        b0 = farBottom - hs; b1 = farBottom + hs;
        t0 = farBottom + up - hs; t1 = farBottom + up + hs;
    }

    private void AddRampFaces(Vector3Int a, int dir, BlockPalette.BlockType bt, System.Func<Material, MeshBatch> B)
    {
        GetRampCorners(a, dir, out var l0, out var l1, out var b0, out var b1, out var t0, out var t1);
        Vector3Int climb = RampDirs[((dir % 4) + 4) % 4];
        Vector3Int side = new Vector3Int(-climb.z, 0, climb.x); // from edge 0 towards edge 1
        Vector3Int high = a + climb;
        Vector3 halfRun = (Vector3)climb * cellSize;
        TileTheme theme = bt.theme;

        // Walking surface, one tile per cell of run. Rails go only where the ramp has a real edge.
        Material slope = theme != null && theme.ramp != null ? theme.ramp : bt.Top;
        if (slope != null)
        {
            Vector3 n = Vector3.Cross(l1 - l0, t0 - l0).normalized;
            if (n.y < 0f) n = -n;
            Vector3 m0 = (l0 + t0) * 0.5f, m1 = (l1 + t1) * 0.5f;
            Rect uv = FullTile;
            if (slope != bt.Top)
            {
                int rails = (HasTwin(a, dir, -side) ? 0 : 1) + (HasTwin(a, dir, side) ? 0 : 2);
                uv = new Rect(rails * 0.25f + UvInset, 0f, 0.25f - 2f * UvInset, 1f);
            }
            B(slope).AddQuad(l0, l1, m1, m0, n, 0, uv);
            B(slope).AddQuad(m0, m1, t1, t0, n, 0, uv);
        }

        // Everything below is skipped where a wall, floor or second ramp already covers it.
        Material sideMat = theme != null && theme.rampSide != null ? theme.rampSide : bt.Side(BlockPalette.Facing.North);
        if (sideMat == null) return;
        bool themed = theme != null && theme.rampSide != null;
        float v = themed ? TileTheme.BrickVersion(a.y) * BrickTile : 0f;
        float vh = themed ? BrickTile : 1f;
        // The themed side is four tiles wide: low and high half, then the same with each tile's bricks
        // flipped. Its texture runs the way the ramp climbs, but walls run left to right as you face them,
        // so where the ramp climbs to the viewer's left the flipped bricks line up with the wall beside it.
        float hw = themed ? 0.25f : 0.5f;

        for (int e = 0; e < 2; e++)
        {
            Vector3Int outward = e == 0 ? -side : side;
            if (HasTwin(a, dir, outward)) continue;
            bool flipped = themed && Vector3.Dot((Vector3)climb, Vector3.Cross(Vector3.up, (Vector3)outward)) < 0f;
            float u0 = flipped ? 0.5f : 0f;
            Rect lowHalf = new Rect(u0, v + UvInset, hw, vh - 2f * UvInset);
            Rect highHalf = new Rect(u0 + hw, v + UvInset, hw, vh - 2f * UvInset);
            Vector3 low = e == 0 ? l0 : l1, far = e == 0 ? b0 : b1, top = e == 0 ? t0 : t1;
            Vector3 midBottom = low + halfRun, midTop = (low + top) * 0.5f;
            if (!map.ContainsKey(a + outward))
                B(sideMat).AddRampSide(low, midBottom, midTop, low, outward, lowHalf, 0f, 0.5f);
            if (!map.ContainsKey(high + outward))
                B(sideMat).AddRampSide(midBottom, far, top, midTop, outward, highHalf, 0.5f, 1f);
        }

        bool sheet = theme != null && theme.wallSheet != null;
        Material plain = sheet ? theme.wallSheet : bt.Side(BlockPalette.Facing.North);
        Rect plainUv = sheet ? new Rect(0f, TileTheme.BrickVersion(a.y) / (float)TileTheme.SheetRows + UvInset, 1f, 1f / TileTheme.SheetRows - 2f * UvInset) : FullTile;
        if (plain != null && !map.ContainsKey(high + climb))
            B(plain).AddQuad(b0, b1, t1, t0, climb, 0, plainUv);
        Material under = theme != null && theme.ceiling != null ? theme.ceiling : bt.Bottom;
        if (under != null && !map.ContainsKey(a + Vector3Int.down))
            B(under).AddQuad(l1, l0, l0 + halfRun, l1 + halfRun, Vector3.down, 0, FullTile);
        if (under != null && !map.ContainsKey(high + Vector3Int.down))
            B(under).AddQuad(l1 + halfRun, l0 + halfRun, b0, b1, Vector3.down, 0, FullTile);
    }

    // A ramp right beside this one, going the same way, so the two make one wider ramp.
    private bool HasTwin(Vector3Int a, int dir, Vector3Int sideways)
        => ramps.TryGetValue(a + sideways, out var r) && ((r.dir - dir) & 3) == 0;

    // Is this cell one of the two a ramp fills? climb is the way that ramp goes up.
    private bool RampFills(Vector3Int cell, out Vector3Int anchor, out Vector3Int climb)
    {
        anchor = cell;
        if (ramps.TryGetValue(cell, out var r)) { climb = RampDirs[r.dir & 3]; return true; }
        foreach (var d in RampDirs)
            if (ramps.TryGetValue(cell - d, out r) && RampDirs[r.dir & 3] == d)
            {
                anchor = cell - d;
                climb = d;
                return true;
            }
        climb = default;
        return false;
    }

    // =====================================================================
    //  Bake / Unbake
    // =====================================================================

    public void Bake()
    {
        RebuildSurface();
        var col = GetOrClear(CollidersName);

        if (mergeColliders)
        {
            var visited = new HashSet<Vector3Int>();
            var keys = new List<Vector3Int>(map.Keys);
            keys.Sort((a, b) => a.y != b.y ? a.y - b.y : (a.z != b.z ? a.z - b.z : a.x - b.x));
            foreach (var p in keys)
            {
                if (visited.Contains(p)) continue;
                int len = 0;
                LavaSettings lava = LavaAt(p);
                bool ice = IceAt(p);
                for (var q = p; map.ContainsKey(q) && LavaAt(q) == lava && IceAt(q) == ice && !visited.Contains(q); q.x++)
                {
                    visited.Add(q);
                    len++;
                }
                MakeBox(col, p, len);
            }
        }
        else
        {
            foreach (var p in map.Keys) MakeBox(col, p, 1);
        }

        foreach (var kv in ramps)
        {
            var go = new GameObject($"Ramp_{kv.Key.x}_{kv.Key.y}_{kv.Key.z}");
            go.layer = gameObject.layer;
            go.transform.SetParent(col, false);
            var mc = go.AddComponent<MeshCollider>();
            mc.sharedMesh = BuildRampMesh(kv.Key, kv.Value.dir);
            mc.convex = true;
            go.isStatic = true;
        }
    }

    private Mesh BuildRampMesh(Vector3Int a, int dir)
    {
        GetRampCorners(a, dir, out var l0, out var l1, out var b0, out var b1, out var t0, out var t1);
        var m = new Mesh { name = "RampCollider" };
        m.SetVertices(new List<Vector3> { l0, l1, b0, b1, t0, t1 }); // 0..5
        m.SetTriangles(new List<int>
        {
            0,1,5, 0,5,4,   // slope
            0,2,3, 0,3,1,   // bottom
            2,4,5, 2,5,3,   // back
            0,4,2,          // side A
            1,3,5           // side B
        }, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    private void MakeBox(Transform parent, Vector3Int p, int lenX)
    {
        LavaSettings lava = LavaAt(p);
        float height = lava != null ? cellSize * (1f - LavaDepth) : cellSize;
        var go = new GameObject($"{(lava != null ? "Lava" : "Box")}_{p.x}_{p.y}_{p.z}");
        go.layer = gameObject.layer; // ground checks and line of sight look for Environment
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(
            (p.x + lenX * 0.5f) * cellSize,
            p.y * cellSize + height * 0.5f,
            (p.z + 0.5f) * cellSize);
        go.AddComponent<BoxCollider>().size = new Vector3(lenX * cellSize, height, cellSize);
        if (lava != null) go.AddComponent<Lava>().settings = lava;
        else if (IceAt(p)) { go.name = $"Ice_{p.x}_{p.y}_{p.z}"; go.AddComponent<Ice>(); }
        go.isStatic = true;
    }

    public void Unbake()
    {
        var t = transform.Find(CollidersName);
        if (t != null) DestroyObj(t.gameObject);
    }

    public void ClearGenerated()
    {
        var s = transform.Find(SurfaceName);
        if (s != null) DestroyObj(s.gameObject);
        Unbake();
    }

    // =====================================================================
    //  Import a flat 2D char map, then extrude walls into columns
    // =====================================================================

    public void ImportFromCharMap()
    {
        if (importMap == null) { Debug.LogError("VoxelLevel: no import map assigned.", this); return; }

        var rows = new List<string>();
        var heights = new List<string>();
        var section = rows;
        foreach (var raw in importMap.text.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n'))
        {
            string t = raw.Trim();
            if (t.Length == 0 || t.StartsWith("//") || t.StartsWith(";")) continue;
            if (t.StartsWith("[") && t.EndsWith("]")) 
            {
                string name = t.ToUpperInvariant();
                section = name.Contains("WALLS") ? rows : name.Contains("HEIGHT") ? heights : null;
                continue;
            }
            section?.Add(raw);
        }

        int H = rows.Count;
        if (H == 0) { Debug.LogError("VoxelLevel: import map had no wall rows.", this); return; }
        int W = 0; foreach (var r in rows) W = Mathf.Max(W, r.Length);

        ClearBlocks();
        for (int r = 0; r < H; r++)
        {
            string row = rows[r];
            for (int c = 0; c < W; c++)
            {
                char ch = c < row.Length ? row[c] : '.';
                int z = H - 1 - r;
                if (importFloorBlock >= 0) SetBlock(new Vector3Int(c, -1, z), importFloorBlock);
                if (importCeilingBlock >= 0) SetBlock(new Vector3Int(c, importHeight, z), importCeilingBlock);
                int open = 0; // empty blocks above the floor
                if (ch == '.' || ch == ' ')
                {
                    open = importHeight;
                    if (r < heights.Count && c < heights[r].Length && char.IsDigit(heights[r][c]))
                        open = Mathf.Clamp(heights[r][c] - '0', 1, importHeight);
                }
                int blk = palette != null ? palette.IndexOfSymbol(ch) : -1;
                if (blk < 0) blk = importWallBlock;
                for (int y = open; y < importHeight; y++) SetBlock(new Vector3Int(c, y, z), blk);
            }
        }
        RebuildSurface();
        Debug.Log($"VoxelLevel: imported {BlockCount} blocks from '{importMap.name}'.", this);
    }

    // =====================================================================
    //  Helpers
    // =====================================================================

    private Transform GetOrClear(string name)
    {
        var t = transform.Find(name);
        if (t != null) DestroyObj(t.gameObject);
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        return go.transform;
    }

    private void BuildChildren(Transform parent, Dictionary<Material, MeshBatch> batches)
    {
        foreach (var kv in batches)
        {
            if (kv.Value.VertCount == 0) continue;
            var go = new GameObject(kv.Key != null ? kv.Key.name : "None");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = kv.Value.ToMesh(kv.Key != null ? kv.Key.name : "None");
            go.AddComponent<MeshRenderer>().sharedMaterial = kv.Key;
            go.isStatic = true;
        }
    }

    private static void DestroyObj(GameObject go)
    {
        if (Application.isPlaying) Destroy(go); else DestroyImmediate(go);
    }

    // =====================================================================
    //  Mesh accumulator
    // =====================================================================

    private class MeshBatch
    {
        private readonly List<Vector3> verts = new List<Vector3>();
        private readonly List<Vector3> norms = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<int> tris = new List<int>();

        public int VertCount => verts.Count;

        private static readonly Vector2[] BaseUv =
            { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };

        public void AddQuad(Vector3 bl, Vector3 br, Vector3 tr, Vector3 tl, Vector3 n, int rot, Rect uv)
        {
            int i = verts.Count;
            verts.Add(bl); verts.Add(br); verts.Add(tr); verts.Add(tl);
            norms.Add(n); norms.Add(n); norms.Add(n); norms.Add(n);
            for (int k = 0; k < 4; k++) uvs.Add(InRect(uv, BaseUv[(k + rot) & 3])); // rotate texture by rot*90 degrees
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
        }

        private static Vector2 InRect(Rect r, Vector2 t) => new Vector2(r.x + t.x * r.width, r.y + t.y * r.height);

        // Part of a ramp's side. d == a makes a triangle. h0 and h1 are the slope's height at each end.
        public void AddRampSide(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Rect uv, float h0, float h1)
        {
            int i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            for (int k = 0; k < 4; k++) norms.Add(n);
            uvs.Add(InRect(uv, new Vector2(0f, 0f))); uvs.Add(InRect(uv, new Vector2(1f, 0f)));
            uvs.Add(InRect(uv, new Vector2(1f, h1))); uvs.Add(InRect(uv, new Vector2(0f, h0)));
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            if (h0 > 0f) { tris.Add(i); tris.Add(i + 2); tris.Add(i + 3); }
        }

        public Mesh ToMesh(string label)
        {
            var mesh = new Mesh { name = "Voxel_" + label };
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}