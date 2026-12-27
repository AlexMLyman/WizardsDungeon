using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The electric bomb launcher: lobs an ElectricBomb that splats on the first thing it touches and then
/// throws arcs around (see ElectricBomb). Held in both hands, pointing forward. A crackling ball sits in
/// the staff's head only while it's ready to fire: it leaves as the bomb, and pops back in when the staff is ready,
/// just after a spark has snaked up the shaft from the grip to the head. The staff
/// can fire again only as the last bomb's fade finishes (Ready Early before it's gone); Fire Rate is just the
/// shortest time between shots.
/// Weapon Damage and Impact Force are the whoosh's: what every enemy it reaches takes, once. The small zaps after
/// it are set on the bomb prefab.
/// (Hold-to-charge, fire-on-release was tried on 2026-12-22 and dropped.)
/// Its special, Skyfall (the Heavy action: Q, the middle mouse button or the left bumper), spends a full mana bar:
/// the staff is raised and a storm cloud calls lightning down on every enemy in view (StormCall).
/// </summary>
public class BombLauncher : Weapon
{
    [Header("Electric Bomb")]
    [SerializeField] private ElectricBomb bombPrefab;
    [Tooltip("Speed along the aim, m/s.")]
    [SerializeField] private float launchSpeed = 16f;
    [Tooltip("Extra upward speed, m/s, so it arcs like a grenade.")]
    [SerializeField] private float launchLift = 3f;
    [Tooltip("The crackling ball in the staff's head. Its scale in the scene is its size when ready.")]
    [SerializeField] private GameObject charge;
    [Tooltip("Seconds before the last bomb's fade finishes that the staff can fire again.")]
    [SerializeField] private float readyEarly = 0.15f;
    [Tooltip("Seconds for the ball to pop into the staff's head when it's ready to fire.")]
    [SerializeField] private float readyPopTime = 0.15f;
    [Tooltip("How much bigger than its resting size it pops to, before settling.")]
    [SerializeField] private float readyPop = 1.6f;
    [Header("Crawling spark")]
    [Tooltip("Seconds the spark takes to snake up the shaft; it reaches the head as the staff becomes ready.")]
    [SerializeField] private float crawlTime = 0.3f;
    [Tooltip("How far it swings to each side of the shaft, in meters at the head (it's kept the same on screen all the way up).")]
    [SerializeField] private float crawlSwing = 0.03f;
    [Tooltip("How many times it swings side to side on the way up.")]
    [SerializeField] private float crawlWaves = 3.5f;
    [Tooltip("Where the climb starts, from the staff's foot (0) to its head (1); the foot is off the bottom of the screen.")]
    [SerializeField, Range(0f, 0.9f)] private float crawlFrom = 0.25f;

    [Header("Special: Skyfall")]
    [SerializeField] private StormCall.Settings skyfall = new();
    [Tooltip("How far the staff is lifted as it's cast.")]
    [SerializeField] private Vector3 raise = new Vector3(0f, 0.12f, 0f);
    [Tooltip("Test switch: the special costs no mana.")]
    [SerializeField] private bool freeSpecial;

    private InputAction _special;
    private StormCall _storm;

    /// <summary>The world-pixel material its lightning is drawn with; the starting staff's special borrows it.</summary>
    public Material ArcMaterial => bombPrefab != null ? bombPrefab.ArcMaterial : null;

    private Vector3 _chargeFull;
    private ElectricBolt _chargeBolt;
    private ElectricBomb _live;
    private bool _wasReady;
    private float _readyAge;

    private const int TrailLength = 4;
    private const float CrawlPixel = 0.017f;   // about the size of the ball's pixels
    private SpriteRenderer[] _crawler;   // the spark, then its trail
    private Sprite[] _crawlFrames;
    private Color _light, _mid, _dark;
    private float _nextCrawlFrame;

    private float TimeToReady => _live != null ? Mathf.Max(0f, _live.TimeLeft - readyEarly) : Mathf.Max(0f, fireCooldownTimer);

