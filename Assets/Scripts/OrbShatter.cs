using UnityEngine;

/// <summary>
/// Where the staff's shot lands (Alex, 2026-12-26): a quick drawn flash (white star, ring, dim ring), a splat left
/// flat on the wall or floor it hit with its glow fading out (about a second), and the shot breaks into shards of
/// its own colors that fly back out, tumble freely, fall and bounce, then blink out. On anything that isn't level
/// geometry (an enemy, a pickup) there's no splat, and the glow just dies quickly where it was.
/// Goes on the root of the hit prefab, with a SpriteRenderer child for the flash. Removes itself when done.
/// </summary>
public class OrbShatter : MonoBehaviour
{
    [Header("Flash")]
    [SerializeField] private SpriteRenderer flash;
    [SerializeField] private Sprite[] flashFrames;
    [Tooltip("How long all the flash frames take together, in seconds.")]
    [SerializeField] private float flashTime = 0.12f;
    [Tooltip("Moves it this far towards the camera, so it doesn't sink into the wall or enemy it hit.")]
    [SerializeField] private float pullForward = 0.35f;

    [Header("Splat")]
    [Tooltip("Left flat on a wall or floor that was hit (never on enemies or other things): fresh, cooling, last drops.")]
    [SerializeField] private SpriteRenderer splat;
    [SerializeField] private Sprite[] splatFrames;
    [Tooltip("How long the splat lasts, in seconds. The glow (a GlowSource with a Fade Time on this prefab) fades with it.")]
    [SerializeField] private float splatTime = 1.2f;
    [Tooltip("How far the splat sits off the surface, so it doesn't flicker into it.")]
    [SerializeField] private float splatLift = 0.04f;
    [Tooltip("The glow, moved off the surface by this much so it lights the wall around the splat. It dims from the moment of the hit, over Splat Time.")]
    [SerializeField] private Transform glow;
    [SerializeField] private float glowLift = 0.25f;
    [Tooltip("What counts as a wall or floor for the splat. Anything else that moves (has a Rigidbody) doesn't.")]
    [SerializeField] private LayerMask surfaces = 1 << 3;   // Environment
    [Tooltip("On anything else, the glow dies out over this many seconds instead, where the shot landed.")]
    [SerializeField] private float airGlowTime = 0.2f;

    public enum Pieces { Shards, Motes }
    [Tooltip("Motes: it breaks back into the staff's motes, which drift, twinkle and burn out. Shards: tumbling drawn shards that fall and bounce.")]
    [SerializeField] private Pieces pieces = Pieces.Motes;

    [Header("Motes")]
    [SerializeField, Range(0, 60)] private int motes = 16;
    [Tooltip("Size in pixels (1/16 m), at random between these. They shrink as they burn out.")]
    [SerializeField] private Vector2 moteSize = new Vector2(1f, 3f);
    [Tooltip("How fast they burst out, in m/s, at random between these.")]
    [SerializeField] private Vector2 moteSpeed = new Vector2(7f, 12f);
    [Tooltip("How quickly the air slows them after the burst. Higher is floatier.")]
    [SerializeField] private float moteDrag = 2f;
    [SerializeField] private float moteGravity = 0.6f;
    [Tooltip("Seconds each mote lasts, at random between these. Most burn out before they reach the floor.")]
    [SerializeField] private Vector2 moteLife = new Vector2(0.45f, 1.1f);
    [SerializeField, Range(0f, 1f)] private float moteBounce = 0.3f;
    [Tooltip("Twinkles per second: each mote dims to half size for a moment, at random.")]
    [SerializeField] private float twinkleRate = 14f;
    [Tooltip("The colors they cool through over their life, pale to dark, stepped like pixels.")]
    [SerializeField] private Color[] moteColors =
    {
        new Color32(255, 150, 128, 255), new Color32(255, 76, 50, 255), new Color32(228, 38, 28, 255), new Color32(160, 22, 16, 255),
    };

