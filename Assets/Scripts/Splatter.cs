using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The mess a killed enemy makes: a gout (a short drawn animation that always faces the camera), and ropes of
/// stuffing that fly off in an arc and leave a mark on whatever wall or floor they land on.
/// </summary>
public class Splatter : MonoBehaviour
{
    // The gout sheet: a row for each animation, two small ones and then two big ones. It has three grays, swapped for
    // the stuffing's light and dark colors and one halfway between, and the same
    // pixel size as WallSplat, so a gout is never turned or resized, or it would look finer than everything else.
    private const int Frames = 8, Rows = 4, Cell = 48;
    private const float GoutPixel = 3f / 32f;
    private const float GoutTime = 0.4f;
    private const float TooClose = 3.5f;   // a big one would cover the view
    private static readonly Dictionary<(Texture2D, Color, Color), Sprite[]> Sheets = new Dictionary<(Texture2D, Color, Color), Sprite[]>();

    private const int Links = 4;           // squares in each rope
    private const float LinkGap = 0.02f;   // seconds between them
    private const float Gravity = 20f, LongestFlight = 2.5f;

    private struct Rope
    {
        public Vector3 from, velocity;
        public float size, mark, landedAt; // landedAt is below 0 while it's flying
        public bool dark;
    }

    private SpriteRenderer _gout;
    private int _row;
    private Rope[] _ropes;
    private Sprite[] _frames;
    private Stuffing _stuffing;
    private Material _material;
    private LayerMask _level;
    private Transform _camera;
    private Mesh _mesh;
    private Vector3[] _corners;
    private float _age;

    /// <param name="hardness">0 for the weakest hits, 1 for the hardest.</param>
    public static void Kill(Vector3 middle, Vector3 launch, float hardness, Stuffing stuffing, Material material, LayerMask level)
    {
        Splatter s = Create(middle, stuffing, material, level);
        float mess = stuffing.mess, reach = Mathf.Lerp(0.5f, 1f, mess); // less of it also stays closer
        s.AddGout(middle, hardness * Mathf.Min(mess * 1.5f, 1f));

        s._ropes = new Rope[Mathf.RoundToInt(Mathf.Lerp(18f, 34f, hardness) * mess)];
        Vector3 along = launch.sqrMagnitude > 0.01f ? launch.normalized : Vector3.up;
        for (int i = 0; i < s._ropes.Length; i++)
        {
            Vector3 velocity;
            if (i % 5 < 2) // sprayed out of its back, onto whatever is behind it
                velocity = (along + Random.insideUnitSphere * 0.55f).normalized * Random.Range(11f, Mathf.Lerp(17f, 26f, hardness)) + Vector3.up * 2f;
            else
            {
                Vector2 flat = Random.insideUnitCircle.normalized * Random.Range(1.5f, Mathf.Lerp(6f, 9f, hardness) * reach);
                velocity = new Vector3(flat.x, Random.Range(2f, 9f * Mathf.Lerp(0.7f, 1f, mess)), flat.y) + along * 2f;
            }
            bool big = Random.value < 0.25f;
            s._ropes[i] = new Rope
            {
                from = middle + Random.insideUnitSphere * 0.25f, velocity = velocity, landedAt = -1f, dark = Random.value < 0.4f,
                size = GoutPixel * (big ? 2f : 1f),
                mark = big ? Random.Range(0.5f, 0.8f) : Random.Range(0.2f, 0.45f)
            };
        }

        if (Physics.Raycast(middle, Vector3.down, out RaycastHit floor, 3f, level, QueryTriggerInteraction.Ignore))
            s.Mark(floor, Mathf.Lerp(0.8f, 1.2f, hardness) * Mathf.Lerp(0.75f, 1f, mess));

        stuffing.Throw(middle, launch + Vector3.up * launch.magnitude * 0.3f, Mathf.RoundToInt(Mathf.Lerp(16f, 30f, hardness) * mess));
        stuffing.Throw(middle, Vector3.up, Mathf.RoundToInt(Mathf.Lerp(6f, 12f, hardness) * mess));
    }

    private static Splatter Create(Vector3 point, Stuffing stuffing, Material material, LayerMask level)
    {
        var s = new GameObject("Splatter").AddComponent<Splatter>();
        s._stuffing = stuffing;
        s._material = material;
        s._level = level;
        s._camera = Camera.main.transform;
        s._frames = GetFrames(stuffing);
        return s;
    }

    private void Start()
    {
        int squares = _ropes.Length * Links;
        _corners = new Vector3[squares * 4];
        var colors = new Color[squares * 4];
        var triangles = new int[squares * 6];
        for (int i = 0; i < squares; i++)
        {
            Color color = _ropes[i / Links].dark ? _stuffing.dark : _stuffing.color;
            for (int c = 0; c < 4; c++) colors[i * 4 + c] = color.linear; // sprites do this themselves, meshes don't
            int t = i * 6, v = i * 4;
            triangles[t] = v; triangles[t + 1] = v + 1; triangles[t + 2] = v + 2;
            triangles[t + 3] = v; triangles[t + 4] = v + 2; triangles[t + 5] = v + 3;
        }
        _mesh = new Mesh { vertices = _corners, colors = colors, triangles = triangles };
        _mesh.MarkDynamic();
        gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
        gameObject.AddComponent<MeshRenderer>().sharedMaterial = _stuffing.burst.GetComponent<ParticleSystemRenderer>().sharedMaterial;
        DrawRopes();
    }

