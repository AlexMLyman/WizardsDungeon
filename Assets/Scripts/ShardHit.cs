using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Where an amulet pellet lands (Alex, 2026-12-28: keep bouncing bits on this weapon, in teal, as the idea rather
/// than the old sprite): a twinkle of the amulet's star for a moment, and a few small teal crystal chips that burst
/// off, tumble, fall, bounce off the floor and walls, and blink out. On a wall or floor it leaves a mark (everything
/// else leaves one): a few specks of crystal set into it, flat on it, that cool from pale to deep teal and dither
/// away, now and then one of them twinkling (Alex, 2026-12-28; a crack-star was tried first, and eight of them
/// together made a heavy splotch). Drawn in the slivers' pixel size, square to the
/// camera, so they match the shot. Made in code by ShardShot; one object a hit, its chips children.
/// </summary>
public class ShardHit : MonoBehaviour
{
    private const int Environment = 1 << 3;
    private const float Gravity = 14f, Bounce = 0.45f, Friction = 0.7f;

    private static readonly Color32 Tip = new Color32(236, 255, 246, 255);
    private static readonly Color32 Pale = new Color32(190, 236, 222, 255);
    private static readonly Color32 Mid = new Color32(140, 198, 186, 255);
    private static readonly Color32 Teal = new Color32(34, 168, 150, 255);
    private static readonly Color32 Deep = new Color32(22, 110, 100, 255);
    private static Sprite[] _chips;
    private static Sprite[][] _marks;   // a few shapes, each cooling through its stages
    private static float _builtFor;

    private class Chip
    {
        public SpriteRenderer r;
        public Vector3 pos, vel;
        public float roll, spin, life, age;
        public bool resting;
    }

    private readonly List<Chip> _list = new List<Chip>();
    private SpriteRenderer _star;
    private Sprite[] _stars;
    private Camera _cam;
    private float _age;
    private SpriteRenderer _mark;
    private Sprite[] _markFrames;
    private float _markLife;
    private float _twinkleAt = -1f;   // when, in its life, one speck twinkles; below 0 for none
    private Vector3 _twinkleSpot;
    private SpriteRenderer _twinkle;
    // How far through its life the mark moves to each next stage: pale, teal, deep, then dithered twice.
    private static readonly float[] MarkStages = { 0.08f, 0.35f, 0.65f, 0.82f };

    /// <summary>Bursts at a hit. Normal is the surface's (zero on an enemy or in the air); dir the shot's flight.</summary>
    public static void Spawn(Vector3 at, Vector3 dir, Vector3 normal, Material material, int layer, int sortingLayer,
                             float pixelsPerMeter, Sprite[] stars, int count, float markLife)
    {
        if (_chips == null || _builtFor != pixelsPerMeter) Build(pixelsPerMeter);
        var go = new GameObject("ShardHit");
        go.layer = layer;
        var hit = go.AddComponent<ShardHit>();
        hit._cam = Camera.main;
        hit._stars = stars;
        bool onSurface = normal != Vector3.zero;
        Vector3 back = onSurface ? normal : -dir.normalized;
        Vector3 start = at + back * 0.08f;
        // Off a surface the chips glance off it (the shot's flight, mirrored); off an enemy they fly back at you.
        Vector3 away = onSurface ? Vector3.Reflect(dir.normalized, normal) : -dir.normalized;
        away = (away + back).normalized;
        for (int i = 0; i < count; i++)
        {
            var c = new Chip();
            var cg = new GameObject("Chip");
            cg.layer = layer;
            cg.transform.SetParent(go.transform, false);
            c.r = cg.AddComponent<SpriteRenderer>();
            c.r.sharedMaterial = material;
            c.r.sortingLayerID = sortingLayer;
            c.r.sprite = _chips[Random.Range(0, _chips.Length)];
            c.pos = start;
            Vector3 v = (away + Random.insideUnitSphere * 0.9f).normalized;
            v.y = Mathf.Abs(v.y) * 0.8f + 0.3f;   // kick up a little, so they arc and fall rather than skid
            c.vel = v.normalized * Random.Range(2.5f, 5f);
            c.roll = Random.Range(0f, 360f);
            c.spin = Random.Range(500f, 1100f) * (Random.value < 0.5f ? -1f : 1f);
            c.life = Random.Range(0.8f, 1.3f);
            hit._list.Add(c);
        }
        if (onSurface && markLife > 0f)
        {
            var mg = new GameObject("Mark");
            mg.layer = layer;
            mg.transform.SetParent(go.transform, false);
            // Flat on the surface, just off it, so it doesn't flicker into it.
            mg.transform.position = at + normal * 0.015f;
            Vector3 up = Vector3.ProjectOnPlane(Vector3.up, normal);
            if (up.sqrMagnitude < 0.01f) up = Vector3.ProjectOnPlane(dir, normal);
            if (up.sqrMagnitude < 0.01f) up = Vector3.forward;
            mg.transform.rotation = Quaternion.LookRotation(-normal, up) * Quaternion.Euler(0f, 0f, Random.Range(0, 4) * 90f);
            hit._mark = mg.AddComponent<SpriteRenderer>();
            hit._mark.sharedMaterial = material;
            hit._mark.sortingLayerID = sortingLayer;
            hit._markFrames = _marks[Random.Range(0, _marks.Length)];
            hit._mark.sprite = hit._markFrames[0];
            hit._markLife = markLife;
            // About one hit in three: one speck twinkles once while it fades.
            if (stars != null && Random.value < 0.35f)
            {
                hit._twinkleAt = Random.Range(0.15f, 0.6f) * markLife;
                hit._twinkleSpot = mg.transform.position + normal * 0.03f + mg.transform.right * Random.Range(-0.08f, 0.08f) + mg.transform.up * Random.Range(-0.08f, 0.08f);
            }
        }
        if (stars != null && stars.Length > 0)
        {
            var sg = new GameObject("Star");
            sg.layer = layer;
            sg.transform.SetParent(go.transform, false);
            sg.transform.position = start;
            hit._star = sg.AddComponent<SpriteRenderer>();
            hit._star.sharedMaterial = material;
            hit._star.sortingLayerID = sortingLayer;
            hit._star.sortingOrder = 1;
            hit._star.sprite = stars[stars.Length - 1];
        }
        hit.LateUpdate();
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        _age += dt;
        if (_cam == null) _cam = Camera.main;
        Transform cam = _cam != null ? _cam.transform : null;

        // The star: open at once, then closes over a tenth of a second.
        if (_star != null)
        {
            int frame = _stars.Length - 1 - (int)(_age / 0.035f);
            if (frame < 0) { Destroy(_star.gameObject); _star = null; }
            else
            {
                _star.sprite = _stars[frame];
                if (cam != null) _star.transform.rotation = Quaternion.LookRotation(_star.transform.position - cam.position, cam.up);
            }
        }

        if (_mark != null)
        {
            float k = _age / _markLife;
            if (k >= 1f) { Destroy(_mark.gameObject); _mark = null; }
            else
            {
                int stage = 0;
                while (stage < MarkStages.Length && k >= MarkStages[stage]) stage++;
                _mark.sprite = _markFrames[stage];
            }
        }

        // The twinkle: opens and closes once, over a quarter second.
        if (_twinkleAt >= 0f && _age >= _twinkleAt)
        {
            float t = (_age - _twinkleAt) / 0.25f;
            if (t >= 1f) { if (_twinkle != null) Destroy(_twinkle.gameObject); _twinkle = null; _twinkleAt = -1f; }
            else
            {
                if (_twinkle == null)
                {
                    var tg = new GameObject("Twinkle");
                    tg.layer = gameObject.layer;
                    tg.transform.SetParent(transform, false);
                    tg.transform.position = _twinkleSpot;
                    _twinkle = tg.AddComponent<SpriteRenderer>();
                    _twinkle.sharedMaterial = _mark != null ? _mark.sharedMaterial : null;
                    _twinkle.sortingOrder = 1;
                }
                float open = t < 0.4f ? t / 0.4f : 1f - (t - 0.4f) / 0.6f;
                _twinkle.sprite = _stars[Mathf.Clamp(Mathf.FloorToInt(open * _stars.Length), 0, _stars.Length - 1)];
                if (cam != null) _twinkle.transform.rotation = Quaternion.LookRotation(_twinkle.transform.position - cam.position, cam.up);
            }
        }

        bool any = false;
        foreach (var c in _list)
        {
            if (c.r == null) continue;
            c.age += dt;
            if (c.age >= c.life) { Destroy(c.r.gameObject); c.r = null; continue; }
            any = true;
            if (!c.resting && dt > 0f)
            {
                c.vel.y -= Gravity * dt;
                Vector3 step = c.vel * dt;
                // Props like braziers aren't solid to them: they fall through, and so don't sit on an invisible box.
                if (Physics.Raycast(c.pos, step, out RaycastHit h, step.magnitude + 0.03f, Environment, QueryTriggerInteraction.Ignore)
                    && SurfaceMarks.Allowed(h.collider))
                {
                    // Bounce: mirror off the surface, lose some, and slide less along it.
                    Vector3 n = h.normal;
                    Vector3 into = Vector3.Project(c.vel, n), along = c.vel - into;
                    c.vel = -into * Bounce + along * Friction;
                    c.pos = h.point + n * 0.03f;
                    c.spin *= 0.6f;
                    if (n.y > 0.7f && c.vel.magnitude < 0.6f) { c.resting = true; c.vel = Vector3.zero; }
                }
                else c.pos += step;
                c.roll += c.spin * dt;
            }
            c.r.transform.position = c.pos;
            if (cam != null)
                c.r.transform.rotation = Quaternion.LookRotation(c.pos - cam.position, cam.up) * Quaternion.Euler(0f, 0f, c.roll);
            // Blinks out over its last fifth.
            float left = (c.life - c.age) / c.life;
            c.r.enabled = left > 0.2f || ((int)(c.age * 30f) & 1) == 0;
        }
        if (!any && _star == null && _mark == null && _twinkle == null && _twinkleAt < 0f) Destroy(gameObject);
    }

    // Small chips of the crystal, a few pixels each, in its colors.
    private static void Build(float ppm)
    {
        _builtFor = ppm;
        string[][] shapes =
        {
            new[] { "TP", "MT" },
            new[] { ".P", "TM", "D." },
            new[] { "PT", ".D" },
            new[] { "TPM" },
            new[] { "P.", "MT", ".D" },
            new[] { "M" , "T" },
        };
        _chips = new Sprite[shapes.Length];
        for (int i = 0; i < shapes.Length; i++)
        {
            string[] rows = shapes[i];
            int h = rows.Length, w = rows[0].Length;
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    char ch = rows[h - 1 - y][x];
                    px[y * w + x] = ch == 'P' ? Pale : ch == 'M' ? Mid : ch == 'T' ? Teal : ch == 'D' ? Deep : ch == 'W' ? Tip : new Color32(0, 0, 0, 0);
                }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px); tex.Apply();
            _chips[i] = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), ppm);
        }

        // The marks: a few specks of crystal, one to two pixels each, scattered close together, in a few layouts.
        const int M = 9, C = 4;
        var rng = new System.Random(7);
        _marks = new Sprite[5][];
        for (int v = 0; v < _marks.Length; v++)
        {
            var shape = new int[M * M];   // 0 empty, 1 speck, 2 bright face of a speck
            int specks = 3 + rng.Next(3);
            for (int n = 0; n < specks; n++)
            {
                int x = C + rng.Next(-3, 4), y = C + rng.Next(-3, 4);
                shape[y * M + x] = 2;
                // Some are two pixels: a darker side beside the bright face.
                if (rng.Next(2) == 0)
                {
                    int dx = rng.Next(2) == 0 ? 1 : 0, dy = 1 - dx;
                    if (x + dx < M && y - dy >= 0 && shape[(y - dy) * M + x + dx] == 0) shape[(y - dy) * M + x + dx] = 1;
                }
            }
            Color32[][] stages =
            {
                new[] { Pale, Tip }, new[] { Teal, Pale }, new[] { Deep, Teal }, new[] { Deep, Teal }, new[] { Deep, Deep },
            };
            _marks[v] = new Sprite[stages.Length];
            for (int s = 0; s < stages.Length; s++)
            {
                var px = new Color32[M * M];
                for (int y = 0; y < M; y++)
                    for (int x = 0; x < M; x++)
                    {
                        int k = shape[y * M + x];
                        if (k == 0) continue;
                        // Dithered away: the darker sides go first, then every other speck.
                        if (s == 3 && k == 1) continue;
                        if (s == 4 && (k == 1 || ((x + y) & 1) == 1)) continue;
                        px[y * M + x] = stages[s][k == 2 ? 1 : 0];
                    }
                var tex = new Texture2D(M, M, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                tex.SetPixels32(px); tex.Apply();
                _marks[v][s] = Sprite.Create(tex, new Rect(0, 0, M, M), new Vector2(0.5f, 0.5f), ppm);
            }
        }
    }
}
