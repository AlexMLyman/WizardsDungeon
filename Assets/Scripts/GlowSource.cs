using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Fakes the light of a torch, shot or charging enemy, with no Light component:
/// EnvironmentTile.shader tints the tiles near `flame`, and a halo quad (GlowHalo.shader) is drawn
/// around it. Can also play flame frames, flash, and fade out. Overall strength and the torch color
/// are set in one place, on EnvironmentPalette.
/// </summary>
[ExecuteAlways]
public class GlowSource : MonoBehaviour
{
    private const int MaxLights = 16; // same as MAX_GLOWS in EnvironmentTile.shader

    private static readonly int GlowPosId = Shader.PropertyToID("_GlowPos");
    private static readonly int GlowColorsId = Shader.PropertyToID("_GlowColors");
    private static readonly int GlowCountId = Shader.PropertyToID("_GlowCount");
    private static readonly int HaloColorId = Shader.PropertyToID("_OwnColor");
    private static readonly int HaloIntensityId = Shader.PropertyToID("_Intensity");

    private static readonly List<GlowSource> All = new List<GlowSource>();
    private static readonly List<GlowSource> Lit = new List<GlowSource>(); // reused every frame
    private static readonly Vector4[] Positions = new Vector4[MaxLights];
    private static readonly Vector4[] Colors = new Vector4[MaxLights];
    private static Vector3 _sortFrom;
    private static readonly System.Comparison<GlowSource> ByDistance =
        (a, b) => a.SqrDistance.CompareTo(b.SqrDistance);
    private static MaterialPropertyBlock _block;

    [Header("Light")]
    [Tooltip("Where the light on the tiles comes from.")]
    [SerializeField] private Transform flame;
    [Tooltip("Off: uses the torch color on EnvironmentPalette.")]
    [SerializeField] private bool ownColor;
    [SerializeField, ColorUsage(false)] private Color color = Color.white;
    [Tooltip("How far the light reaches, in meters. 0 lights no tiles and only shows the halo.")]
    [SerializeField, Min(0f)] private float radius = 4f;
    [SerializeField, Range(0f, 1f)] private float strength = 1f;
    [Tooltip("How much the reach wavers while playing.")]
    [SerializeField, Range(0f, 0.3f)] private float flicker = 0.06f;
    [SerializeField] private float flickerSpeed = 5f;

    [Header("Halo")]
    [Tooltip("A quad using the GlowHalo material. Optional.")]
    [SerializeField] private Renderer halo;

    [Header("Fade")]
    [Tooltip("Fades out over this many seconds after appearing, for impacts. 0 stays lit.")]
    [SerializeField, Min(0f)] private float fadeTime;
    [Tooltip("Use instead of Fade Time: stays lit while these particles last, dimming as they run out.")]
    [SerializeField] private ParticleSystem particles;

    [Header("Flame animation")]
    [SerializeField] private SpriteRenderer sprite;
    [SerializeField] private Sprite[] frames;
    [SerializeField] private float framesPerSecond = 10f;

    private float _phase, _waver = 1f, _age;
    private float _level = 1f;
    private float _hold, _fade; // seconds fully lit, then seconds fading. Both 0 stays lit.
    private bool _lightOff, _haloOff; // a newer impact on the same spot has taken over

    /// <summary>Dims light and halo together, 0 to 1. Used for charge-ups.</summary>
    public float Level
    {
        get => _level;
        set { _level = value; ApplyHalo(); }
    }

    private float _fadePower = 0.5f;   // 0.5 holds bright then drops; 2 starts dimming at once
    private float Fade => _fade > 0f ? Mathf.Pow(Mathf.Clamp01((_hold + _fade - _age) / _fade), _fadePower) : 1f;
    private float Strength => strength * _level * Fade;
    private Vector3 FlamePosition => flame != null ? flame.position : transform.position;
    private float SqrDistance => (FlamePosition - _sortFrom).sqrMagnitude;

    private void OnEnable()
    {
        _phase = Random.value * 100f; // so neighbours don't flicker together
        _waver = 1f;
        _age = 0f;
        if (All.Count == 0) RenderPipelineManager.beginCameraRendering += Upload;
        _lightOff = _haloOff = false;
        _hold = 0f;
        _fade = fadeTime;
        _fadePower = 0.5f;
        if (particles != null)
        {
            _hold = particles.main.duration;
            _fade = particles.main.startLifetime.constantMax;
        }
        if (_fade > 0f) ReplaceNearbyImpacts();
        All.Add(this);
        ApplyHalo();
    }

