using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tells the player what is happening to them with colored edges around the screen, and points at whatever hit
/// them with an arc around the crosshair and a streak from the edge. Each kind of thing has its
/// own look, set on Assets/Resources/ScreenFeedback.prefab, which loads itself so that scenes don't need it.
/// To add one, add it to Kind before Poison and to the prefab's list in the same order.
/// Poison and ice last a while, so they have their own settings, and tint the world a little.
/// </summary>
public class ScreenFeedback : MonoBehaviour
{
    public enum Kind { Hit, Lava, Poison }

    [Serializable]
    private class Look
    {
        public string name;
        public Color color = Color.red;
        [Tooltip("Where it thins out towards the middle of the screen.")]
        public Color innerColor = Color.red;
        [Tooltip("How far in from each edge it comes, in screen heights.")]
        public Vector4 leftRightTopBottom = Vector4.one * 0.15f;
        [Tooltip("Also show where it came from.")]
        public bool pointsAtSource;
        [Tooltip("0 is even edges. 1 is flames and embers along the bottom.")]
        [Range(0f, 1f)] public float flames;
        [Tooltip("The edges push in and then draw back out, instead of thinning out where they are.")]
        public bool pulses;
        [Tooltip("If it pulses: seconds it takes to push in.")]
        public float pushInTime = 0.08f;
        public float seconds = 0.4f;

        [NonSerialized] public RawImage image;
        [NonSerialized] public Material material;
        [NonSerialized] public float left, strength;
    }

    [SerializeField] private Shader shader;
    [SerializeField] private Look[] looks;

    private enum LowHealthLook { Off, Dull, Heartbeat, Both }

    [Header("When health is low")]
    [Tooltip("Dull drains the color out of the world and turns it red. Heartbeat is beating edges.")]
    [SerializeField] private LowHealthLook lowHealthLook = LowHealthLook.Both;
    [Tooltip("The share of full health it starts at.")]
    [SerializeField, Range(0f, 1f)] private float lowHealth = 0.25f;

    [Header("Dull")]
    [SerializeField] private Shader dullShader;
    [Tooltip("What white turns into.")]
    [SerializeField] private Color dullTint = new Color32(228, 158, 158, 255);
    [Tooltip("1 leaves no colors but the tint.")]
    [SerializeField, Range(0f, 1f)] private float dullColorLoss = 0.7f;
    [Tooltip("How much of it there is when it starts, and when almost dead.")]
    [SerializeField] private Vector2 dullAmount = new Vector2(0.27f, 1f);
    [Tooltip("Seconds to come in or go away.")]
    [SerializeField] private float dullFade = 0.6f;

    [Header("Heartbeat")]
    [SerializeField] private Color heartbeatColor = new Color32(150, 16, 36, 255);
    [SerializeField] private Color heartbeatInnerColor = new Color32(84, 8, 26, 255);
    [Tooltip("How far in from the sides it comes between beats, in screen heights. Two thirds of that from the top and bottom.")]
    [SerializeField] private float heartbeatRest = 0.028f;
    [Tooltip("The same, on the beat.")]
    [SerializeField] private float heartbeatReach = 0.075f;
    [Tooltip("Beats per minute when it starts, and when almost dead.")]
    [SerializeField] private Vector2 heartbeatSpeed = new Vector2(60f, 120f);

    [Header("Poison")]
    [SerializeField] private Shader poisonShader;
    [SerializeField] private Color poisonColor = new Color32(88, 190, 52, 255);
    [SerializeField] private Color poisonDarkColor = new Color32(20, 88, 38, 255);
    [Tooltip("How much of the dark part is filled in. 1 is solid, 0.75 has a hole in every fourth dot, 0.5 is a checkerboard.")]
    [SerializeField, Range(0f, 1f)] private float poisonSolid = 0.75f;
    [Tooltip("How far in from the edges it comes while poisoned, in screen heights.")]
    [SerializeField] private float poisonRest = 0.042f;
    [Tooltip("The same, when it hurts.")]
    [SerializeField] private float poisonSurge = 0.082f;
    [Tooltip("Seconds to draw back after it hurts.")]
    [SerializeField] private float poisonSurgeTime = 0.6f;
    [Tooltip("How much the waves move the edge. 0 is straight.")]
    [SerializeField, Range(0f, 0.9f)] private float poisonWaves = 0.45f;
    [Tooltip("Seconds for a wave to pass.")]
    [SerializeField] private float poisonWaveTime = 3f;
    [Tooltip("Seconds to go away at the end.")]
    [SerializeField] private float poisonFade = 0.9f;