    [Header("Shards")]
    [SerializeField, Range(0, 40)] private int chips = 8;
    [Tooltip("The shards, drawn: a 4x4 grid of 8x8 tiles, one shard per row, turned a quarter more in each column (staff_shards.png). Empty for plain square chips.")]
    [SerializeField] private Texture2D shardAtlas;
    [Tooltip("How fast a shard spins at full speed, in turns per second. It slows as the shard slows, so one lying on the floor lies still.")]
    [SerializeField] private float spin = 2.5f;
    [Tooltip("One pixel, in meters (the orb's pixels are 1/16 m).")]
    [SerializeField] private float pixel = 0.0625f;
    [Tooltip("How fast they fly out, in m/s, at random between these.")]
    [SerializeField] private Vector2 speed = new Vector2(2f, 4.5f);
    [Tooltip("How wide the spray is, in degrees, around the way back from what was hit.")]
    [SerializeField, Range(0f, 90f)] private float spread = 70f;
    [Tooltip("Seconds each chip lasts, at random between these.")]
    [SerializeField] private Vector2 life = new Vector2(1.4f, 2.4f);
    [SerializeField] private float gravity = 1.2f;
    [Tooltip("How much speed a chip keeps when it bounces (0 to 1).")]
    [SerializeField, Range(0f, 1f)] private float bounce = 0.45f;
    [Tooltip("Without a shard atlas: the colors plain square chips take, one each at random.")]
    [SerializeField] private Color[] colors =
    {
        new Color32(255, 244, 236, 255), new Color32(255, 150, 128, 255), new Color32(255, 76, 50, 255),
        new Color32(228, 38, 28, 255), new Color32(228, 38, 28, 255), new Color32(160, 22, 16, 255),
    };

    private float _age;
    private ParticleSystem _ps;
    /// <summary>Plays in real seconds, so it isn't lost in a special's slow motion (CrimsonBloom). Set before Start.</summary>
    [System.NonSerialized] public bool RealTime;
    private static Material _chipMaterial;

    private void Start()
    {
        Camera cam = Camera.main;
        Vector3 back = -transform.forward;   // made facing along the shot, so back is towards the shooter
        Vector3 at = transform.position, normal = back;

        // What it landed on: only a still wall or floor gets a splat. On an enemy, which may die and fly off a
        // moment later, a splat would be left hanging in the air.
        bool onSurface = false;
        if (Physics.Raycast(at - transform.forward * 0.5f, transform.forward, out RaycastHit hit, 1f, ~0, QueryTriggerInteraction.Ignore))
        {
            normal = hit.normal;
            at = hit.point;   // the surface itself; where the shot stopped can be a little inside it
            onSurface = (surfaces.value & (1 << hit.collider.gameObject.layer)) != 0 && hit.rigidbody == null
                        && SurfaceMarks.Allowed(hit.collider);   // not on braziers and the like
        }
        transform.rotation = Quaternion.LookRotation(-normal);   // its forward now goes into the surface

        if (!onSurface)
        {
            if (splat != null) splat.enabled = false;
            splatFrames = null;
            splatTime = 0f;
            if (glow != null && glow.TryGetComponent(out GlowSource g)) g.FadeOver(airGlowTime);
        }
        else
        {
            // On a wall the light starts dimming the moment it lands, rather than staying bright on the splat.
            if (glow != null && glow.TryGetComponent(out GlowSource g)) g.FadeOver(splatTime, 2f);
            if (splat != null)
            {
                splat.transform.position = at + normal * splatLift;
                splat.transform.rotation = Quaternion.LookRotation(-normal) * Quaternion.Euler(0f, 0f, 90f * Random.Range(0, 4));
                if (splatFrames != null && splatFrames.Length > 0) splat.sprite = splatFrames[0];
            }
        }
        if (glow != null) glow.position = at + normal * glowLift;
        if (flash != null)
        {
            Vector3 pull = cam != null ? (cam.transform.position - at) : normal;
            flash.transform.position = at + pull.normalized * Mathf.Min(pullForward, pull.magnitude * 0.5f);
            if (flashFrames != null && flashFrames.Length > 0) flash.sprite = flashFrames[0];
        }
        if (pieces == Pieces.Motes) BuildMotes(back); else BuildChips(back);
        if (_ps != null) _ps.transform.position = flash != null ? flash.transform.position : at;
        if (RealTime)
            foreach (var p in GetComponentsInChildren<ParticleSystem>(true)) { var m = p.main; m.useUnscaledTime = true; }
    }

