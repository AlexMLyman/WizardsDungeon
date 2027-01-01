using UnityEngine;

/// <summary>
/// The amulet's pellet (Alex, 2026-12-28: slivers and sparkles mixed): a small teal crystal sliver that points the
/// way it flies, and now and then one that carries a twinkling star, like the sparkles on the amulet itself. Drawn in
/// pixels, in 16 directions rather than rotated, so its pixels stay square. Every shot has a teal halo (Alex: too
/// small to see without), the star-carriers a bigger one. Where it lands, its light stays a moment
/// and fades rather than vanishing with it, and it bursts into bouncing teal chips (ShardHit). The shot's
/// Projectile has no hit effect of its own.
/// Goes on the shot, next to Projectile. Writes its sprite child's rotation; that child's Billboard
/// is switched off, so only one script turns it.
/// </summary>
public class ShardShot : MonoBehaviour
{
    [Tooltip("The shot's sprite child; its sprite is replaced with the sliver.")]
    [SerializeField] private SpriteRenderer sprite;
    [Tooltip("The shot's halo; bigger on the shots carrying a star.")]
    [SerializeField] private GameObject halo;
    [Tooltip("Pixels a meter: fewer is bigger. 40 was too small to see (Alex, 2026-12-28).")]
    [SerializeField] private float pixelsPerMeter = 13f;
    [SerializeField] private float starHaloScale = 1.4f;
    [Tooltip("How many of the shots carry a star.")]
    [SerializeField, Range(0f, 1f)] private float starChance = 0.35f;
    [SerializeField] private float starFramesPerSecond = 14f;
    [Tooltip("The small teal light it leaves where it lands, fading over Light After seconds. Eight a blast, so small; ones on the same spot replace each other.")]
    [SerializeField] private float lightAfter = 0.3f;
    [SerializeField] private Color lightColor = new Color32(40, 200, 170, 255);
    [SerializeField] private float lightReach = 2f;
    [SerializeField, Range(0f, 1f)] private float lightStrength = 0.5f;
    [Tooltip("Teal chips that burst off where it lands and bounce. Eight pellets a blast, so a few each.")]
    [SerializeField, Min(0)] private int chips = 3;
    [Tooltip("How long the mark it leaves on a wall or floor lasts, in seconds; its light fades with it.")]
    [SerializeField] private float markLife = 2f;

    private static readonly Color32 Tip = new Color32(236, 255, 246, 255);
    private static readonly Color32 Pale = new Color32(190, 236, 222, 255);
    private static readonly Color32 Mid = new Color32(140, 198, 186, 255);
    private static readonly Color32 Teal = new Color32(34, 168, 150, 255);
    private static readonly Color32 StarArm = new Color32(150, 230, 210, 255);
    private static readonly Color32 StarTip = new Color32(92, 199, 180, 255);

    private const int Directions = 16, Size = 11;
    private static Sprite[] _slivers;
    private static Sprite[] _stars;
    private static float _builtFor;

    private Projectile _projectile;
    private Camera _cam;
    private Vector3 _from, _last;
    private SpriteRenderer _star;
    private float _age, _starPhase;
    private bool _hasStar;
    private Vector3 _haloScale;

    private void Awake()
    {
        _projectile = GetComponent<Projectile>();
        if (_projectile != null) _projectile.Arrived += OnArrived;
        if (_slivers == null || _builtFor != pixelsPerMeter) Build(pixelsPerMeter);
        if (sprite != null)
        {
            var bb = sprite.GetComponent<Billboard>();
            if (bb != null) bb.enabled = false;
            sprite.sprite = _slivers[0];
            sprite.transform.localScale = Vector3.one;
        }
        _hasStar = Random.value < starChance;
        if (halo != null && _hasStar) halo.transform.localScale *= starHaloScale;
        if (halo != null) { _haloScale = halo.transform.localScale; halo.transform.localScale = Vector3.zero; }
        if (_hasStar && sprite != null)
        {
            var go = new GameObject("Star");
            go.layer = sprite.gameObject.layer;
            go.transform.SetParent(sprite.transform, false);
            _star = go.AddComponent<SpriteRenderer>();
            _star.sharedMaterial = sprite.sharedMaterial;
            _star.sortingLayerID = sprite.sortingLayerID;
            _star.sortingOrder = sprite.sortingOrder + 1;
            _star.sprite = _stars[0];
            _starPhase = Random.value * 4f;
        }
        _cam = Camera.main;
        _from = _last = transform.position;
    }

    private void OnDestroy() { if (_projectile != null) _projectile.Arrived -= OnArrived; }