    [Tooltip("What white turns into while poisoned.")]
    [SerializeField] private Color poisonTint = new Color32(172, 236, 144, 255);

    [Header("Ice")]
    [SerializeField] private Shader iceShader;
    [SerializeField] private Color iceColor = new Color32(255, 255, 255, 255);
    [SerializeField] private Color iceMiddleColor = new Color32(220, 234, 240, 255);
    [SerializeField] private Color iceDarkColor = new Color32(146, 170, 186, 255);
    [Tooltip("How much of the shards is filled in. 1 is solid, 0.75 has a hole in every fourth dot, 0.5 is a checkerboard.")]
    [SerializeField, Range(0f, 1f)] private float iceSolid = 0.75f;
    [Tooltip("How much longer the shards get in the corners, in pixels (the screen is 101 high). 0 is a straight frame.")]
    [SerializeField, Range(0f, 20f)] private float iceCorners = 9f;
    [Tooltip("Seconds to grow.")]
    [SerializeField] private float iceGrowTime = 0.16f;
    [Tooltip("Seconds to melt, at the end. Matches Thaw Time on the player.")]
    [SerializeField] private float iceMeltTime = 0.6f;
    [Tooltip("Seconds to fly apart when the push spell breaks it.")]
    [SerializeField] private float iceBreakTime = 0.15f;
    [Tooltip("What white turns into while frozen.")]
    [SerializeField] private Color iceTint = new Color32(166, 214, 250, 255);
    [Tooltip("How much of the other colors goes away while frozen.")]
    [SerializeField, Range(0f, 1f)] private float iceColorLoss = 0.5f;

    [Header("Where a hit came from")]
    [SerializeField] private Shader directionShader;
    [SerializeField] private bool showArc = true;
    [SerializeField] private bool showSlash = false;
    [SerializeField] private Color directionColor = new Color32(255, 52, 52, 255);
    [SerializeField] private Color directionOutline = new Color32(70, 6, 16, 255);
    [Tooltip("Seconds. The arc keeps pointing at the attacker while the player turns.")]
    [SerializeField] private float arcTime = 0.6f;
    [SerializeField] private float slashTime = 0.2f;
    [Tooltip("Distance from the crosshair, in screen heights.")]
    [SerializeField] private float arcRadius = 0.24f;
    [SerializeField] private float arcThickness = 0.026f;
    [Tooltip("How much of the circle the arc covers, in degrees.")]
    [SerializeField, Range(10f, 120f)] private float arcWidth = 30f;
    [Tooltip("How far in from the edge of the screen the slash comes, in screen heights.")]
    [SerializeField] private float slashLength = 0.12f;
    [Tooltip("Width of the slash at the edge of the screen, in screen heights.")]
    [SerializeField] private float slashWidth = 0.07f;

    private class Pointer
    {
        public RawImage image;
        public Material material;
        public Vector3 from; // towards the attacker, in the world
        public float age = float.MaxValue;
    }
    private readonly Pointer[] _pointers = new Pointer[3]; // hits that can show at once

    private static readonly int ColorId = Shader.PropertyToID("_Color"), InnerColorId = Shader.PropertyToID("_InnerColor"),
        ReachId = Shader.PropertyToID("_Reach"), StrengthId = Shader.PropertyToID("_Strength"), FlamesId = Shader.PropertyToID("_Flames"),
        DirectionId = Shader.PropertyToID("_Direction"), ArcId = Shader.PropertyToID("_Arc"), SlashId = Shader.PropertyToID("_Slash"),
        OutlineId = Shader.PropertyToID("_Outline"), SizeId = Shader.PropertyToID("_Size"), WavesId = Shader.PropertyToID("_Waves"),
        MiddleColorId = Shader.PropertyToID("_MidColor"), IceId = Shader.PropertyToID("_Ice");