    private void Update()
    {
        _age += RealTime ? Time.unscaledDeltaTime : Time.deltaTime;
        if (flash != null)
        {
            // Billboarded, so the drawn flash always faces the camera square on.
            Camera cam = Camera.main;
            if (cam != null) flash.transform.rotation = cam.transform.rotation;
            int n = flashFrames != null ? flashFrames.Length : 0;
            int i = (int)(_age / Mathf.Max(0.01f, flashTime) * n);
            if (i >= n) flash.enabled = false;
            else flash.sprite = flashFrames[i];
        }
        if (splat != null && splatFrames != null && splatFrames.Length > 0)
        {
            int i = (int)(_age / Mathf.Max(0.01f, splatTime) * splatFrames.Length);
            if (i >= splatFrames.Length) splat.enabled = false;
            else splat.sprite = splatFrames[i];
        }
        if (_moteBuf != null) Twinkle();
        if (_age > Mathf.Max(flashTime, splatTime, airGlowTime) && !AnyAlive()) Destroy(gameObject);
    }

    private ParticleSystem.Particle[] _moteBuf;

    // The motes or shards, and any particles kept on the prefab itself (the bouncing specks).
    private bool AnyAlive()
    {
        foreach (var p in GetComponentsInChildren<ParticleSystem>()) if (p.IsAlive()) return true;
        return false;
    }

    // Each mote now and then drops to half size for a frame or two, so the cloud glitters.
    private void Twinkle()
    {
        int n = _ps.GetParticles(_moteBuf);
        int tick = Mathf.FloorToInt(Time.time * twinkleRate);
        for (int i = 0; i < n; i++)
        {
            uint seed = _moteBuf[i].randomSeed;
            float size = pixel * Mathf.Round(Mathf.Lerp(moteSize.x, moteSize.y, (seed % 1000) / 999f));
            uint h = (seed ^ (uint)tick * 2654435761u) * 2246822519u;
            bool dim = (h >> 24) < 64;   // about a quarter of the time
            _moteBuf[i].startSize = dim ? size * 0.5f : size;
        }
        _ps.SetParticles(_moteBuf, n);
    }

