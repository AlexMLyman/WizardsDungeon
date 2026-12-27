using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The starting staff's special (Alex, 2026-12-26): the Heavy action (Q, middle mouse, left bumper) spends a full
/// mana bar. Four beats, timed in real seconds while the game itself is slowed right down:
///   1. Gather: the level goes dark (dithered, not red: CrimsonDark.hlsl), the staff rises and its halo swells,
///      and motes stream in from all over the room into the gem.
///   2. Mark: every enemy in view gets three scarlet motes circling it, the staff's own three handed out.
///   3. Run: one blob shoots out and goes through every marked enemy in turn with sharp turns, the one you aimed
///      at first, leaving a scarlet trail. Each takes its hit and shatters as it's reached.
///   4. Release: the whole trail flashes white and breaks into motes, time snaps back with a big shake, and the
///      dark lifts.
/// Goes on the staff, next to its Weapon (and StaffLife, if there is one). Only works while the staff is in hand.
/// </summary>
public class CrimsonBloom : MonoBehaviour
{
    [SerializeField] private float cost = 100f;
    [Tooltip("Test switch: the special costs no mana.")]
    [SerializeField] private bool freeSpecial;

    [Header("Look")]
    [Tooltip("The staff's normal shot (Tracer). Its Projectile is taken off; this moves the blob itself.")]
    [SerializeField] private GameObject blobPrefab;
    [Tooltip("The staff's normal hit (StaffOrbHit).")]
    [SerializeField] private GameObject hitPrefab;
    [Tooltip("How much bigger the ball is than a normal shot.")]
    [SerializeField] private float ballScale = 2.4f;
    [Tooltip("Where the staff is moved while it gathers: just lifted, as if raised in the right hand.")]
    // Worked out from the art (2026-12-26): staff.png's shaft is a 45 degree pixel diagonal, and the Staff is turned
    // -57 degrees, so it leans at 78 on screen: +12 would stand it upright. Moving it to the middle of the screen (in
    // both hands) covered the aim point and hid the ball's flight, so now it's only lifted 0.2 m where it is and turned
    // 6 degrees more upright: the gem lands about 0.78 across the screen and 0.62 up. Gem below follows these.
    [SerializeField] private Vector3 holdOffset = new Vector3(0f, 0.2f, 0f);
    [Tooltip("How far the staff is turned towards upright while held there, in degrees.")]
    [SerializeField] private float holdTilt = 6f;
    [Tooltip("The faint rings that sweep in across the dark level.")]
    [SerializeField] private Color ringColor = new Color32(70, 8, 6, 255);
    [SerializeField] private Color lightColor = new Color32(255, 150, 128, 255);
    [SerializeField] private Color midColor = new Color32(255, 76, 50, 255);
    [SerializeField] private Color darkColor = new Color32(160, 22, 16, 255);
    [Tooltip("One pixel, in meters, for the motes and the trail, as seen from Pixel Distance away. Nearer or farther they're resized to stay the same size on screen, so one passing the camera isn't a big block.")]
    [SerializeField] private float pixel = 0.0625f;
    [SerializeField] private float pixelDistance = 8f;

    [Header("1. Gather")]
    [SerializeField] private float gatherTime = 0.7f;
    [SerializeField] private int gatherMotes = 70;
    [Tooltip("How far away the motes start, in meters.")]
    [SerializeField] private Vector2 gatherFrom = new Vector2(3f, 12f);

    [Header("2. Mark")]
    [SerializeField] private float markTime = 0.35f;
    [SerializeField] private float markRadius = 0.6f;
    [Tooltip("Enemies this far away can be marked, if you can see them.")]
    [SerializeField] private float range = 30f;
    [Tooltip("How wide the aim is: a near miss still picks the enemy you meant.")]
    [SerializeField] private float aimRadius = 0.6f;

