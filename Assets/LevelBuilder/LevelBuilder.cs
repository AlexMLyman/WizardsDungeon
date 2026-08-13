using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Two-stage level construction from an ASCII map.
///
///   STAGE 1 - Generate: every exposed wall face, floor and ceiling becomes its own
///             GameObject (a unit quad, scaled and rotated into place). Fully editable:
///             click a face, change its material, move it, delete it, add your own.
///
///   STAGE 2 - Bake: merges the CURRENT scene state - including every tweak you made -
///             into one mesh per material. Sources are disabled, not destroyed, so Unbake
///             restores them with your edits intact.
///
/// The text map is the source of truth for Generate. The scene is the source of truth for
/// Bake. Re-running Generate rebuilds from text and discards stage-1 tweaks.
///
/// HIERARCHY produced under the builder:
///   [Generated Level]
///     Walls/      one quad per exposed wall face
///     Floors/     one quad per open cell
///     Ceilings/   one quad per open cell
///     Colliders/  merged full-height boxes
///     Entities/   spawned prefabs
///     [Merged]    created by Bake
///
/// COORDINATES: cell (col c, row r) -> local space of the generated root.
///   x = c * cellSize .. (c+1) * cellSize          (column 0 is west, +x is east)
///   z = (H-r-1)*cellSize .. (H-r)*cellSize        (row 0 is the TOP of the text = north / +z)
/// So the level reads the same in the Scene view (top-down, +z up) as it does in the text file.
/// </summary>
public class LevelBuilder : MonoBehaviour
{
    [Header("Inputs")]
    public TextAsset mapFile;
    public TilePalette palette;

    [Header("Grid dimensions (metres)")]
    public float cellSize = 3f;
    public float wallHeight = 3f;

    [Header("What to generate")]
    public bool generateFloors = true;
    public bool generateCeilings = true;
    public bool mergeWallColliders = true;

    [Header("Bake options")]
    [Tooltip("Also merge mesh renderers found under the Entities group. Off by default, since " +
             "entity prefabs usually need their own transform and scripts at runtime.")]
    public bool mergeEntityMeshes = false;

    public string generatedRootName = "[Generated Level]";

    public const string MergedGroupName = "[Merged]";
    private const string WallsGroup = "Walls";
    private const string FloorsGroup = "Floors";
    private const string CeilingsGroup = "Ceilings";
    private const string CollidersGroup = "Colliders";
    private const string EntitiesGroup = "Entities";

    // Shared unit quad reused by every face. Serialized so it survives scene save/reload.
    [SerializeField, HideInInspector] private Mesh quadMesh;

    public Transform GeneratedRoot => transform.Find(generatedRootName);
    public Transform MergedRoot
    {
        get { var r = GeneratedRoot; return r != null ? r.Find(MergedGroupName) : null; }
    }
    public bool IsBaked => MergedRoot != null;

    // =====================================================================
    //  STAGE 1 - Generate editable geometry
    // =====================================================================

