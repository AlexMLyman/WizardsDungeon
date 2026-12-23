using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Draws electric arcs as world pixels: square dots the size of the world's dither dot, snapped to a 3D grid
/// of that size and turned to face the camera, so arcs look made of the same pixels as the tiles and the
/// bomb's field. Everything goes into one mesh, rebuilt each frame from what ElectricArc adds.
/// </summary>
public class ArcPixels : MonoBehaviour
{
    public const float Dot = 0.09375f;   // DITHER_DOT in Dither.hlsl: half a pixel of the 3 m, 16 pixel tiles
    private const int MaxDots = 12000;
    private const float NearCut = 1f;   // meters from the camera

    private struct Px { public Vector3 at; public Color32 color; public float size; }

    private static ArcPixels _instance;
    private static readonly List<Px> Back = new(), Front = new();

    private Mesh _mesh;
    private readonly List<Vector3> _verts = new();
    private readonly List<Color32> _colors = new();
    private readonly List<int> _tris = new();

    /// <summary>Snaps a point to the centre of its grid cell.</summary>
    public static Vector3Int Cell(Vector3 p) => new(Mathf.FloorToInt(p.x / Dot), Mathf.FloorToInt(p.y / Dot), Mathf.FloorToInt(p.z / Dot));
    public static Vector3 Centre(Vector3Int c) => new((c.x + 0.5f) * Dot, (c.y + 0.5f) * Dot, (c.z + 0.5f) * Dot);

    /// <param name="back">Drawn behind the front dots (the glow).</param>
    public static void Add(Vector3 at, Color color, float size, bool back, Material material)
    {
        if (_instance == null) Create(material);
        var list = back ? Back : Front;
        if (Back.Count + Front.Count >= MaxDots) return;
        // Mesh colors aren't converted for the color space the way a LineRenderer's are.
        if (QualitySettings.activeColorSpace == ColorSpace.Linear) color = color.linear;
        list.Add(new Px { at = at, color = color, size = size });
    }

    private static void Create(Material material)
    {
        var go = new GameObject("Arc Pixels");
        _instance = go.AddComponent<ArcPixels>();
        _instance._mesh = new Mesh { name = "Arc Pixels", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        _instance._mesh.MarkDynamic();
        go.AddComponent<MeshFilter>().sharedMesh = _instance._mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    private void LateUpdate()
    {
        _verts.Clear(); _colors.Clear(); _tris.Clear();
        var cam = Camera.main;
        if (cam != null && Back.Count + Front.Count > 0)
        {
            Transform t = cam.transform;
            Vector3 right = t.right * 0.5f, up = t.up * 0.5f, away = t.forward * (Dot * 0.6f), eye = t.position;
            // Dots right in front of the camera would fill the screen with blocks: leave them out.
            const float near = NearCut * NearCut;
            foreach (var p in Back) if ((p.at - eye).sqrMagnitude > near) Quad(p.at + away, p.color, p.size, right, up);
            foreach (var p in Front) if ((p.at - eye).sqrMagnitude > near) Quad(p.at, p.color, p.size, right, up);
        }
        Back.Clear(); Front.Clear();
        _mesh.Clear();
        if (_verts.Count == 0) return;
        _mesh.SetVertices(_verts);
        _mesh.SetColors(_colors);
        _mesh.SetTriangles(_tris, 0, false);
        _mesh.bounds = new Bounds(cam.transform.position, Vector3.one * 2000f);
    }

    private void Quad(Vector3 at, Color32 color, float size, Vector3 right, Vector3 up)
    {
        int i = _verts.Count;
        Vector3 r = right * size, u = up * size;
        _verts.Add(at - r - u); _verts.Add(at - r + u); _verts.Add(at + r + u); _verts.Add(at + r - u);
        for (int k = 0; k < 4; k++) _colors.Add(color);
        _tris.Add(i); _tris.Add(i + 1); _tris.Add(i + 2);
        _tris.Add(i); _tris.Add(i + 2); _tris.Add(i + 3);
    }
}
