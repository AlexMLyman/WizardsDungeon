using UnityEngine;

/// <summary>
/// An ember trail behind a shot (Alex, 2026-12-25, option A in ClaudeNotes/mockups/staff_tracer.png): single pixels
/// let go along the shot's path, left behind in the world, drifting down and fading from pale to dark red. When the
/// shot lands, a few carry on into the hit, and the trail lives on, unparented, until its last pixel is gone.
/// Goes on a tracer, next to its Projectile. Builds its particle system when the shot is made.
/// </summary>
[RequireComponent(typeof(Projectile))]
public class ShotTrail : MonoBehaviour
{
    [Tooltip("Pixels let go per meter the shot travels.")]
    [SerializeField] private float perMeter = 6f;
    [Tooltip("How long each pixel lasts, at random between these, in seconds.")]
    [SerializeField] private Vector2 life = new Vector2(0.25f, 0.6f);
    [Tooltip("One pixel, in meters (the tracer's own sprite pixel is 1/16 m).")]
    [SerializeField] private float pixelSize = 0.0625f;
    [Tooltip("How fast each pixel drifts off at random, in m/s, and how fast they fall.")]
    [SerializeField] private float drift = 0.5f;
    [SerializeField] private float fall = 0.15f;
    [Tooltip("How much of the shot's speed a pixel keeps when it's let go.")]
    [SerializeField, Range(0f, 0.5f)] private float carry = 0.04f;
    [Tooltip("Colors over a pixel's life: pale, bright, red, dark.")]
    [SerializeField] private Color pale = new Color32(255, 150, 128, 255);
    [SerializeField] private Color bright = new Color32(255, 76, 50, 255);
    [SerializeField] private Color red = new Color32(228, 38, 28, 255);
    [SerializeField] private Color dark = new Color32(160, 22, 16, 255);

    [Tooltip("Optional: a small texture for each pixel in place of a plain square, such as the book's ember (a white dot in a dark ring). Sized by its width in pixels.")]
    [SerializeField] private Texture2D pixelTexture;

    [Header("Landing")]
    [Tooltip("Pixels that carry on into the hit when the shot lands.")]
    [SerializeField, Range(0, 30)] private int carryOn = 8;
    [Tooltip("How fast they carry on, in m/s, at random between these.")]
    [SerializeField] private Vector2 carryOnSpeed = new Vector2(1.5f, 4f);

    private ParticleSystem _ps;
    private static Material _material;

    // Start, not Awake, so the trail is only built when the component is switched on.
    private void Start()
    {
        GetComponent<Projectile>().Arrived += OnArrived;
        Build();
    }

    private void Build()
    {
        var go = new GameObject("Trail");
        go.layer = gameObject.layer;
        go.transform.SetParent(transform, false);
        _ps = go.AddComponent<ParticleSystem>();
        _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = _ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0f, drift);
        main.startSize = pixelTexture != null ? new ParticleSystem.MinMaxCurve(Size) : new ParticleSystem.MinMaxCurve(pixelSize * 0.8f, pixelSize * 1.3f);
        main.gravityModifier = fall;
        main.maxParticles = 300;
        main.playOnAwake = false;
        main.emitterVelocityMode = ParticleSystemEmitterVelocityMode.Transform;

        var em = _ps.emission;
        em.rateOverTime = 0f;
        em.rateOverDistance = perMeter;

        var shape = _ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = pixelSize * 1.5f;

        var inherit = _ps.inheritVelocity;
        inherit.enabled = carry > 0f;
        inherit.mode = ParticleSystemInheritVelocityMode.Initial;
        inherit.curveMultiplier = carry;

        // Pixels that reach a wall bounce off it instead of vanishing into it.
        var hit = _ps.collision;
        hit.enabled = true;
        hit.type = ParticleSystemCollisionType.World;
        hit.mode = ParticleSystemCollisionMode.Collision3D;
        hit.quality = ParticleSystemCollisionQuality.Medium;
        hit.bounce = 0.4f;
        hit.dampen = 0.3f;
        hit.radiusScale = 0.5f;

        var col = _ps.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(new[] { new GradientColorKey(pale, 0f), new GradientColorKey(bright, 0.2f), new GradientColorKey(red, 0.5f), new GradientColorKey(dark, 1f) },
                     new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;

        var size = _ps.sizeOverLifetime;
        size.enabled = pixelTexture == null;   // a textured pixel keeps its size: shrinking would blur its ring
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.5f));

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = Material(GetComponentInChildren<SpriteRenderer>(), pixelTexture);
        r.renderMode = ParticleSystemRenderMode.Billboard;
        _ps.Play();
    }

    // One shared material for every trail: the tracer's own sprite material, on a plain white pixel.
    private float Size => pixelTexture != null ? pixelSize * pixelTexture.width : pixelSize;

    private static readonly System.Collections.Generic.Dictionary<Texture2D, Material> Textured = new System.Collections.Generic.Dictionary<Texture2D, Material>();

    private static Material Material(SpriteRenderer like, Texture2D texture)
    {
        if (texture != null)
        {
            if (Textured.TryGetValue(texture, out var m) && m != null) return m;
            m = like != null ? new Material(like.sharedMaterial) : new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default"));
            m.mainTexture = texture;
            Textured[texture] = m;
            return m;
        }
        if (_material != null) return _material;
        var white = new Texture2D(1, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        white.SetPixel(0, 0, Color.white); white.Apply();
        _material = like != null ? new Material(like.sharedMaterial) : new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default"));
        _material.mainTexture = white;
        return _material;
    }

    // The shot lands: the trail is let go to live out its pixels, and a few carry on into the hit.
    private void OnArrived(Vector3 start, Vector3 end)
    {
        if (_ps == null) return;
        var em = _ps.emission;
        em.enabled = false;
        _ps.transform.SetParent(null, true);
        Vector3 dir = (end - start).normalized;
        var p = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        for (int i = 0; i < carryOn; i++)
        {
            p.position = end - dir * Random.Range(0.05f, 0.4f);
            p.velocity = dir * Random.Range(carryOnSpeed.x, carryOnSpeed.y) + Random.insideUnitSphere * drift * 2f;
            p.startLifetime = Random.Range(life.x * 0.5f, life.y * 0.6f);
            p.startSize = pixelTexture != null ? Size : pixelSize * Random.Range(0.8f, 1.3f);
            _ps.Emit(p, 1);
        }
        Destroy(_ps.gameObject, life.y + 0.1f);
        _ps = null;
    }
}