    [Header("3. Run")]
    [Tooltip("How fast the blob goes, in meters per real second (the world around it is slowed).")]
    [SerializeField] private float runSpeed = 45f;
    [SerializeField] private float aimedDamage = 250f;
    [SerializeField] private float damage = 150f;
    [SerializeField] private float force = 700f;
    [Tooltip("A trail pixel every this many meters.")]
    [SerializeField] private float trailStep = 0.18f;
    [Tooltip("Draws the trail's solid core in world pixels, like the storm staff's lightning (Electric material).")]
    [SerializeField] private Material trailMaterial;
    [Tooltip("Real seconds the core of the trail lasts behind the ball before it thins away.")]
    [SerializeField] private float coreLife = 0.6f;
    [Tooltip("The core isn't drawn nearer the camera than this, in meters: up close its pixels are big blocks (at 3 m they still were).")]
    [SerializeField] private float coreFrom = 6f;
    [Tooltip("Sparks thrown off the ball as it flies, per real second.")]
    [SerializeField] private float sparksPerSecond = 160f;
    [Tooltip("The chance, for each trail pixel, of a mote flung out sideways from the trail.")]
    [SerializeField, Range(0f, 1f)] private float sideSparks = 0.3f;

    [Header("4. Release")]
    [SerializeField] private float flashTime = 0.08f;
    [SerializeField] private float releaseTime = 0.45f;

    [Header("Weight")]
    [SerializeField, Range(0.05f, 1f)] private float slowScale = 0.15f;
    [Tooltip("Real seconds to ease back to full speed after the release.")]
    [SerializeField] private float slowEase = 0.35f;
    [SerializeField, Range(0f, 1f)] private float castShake = 0.3f;
    [SerializeField, Range(0f, 1f)] private float hitShake = 0.25f;
    [SerializeField, Range(0f, 1f)] private float releaseShake = 1f;
    [SerializeField] private LayerMask surfaces = (1 << 0) | (1 << 3);

    private enum Beat { Idle, Gather, Mark, Run, Release }
    private enum Kind { Gather, Mark, Trail, Spark }

    private class Dot
    {
        public Transform t; public SpriteRenderer r; public Kind kind;
        public Vector3 from, side, v; public float age, life, turn, pixels; public Enemy enemy;
    }

    private static readonly int DarkId = Shader.PropertyToID("_CrimsonDark"), AtId = Shader.PropertyToID("_CrimsonAt"),
        RingId = Shader.PropertyToID("_CrimsonRing");
    private float _sparkDue;
    private readonly List<Vector4> _path = new List<Vector4>();   // where the ball has been, and when (real seconds)
    private readonly HashSet<Vector3Int> _front = new HashSet<Vector3Int>(), _back = new HashSet<Vector3Int>();
    private static Sprite _pixel;

    private Weapon _weapon;
    private StaffLife _life;
    private InputAction _special;
    private Material _material;
    private Beat _beat;
    private float _beatAge;
    private readonly List<Dot> _dots = new List<Dot>();
    private readonly List<Enemy> _targets = new List<Enemy>();
    private Enemy _aimed;
    private Vector3 _aimEnd;
    private Transform _blob;
    private int _next;
    private float _sinceTrail;

    public bool Busy => _beat != Beat.Idle;

    private void Awake()
    {
        _weapon = GetComponent<Weapon>();
        _life = GetComponent<StaffLife>();
    }

    private void OnDisable() => Finish(true);

    private void Update()
    {
        if (_special == null)
        {
            var input = FindFirstObjectByType<PlayerInput>();
            _special = input != null ? input.actions.FindAction("Heavy") : null;
        }
        if (_special != null && !PauseManager.IsPaused && Time.timeScale > 0f && _special.WasPressedThisFrame()) TryCast();
        if (PauseManager.IsPaused) return;
        float dt = Time.unscaledDeltaTime;
        Step(dt);
        StepDots(dt);
        DrawCore();
    }

    /// <summary>Casts it now if there's the mana. Public so tests can call it.</summary>
    public bool TryCast()
    {
        if (Busy || _weapon == null || _weapon.Eye == null || blobPrefab == null) return false;
        if (!freeSpecial && (_weapon._playerStats == null || !_weapon._playerStats.ConsumeMana(cost))) return false;
        if (_material == null)
        {
            var sr = blobPrefab.GetComponentInChildren<SpriteRenderer>();
            _material = sr != null ? sr.sharedMaterial : null;
        }
        _weapon.StartCoroutine(_weapon.RaiseRoutine(holdOffset, 0.18f, gatherTime + markTime, 0.35f, holdTilt));
        SpecialCast.ClearShots();
        Shader.SetGlobalColor(RingId, ringColor);
        ScreenShake.Add(castShake);
        SlowMotion.Play(slowScale, 30f, slowEase);   // held until the release lets it go
        _beat = Beat.Gather;
        _beatAge = 0f;
        for (int i = 0; i < gatherMotes; i++) AddGatherMote();
        return true;
    }