    private static ScreenFeedback _current;

    private const float PushIn = 0.12f; // seconds for poison to surge

    private RawImage _heartImage, _poisonImage, _iceImage;
    private Material _heartMaterial, _poisonMaterial, _iceMaterial;
    private ScreenDullPass _dull;
    private float _health = 1f, _heartShown, _beat, _dullShown, _poisonShown, _sinceSurge = float.MaxValue, _frozenLeft, _iceGrown, _iceLeft;
    private bool _poisoned, _iceBreaking;

    /// <summary>Gets it ready, so the first hit doesn't cause a hitch.</summary>
    public static void Load()
    {
        if (_current == null) _current = Instantiate(Resources.Load<ScreenFeedback>("ScreenFeedback"));
    }

    /// <param name="strength">0 to 1.</param>
    /// <param name="direction">The way the hit was travelling, in the world. Zero if it didn't come from anywhere.</param>
    public static void Show(Kind kind, float strength, Vector3 direction)
    {
        Load();
        if (kind == Kind.Poison) _current._sinceSurge = 0f;
        else _current.Begin(_current.looks[(int)kind], strength, direction);
    }

    /// <param name="share">0 to 1, where 1 is full health.</param>
    public static void SetHealth(float share)
    {
        Load();
        _current._health = share;
    }

    /// <summary>Keeps the poison showing until it is turned off. Show makes it surge.</summary>
    public static void SetPoisoned(bool poisoned)
    {
        Load();
        _current._poisoned = poisoned;
    }

    /// <summary>Shows ice for this long. It melts during the last part of it.</summary>
    public static void Freeze(float seconds)
    {
        Load();
        _current._frozenLeft = seconds;
        _current._iceBreaking = false;
    }

    /// <summary>Gets rid of the ice at once.</summary>
    public static void BreakIce()
    {
        Load();
        _current._frozenLeft = 0f;
        _current._iceBreaking = true;
    }

    private void Awake()
    {
        _dull = new ScreenDullPass(dullShader);
        // Later ones are drawn over earlier ones: poison, ice, dying, then hits.
        _poisonImage = NewImage("Poison", _poisonMaterial = new Material(poisonShader));
        _iceImage = NewImage("Ice", _iceMaterial = new Material(iceShader));
        _heartImage = NewImage("Heartbeat", _heartMaterial = new Material(shader));
        foreach (Look look in looks)
        {
            look.image = NewImage(look.name, look.material = new Material(shader));
            look.material.SetColor(ColorId, look.color);
            look.material.SetColor(InnerColorId, look.innerColor);
            look.material.SetFloat(FlamesId, look.flames);
        }
        for (int i = 0; i < _pointers.Length; i++)
        {
            var p = _pointers[i] = new Pointer { material = new Material(directionShader) };
            p.image = NewImage("Direction", p.material);
            p.material.SetColor(ColorId, directionColor);
            p.material.SetColor(OutlineId, directionOutline);
        }
    }

    private RawImage NewImage(string label, Material material)
    {
        var image = new GameObject(label).AddComponent<RawImage>();
        image.transform.SetParent(transform, false);
        image.raycastTarget = false;
        image.rectTransform.anchorMin = Vector2.zero;
        image.rectTransform.anchorMax = Vector2.one;
        image.rectTransform.sizeDelta = Vector2.zero;
        image.material = material;
        image.enabled = false;
        return image;
    }

    private void Begin(Look look, float strength, Vector3 direction)
    {
        Vector3 from = new Vector3(-direction.x, 0f, -direction.z);
        if (look.pointsAtSource && from.sqrMagnitude > 0.0001f) PointTo(from.normalized);
        look.strength = strength;
        look.left = look.seconds;
        PoseEdges(look);
        look.image.enabled = true;
    }

