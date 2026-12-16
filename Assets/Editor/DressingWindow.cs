using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Places flat decorations (blood, bones, slime...) freely on the floors, walls and ramps of a
/// VoxelLevel, off the grid. Each one is an ordinary SpriteRenderer under a "Dressing" object, so it
/// can be moved, rotated and scaled by hand afterwards. They have no colliders.
/// Also places upright prop prefabs (torch, lantern, brazier), which keep their own size.
///
/// Open via: Tools > Dressing. While Place is on, in the Scene view:
///   Click ............. place          Shift + click ... remove
///   ,  /  . ........... change sprite  [  /  ] ......... smaller / bigger
///   R ................. turn           Esc ............. stop
///   Ctrl (held) ....... line up with the middle of the tile, and props to even heights
/// </summary>
public class DressingWindow : EditorWindow
{
    private const string SetPath = "Assets/VoxelEditor/DressingSet.asset";
    private const string SpriteMaterialPath =
        "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";
    private const string RootName = "Dressing";
    private const float WallGap = 0.3f;     // how far a prop hangs in front of a wall
    private const float Lift = 0.01f;       // keeps it off the surface so the two don't flicker
    private const int SortingOrder = -10;   // drawn before enemies, pickups and effects

    [SerializeField] private DressingSet set;
    [SerializeField] private int current;
    [SerializeField] private float size = 2f;
    [SerializeField] private float stretch = 1f;
    [SerializeField] private bool randomTurn = true;
    [SerializeField] private float sizeVariation = 0.15f;

    private bool _placing;
    private float _angle, _sizeFactor = 1f;
    private bool _flip;
    private SpriteRenderer _ghost;
    private Vector2 _scroll;

    [MenuItem("Tools/Dressing")]
    private static void Open() => GetWindow<DressingWindow>("Dressing");

    private void OnEnable()
    {
        if (set == null) set = AssetDatabase.LoadAssetAtPath<DressingSet>(SetPath);
        SceneView.duringSceneGui += OnSceneGui;
    }

    private void OnDisable()
    {
        SceneView.duringSceneGui -= OnSceneGui;
        StopPlacing();
    }

    // ---- window ----

    private void OnGUI()
    {
        set = (DressingSet)EditorGUILayout.ObjectField("Sprites", set, typeof(DressingSet), false);
        if (set == null) return;

        var serialized = new SerializedObject(set);
        _scroll = EditorGUILayout.BeginScrollView(_scroll);

        const float cell = 64f;
        int perRow = Mathf.Max(1, (int)((position.width - 20f) / (cell + 4f)));
        for (int i = 0; i < Count; i += perRow)
        {
            using (new EditorGUILayout.HorizontalScope())
                for (int k = i; k < Mathf.Min(i + perRow, Count); k++)
                    SpriteButton(k, GUILayoutUtility.GetRect(cell, cell, GUILayout.ExpandWidth(false)));
        }

        EditorGUILayout.Space();
        size = EditorGUILayout.Slider("Size (m)", size, 0.25f, 8f);
        stretch = EditorGUILayout.Slider("Stretch", stretch, 0.25f, 4f);
        sizeVariation = EditorGUILayout.Slider("Size Variation", sizeVariation, 0f, 0.5f);
        randomTurn = EditorGUILayout.Toggle("Random Turn", randomTurn);

        bool want = GUILayout.Toggle(_placing, _placing ? "Placing (Esc to stop)" : "Place", "Button", GUILayout.Height(28));
        if (want && !_placing) StartPlacing();
        else if (!want && _placing) StopPlacing();

        EditorGUILayout.HelpBox("Click a floor, wall or ramp to place. Shift+click removes. Hold Ctrl to line up with the tiles.\n" +
                                ", and . change sprite.  [ and ] change size.  R turns.", MessageType.None);
        EditorGUILayout.PropertyField(serialized.FindProperty("sprites"), new GUIContent("Edit Sprites (drag more in here)"), true);
        EditorGUILayout.PropertyField(serialized.FindProperty("props"), new GUIContent("Edit Props"), true);
        serialized.ApplyModifiedProperties();
        EditorGUILayout.EndScrollView();
    }

    private void SpriteButton(int i, Rect r)
    {
        var s = SpriteAt(i);
        if (GUI.Button(r, GUIContent.none))
        {
            current = i;
            StartPlacing();
        }
        if (i == current) EditorGUI.DrawRect(r, new Color(0.3f, 0.7f, 1f, 0.5f));
        if (s == null) return;
        Rect t = s.rect;
        var uv = new Rect(t.x / s.texture.width, t.y / s.texture.height, t.width / s.texture.width, t.height / s.texture.height);
        GUI.DrawTextureWithTexCoords(new Rect(r.x + 4, r.y + 4, r.width - 8, r.height - 8), s.texture, uv);
    }

    // Sprites and props share one numbering, sprites first.
    private int Count => set != null ? set.sprites.Count + set.props.Count : 0;

    private GameObject PropAt(int i)
        => set != null && i >= set.sprites.Count && i < Count ? set.props[i - set.sprites.Count] : null;