    // Impacts pile up quickly with automatic fire and shotgun pellets. The newest one on a spot takes
    // over, which leaves lights for the torches and stops stacked halos from turning solid.
    private void ReplaceNearbyImpacts()
    {
        foreach (var g in All)
        {
            if (g == this || g._fade <= 0f) continue;
            float d = (g.FlamePosition - FlamePosition).sqrMagnitude;
            if (d < 1f) g._lightOff = true;
            if (d < 0.1f) g._haloOff = true;
        }
    }

    private void OnDisable()
    {
        All.Remove(this);
        if (All.Count > 0) return;
        RenderPipelineManager.beginCameraRendering -= Upload;
        Shader.SetGlobalFloat(GlowCountId, 0f);
    }

    private void OnValidate() => ApplyHalo();

    /// <summary>Starts fading out now, over this many seconds, whatever the Fade Time says. A power of 0.5 holds
    /// bright and drops at the end (the usual impact); 2 starts dimming straight away.</summary>
    public void FadeOver(float seconds, float power = 0.5f)
    {
        _fadePower = power;
        _age = 0f;
        _hold = 0f;
        _fade = Mathf.Max(0.01f, seconds);
        ReplaceNearbyImpacts();   // for lights made in code, which had no Fade Time when they appeared
    }

    /// <summary>For lights made in code, such as the one over a lava pool.</summary>
    public void Configure(Color lightColor, float reach, float lightStrength)
    {
        ownColor = true;
        color = lightColor;
        radius = reach;
        strength = lightStrength;
        ApplyHalo();
    }

    private void Update()
    {
        if (!Application.isPlaying) return;
        float t = Time.time + _phase;
        _waver = 1f + (Mathf.PerlinNoise(t * flickerSpeed, _phase) * 2f - 1f) * flicker;
        if (sprite != null && frames != null && frames.Length > 0)
            sprite.sprite = frames[(int)(t * framesPerSecond) % frames.Length];

        if (_fade <= 0f) return;
        _age += Time.deltaTime;
        ApplyHalo();
    }

    private void ApplyHalo()
    {
        if (halo == null) return;
        _block ??= new MaterialPropertyBlock();
        _block.Clear();
        _block.SetVector(HaloColorId, OwnColor());
        _block.SetFloat(HaloIntensityId, _haloOff ? 0f : _level * Fade);
        halo.SetPropertyBlock(_block);
    }

    // w is 0 when the palette's torch color should be used instead.
    private Vector4 OwnColor()
    {
        if (!ownColor) return Vector4.zero;
        Color c = QualitySettings.activeColorSpace == ColorSpace.Linear ? color.linear : color;
        return new Vector4(c.r, c.g, c.b, 1f);
    }

    // The shader takes a limited number of lights, so each camera gets the ones nearest to it. The
    // farthest fade out as the first one left out comes as close as they are, so nothing pops.
    private static void Upload(ScriptableRenderContext context, Camera camera)
    {
        Lit.Clear();
        foreach (var g in All)
            if (g.radius > 0f && !g._lightOff && g.Strength > 0.01f) Lit.Add(g);

        _sortFrom = camera.transform.position;
        int count = Mathf.Min(Lit.Count, MaxLights);
        float cutoff = float.MaxValue;
        if (Lit.Count > MaxLights)
        {
            Lit.Sort(ByDistance);
            cutoff = Mathf.Sqrt(Lit[MaxLights].SqrDistance);
        }
        for (int i = 0; i < count; i++)
        {
            GlowSource g = Lit[i];
            Vector3 p = g.FlamePosition;
            float reach = g.radius * g._waver;
            Positions[i] = new Vector4(p.x, p.y, p.z, reach);
            Vector4 c = g.OwnColor();
            float s = g.Strength * Mathf.Clamp01((cutoff - Mathf.Sqrt(g.SqrDistance)) / 4f);
            // Strength in w, negative for "use the palette's torch color".
            Colors[i] = new Vector4(c.x, c.y, c.z, c.w > 0f ? s : -s);
        }
        Shader.SetGlobalVectorArray(GlowPosId, Positions);
        Shader.SetGlobalVectorArray(GlowColorsId, Colors);
        Shader.SetGlobalFloat(GlowCountId, count);
    }
}