    private void OnDestroy() => Destroy(_mesh);

    private void LateUpdate()
    {
        float before = _age;
        _age += Time.deltaTime;
        bool busy = PlayGout();
        for (int i = 0; i < _ropes.Length; i++)
        {
            if (_ropes[i].landedAt < 0f) Fly(ref _ropes[i], before);
            busy |= _ropes[i].landedAt < 0f || _age - _ropes[i].landedAt < Links * LinkGap;
        }
        if (busy) DrawRopes();
        else Destroy(gameObject);
    }

    private void Fly(ref Rope rope, float before)
    {
        if (_age > LongestFlight) { rope.landedAt = _age; return; }
        if (!Physics.Linecast(At(rope, before), At(rope, _age), out RaycastHit hit, _level, QueryTriggerInteraction.Ignore)) return;
        rope.landedAt = _age;
        Mark(hit, rope.mark);
    }

    private static Vector3 At(in Rope rope, float age) => rope.from + rope.velocity * age + Vector3.down * (0.5f * Gravity * age * age);

    private void Mark(RaycastHit hit, float size)
    {
        if (hit.collider.GetComponent<Lava>() != null || hit.collider.GetComponentInParent<Breakable>() != null || hit.collider.GetComponentInParent<Door>() != null) return;
        WallSplat.Spawn(hit.point, hit.normal, size, _stuffing, _material);
    }

    private void DrawRopes()
    {
        Vector3 right = _camera.right * 0.5f, up = _camera.up * 0.5f;
        var bounds = new Bounds(_ropes[0].from, Vector3.zero);
        int v = 0;
        foreach (Rope rope in _ropes)
            for (int i = 0; i < Links; i++)
            {
                float age = _age - i * LinkGap;
                bool gone = age < 0f || (rope.landedAt >= 0f && age > rope.landedAt);
                Vector3 at = At(rope, Mathf.Max(age, 0f));
                float size = gone ? 0f : i < 2 ? rope.size : GoutPixel;
                _corners[v++] = at - right * size - up * size;
                _corners[v++] = at - right * size + up * size;
                _corners[v++] = at + right * size + up * size;
                _corners[v++] = at + right * size - up * size;
                bounds.Encapsulate(at);
            }
        _mesh.vertices = _corners;
        bounds.Expand(0.5f);
        _mesh.bounds = bounds;
    }

    private void AddGout(Vector3 at, float hardness)
    {
        Vector3 toCamera = _camera.position - at;
        bool big = Random.value < Mathf.Lerp(0.15f, 0.9f, hardness) && toCamera.magnitude > TooClose;
        _row = Random.Range(0, 2) + (big ? 2 : 0);
        _gout = new GameObject("Gout").AddComponent<SpriteRenderer>();
        _gout.transform.SetParent(transform);
        _gout.transform.position = at + toCamera.normalized * 0.4f;
        _gout.sharedMaterial = _material;
        _gout.flipX = Random.value < 0.5f;
        PlayGout();
    }

    private bool PlayGout()
    {
        int frame = (int)(_age / GoutTime * Frames);
        _gout.enabled = frame < Frames;
        if (!_gout.enabled) return false;
        _gout.sprite = _frames[_row * Frames + frame];
        _gout.transform.rotation = _camera.rotation;
        return true;
    }

    private static Sprite[] GetFrames(Stuffing stuffing)
    {
        var key = (stuffing.gouts, stuffing.color, stuffing.dark);
        if (Sheets.TryGetValue(key, out Sprite[] frames) && frames[0] != null) return frames;

        Color32 light = stuffing.color, middle = Color.Lerp(stuffing.dark, stuffing.color, 0.5f), dark = stuffing.dark;
        Color32[] pixels = stuffing.gouts.GetPixels32();
        for (int i = 0; i < pixels.Length; i++)
            if (pixels[i].a > 0) pixels[i] = pixels[i].r > 223 ? light : pixels[i].r > 160 ? middle : dark;
        var sheet = new Texture2D(stuffing.gouts.width, stuffing.gouts.height, TextureFormat.RGBA32, false)
            { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
        sheet.SetPixels32(pixels);
        sheet.Apply(false, true);

        frames = new Sprite[Rows * Frames];
        for (int i = 0; i < frames.Length; i++)
            frames[i] = Sprite.Create(sheet, new Rect(i % Frames * Cell, (Rows - 1 - i / Frames) * Cell, Cell, Cell), new Vector2(0.5f, 0.5f), 1f / GoutPixel, 0, SpriteMeshType.FullRect);
        return Sheets[key] = frames;
    }
}