    protected override bool CanFire() => (_storm == null || !_storm.Casting) && (_live == null || _live.TimeLeft <= readyEarly);

    public override float CooldownProgress => _live != null ? _live.Readiness(readyEarly) : base.CooldownProgress;

    private void Awake()
    {
        if (charge == null) return;
        _chargeFull = charge.transform.localScale;
        _chargeBolt = charge.GetComponent<ElectricBolt>();
        MakeFront();
        MakeCrawler();
    }

    // The ball sits behind the staff, so the cage bars cross over it. A second, sparser one in front of the
    // staff puts a couple of crackles over the bars too, so the ball looks inside the cage, not behind it.
    private void MakeFront()
    {
        var back = charge.GetComponent<SpriteRenderer>();
        if (_chargeBolt == null || back == null) return;
        var front = Instantiate(charge, charge.transform);
        front.name = "Charge Front";
        front.transform.localPosition = Vector3.zero;
        front.transform.localRotation = Quaternion.identity;
        front.transform.localScale = Vector3.one;
        foreach (Transform child in front.transform) Destroy(child.gameObject);
        front.GetComponent<SpriteRenderer>().sortingOrder = back.sortingOrder + 2;
        front.GetComponent<ElectricBolt>().Look = ElectricBolt.BoltLook.CageFront;
    }