    private void BuildMotes(Vector3 back)
    {
        if (motes <= 0) return;
        var go = new GameObject("Motes");
        go.layer = gameObject.layer;
        go.transform.SetParent(transform, false);
        go.transform.rotation = Quaternion.LookRotation(back);
        _ps = go.AddComponent<ParticleSystem>();
        _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = _ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.duration = 0.1f;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(moteLife.x, moteLife.y);
        main.startSpeed = new ParticleSystem.MinMaxCurve(moteSpeed.x, moteSpeed.y);
        main.startSize = pixel * moteSize.y;
        main.gravityModifier = moteGravity;
        main.maxParticles = motes;
        main.startColor = Color.white;

        var em = _ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)motes) });

        // Most fly back out of the hit, the rest wide to the sides.
        var shape = _ps.shape;
        shape.shapeType = ParticleSystemShapeType.Hemisphere;
        shape.radius = pixel * 2f;

        // A fast burst that the air takes the edge off, so they still drift at the end.
        var slow = _ps.limitVelocityOverLifetime;
        slow.enabled = true;
        slow.limit = 1f;
        slow.dampen = Mathf.Clamp01(moteDrag * 0.02f);

        var hit = _ps.collision;
        hit.enabled = true;
        hit.type = ParticleSystemCollisionType.World;
        hit.mode = ParticleSystemCollisionMode.Collision3D;
        hit.quality = ParticleSystemCollisionQuality.Medium;
        hit.bounce = moteBounce;
        hit.dampen = 0.3f;
        hit.radiusScale = 0.5f;

        // Cooling, stepped like pixels: pale, scarlet, red, dark, then out.
        var col = _ps.colorOverLifetime;
        col.enabled = true;
        var cool = new Gradient { mode = GradientMode.Fixed };
        var keys = new GradientColorKey[Mathf.Clamp(moteColors.Length, 1, 8)];
        for (int i = 0; i < keys.Length; i++) keys[i] = new GradientColorKey(moteColors[i], (i + 1f) / keys.Length);
        cool.SetKeys(keys, new[] { new GradientAlphaKey(1f, 0.92f), new GradientAlphaKey(0f, 1f) });
        col.color = cool;

        // They burn down as they cool.
        var grow = _ps.sizeOverLifetime;
        grow.enabled = true;
        grow.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.6f, 0.8f), new Keyframe(1f, 0.4f)));

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.sharedMaterial = ChipMaterial(flash);
        _moteBuf = new ParticleSystem.Particle[motes];
        _ps.Play();
    }

    private void BuildChips(Vector3 back)
    {
        if (chips <= 0) return;
        var go = new GameObject("Chips");
        go.layer = gameObject.layer;
        go.transform.SetParent(transform, false);
        go.transform.rotation = Quaternion.LookRotation(back);
        _ps = go.AddComponent<ParticleSystem>();
        _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = _ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.duration = 0.1f;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
        bool drawn = shardAtlas != null;
        // A drawn shard fills an 8x8 tile; plain chips are 1 to 2 pixels.
        main.startSize = drawn ? new ParticleSystem.MinMaxCurve(pixel * 8f) : new ParticleSystem.MinMaxCurve(pixel, pixel * 2f);
        main.gravityModifier = gravity;
        main.maxParticles = chips;
        var grad = new Gradient { mode = GradientMode.Fixed };
        var keys = new GradientColorKey[Mathf.Min(8, colors.Length)];
        for (int i = 0; i < keys.Length; i++) keys[i] = new GradientColorKey(colors[i], (i + 1f) / keys.Length);
        grad.SetKeys(keys, new[] { new GradientAlphaKey(1f, 0f) });
        main.startColor = drawn ? new ParticleSystem.MinMaxGradient(Color.white) : new ParticleSystem.MinMaxGradient(grad) { mode = ParticleSystemGradientMode.RandomColor };

        if (drawn)
        {
            // Each shard picks a row (its shape) at random and keeps that one drawing (the first column).
            var sheet = _ps.textureSheetAnimation;
            sheet.enabled = true;
            sheet.mode = ParticleSystemAnimationMode.Grid;
            sheet.numTilesX = 4;
            sheet.numTilesY = 4;
            sheet.animation = ParticleSystemAnimationType.SingleRow;
            sheet.rowMode = ParticleSystemAnimationRowMode.Random;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            sheet.startFrame = new ParticleSystem.MinMaxCurve(0f);
        }

        // They tumble freely, like the zombie's pieces: any starting angle, spinning either way as fast as they
        // fly, so they slow down with each bounce and lie still once they've landed.
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        var turn = _ps.rotationBySpeed;
        turn.enabled = true;
        turn.range = new Vector2(0f, Mathf.Max(0.1f, speed.y));
        turn.z = new ParticleSystem.MinMaxCurve(spin * Mathf.PI * 2f,
            AnimationCurve.Linear(0f, 0f, 1f, -1f), AnimationCurve.Linear(0f, 0f, 1f, 1f));

        var em = _ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)chips) });

        var shape = _ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = spread;
        shape.radius = pixel * 2f;

        var hit = _ps.collision;
        hit.enabled = true;
        hit.type = ParticleSystemCollisionType.World;
        hit.mode = ParticleSystemCollisionMode.Collision3D;
        hit.quality = ParticleSystemCollisionQuality.Medium;
        hit.bounce = bounce;
        hit.dampen = 0.2f;
        hit.radiusScale = 0.5f;

        // They blink out at the very end instead of fading, like pixels do.
        var col = _ps.colorOverLifetime;
        col.enabled = true;
        var fade = new Gradient { mode = GradientMode.Fixed };
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f) },
                     new[] { new GradientAlphaKey(1f, 0.85f), new GradientAlphaKey(0f, 1f) });
        col.color = fade;

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.sharedMaterial = drawn ? ShardMaterial(flash, shardAtlas) : ChipMaterial(flash);
        _ps.Play();
    }

    private static Material _shardMaterial;
    private static Material ShardMaterial(SpriteRenderer like, Texture2D atlas)
    {
        if (_shardMaterial != null && _shardMaterial.mainTexture == atlas) return _shardMaterial;
        atlas.filterMode = FilterMode.Point;   // crisp pixels, whatever the import says
        _shardMaterial = like != null ? new Material(like.sharedMaterial) : new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default"));
        _shardMaterial.mainTexture = atlas;
        return _shardMaterial;
    }

    // One shared material for every chip: the flash's own sprite material, on a plain white pixel.
    private static Material ChipMaterial(SpriteRenderer like)
    {
        if (_chipMaterial != null) return _chipMaterial;
        var white = new Texture2D(1, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        white.SetPixel(0, 0, Color.white); white.Apply();
        _chipMaterial = like != null ? new Material(like.sharedMaterial) : new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default"));
        _chipMaterial.mainTexture = white;
        return _chipMaterial;
    }
}