    private static void PoseEdges(Look look)
    {
        float size = 1f, strength = look.strength;
        if (look.pulses)
        {
            float age = look.seconds - look.left;
            size = age < look.pushInTime
                ? Mathf.Lerp(0.3f, 1f, age / look.pushInTime)
                : Mathf.SmoothStep(1f, 0f, (age - look.pushInTime) / (look.seconds - look.pushInTime));
            size *= look.strength;
            strength = 1f;
        }
        // Full for the first third, then away.
        else strength *= Mathf.Clamp01(look.left / look.seconds * 1.5f);
        look.material.SetVector(ReachId, look.leftRightTopBottom * size);
        look.material.SetFloat(StrengthId, strength);
    }

    private void PointTo(Vector3 from)
    {
        // Another hit from the same place starts that one again. Otherwise the oldest is replaced.
        Pointer use = _pointers[0];
        foreach (Pointer p in _pointers)
        {
            if (p.age < arcTime && Vector3.Dot(p.from, from) > 0.95f) { use = p; break; }
            if (p.age > use.age) use = p;
        }
        use.from = from;
        use.age = 0f;
        Pose(use);
    }

    private void Pose(Pointer p)
    {
        bool arc = showArc && p.age < arcTime, slash = showSlash && p.age < slashTime;
        p.image.enabled = (arc || slash) && Camera.main != null;
        if (!p.image.enabled) return;

        // Seen from above: in front is up the screen, behind is down.
        Transform cam = Camera.main.transform;
        Vector3 ahead = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
        var way = new Vector2(Vector3.Dot(p.from, Vector3.Cross(Vector3.up, ahead)), Vector3.Dot(p.from, ahead)).normalized;
        p.material.SetVector(DirectionId, way);

        // The arc stays whole, then narrows to nothing. The slash shoots in and pulls back out.
        float arcSize = arc ? Mathf.Clamp01((arcTime - p.age) / (arcTime * 0.35f)) : 0f;
        float k = p.age / slashTime;
        float slashSize = slash ? Mathf.Clamp01(Mathf.Min(0.5f + k * 4f, (1f - k) * 1.6f)) : 0f;
        p.material.SetVector(ArcId, new Vector4(arcRadius, arcThickness * 0.5f, arcWidth * 0.5f * Mathf.Deg2Rad, arcSize));
        p.material.SetVector(SlashId, new Vector4(slashLength, slashWidth * 0.5f, slashSize, 0f));
    }

    private bool IsLow(LowHealthLook look)
        => _health <= lowHealth && (lowHealthLook == look || lowHealthLook == LowHealthLook.Both);

    private void Tint()
    {
        float target = IsLow(LowHealthLook.Dull) ? Mathf.Lerp(dullAmount.y, dullAmount.x, _health / Mathf.Max(lowHealth, 0.01f)) : 0f;
        _dullShown = Mathf.MoveTowards(_dullShown, target, Time.deltaTime / Mathf.Max(dullFade, 0.01f));

        // Poison and ice go on top of it, in the same pass.
        float ice = _iceGrown * _iceLeft;
        Color tint = Color.Lerp(Color.white, dullTint, _dullShown) * Color.Lerp(Color.white, poisonTint, _poisonShown) * Color.Lerp(Color.white, iceTint, ice);
        float colorLeft = (1f - dullColorLoss * _dullShown) * (1f - iceColorLoss * ice);
        _dull.Set(_dullShown > 0f || _poisonShown > 0f || ice > 0f, tint, 1f - colorLeft);
    }

    private void Heartbeat()
    {
        bool low = IsLow(LowHealthLook.Heartbeat);
        _heartShown = Mathf.MoveTowards(_heartShown, low ? 1f : 0f, Time.deltaTime * 3f);
        _heartImage.enabled = _heartShown > 0f;
        if (!_heartImage.enabled)
        {
            _beat = 0f;
            return;
        }
        float speed = Mathf.Lerp(heartbeatSpeed.y, heartbeatSpeed.x, _health / Mathf.Max(lowHealth, 0.01f));
        _beat = Mathf.Repeat(_beat + Time.deltaTime * speed / 60f, 1f);
        // A strong beat, then a weaker one close behind it.
        float push = Mathf.Max(Thump(_beat), Thump(_beat - 0.3f) * 0.6f);
        float reach = Mathf.Lerp(heartbeatRest, heartbeatReach, push) * _heartShown;
        _heartMaterial.SetColor(ColorId, heartbeatColor);
        _heartMaterial.SetColor(InnerColorId, heartbeatInnerColor);
        _heartMaterial.SetVector(ReachId, new Vector4(reach, reach, reach * 0.65f, reach * 0.65f));
        _heartMaterial.SetFloat(StrengthId, 1f);
    }