    // The crawling spark: a few code-drawn crackle frames, and smaller dots trailing behind it.
    private void MakeCrawler()
    {
        ElectricPalette.Get(bombPrefab != null ? bombPrefab.Colors : ElectricColors.Violet, out _light, out _mid, out _dark);
        var source = charge.GetComponent<SpriteRenderer>();
        _crawlFrames = new Sprite[4];
        for (int f = 0; f < _crawlFrames.Length; f++)
        {
            const int size = 5;
            var px = new Color32[size * size];
            var rnd = new System.Random(31 + f * 17);
            // A bright point with two or three thin jags off it.
            px[2 * size + 2] = _light;
            var ways = new[] { (1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, -1), (1, -1), (-1, 1) };
            int jags = 2 + rnd.Next(2);
            for (int j = 0; j < jags; j++)
            {
                var (dx, dy) = ways[rnd.Next(ways.Length)];
                px[(2 + dy) * size + 2 + dx] = _mid;
                if (rnd.NextDouble() < 0.5) px[(2 + dy * 2) * size + 2 + dx * 2] = _dark;
            }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px);
            tex.Apply();
            _crawlFrames[f] = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 1f / CrawlPixel);
        }
        var dot = new Texture2D(1, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        dot.SetPixel(0, 0, Color.white);
        dot.Apply();
        var dotSprite = Sprite.Create(dot, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f / CrawlPixel);

        _crawler = new SpriteRenderer[1 + TrailLength];
        for (int i = 0; i < _crawler.Length; i++)
        {
            var go = new GameObject(i == 0 ? "Crawling Spark" : "Spark Trail") { layer = charge.layer };
            go.transform.SetParent(transform, false);
            var r = go.AddComponent<SpriteRenderer>();
            r.sharedMaterial = source != null ? source.sharedMaterial : null;
            r.sortingOrder = 501;   // on the shaft, in front of it
            r.sprite = i == 0 ? _crawlFrames[0] : dotSprite;
            r.color = i == 0 ? Color.white : i < 3 ? _mid : _dark;
            go.SetActive(false);
            _crawler[i] = r;
        }
    }

    // Snakes up the shaft from crawlFrom to the head over the last crawlTime before the staff is ready.
    private void Crawl(bool ready)
    {
        if (_crawler == null) return;
        float left = TimeToReady;
        bool on = !ready && left <= crawlTime && crawlTime > 0f;
        for (int i = 0; i < _crawler.Length; i++)
            if (_crawler[i].gameObject.activeSelf != on) _crawler[i].gameObject.SetActive(on);
        if (!on) return;

        Vector3 head = charge.transform.localPosition, along = head.normalized;
        Vector3 side = Vector3.Cross(along, Vector3.forward).normalized;   // across the shaft, facing the camera
        float s = 1f - left / crawlTime;
        // The foot is much nearer the camera than the head: shrink the spark there so it looks the same size all the way.
        Transform eye = cameraTransform != null ? cameraTransform : (Camera.main != null ? Camera.main.transform : null);
        float Depth(Vector3 local) => eye == null ? 1f : Mathf.Max(0.05f, Vector3.Dot(transform.TransformPoint(local) - eye.position, eye.forward));
        float headDepth = Depth(head);
        for (int i = 0; i < _crawler.Length; i++)
        {
            float t = Mathf.Lerp(crawlFrom, 1f, Mathf.Clamp01(s - i * 0.045f));
            float k = Depth(head * t) / headDepth;
            float swing = Mathf.Sin(t * crawlWaves * Mathf.PI * 2f) * crawlSwing * k;
            var tr = _crawler[i].transform;
            tr.localPosition = head * t + side * swing;
            tr.localRotation = Quaternion.identity;
            tr.localScale = Vector3.one * (k * (i == 0 ? 1f : i < 3 ? 1.5f : 1f));
            _crawler[i].enabled = i == 0 || s - i * 0.045f > 0f;
        }
        if (Time.time >= _nextCrawlFrame)
        {
            _nextCrawlFrame = Time.time + 1f / 20f;
            _crawler[0].sprite = _crawlFrames[Random.Range(0, _crawlFrames.Length)];
            _crawler[0].flipX = Random.value < 0.5f;
        }
    }

    // A full mana bar (or the test switch), and not while one is still going.
    private void TrySpecial()
    {
        if (_storm != null || cameraTransform == null || bombPrefab == null) return;
        if (!freeSpecial && (_playerStats == null || !_playerStats.ConsumeMana(skyfall.cost))) return;
        SpecialCast.ClearShots();
        SpecialCast.Guard(skyfall.gather + skyfall.strikeTime + 0.4f);   // no enemy shot gets through while the storm strikes
        StartCoroutine(RaiseRoutine(raise, 0.12f, skyfall.gather + 0.25f, 0.35f));
        _storm = StormCall.Cast(skyfall, cameraTransform, bombPrefab.ArcMaterial, bombPrefab.SparksPrefab, bombPrefab.Colors);
    }

    protected override void Fire()
    {
        PlayFireEffects();
        float startSize = 0f;
        if (_chargeBolt != null && _chargeBolt.Renderer != null) startSize = _chargeBolt.Renderer.transform.lossyScale.x;
        if (bombPrefab == null) return;
        Vector3 velocity = cameraTransform.forward * launchSpeed + Vector3.up * launchLift;
        var bomb = Instantiate(bombPrefab, GetMuzzlePosition(), Quaternion.identity);
        _live = bomb;
        bomb.Launch(cameraTransform.position, velocity, _hittableMask, weaponDamage, impactForce, startSize);
    }

    private void Update()
    {
        if (_special == null)
        {
            var input = FindFirstObjectByType<PlayerInput>();
            _special = input != null ? input.actions.FindAction("Heavy") : null;
        }
        if (_special != null && Time.timeScale > 0f && !PauseManager.IsPaused && _special.WasPressedThisFrame()) TrySpecial();
        if (charge == null) return;
        // Nothing in the head while it recharges; when it's ready the ball pops in, crackling hard, and settles.
        bool ready = CooldownProgress >= 1f && CanFire();
        Crawl(ready);
        if (ready && !_wasReady) _readyAge = 0f;
        _wasReady = ready;
        if (charge.activeSelf != ready) charge.SetActive(ready);
        if (!ready) return;
        _readyAge += Time.deltaTime;
        float t = Mathf.Clamp01(_readyAge / Mathf.Max(readyPopTime, 0.001f));
        float size = t < 0.5f ? Mathf.Lerp(0f, readyPop, t * 2f) : Mathf.Lerp(readyPop, 1f, t * 2f - 1f);
        charge.transform.localScale = _chargeFull * size;
        if (_chargeBolt != null) _chargeBolt.Rate = t < 1f ? 3f : 1f;
    }
}