    private void LateUpdate()
    {
        if (sprite == null) return;
        if (_cam == null) _cam = Camera.main;
        if (_cam == null) return;
        Vector3 at = transform.position;
        Vector3 move = at - _last;
        if (move.sqrMagnitude < 1e-8f) move = at - _from;
        _last = at;

        // The halo grows in over its first meter and a half: right by the camera, eight of them made one big blob.
        if (halo != null) halo.transform.localScale = _haloScale * Mathf.Clamp01(Vector3.Distance(at, _from) / 1.5f);

        // Face the camera squarely (no roll), and pick the drawing whose point matches the flight on screen.
        Transform cam = _cam.transform;
        sprite.transform.rotation = Quaternion.LookRotation(sprite.transform.position - cam.position, cam.up);
        if (move.sqrMagnitude > 1e-8f)
        {
            Vector3 local = Quaternion.Inverse(sprite.transform.rotation) * move;
            // The sprite faces away from the camera, so its x runs to screen right as seen.
            float angle = Mathf.Atan2(local.y, local.x) * Mathf.Rad2Deg;
            int i = Mathf.RoundToInt(angle / (360f / Directions));
            sprite.sprite = _slivers[((i % Directions) + Directions) % Directions];
        }

        if (_star != null)
        {
            _age += Time.deltaTime;
            // Twinkles: opens to the long star and back, over and over.
            int[] cycle = { 0, 1, 2, 3, 2, 1 };
            _star.sprite = _stars[cycle[(int)((_age * starFramesPerSecond + _starPhase * cycle.Length)) % cycle.Length]];
        }
    }

    // Its light stays where it landed, fading, instead of going out with it.
    private void OnArrived(Vector3 start, Vector3 end)
    {
        Vector3 dir = end - start;
        Vector3 normal = Vector3.zero;
        if (dir.sqrMagnitude > 1e-6f && Physics.Raycast(end - dir.normalized * 0.3f, dir.normalized, out RaycastHit h, 0.6f, 1 << 3, QueryTriggerInteraction.Ignore)
            && SurfaceMarks.Allowed(h.collider))
            normal = h.normal;   // landed on the level, not an enemy
        if (chips > 0 && sprite != null)
            ShardHit.Spawn(end, dir, normal, sprite.sharedMaterial, sprite.gameObject.layer, sprite.sortingLayerID, pixelsPerMeter, _stars, chips, markLife);

        if (lightReach <= 0f) return;
        var go = new GameObject("ShardLight");
        go.transform.position = end - (end - start).normalized * 0.2f;
        var glow = go.AddComponent<GlowSource>();
        glow.Configure(lightColor, lightReach, lightStrength);
        // On a wall its light fades with the mark; on an enemy or in the air it goes quickly.
        float fade = normal != Vector3.zero && markLife > 0f ? markLife : lightAfter;
        glow.FadeOver(fade, 2f);
        Destroy(go, fade + 0.1f);
    }

    // ---- The drawings, made once ----

    private static void Build(float ppm)
    {
        _builtFor = ppm;
        _slivers = new Sprite[Directions];
        for (int d = 0; d < Directions; d++)
        {
            float a = d * Mathf.PI * 2f / Directions;
            Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            var px = new Color32[Size * Size];
            Vector2 c = new Vector2(Size / 2f, Size / 2f);
            // Tail to point: teal, pale teal, pale, white tip; a second strand beside the middle makes it a sliver
            // rather than a line.
            Plot(px, c + dir * -3.5f, Teal);
            Plot(px, c + dir * -2.5f, Teal);
            Plot(px, c + dir * -1.5f, Mid);
            Plot(px, c + dir * -0.5f, Mid);
            Plot(px, c + dir * 0.5f, Pale);
            Plot(px, c + dir * 1.5f, Pale);
            Plot(px, c + dir * 2.5f, Tip);
            Vector2 side = new Vector2(-dir.y, dir.x);
            Plot(px, c + dir * -0.5f + side * 0.9f, Teal, false);
            Plot(px, c + dir * 0.5f + side * 0.9f, Mid, false);
            _slivers[d] = Make(px, Size, ppm);
        }

        // The star, as on the amulet: a dot, a small star, a star, a long star with glints, tips fading teal.
        const int S = 9, M = 4;
        int[][] arms = { new int[0], new[] { 1 }, new[] { 1, 2 }, new[] { 1, 2, 3 } };
        _stars = new Sprite[4];
        for (int i = 0; i < 4; i++)
        {
            var f = new Color32[S * S];
            f[M * S + M] = i == 0 ? StarArm : Tip;
            int len = arms[i].Length;
            foreach (int k in arms[i])
            {
                Color32 col = k == len ? (len > 1 ? StarTip : StarArm) : k == 1 ? Tip : StarArm;
                f[M * S + M + k] = f[M * S + M - k] = f[(M + k) * S + M] = f[(M - k) * S + M] = col;
            }
            if (i == 3) f[(M + 1) * S + M + 1] = f[(M - 1) * S + M - 1] = f[(M + 1) * S + M - 1] = f[(M - 1) * S + M + 1] = StarTip;
            _stars[i] = Make(f, S, ppm);
        }
    }

    private static void Plot(Color32[] px, Vector2 at, Color32 c, bool over = true)
    {
        int x = Mathf.FloorToInt(at.x), y = Mathf.FloorToInt(at.y);
        if (x < 0 || y < 0 || x >= Size || y >= Size) return;
        if (!over && px[y * Size + x].a > 0) return;
        px[y * Size + x] = c;
    }

    private static Sprite Make(Color32[] px, int size, float ppm)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels32(px); tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), ppm);
    }
}