    private Vector3 Gem
    {
        get
        {
            Transform eye = _weapon.Eye;
            // Worked out from staff.png: the gem is 1.134 m from the sprite's pivot, at 79.1 degrees when the staff
            // rests (pivot at 0.65, -1.15 from the eye, 1.3 m out). The hold moves the pivot and turns the staff by the tilt.
            float a = (79.1f + holdTilt) * Mathf.Deg2Rad;
            float x = 0.65f + holdOffset.x + 1.134f * Mathf.Cos(a), y = -1.15f + holdOffset.y + 1.134f * Mathf.Sin(a);
            return eye.position + eye.forward * 1.3f + eye.right * x + eye.up * y;   // the held gem, 1.3 m out like the weapons
        }
    }

    private void Step(float dt)
    {
        if (_beat == Beat.Idle) return;
        _beatAge += dt;
        SpecialCast.Guard(0.4f);   // no enemy shot gets through while it plays, nor just after
        Vector3 me = _weapon.Eye.position;
        Shader.SetGlobalVector(AtId, new Vector4(me.x, me.y, me.z, Time.unscaledTime));
        switch (_beat)
        {
            case Beat.Gather:
            {
                float k = Mathf.Clamp01(_beatAge / gatherTime);
                Shader.SetGlobalFloat(DarkId, k);
                if (_life != null) { _life.Surge = k; _life.Intake = 0.3f + 0.7f * k; }
                if (k >= 1f) { if (_life != null) _life.Intake = 0f; PickTargets(); Next(Beat.Mark); }
                break;
            }
            case Beat.Mark:
                if (_beatAge >= markTime) { _weapon.PlayCastEffectsNoKick(); ScreenShake.Add(castShake); Launch(); Next(Beat.Run); }
                break;
            case Beat.Run:
                Run(dt);
                break;
            case Beat.Release:
            {
                float k = Mathf.Clamp01(_beatAge / releaseTime);
                Shader.SetGlobalFloat(DarkId, 1f - k);
                if (_life != null) _life.Surge = 1f - k;
                if (_beatAge >= flashTime) foreach (var d in _dots) if (d.kind == Kind.Trail) Burst(d);
                if (k >= 1f) Finish(false);
                break;
            }
        }
    }

    private void Next(Beat beat) { _beat = beat; _beatAge = 0f; }

    // Everyone in view, the one you aimed at first, then each next one the nearest to the last.
    private void PickTargets()
    {
        _targets.Clear();
        Transform eye = _weapon.Eye;
        _aimed = null;
        _aimEnd = eye.position + eye.forward * range;
        if (Physics.SphereCast(eye.position, aimRadius, eye.forward, out RaycastHit hit, range, _weapon.HittableMask, QueryTriggerInteraction.Ignore))
        {
            _aimEnd = hit.point;
            _aimed = hit.collider.GetComponentInParent<Enemy>();
            if (_aimed != null && _aimed.IsDead) _aimed = null;
        }
        var seen = new List<Enemy>();
        foreach (var e in FindObjectsByType<Enemy>(FindObjectsSortMode.None))
        {
            if (e.IsDead || e == _aimed) continue;
            Vector3 body = BodyOf(e);
            if (Vector3.Distance(eye.position, body) > range) continue;
            if (Physics.Linecast(eye.position, body, surfaces, QueryTriggerInteraction.Ignore)) continue;
            seen.Add(e);
        }
        Vector3 from = eye.position;
        if (_aimed != null) { _targets.Add(_aimed); from = BodyOf(_aimed); }
        while (seen.Count > 0)
        {
            int best = 0;
            float bd = float.MaxValue;
            for (int i = 0; i < seen.Count; i++)
            {
                float d = (BodyOf(seen[i]) - from).sqrMagnitude;
                if (d < bd) { bd = d; best = i; }
            }
            _targets.Add(seen[best]);
            from = BodyOf(seen[best]);
            seen.RemoveAt(best);
        }
        // The staff's three motes leave it to mark them.
        if (_life != null && _targets.Count > 0) _life.HideMotes = true;
        foreach (var e in _targets)
            for (int k = 0; k < 3; k++)
            {
                var d = AddDot(Kind.Mark, BodyOf(e), k == 0 ? lightColor : midColor, 3f);
                d.enemy = e;
                d.turn = k / 3f;
            }
    }