    /// <param name="instantiate">
    /// How entity prefabs are spawned. Defaults to Object.Instantiate. The editor passes a
    /// version using PrefabUtility so spawned entities keep their prefab link.
    /// </param>
    public GameObject Generate(Func<GameObject, GameObject> instantiate = null)
    {
        if (mapFile == null) { Debug.LogError("LevelBuilder: no map file assigned.", this); return null; }
        if (palette == null) { Debug.LogError("LevelBuilder: no palette assigned.", this); return null; }
        if (instantiate == null) instantiate = (p) => Instantiate(p);

        LevelData data = ParseMap(mapFile.text);
        if (data == null || data.height == 0)
        {
            Debug.LogError("LevelBuilder: map is empty or could not be parsed.", this);
            return null;
        }

        ClearGenerated();
        EnsureQuadMesh();

        int W = data.width, H = data.height;

        var root = new GameObject(generatedRootName);
        root.transform.SetParent(transform, false);

        Transform walls    = NewGroup(root.transform, WallsGroup);
        Transform floors   = generateFloors   ? NewGroup(root.transform, FloorsGroup)   : null;
        Transform ceilings = generateCeilings ? NewGroup(root.transform, CeilingsGroup) : null;

        bool IsWall(int c, int r)
        {
            if (c < 0 || c >= W || r < 0 || r >= H) return true; // out of bounds counts as solid
            return palette.IsWallSymbol(data.walls[r][c]);
        }

        for (int r = 0; r < H; r++)
        {
            for (int c = 0; c < W; c++)
            {
                char wc = data.walls[r][c];
                float cx = (c + 0.5f) * cellSize;              // cell centre X
                float cz = (H - r - 0.5f) * cellSize;          // cell centre Z
                float x0 = c * cellSize, x1 = (c + 1) * cellSize;
                float z0 = (H - r - 1) * cellSize, z1 = (H - r) * cellSize;

                if (palette.IsWallSymbol(wc))
                {
                    var tile = palette.GetWallTile(wc);
                    if (tile == null) continue;

                    // A face exists only where the block borders open space. Each face picks its
                    // own material from the tile's per-side overrides.
                    if (!IsWall(c + 1, r))
                        AddFace(walls, $"W_r{r}_c{c}_East", tile.Face(TilePalette.Facing.East),
                                new Vector3(x1, wallHeight * 0.5f, cz), Vector3.right, true);
                    if (!IsWall(c - 1, r))
                        AddFace(walls, $"W_r{r}_c{c}_West", tile.Face(TilePalette.Facing.West),
                                new Vector3(x0, wallHeight * 0.5f, cz), Vector3.left, true);
                    if (!IsWall(c, r - 1))
                        AddFace(walls, $"W_r{r}_c{c}_North", tile.Face(TilePalette.Facing.North),
                                new Vector3(cx, wallHeight * 0.5f, z1), Vector3.forward, true);
                    if (!IsWall(c, r + 1))
                        AddFace(walls, $"W_r{r}_c{c}_South", tile.Face(TilePalette.Facing.South),
                                new Vector3(cx, wallHeight * 0.5f, z0), Vector3.back, true);
                }
                else // open cell -> floor + ceiling
                {
                    if (floors != null)
                    {
                        Material fm = palette.GetSurfaceMaterial(data.floor[r][c]) ?? palette.defaultFloor;
                        if (fm != null)
                            AddFace(floors, $"F_r{r}_c{c}", fm, new Vector3(cx, 0f, cz), Vector3.up, false);
                    }
                    if (ceilings != null)
                    {
                        Material cm = palette.GetSurfaceMaterial(data.ceiling[r][c]) ?? palette.defaultCeiling;
                        if (cm != null)
                            AddFace(ceilings, $"C_r{r}_c{c}", cm, new Vector3(cx, wallHeight, cz), Vector3.down, false);
                    }
                }
            }
        }

        // ---- colliders (greedy horizontal merge) ----
        Transform colRoot = NewGroup(root.transform, CollidersGroup);
        for (int r = 0; r < H; r++)
        {
            int c = 0;
            while (c < W)
            {
                if (!palette.IsWallSymbol(data.walls[r][c])) { c++; continue; }
                int cStart = c;
                c++;
                if (mergeWallColliders)
                    while (c < W && palette.IsWallSymbol(data.walls[r][c])) c++;
                int cEnd = c - 1;
                int count = cEnd - cStart + 1;

                var box = new GameObject($"WallCollider_r{r}_c{cStart}");
                box.transform.SetParent(colRoot, false);
                box.transform.localPosition = new Vector3(
                    (cStart + cEnd + 1) * cellSize * 0.5f,
                    wallHeight * 0.5f,
                    (H - r - 0.5f) * cellSize);
                var bc = box.AddComponent<BoxCollider>();
                bc.size = new Vector3(count * cellSize, wallHeight, cellSize);
                box.isStatic = true;
            }
        }

        // ---- entities ----
        Transform entRoot = NewGroup(root.transform, EntitiesGroup);
        for (int r = 0; r < H; r++)
        {
            for (int c = 0; c < W; c++)
            {
                var ent = palette.GetEntity(data.entities[r][c]);
                if (ent == null || ent.prefab == null) continue;

                var inst = instantiate(ent.prefab);
                if (inst == null) continue;
                inst.transform.SetParent(entRoot, false);
                inst.transform.localPosition = new Vector3(
                    (c + 0.5f) * cellSize, ent.yOffset, (H - r - 0.5f) * cellSize);
            }
        }

        return root;
    }

