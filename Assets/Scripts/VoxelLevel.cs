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

    [Header("Bake")]
    [Tooltip("Merge runs of blocks along X into single box colliders.")]
    public bool mergeColliders = true;

    [Header("Import from a 2D text map")]
    public TextAsset importMap;
    public int importHeight = 3;
    public int importWallBlock = 0;
    [Tooltip("Block index for a floor slab under every cell at y = -1. Set to -1 for no floor.")]
    public int importFloorBlock = -1;

    // ---- serialized stores ----
    [Serializable] private struct Voxel { public Vector3Int pos; public int block; }
    [Serializable] private struct FaceOverride { public Vector3Int cell; public int face; public Material material; }
    [Serializable] private struct FaceRot { public Vector3Int cell; public int face; public int rot; }
    [Serializable] private struct RampCell { public Vector3Int cell; public int block; public int dir; }
    [SerializeField, HideInInspector] private List<Voxel> saved = new List<Voxel>();
    [SerializeField, HideInInspector] private List<FaceOverride> savedOverrides = new List<FaceOverride>();
    [SerializeField, HideInInspector] private List<FaceRot> savedRotations = new List<FaceRot>();
    [SerializeField, HideInInspector] private List<RampCell> savedRamps = new List<RampCell>();

    // ---- working stores ----
    private Dictionary<Vector3Int, int> map = new Dictionary<Vector3Int, int>();
    private Dictionary<(Vector3Int, int), Material> overrides = new Dictionary<(Vector3Int, int), Material>();
    private Dictionary<(Vector3Int, int), int> rotations = new Dictionary<(Vector3Int, int), int>();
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

        ramps = new Dictionary<Vector3Int, (int block, int dir)>(savedRamps.Count);
        foreach (var o in savedRamps) ramps[o.cell] = (o.block, o.dir);
    }

    // =====================================================================
    //  Block edits
    // =====================================================================

    public bool Has(Vector3Int p) => map.ContainsKey(p);
    public int GetBlock(Vector3Int p) => map.TryGetValue(p, out var b) ? b : -1;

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
        for (int f = 0; f < 6; f++) { overrides.Remove((p, f)); rotations.Remove((p, f)); } // prune this cell's face data
        return true;
    }

    public void ClearBlocks() { map.Clear(); overrides.Clear(); rotations.Clear(); ramps.Clear(); }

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

    public void RebuildSurface()
    {
        var parent = GetOrClear(SurfaceName);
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
            for (int fi = 0; fi < Dirs.Length; fi++)
            {
                Vector3Int d = Dirs[fi];
                if (map.ContainsKey(p + d)) continue;   // neighbour solid -> face hidden

                Material mat;
                if (!overrides.TryGetValue((p, fi), out mat) || mat == null)
                    mat = FaceMaterial(bt, d);
                if (mat != null)
                {
                    int rot = rotations.TryGetValue((p, fi), out var rr) ? rr : 0;
                    AddFace(B(mat), p, d, rot);
                }
            }
        }

        foreach (var kv in ramps)
        {
            var rbt = palette.Get(kv.Value.block);
            if (rbt != null) AddRampFaces(kv.Key, kv.Value.dir, rbt, B);
        }

        BuildChildren(parent, batches);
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

    private void AddFace(MeshBatch b, Vector3Int p, Vector3Int d, int rot)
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
            n, rot);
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
        Material slope = bt.Top;
        Material side = bt.Side(BlockPalette.Facing.North);
        Vector3 fwd = ((Vector3)RampDirs[((dir % 4) + 4) % 4]).normalized;
        Vector3 sideN = new Vector3(-fwd.z, 0f, fwd.x).normalized;

        if (slope != null)
        {
            Vector3 n = Vector3.Cross(l1 - l0, t0 - l0).normalized;
            if (n.y < 0f) n = -n;
            B(slope).AddQuad(l0, l1, t1, t0, n, 0);   // walkable slope
        }
        if (side != null)
        {
            B(side).AddQuad(l1, l0, b0, b1, Vector3.down, 0); // bottom
            B(side).AddQuad(b0, b1, t1, t0, fwd, 0);          // high back
            B(side).AddTri(l0, b0, t0, -sideN);               // side A
            B(side).AddTri(l1, t1, b1, sideN);                // side B
        }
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
            var occ = new HashSet<Vector3Int>(map.Keys);
            var visited = new HashSet<Vector3Int>();
            var keys = new List<Vector3Int>(map.Keys);
            keys.Sort((a, b) => a.y != b.y ? a.y - b.y : (a.z != b.z ? a.z - b.z : a.x - b.x));
            foreach (var p in keys)
            {
                if (visited.Contains(p)) continue;
                int len = 0;
                while (occ.Contains(new Vector3Int(p.x + len, p.y, p.z)))
                {
                    visited.Add(new Vector3Int(p.x + len, p.y, p.z));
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
        var go = new GameObject($"Box_{p.x}_{p.y}_{p.z}");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(
            (p.x + lenX * 0.5f) * cellSize,
            (p.y + 0.5f) * cellSize,
            (p.z + 0.5f) * cellSize);
        go.AddComponent<BoxCollider>().size = new Vector3(lenX * cellSize, cellSize, cellSize);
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
        bool inWalls = true;
        foreach (var raw in importMap.text.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n'))
        {
            string t = raw.Trim();
            if (t.Length == 0 || t.StartsWith("//") || t.StartsWith(";")) continue;
            if (t.StartsWith("[") && t.EndsWith("]")) { inWalls = t.ToUpperInvariant().Contains("WALLS"); continue; }
            if (inWalls) rows.Add(raw);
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
                if (ch == '.' || ch == ' ') continue;
                int blk = palette != null ? palette.IndexOfSymbol(ch) : -1;
                if (blk < 0) blk = importWallBlock;
                for (int y = 0; y < importHeight; y++) SetBlock(new Vector3Int(c, y, z), blk);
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

        public void AddQuad(Vector3 bl, Vector3 br, Vector3 tr, Vector3 tl, Vector3 n, int rot)
        {
            int i = verts.Count;
            verts.Add(bl); verts.Add(br); verts.Add(tr); verts.Add(tl);
            norms.Add(n); norms.Add(n); norms.Add(n); norms.Add(n);
            for (int k = 0; k < 4; k++) uvs.Add(BaseUv[(k + rot) & 3]); // rotate texture by rot*90 degrees
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
        }

        public void AddTri(Vector3 a, Vector3 b, Vector3 c, Vector3 n)
        {
            int i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            norms.Add(n); norms.Add(n); norms.Add(n);
            uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(1, 0)); uvs.Add(new Vector2(0, 1));
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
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