    private void Launch()
    {
        // It leaves from a little way out, so it isn't a big blot right in front of the camera.
        Transform eye = _weapon.Eye;
        var go = Instantiate(blobPrefab, Gem + eye.forward * 1.2f, Quaternion.identity);
        foreach (var p in go.GetComponentsInChildren<Projectile>()) { p.enabled = false; Destroy(p); }
        go.transform.localScale *= ballScale;
        _blob = go.transform;
        _path.Clear();
        _path.Add(new Vector4(go.transform.position.x, go.transform.position.y, go.transform.position.z, Time.unscaledTime));
        _next = 0;
        _sinceTrail = 0f;
    }

    private void Run(float dt)
    {
        if (_blob == null) { Next(Beat.Release); return; }
        // Skip anyone who died some other way before it got there.
        while (_next < _targets.Count && (_targets[_next] == null || _targets[_next].IsDead)) _next++;
        bool last = _next >= _targets.Count;
        Vector3 to = last ? _aimEnd : BodyOf(_targets[_next]);
        if (last && _targets.Count > 0) { Release(); return; }   // done: everyone's been hit
        Vector3 at = _blob.position;
        float step = runSpeed * dt;
        Vector3 way = to - at;
        Vector3 moved = way.magnitude <= step ? to : at + way.normalized * step;
        TrailAlong(at, moved);
        _blob.position = moved;
        _path.Add(new Vector4(moved.x, moved.y, moved.z, Time.unscaledTime));
        // Sparks thrown off it as it tears through, left behind to fall.
        _sparkDue += dt * sparksPerSecond;
        while (_sparkDue >= 1f)
        {
            _sparkDue -= 1f;
            float roll = Random.value;
            var sp = AddDot(Kind.Spark, moved + Random.insideUnitSphere * 0.2f * ballScale, roll < 0.3f ? Color.white : roll < 0.6f ? lightColor : midColor, Random.Range(1, 3));
            sp.life = Random.Range(0.2f, 0.55f);
            sp.v = Random.insideUnitSphere * Random.Range(1.5f, 4.5f) - way.normalized * 1.5f;
        }
        if (way.sqrMagnitude > 0.0001f) _blob.rotation = Quaternion.LookRotation(way);
        if (moved != to) return;
        if (last) { Hit(null, to, way); Release(); return; }   // nobody to hunt: it lands where you aimed
        Hit(_targets[_next], to, way);
        _next++;
    }

    private void TrailAlong(Vector3 a, Vector3 b)
    {
        float length = Vector3.Distance(a, b);
        _sinceTrail += length;
        while (_sinceTrail >= trailStep)
        {
            _sinceTrail -= trailStep;
            Vector3 p = Vector3.Lerp(b, a, length > 0f ? _sinceTrail / length : 0f);
            // A dithered ribbon: mostly scarlet, crimson edges, the odd pale pixel.
            float roll = Random.value;
            Color c = roll < 0.15f ? lightColor : roll < 0.75f ? midColor : darkColor;
            AddDot(Kind.Trail, p + Random.insideUnitSphere * pixel, c, roll < 0.3f ? 2f : 1f);
            // Now and then a mote flung out sideways, square to the path, so the trail has some depth from any angle.
            if (Random.value < sideSparks)
            {
                Vector3 along = (b - a).normalized;
                Vector3 side = Vector3.ProjectOnPlane(Random.onUnitSphere, along).normalized;
                var sp = AddDot(Kind.Spark, p, Random.value < 0.35f ? lightColor : midColor, Random.Range(1, 3));
                sp.life = Random.Range(0.3f, 0.6f);
                sp.v = side * Random.Range(2f, 4.5f);
            }
        }
    }

    private void Hit(Enemy enemy, Vector3 at, Vector3 way)
    {
        Vector3 dir = way.sqrMagnitude > 0.0001f ? way.normalized : _weapon.Eye.forward;
        if (enemy != null && !enemy.IsDead) enemy.TakeDamage(enemy == _aimed ? aimedDamage : damage, at, dir, force);
        if (hitPrefab != null) Instantiate(hitPrefab, at, Quaternion.LookRotation(dir));
        ScreenShake.Add(hitShake);
        foreach (var d in _dots) if (d.kind == Kind.Mark && d.enemy == enemy) d.life = 0f;
    }