    private static Transform NewGroup(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    /// <summary>Places one quad facing <paramref name="normal"/>, scaled to a wall or floor cell.</summary>
    private void AddFace(Transform parent, string name, Material mat, Vector3 pos, Vector3 normal, bool isWall)
    {
        if (mat == null) return;

        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        // Quad's own normal is +Z, so aim +Z along the face normal. Vertical faces keep world up;
        // horizontal ones use north as their reference up so texture orientation stays consistent.
        go.transform.localRotation = isWall
            ? Quaternion.LookRotation(normal, Vector3.up)
            : Quaternion.LookRotation(normal, Vector3.forward);
        go.transform.localScale = isWall
            ? new Vector3(cellSize, wallHeight, 1f)
            : new Vector3(cellSize, cellSize, 1f);

        go.AddComponent<MeshFilter>().sharedMesh = quadMesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        go.isStatic = true;
    }

    private void EnsureQuadMesh()
    {
        if (quadMesh != null) return;
        quadMesh = new Mesh { name = "RetroLevelKit_UnitQuad" };
        quadMesh.SetVertices(new List<Vector3> {
            new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
            new Vector3( 0.5f,  0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) });
        quadMesh.SetNormals(new List<Vector3> {
            Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward });
        quadMesh.SetUVs(0, new List<Vector2> {
            new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
        quadMesh.SetTriangles(new List<int> { 0, 1, 2, 0, 2, 3 }, 0);
        quadMesh.RecalculateBounds();
    }

    // =====================================================================
    //  STAGE 2 - Bake / Unbake
    // =====================================================================

    /// <summary>
    /// Merges every active, mergeable MeshRenderer under the generated root into one mesh per
    /// material. Reads the live scene, so all stage-1 tweaks are included. Source objects are
    /// disabled rather than destroyed so Unbake can bring them back.
    /// </summary>
    public GameObject Bake()
    {
        Transform root = GeneratedRoot;
        if (root == null) { Debug.LogError("LevelBuilder: nothing generated yet - press Generate first.", this); return null; }

        Unbake(); // clear any previous merge and re-enable its sources

        Transform entities = root.Find(EntitiesGroup);
        Transform colliders = root.Find(CollidersGroup);

        var sources = new List<MeshFilter>();
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>(false))
        {
            if (mf.sharedMesh == null) continue;
            if (!mf.gameObject.activeInHierarchy) continue;
            if (mf.GetComponentInParent<DoNotMerge>() != null) continue;
            if (colliders != null && mf.transform.IsChildOf(colliders)) continue;
            if (!mergeEntityMeshes && entities != null && mf.transform.IsChildOf(entities)) continue;

            var mr = mf.GetComponent<MeshRenderer>();
            if (mr == null || !mr.enabled) continue;
            sources.Add(mf);
        }

        if (sources.Count == 0)
        {
            Debug.LogWarning("LevelBuilder: found nothing to merge.", this);
            return null;
        }

        var batches = new Dictionary<Material, MeshBatch>();
        Matrix4x4 toRoot = root.worldToLocalMatrix;

        foreach (var mf in sources)
        {
            Mesh mesh = mf.sharedMesh;
            Material[] mats = mf.GetComponent<MeshRenderer>().sharedMaterials;
            Matrix4x4 m = toRoot * mf.transform.localToWorldMatrix;
            Matrix4x4 nrm = Matrix4x4.Transpose(Matrix4x4.Inverse(m));

            var verts = mesh.vertices;
            var norms = mesh.normals;
            var uvs = mesh.uv;

            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                Material mat = (mats != null && sub < mats.Length) ? mats[sub] : null;
                if (mat == null) continue;
                if (!batches.TryGetValue(mat, out var batch)) { batch = new MeshBatch(); batches[mat] = batch; }
                batch.Append(mesh.GetTriangles(sub), verts, norms, uvs, m, nrm);
            }
        }

        var merged = new GameObject(MergedGroupName);
        merged.transform.SetParent(root, false);

        foreach (var kv in batches)
        {
            if (kv.Value.verts.Count == 0) continue;
            var go = new GameObject("Merged_" + kv.Key.name);
            go.transform.SetParent(merged.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = kv.Value.ToMesh(kv.Key.name);
            go.AddComponent<MeshRenderer>().sharedMaterial = kv.Key;
            go.isStatic = true;
        }

        foreach (var mf in sources) mf.gameObject.SetActive(false);

        Debug.Log($"LevelBuilder: baked {sources.Count} faces into {batches.Count} mesh(es).", this);
        return merged;
    }

    /// <summary>Removes the merged output and re-enables the source faces, tweaks intact.</summary>
    public void Unbake()
    {
        Transform root = GeneratedRoot;
        if (root == null) return;

        Transform merged = root.Find(MergedGroupName);
        if (merged != null) DestroyObj(merged.gameObject);

        // Re-enable every face that a previous bake switched off.
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            if (!mf.gameObject.activeSelf) mf.gameObject.SetActive(true);
    }

    /// <summary>
    /// Permanently deletes the disabled source faces left behind by Bake. Do this only when you
    /// are done editing a level - after this, Unbake can no longer restore your tweaks and the
    /// only way back is a fresh Generate from the text map.
    /// </summary>
    public int StripBakedSources()
    {
        Transform root = GeneratedRoot;
        if (root == null || !IsBaked) return 0;

        var doomed = new List<GameObject>();
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            if (!mf.gameObject.activeSelf) doomed.Add(mf.gameObject);

        foreach (var go in doomed) DestroyObj(go);
        return doomed.Count;
    }

    public void ClearGenerated()
    {
        var existing = transform.Find(generatedRootName);
        while (existing != null)
        {
            DestroyObj(existing.gameObject);
            existing = transform.Find(generatedRootName);
        }
    }

    private static void DestroyObj(GameObject go)
    {
        if (Application.isPlaying) Destroy(go);
        else DestroyImmediate(go);
    }

    // =====================================================================
    //  Parsing
    // =====================================================================

    private class LevelData
    {
        public string[] walls, floor, ceiling, entities;
        public int width, height;
    }

    private LevelData ParseMap(string text)
    {
        var walls = new List<string>();
        var floor = new List<string>();
        var ceiling = new List<string>();
        var entities = new List<string>();
        List<string> current = walls; // lines before any [SECTION] header are treated as walls

        string[] lines = text.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');
        foreach (var raw in lines)
        {
            string t = raw.Trim();
            if (t.Length == 0) continue;                            // blank lines ignored (use '.')
            if (t.StartsWith("//") || t.StartsWith(";")) continue;  // comments

            if (t.StartsWith("[") && t.EndsWith("]"))
            {
                switch (t.Substring(1, t.Length - 2).Trim().ToUpperInvariant())
                {
                    case "WALLS": current = walls; break;
                    case "FLOOR": current = floor; break;
                    case "CEILING": current = ceiling; break;
                    case "ENTITIES":
                    case "ENTITY": current = entities; break;
                    default:
                        Debug.LogWarning($"LevelBuilder: unknown section '{t}' ignored.");
                        current = null; break;
                }
                continue;
            }
            current?.Add(raw); // keep original spacing; leading/trailing spaces are meaningful cells
        }

        int width = 0;
        foreach (var row in walls) width = Mathf.Max(width, row.Length);
        int height = walls.Count;
        if (height == 0 || width == 0) return null;

        return new LevelData
        {
            walls = Normalize(walls, width, height),
            floor = Normalize(floor, width, height),
            ceiling = Normalize(ceiling, width, height),
            entities = Normalize(entities, width, height),
            width = width,
            height = height
        };
    }

    // Pad/trim every layer to exactly (height x width) so indexing is always safe.
    private static string[] Normalize(List<string> rows, int width, int height)
    {
        var result = new string[height];
        for (int r = 0; r < height; r++)
        {
            string row = r < rows.Count ? rows[r] : "";
            if (row.Length < width) row += new string('.', width - row.Length);
            else if (row.Length > width) row = row.Substring(0, width);
            result[r] = row;
        }
        return result;
    }

    // =====================================================================
    //  Mesh accumulator used by Bake
    // =====================================================================

    private class MeshBatch
    {
        public readonly List<Vector3> verts = new List<Vector3>();
        public readonly List<Vector3> normals = new List<Vector3>();
        public readonly List<Vector2> uvs = new List<Vector2>();
        public readonly List<int> tris = new List<int>();

        public void Append(int[] srcTris, Vector3[] srcVerts, Vector3[] srcNorms, Vector2[] srcUvs,
                           Matrix4x4 m, Matrix4x4 normalMatrix)
        {
            // Remap only the vertices this submesh actually uses.
            var remap = new Dictionary<int, int>();
            foreach (int si in srcTris)
            {
                if (!remap.TryGetValue(si, out int di))
                {
                    di = verts.Count;
                    remap[si] = di;
                    verts.Add(m.MultiplyPoint3x4(srcVerts[si]));
                    normals.Add(srcNorms != null && si < srcNorms.Length
                        ? normalMatrix.MultiplyVector(srcNorms[si]).normalized
                        : Vector3.up);
                    uvs.Add(srcUvs != null && si < srcUvs.Length ? srcUvs[si] : Vector2.zero);
                }
                tris.Add(di);
            }
        }

        public Mesh ToMesh(string label)
        {
            var mesh = new Mesh { name = "Merged_" + label };
            if (verts.Count > 65000)
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