    private Sprite SpriteAt(int i)
    {
        if (set == null || i < 0 || i >= Count) return null;
        if (i < set.sprites.Count) return set.sprites[i];
        var r = PropSprite(PropAt(i));
        return r != null ? r.sprite : null;
    }

    private static SpriteRenderer PropSprite(GameObject prop)
        => prop != null ? prop.GetComponentInChildren<SpriteRenderer>(true) : null;

    // ---- scene view ----

    private void StartPlacing()
    {
        if (_placing) return;
        _placing = true;
        Tools.current = Tool.Move; // leaves the voxel paint tool, which would also react to clicks
        Reroll();
        SceneView.lastActiveSceneView?.Focus();
    }

    private void StopPlacing()
    {
        _placing = false;
        if (_ghost != null) DestroyImmediate(_ghost.gameObject);
        Repaint();
    }

    private void Reroll()
    {
        _sizeFactor = Random.Range(1f - sizeVariation, 1f + sizeVariation);
        if (!randomTurn) { _flip = false; return; }
        _angle = Random.Range(0f, 360f);
        _flip = Random.value < 0.5f;
    }

    private void OnSceneGui(SceneView view)
    {
        if (!_placing) return;
        if (ToolManager.activeToolType == typeof(VoxelPaintTool)) { StopPlacing(); return; }

        Event e = Event.current;
        HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));
        if (e.type == EventType.KeyDown) HandleKey(e);
        if (!_placing) return;

        Sprite sprite = SpriteAt(current);
        GameObject prop = PropAt(current);
        bool hit = Raycast(HandleUtility.GUIPointToWorldRay(e.mousePosition), out Vector3 point, out Vector3 normal);
        if (hit && !e.shift && (e.control || e.command)) point = LineUp(point, normal, prop != null);
        UpdateGhost(sprite, prop, hit && !e.shift, point, normal);

        if (e.type == EventType.MouseMove) view.Repaint();
        if (e.type != EventType.MouseDown || e.button != 0 || e.alt || !hit) return;

        if (e.shift) RemoveAt(point);
        else if (prop != null)
        {
            var go = CreateProp(prop, point, normal);
            Undo.RegisterCreatedObjectUndo(go, "Place Prop");
            Undo.SetTransformParent(go.transform, Root(), "Place Prop");
            EditorSceneManager.MarkSceneDirty(go.scene);
        }
        else if (sprite != null)
        {
            var r = Create(sprite, point, normal, _angle, size * _sizeFactor, stretch, _flip);
            Undo.RegisterCreatedObjectUndo(r.gameObject, "Place Dressing");
            Undo.SetTransformParent(r.transform, Root(), "Place Dressing");
            EditorSceneManager.MarkSceneDirty(r.gameObject.scene);
            Reroll();
        }
        e.Use();
    }

    private void HandleKey(Event e)
    {
        int count = Count;
        switch (e.keyCode)
        {
            case KeyCode.Comma: if (count > 0) current = (current + count - 1) % count; break;
            case KeyCode.Period: if (count > 0) current = (current + 1) % count; break;
            case KeyCode.LeftBracket: size = Mathf.Max(0.25f, size / 1.1f); break;
            case KeyCode.RightBracket: size = Mathf.Min(8f, size * 1.1f); break;
            case KeyCode.R: _angle = Mathf.Repeat(_angle + 15f, 360f); break;
            case KeyCode.Escape: StopPlacing(); break;
            default: return;
        }
        e.Use();
        Repaint();
        SceneView.RepaintAll();
    }

    private void UpdateGhost(Sprite sprite, GameObject prop, bool visible, Vector3 point, Vector3 normal)
    {
        if (_ghost == null)
        {
            _ghost = NewRenderer("Dressing Preview");
            _ghost.gameObject.hideFlags = HideFlags.HideAndDontSave;
            _ghost.color = new Color(1f, 1f, 1f, 0.6f);
        }
        _ghost.enabled = visible && sprite != null;
        if (!_ghost.enabled) return;
        if (prop != null)
        {
            var source = PropSprite(prop).transform;
            PropPose(prop, point, normal, out Vector3 position, out Quaternion rotation);
            _ghost.sprite = sprite;
            _ghost.flipX = false;
            _ghost.transform.SetPositionAndRotation(
                position + rotation * prop.transform.InverseTransformPoint(source.position), rotation);
            _ghost.transform.localScale = source.lossyScale;
        }
        else Pose(_ghost, sprite, point, normal, _angle, size * _sizeFactor, stretch, _flip);
    }

    // ---- placing ----

    public static SpriteRenderer Create(Sprite sprite, Vector3 point, Vector3 normal, float angle, float size, float stretch, bool flip)
    {
        var r = NewRenderer(sprite.name);
        Pose(r, sprite, point, normal, angle, size, stretch, flip);
        return r;
    }

    public static GameObject CreateProp(GameObject prefab, Vector3 point, Vector3 normal)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        PropPose(prefab, point, normal, out Vector3 position, out Quaternion rotation);
        go.transform.SetPositionAndRotation(position, rotation);
        return go;
    }

    // Always upright. On a wall it hangs in front, facing out; on a floor it stands facing south,
    // raised by the height saved in the prefab, which pickups use to float.
    private static void PropPose(GameObject prefab, Vector3 point, Vector3 normal, out Vector3 position, out Quaternion rotation)
    {
        bool wall = Mathf.Abs(normal.y) < 0.5f;
        position = wall ? point + normal * WallGap : point + Vector3.up * prefab.transform.position.y;
        rotation = wall ? Quaternion.LookRotation(-normal, Vector3.up) : Quaternion.identity;
    }

    private static Vector3 LineUp(Vector3 p, Vector3 normal, bool evenHeight)
    {
        const float cell = 3f;
        if (Mathf.Abs(normal.x) < 0.5f) p.x = (Mathf.Floor(p.x / cell) + 0.5f) * cell;
        if (Mathf.Abs(normal.z) < 0.5f) p.z = (Mathf.Floor(p.z / cell) + 0.5f) * cell;
        if (evenHeight && Mathf.Abs(normal.y) < 0.5f) p.y = Mathf.Round(p.y * 2f) * 0.5f;
        return p;
    }

    private static SpriteRenderer NewRenderer(string name)
    {
        var r = new GameObject(name).AddComponent<SpriteRenderer>();
        var unlit = AssetDatabase.LoadAssetAtPath<Material>(SpriteMaterialPath);
        if (unlit != null) r.sharedMaterial = unlit;
        r.sortingOrder = SortingOrder;
        return r;
    }

    private static void Pose(SpriteRenderer r, Sprite sprite, Vector3 point, Vector3 normal, float angle, float size, float stretch, bool flip)
    {
        Vector3 up = Mathf.Abs(normal.y) > 0.5f ? Vector3.forward : Vector3.up;
        r.sprite = sprite;
        r.flipX = flip;
        r.transform.SetPositionAndRotation(point + normal * Lift,
            Quaternion.AngleAxis(angle, normal) * Quaternion.LookRotation(-normal, up));
        float scale = size / sprite.bounds.size.x;
        r.transform.localScale = new Vector3(scale, scale * stretch, 1f);
    }

    private static Transform Root()
    {
        var scene = EditorSceneManager.GetActiveScene();
        var root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == RootName);
        if (root == null)
        {
            root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Place Dressing");
        }
        return root.transform;
    }

    private static void RemoveAt(Vector3 point)
    {
        GameObject best = null;
        float bestDistance = float.MaxValue;
        foreach (Transform child in Root())
        {
            var r = PropSprite(child.gameObject);
            if (r == null) continue;
            float d = Vector3.Distance(r.transform.position, point);
            if (d < bestDistance && d < r.bounds.extents.magnitude) { best = child.gameObject; bestDistance = d; }
        }
        if (best != null) Undo.DestroyObjectImmediate(best);
    }

    /// <summary>
    /// Finds the nearest level surface facing the ray. Works on the visible meshes, so the level
    /// doesn't need to be baked. Faces seen from behind are ignored. From above the level you
    /// hit the top of the roof, so place dressing with the Scene camera inside the room.
    /// </summary>
    public static bool Raycast(Ray ray, out Vector3 point, out Vector3 normal)
    {
        float best = float.MaxValue;
        point = normal = Vector3.zero;
        foreach (var level in Object.FindObjectsByType<VoxelLevel>())
        foreach (var filter in level.GetComponentsInChildren<MeshFilter>())
        {
            var mesh = filter.sharedMesh;
            if (mesh == null || !filter.GetComponent<Renderer>().bounds.IntersectRay(ray)) continue;
            Transform t = filter.transform;
            Vector3 o = t.InverseTransformPoint(ray.origin), d = t.InverseTransformVector(ray.direction);
            var verts = mesh.vertices;
            var normals = mesh.normals;
            var tris = mesh.triangles;
            for (int i = 0; i < tris.Length; i += 3)
            {
                Vector3 n = normals[tris[i]];
                float facing = Vector3.Dot(n, d);
                if (facing >= 0f) continue;
                Vector3 a = verts[tris[i]], b = verts[tris[i + 1]], c = verts[tris[i + 2]];
                float s = Vector3.Dot(n, a - o) / facing;
                if (s <= 0f || s >= best || !Inside(o + d * s, a, b, c, n)) continue;
                best = s;
                point = t.TransformPoint(o + d * s);
                normal = t.TransformDirection(n).normalized;
            }
        }
        return best < float.MaxValue;
    }

    // Triangles in the level mesh aren't wound consistently, so accept either direction.
    private static bool Inside(Vector3 p, Vector3 a, Vector3 b, Vector3 c, Vector3 n)
    {
        float x = Vector3.Dot(Vector3.Cross(b - a, p - a), n);
        float y = Vector3.Dot(Vector3.Cross(c - b, p - b), n);
        float z = Vector3.Dot(Vector3.Cross(a - c, p - c), n);
        const float e = -1e-5f;
        return (x >= e && y >= e && z >= e) || (x <= -e && y <= -e && z <= -e);
    }
}
