using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The staff's shot in flight: a crackling ball whose arcs jump about (the frame changes every 1/20 s),
/// in the electricity's three tones, dropping sparks behind it that fall and bounce. Goes on the shot
/// (the Tracer) next to its Projectile. The frames are drawn in code once per color set.
/// </summary>
public class ElectricBolt : MonoBehaviour
{
    [SerializeField] private ElectricColors colors = ElectricColors.Violet;
    [Tooltip("Ball: a bright core with tendrils (the bomb). Cage: a small core with thin crackles and no solid ring, to sit inside something (the staff's head).")]
    [SerializeField] private BoltLook look = BoltLook.Ball;
    [Tooltip("The shot's sprite, which shows the frames.")]
    [SerializeField] private SpriteRenderer sprite;
    [SerializeField] private float framesPerSecond = 20f;
    [Tooltip("The shot's glow, recolored to the dark tone. Optional.")]
    [SerializeField] private GlowSource glow;
    [SerializeField] private float glowRadius = 2f;
    [SerializeField, Range(0f, 1f)] private float glowStrength = 1f;
    [SerializeField] private ElectricSparks sparks;
    [Tooltip("One spark is dropped every this many meters of flight.")]
    [SerializeField] private float sparkSpacing = 0.6f;

    private const int FrameCount = 8;

    public SpriteRenderer Renderer => sprite;
    /// <summary>Multiplies the frame rate, for crackling harder while charging.</summary>
    public float Rate { get; set; } = 1f;
    public enum BoltLook { Ball, Cage, CageFront }
    /// <summary>Set before Start (just after Instantiate) to draw another look.</summary>
    public BoltLook Look { get => look; set => look = value; }
    private const int Pixels = 24;   // across a frame; the sprite is 1 unit wide at scale 1 either way
    private static readonly Dictionary<(ElectricColors, BoltLook), Sprite[]> Frames = new();
    private Sprite[] _frames;
    private int _frame;
    private float _nextFrame, _travelled;
    private Vector3 _last;
    private ElectricSparks _sparks;

    private void Start()
    {
        _frames = FramesFor(colors, look);
        ElectricPalette.Get(colors, out _, out _, out Color dark);
        if (sprite != null) { sprite.color = Color.white; sprite.sprite = _frames[0]; }
        if (glow != null) glow.Configure(dark, glowRadius, glowStrength);
        _sparks = ElectricSparks.For(sparks, colors);
        _last = transform.position;
    }

    private void Update()
    {
        if (sprite != null && Time.time >= _nextFrame)
        {
            _frame = (_frame + Random.Range(1, FrameCount)) % FrameCount;   // never the same frame twice
            sprite.sprite = _frames[_frame];
            _nextFrame = Time.time + 1f / (framesPerSecond * Mathf.Max(Rate, 0.01f));
        }
        if (_sparks == null) return;
        Vector3 now = transform.position;
        Vector3 step = now - _last;
        float length = step.magnitude;
        _travelled += length;
        int drops = 0;
        while (_travelled >= sparkSpacing && drops < 6)
        {
            _travelled -= sparkSpacing;
            Vector3 at = now - step * (_travelled / Mathf.Max(length, 0.001f));
            _sparks.Burst(at, Random.onUnitSphere, 1, 1.2f, 1f, 0.6f);
            drops++;
        }
        _last = now;
    }

    private static Sprite[] FramesFor(ElectricColors colors, BoltLook look)
    {
        if (Frames.TryGetValue((colors, look), out var frames) && frames[0] != null) return frames;
        ElectricPalette.Get(colors, out Color light, out Color mid, out Color dark);
        frames = new Sprite[FrameCount];
        for (int i = 0; i < FrameCount; i++) frames[i] = Frame(light, mid, dark, 11 + i * 7, look);
        Frames[(colors, look)] = frames;
        return frames;
    }

    /// <summary>A crackling ball: light core, middle ring, jagged arcs with the odd branch, dark afterglow.
    /// The cage look is smaller (16 pixels) and hollow: no core, so nothing bright shows through the holes of whatever
    /// it sits behind, just thin crackles from the middle outward, mostly in the middle tone.</summary>
    private static Sprite Frame(Color32 light, Color32 mid, Color32 dark, int seed, BoltLook look)
    {
        bool cage = look != BoltLook.Ball, front = look == BoltLook.CageFront;
        int size = cage ? 16 : Pixels;
        float c = (size - 1) / 2f, core = cage ? 2f : 2.7f, reach = size / 2f - 0.5f;
        int tendrils = front ? 2 : 6;
        float wiggle = cage ? 2f : 2.6f;
        var rnd = new System.Random(seed);
        float U(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
        var px = new Color32[size * size];
        void Put(int x, int y, Color32 col) { if (x >= 0 && x < size && y >= 0 && y < size) px[y * size + x] = col; }
        var after = new List<Vector2Int>();

        float a0 = U(0f, Mathf.PI * 2f);
        for (int k = 0; k < tendrils; k++)
        {
            float a = a0 + k * Mathf.PI * 2f / tendrils + U(-0.35f, 0.35f);
            float dx = Mathf.Cos(a), dy = Mathf.Sin(a), nx = -dy, ny = dx, j = 0f;
            float r = cage ? core : core + 0.6f, end = reach * U(cage ? 0.55f : 0.6f, 1f);
            int side = rnd.Next(2) == 0 ? -1 : 1;
            int branches = 0;
            while (r < end)
            {
                if (rnd.NextDouble() < 0.6) side = -side;
                j = Mathf.Clamp(j + side, -wiggle, wiggle);
                if (branches < (front ? 0 : cage ? 1 : 2) && r > core + 3f && rnd.NextDouble() < 0.2)
                {
                    branches++;
                    int len = rnd.Next(2, 5);
                    for (int s = 1; s <= len; s++)
                        Put(Mathf.RoundToInt(c + dx * (r + s) + nx * (j + side * (s + 1))),
                            Mathf.RoundToInt(c + dy * (r + s) + ny * (j + side * (s + 1))), s == len ? light : s > len / 2 ? dark : mid);
                }
                int x = Mathf.RoundToInt(c + dx * r + nx * j), y = Mathf.RoundToInt(c + dy * r + ny * j);
                // A ball's tendrils start bright near the core.
                Put(x, y, !cage && r < core + 2.5f ? light : mid);
                after.Add(new Vector2Int(x + rnd.Next(-1, 2), y + rnd.Next(-1, 2)));
                r += 1f;
            }
            Put(Mathf.RoundToInt(c + dx * r + nx * j), Mathf.RoundToInt(c + dy * r + ny * j), light);   // bright tip
        }
        if (!front)
        foreach (var p in after)
            if (p.x >= 0 && p.x < size && p.y >= 0 && p.y < size && px[p.y * size + p.x].a == 0 && rnd.NextDouble() < 0.45)
                Put(p.x, p.y, dark);
        for (int x = 0; x < size; x++)
        for (int y = 0; y < size; y++)
        {
            float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
            if (cage) continue;
            if (d < core) Put(x, y, light);
            else if (d < core + 1.3f && rnd.NextDouble() < 0.8) Put(x, y, mid);
        }

        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Electric Bolt", hideFlags = HideFlags.DontSave,
        };
        tex.SetPixels32(px);
        tex.Apply(false, true);
        var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        sprite.hideFlags = HideFlags.DontSave;
        return sprite;
    }
}