    private void Release()
    {
        if (_blob != null) { Instantiate(hitPrefab, _blob.position, _blob.rotation); Destroy(_blob.gameObject); }
        _blob = null;
        foreach (var d in _dots) if (d.kind == Kind.Trail) d.r.color = Color.white;
        foreach (var d in _dots) if (d.kind == Kind.Mark) d.life = 0f;
        ScreenShake.Add(releaseShake);
        SlowMotion.Play(slowScale, 0f, slowEase);   // let go: ease back to full speed
        if (_life != null) _life.HideMotes = false;
        _weapon.PlayCastEffectsNoKick();   // the motes grow back out of the gem
        Next(Beat.Release);
    }

    private void Finish(bool cut)
    {
        Shader.SetGlobalFloat(DarkId, 0f);
        if (_life != null) { _life.Surge = 0f; _life.HideMotes = false; _life.Intake = 0f; }
        if (cut)
        {
            if (_blob != null) Destroy(_blob.gameObject);
            _blob = null;
            foreach (var d in _dots) if (d.t != null) Destroy(d.t.gameObject);
            _dots.Clear();
            if (_beat != Beat.Idle) SlowMotion.Play(slowScale, 0f, 0.05f);
        }
        _beat = Beat.Idle;
    }

    // The trail's core: a solid ribbon of world pixels on the same grid as the storm staff's lightning, white-hot
    // right behind the ball, then scarlet with a dark crimson edge, thinning away from the tail. At the release the
    // whole of it flashes white for a moment.
    private void DrawCore()
    {
        if (trailMaterial == null)
        {
            // Not set: borrow the storm staff's, which draws its lightning the same way.
            var storm = FindAnyObjectByType<BombLauncher>(FindObjectsInactive.Include);
            trailMaterial = storm != null ? storm.ArcMaterial : null;
        }
        if (trailMaterial == null || _path.Count < 2) return;
        bool flash = _beat == Beat.Release && _beatAge < flashTime;
        if (_beat != Beat.Run && !flash) { if (_beat != Beat.Release) _path.Clear(); return; }
        float now = Time.unscaledTime, dot = ArcPixels.Dot;
        Vector3 eye = _weapon.Eye.position;
        _front.Clear(); _back.Clear();
        for (int i = _path.Count - 1; i > 0; i--)
        {
            Vector4 a4 = _path[i - 1], b4 = _path[i];
            float age = now - b4.w;
            if (!flash && age > coreLife) break;
            Vector3 a = a4, b = b4;
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(a, b) / (dot * 0.5f)));
            for (int k = 0; k <= steps; k++)
            {
                Vector3 p = Vector3.Lerp(b, a, k / (float)steps);
                // Near the camera world pixels are big blocks: the core starts a few meters out.
                if ((p - eye).sqrMagnitude < coreFrom * coreFrom) continue;
                Vector3Int cell = ArcPixels.Cell(p);
                float fade = flash ? 0f : age / coreLife;
                if (_front.Add(cell))
                {
                    Color c = flash || age < 0.05f ? Color.white : age < 0.18f ? lightColor : midColor;
                    // The core thins as it ages: two dots wide, then one.
                    ArcPixels.Add(ArcPixels.Centre(cell), c, dot * (fade < 0.5f ? 2f : 1f), false, trailMaterial);
                }
                if (fade < 0.75f && _back.Add(cell))
                    ArcPixels.Add(ArcPixels.Centre(cell), flash ? lightColor : fade < 0.35f ? midColor : darkColor, dot * (fade < 0.35f ? 4f : 3f), true, trailMaterial);
            }
        }
    }

    // ---- Motes and trail pixels: plain square sprites in the world, always facing the camera. ----

    private void AddGatherMote()
    {
        Vector3 gem = Gem;
        // From the room in front: ones from behind would fly past the camera.
        Transform eye = _weapon.Eye;
        Vector3 way = Random.onUnitSphere;
        if (Vector3.Dot(way, eye.forward) < 0.25f) way = Vector3.Reflect(way, eye.forward) + eye.forward * 0.5f;
        way.y = way.y * 0.6f;
        way.Normalize();
        float far = Random.Range(gatherFrom.x, gatherFrom.y);
        Vector3 from = Physics.Raycast(gem, way, out RaycastHit h, far, surfaces, QueryTriggerInteraction.Ignore)
            ? h.point + h.normal * 0.1f : gem + way.normalized * far;
        float roll = Random.value;
        var d = AddDot(Kind.Gather, from, roll < 0.3f ? lightColor : roll < 0.8f ? midColor : darkColor, Random.Range(1, 4));
        d.from = from;
        d.side = Vector3.Cross(way, Vector3.up).normalized * Random.Range(-1.5f, 1.5f);
        d.life = gatherTime * Random.Range(0.55f, 1f);   // they arrive at different times, the last as the gather ends
    }

    private Dot AddDot(Kind kind, Vector3 at, Color color, float pixels)
    {
        if (_pixel == null)
        {
            var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            tex.SetPixel(0, 0, Color.white); tex.Apply();
            _pixel = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        }
        var go = new GameObject("Mote");
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = _pixel;
        if (_material != null) r.sharedMaterial = _material;
        r.color = color;
        go.transform.position = at;
        var d = new Dot { t = go.transform, r = r, kind = kind, life = 999f, pixels = pixels };
        Size(d, Camera.main);
        _dots.Add(d);
        return d;
    }

    // A trail pixel breaks into a mote: a kick in a random direction, then it falls, cools and goes out.
    private void Burst(Dot d)
    {
        d.kind = Kind.Spark;
        d.age = 0f;
        d.life = Random.Range(0.25f, 0.6f);
        d.v = Random.insideUnitSphere * Random.Range(0.5f, 2.5f) + Vector3.up * 0.5f;
        d.r.color = Random.value < 0.4f ? lightColor : midColor;
    }

    private void StepDots(float dt)
    {
        Camera cam = Camera.main;
        Quaternion face = cam != null ? cam.transform.rotation : Quaternion.identity;
        Vector3 gem = _weapon != null && _weapon.Eye != null ? Gem : Vector3.zero;
        for (int i = _dots.Count - 1; i >= 0; i--)
        {
            var d = _dots[i];
            if (d.t == null) { _dots.RemoveAt(i); continue; }
            d.age += dt;
            if (d.age >= d.life)
            {
                Destroy(d.t.gameObject);
                _dots.RemoveAt(i);
                continue;
            }
            switch (d.kind)
            {
                case Kind.Gather:
                {
                    // Curving in, faster and faster, into the gem.
                    float k = d.age / d.life;
                    float e = k * k;
                    d.t.position = Vector3.Lerp(d.from, gem, e) + d.side * Mathf.Sin(e * Mathf.PI);
                    break;
                }
                case Kind.Mark:
                    if (d.enemy == null || d.enemy.IsDead) { d.life = 0f; break; }
                    d.turn += dt * 1.6f;
                    float a = d.turn * Mathf.PI * 2f;
                    Vector3 right = cam != null ? cam.transform.right : Vector3.right;
                    d.t.position = BodyOf(d.enemy) + (right * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a) * 0.45f) * markRadius
                                   + (cam != null ? -cam.transform.forward * Mathf.Sin(a) * 0.3f : Vector3.zero);
                    break;
                case Kind.Spark:
                {
                    d.v += Vector3.down * 3f * dt;
                    d.t.position += d.v * dt;
                    float k = d.age / d.life;
                    d.r.color = k < 0.4f ? d.r.color : k < 0.75f ? midColor : darkColor;
                    break;
                }
            }
            d.t.rotation = face;
            Size(d, cam);
        }
    }

    // The same size on screen however near or far, and the gathering ones swallowed by the gem as they arrive.
    private void Size(Dot d, Camera cam)
    {
        float far = cam != null ? Mathf.Max(0.3f, Vector3.Distance(cam.transform.position, d.t.position)) : pixelDistance;
        float shrink = d.kind == Kind.Gather ? 1f - Mathf.Pow(Mathf.Clamp01(d.age / d.life), 3f) : 1f;
        d.t.localScale = Vector3.one * (pixel * d.pixels * far / pixelDistance * shrink);
        if (cam != null) d.t.rotation = cam.transform.rotation;
    }

    private static Vector3 BodyOf(Enemy enemy)
    {
        var body = enemy.GetComponentInChildren<Collider>();
        return body != null ? body.bounds.center : enemy.transform.position + Vector3.up;
    }
}