    private void Poison()
    {
        _sinceSurge += Time.deltaTime;
        _poisonShown = Mathf.MoveTowards(_poisonShown, _poisoned ? 1f : 0f, Time.deltaTime / Mathf.Max(_poisoned ? PushIn : poisonFade, 0.01f));
        _poisonImage.enabled = _poisonShown > 0f;
        if (!_poisonImage.enabled) return;
        float surge = _sinceSurge < PushIn
            ? Mathf.SmoothStep(0f, 1f, _sinceSurge / PushIn)
            : Mathf.SmoothStep(1f, 0f, (_sinceSurge - PushIn) / Mathf.Max(poisonSurgeTime, 0.01f));
        _poisonMaterial.SetColor(ColorId, poisonColor);
        _poisonMaterial.SetColor(InnerColorId, poisonDarkColor);
        _poisonMaterial.SetFloat(SizeId, Mathf.Lerp(poisonRest, poisonSurge, surge) * _poisonShown);
        _poisonMaterial.SetVector(WavesId, new Vector4(poisonWaves, Mathf.Max(poisonWaveTime, 0.1f), poisonSolid, 0f));
    }

    private void Ice()
    {
        bool frozen = _frozenLeft > iceMeltTime;
        _frozenLeft -= Time.deltaTime;
        if (_iceBreaking)
        {
            _iceGrown = Mathf.MoveTowards(_iceGrown, 0f, Time.deltaTime / Mathf.Max(iceBreakTime, 0.01f));
            _iceBreaking = _iceGrown > 0f;
        }
        else if (frozen)
        {
            _iceGrown = Mathf.MoveTowards(_iceGrown, 1f, Time.deltaTime / Mathf.Max(iceGrowTime, 0.01f));
            _iceLeft = 1f;
        }
        else
        {
            _iceLeft = Mathf.MoveTowards(_iceLeft, 0f, Time.deltaTime / Mathf.Max(iceMeltTime, 0.01f));
            if (_iceLeft <= 0f) _iceGrown = 0f;
        }
        _iceImage.enabled = _iceGrown > 0f;
        if (!_iceImage.enabled) return;
        _iceMaterial.SetColor(ColorId, iceColor);
        _iceMaterial.SetColor(MiddleColorId, iceMiddleColor);
        _iceMaterial.SetColor(InnerColorId, iceDarkColor);
        float grown = 1f - (1f - _iceGrown) * (1f - _iceGrown); // fastest at the start
        _iceMaterial.SetVector(IceId, new Vector4(grown, _iceLeft, iceSolid, iceCorners));
    }

    // Quickly in, slower out.
    private static float Thump(float t)
        => t < 0f ? 0f : t < 0.08f ? t / 0.08f : Mathf.SmoothStep(1f, 0f, (t - 0.08f) / 0.27f);

    private void Update()
    {
        Heartbeat();
        Poison();
        Ice();
        Tint();
        foreach (Pointer p in _pointers)
        {
            if (!p.image.enabled) continue;
            p.age += Time.deltaTime;
            Pose(p);
        }
        foreach (Look look in looks)
        {
            if (look.left <= 0f) continue;
            look.left -= Time.deltaTime;
            look.image.enabled = look.left > 0f;
            PoseEdges(look);
        }
    }

    private void OnDestroy()
    {
        _dull?.Dispose();
        Destroy(_heartMaterial);
        Destroy(_poisonMaterial);
        Destroy(_iceMaterial);
        foreach (Look look in looks) Destroy(look.material);
        foreach (Pointer p in _pointers) Destroy(p.material);
    }
}
