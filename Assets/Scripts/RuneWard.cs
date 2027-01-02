using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A rune ward (Alex, 2027-01-01): a burning pentagram on the floor. Anyone who steps on it, player or enemy, sets it
/// off: a short wind-up (the lines heat and flicker, the motes thicken), then it flares white-hot and blasts everyone
/// standing on it upward, then goes dark and relights clockwise until it's armed again. Embers rise off it all the
/// time so it can be spotted across a room. A placed object, not a block (DESIGN.md, Hazards).
/// The trigger is a box on this object, on the Ignore Raycast layer so shots pass through it; the sprite lies flat
/// just above the floor.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class RuneWard : MonoBehaviour
{
    private enum State { Armed, WindUp, Flare, Recharge }

    [SerializeField] private SpriteRenderer sprite;
    [SerializeField] private Sprite armedSprite, windUpSprite, flareSprite;
    [Tooltip("Dark, with the lines relighting clockwise from the top: shown in order over Recharge Time.")]
    [SerializeField] private Sprite[] rechargeSprites;

    [Header("Timing")]
    [Tooltip("Seconds from being stepped on to the blast: long enough to jump off if you're quick.")]
    [SerializeField, Min(0f)] private float windUp = 0.8f;
    [SerializeField, Min(0.05f)] private float flareTime = 0.3f;
    [SerializeField, Min(0.1f)] private float rechargeTime = 4f;

    [Header("Blast")]
    [SerializeField, Min(0f)] private float playerDamage = 30f;
    [SerializeField, Min(0f)] private float enemyDamage = 60f;
    [Tooltip("How high the player is thrown (m), as lava's bounce.")]
    [SerializeField, Min(0f)] private float playerBounce = 2.5f;
    [Tooltip("The push given to enemies, as for a shot.")]
    [SerializeField, Min(0f)] private float enemyForce = 400f;
    [Tooltip("How high above the ward the blast reaches.")]
    [SerializeField, Min(0.5f)] private float blastHeight = 2.5f;

    [Header("Motes")]
    [SerializeField] private Material moteMaterial;
    [SerializeField, ColorUsage(false)] private Color moteLight = new Color32(255, 214, 120, 255);
    [SerializeField, ColorUsage(false)] private Color moteMid = new Color32(240, 110, 40, 255);
    [Tooltip("Motes a second while armed; more during the wind-up, a few while recharging.")]
    [SerializeField, Min(0f)] private float moteRate = 7f;
    [SerializeField, Min(0.1f)] private float moteRise = 2.2f;
    [Tooltip("Motes a second shooting up during the wind-up, to telegraph the hit (Alex: about the old blast's amount).")]
    [SerializeField, Min(0f)] private float windUpMotes = 110f;
    [Tooltip("Embers thrown up at once by the blast, through the pillar.")]
    [SerializeField, Min(0)] private int burstCount = 40;

    [Header("Pillar and smoke")]
    [Tooltip("The column of flame at the blast (WardPillar.shader on Resources/WardPillar): how tall, how wide, how long.")]
    [SerializeField, Min(0.5f)] private float pillarHeight = 4.2f;
    [SerializeField, Min(0.1f)] private float pillarRadius = 0.7f;
    [SerializeField, Min(0.05f)] private float pillarTime = 0.5f;
    [Tooltip("Smoke puffing out from the pillar's base as it shoots up, then floating up (Alex, 2027-01-01).")]
    [SerializeField, Min(0)] private int smokeCount = 26;
    [SerializeField, Min(0.1f)] private float smokeTime = 1.6f;
    // Renamed from smokeLight/smokeDark (Alex, 2027-01-01): an open Editor kept the first, brown defaults in memory.
    [SerializeField, ColorUsage(false)] private Color smokeWhite = new Color32(236, 236, 240, 255);
    [SerializeField, ColorUsage(false)] private Color smokeGrey = new Color32(170, 170, 178, 255);
    [Tooltip("How much bigger the pentagram swells at the blast, settling over Flare Time.")]
    [SerializeField, Min(1f)] private float flarePop = 1.35f;
    [Tooltip("Screen shake at the blast for a player standing on it, fading to nothing by Shake Reach metres away.")]
    [SerializeField, Range(0f, 1f)] private float blastShake = 0.6f;
    [SerializeField, Min(1f)] private float shakeReach = 12f;

    private State _state = State.Armed;
    private float _windUpEmit;
    private Vector3 _spriteSize = Vector3.one;
    private float _t;
    private BoxCollider _box;
    private ParticleSystem _motes, _smoke;
    private MeshRenderer _pillar;
    private float _pillarAge = -1f;
    private bool _smoked;
    private static Mesh _pillarMesh;
    private static Material _pillarMat;
    private static MaterialPropertyBlock _pillarBlock;
    private static readonly int PillarId = Shader.PropertyToID("_Pillar"), BurnId = Shader.PropertyToID("_Burn");
    private readonly HashSet<Transform> _hit = new HashSet<Transform>();
    private static readonly Collider[] Overlap = new Collider[32];

    private void Awake()
    {
        _box = GetComponent<BoxCollider>();
        _box.isTrigger = true;
        _motes = MakeMotes();
        _smoke = MakeSmoke();
        if (sprite != null) _spriteSize = sprite.transform.localScale;
        Show(armedSprite);
    }

    private void OnTriggerStay(Collider other)
    {
        if (_state != State.Armed || !Sets(other)) return;
        _state = State.WindUp; _t = 0f; _windUpEmit = 0f;
    }

    // The player and enemies set it off; shots, pickups and corpses don't.
    private static bool Sets(Collider c) =>
        c.GetComponentInParent<PlayerStats>() != null || c.GetComponentInParent<Enemy>() != null;

    private void Update()
    {
        _t += Time.deltaTime;
        StepPillar(Time.deltaTime);
        switch (_state)
        {
            case State.WindUp:
                // Flickers between hot and armed, faster as it builds.
                float k = _t / Mathf.Max(0.01f, windUp);
                float period = Mathf.Lerp(0.12f, 0.04f, k);
                Show(Mathf.Repeat(_t, period) < period * 0.6f ? windUpSprite : armedSprite);
                // A fountain of motes shooting up off the lines, thickening as it builds.
                // Starts as a trickle and builds, so the last moment before the blast stands out.
                _windUpEmit += windUpMotes * Mathf.Lerp(0.15f, 1.5f, k * k) * Time.deltaTime;
                for (; _windUpEmit >= 1f; _windUpEmit -= 1f) Spark(Random.Range(1.5f, 4.5f), 0.3f, Random.Range(0.35f, 0.7f), 0.45f);
                if (_t >= windUp) Blast();
                break;
            case State.Flare:
                if (sprite != null) sprite.transform.localScale = _spriteSize * Mathf.Lerp(flarePop, 1f, Mathf.Clamp01(_t / flareTime));
                if (_t >= flareTime) { _state = State.Recharge; _t = 0f; SetRate(moteRate * 0.2f); }
                break;
            case State.Recharge:
                if (rechargeSprites != null && rechargeSprites.Length > 0)
                    Show(rechargeSprites[Mathf.Min(rechargeSprites.Length - 1, (int)(_t / rechargeTime * rechargeSprites.Length))]);
                if (_t >= rechargeTime) { _state = State.Armed; _t = 0f; Show(armedSprite); SetRate(moteRate); }
                break;
        }
    }

    private void Blast()
    {
        _state = State.Flare; _t = 0f;
        Show(flareSprite);
        SetRate(moteRate);
        if (_motes != null) Burst();
        StartPillar();
        var cam = Camera.main;
        if (cam != null)
        {
            float d = Vector3.Distance(cam.transform.position, transform.position);
            float shake = blastShake * Mathf.Clamp01(1f - (d - 1.5f) / shakeReach);
            if (shake > 0.01f) ScreenShake.Add(shake);
        }

        Vector3 half = Vector3.Scale(_box.size, transform.lossyScale) * 0.5f;
        half.y = blastHeight * 0.5f;
        Vector3 centre = transform.TransformPoint(_box.center); centre.y = transform.position.y + half.y;
        int n = Physics.OverlapBoxNonAlloc(centre, half, Overlap, transform.rotation, ~0, QueryTriggerInteraction.Collide);
        _hit.Clear();
        for (int i = 0; i < n; i++)
        {
            var c = Overlap[i];
            var stats = c.GetComponentInParent<PlayerStats>();
            if (stats != null)
            {
                if (!_hit.Add(stats.transform)) continue;
                stats.TakeDamage(playerDamage, Vector3.up, ScreenFeedback.Kind.Lava);
                var fpc = stats.GetComponent<FirstPersonController>();
                if (fpc != null) fpc.Bounce(playerBounce);
                continue;
            }
            var enemy = c.GetComponentInParent<Enemy>();
            if (enemy != null && _hit.Add(enemy.transform))
                enemy.TakeDamage(enemyDamage, enemy.transform.position, Vector3.up, enemyForce);
        }
    }

    private void Show(Sprite s) { if (sprite != null && s != null) sprite.sprite = s; }

    private void SetRate(float r) { if (_motes != null) { var e = _motes.emission; e.rateOverTime = r; } }

    // Embers shooting up through the pillar.
    private void Burst()
    {
        for (int i = 0; i < burstCount; i++)
            Spark(Random.value < 0.3f ? Random.Range(8f, 12f) : Random.Range(4f, 8f), 1.2f, Random.Range(0.6f, 1.3f), 0.35f);
    }

    // The column of flame: an open cylinder on the pentagram, drawn by WardPillar.shader, living Pillar Time.
    private void StartPillar()
    {
        _pillarAge = 0f; _smoked = false;
        if (_pillar == null)
        {
            if (_pillarMat == null) _pillarMat = Resources.Load<Material>("WardPillar");
            if (_pillarMat == null) return;
            var go = new GameObject("Pillar");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = PillarMesh();
            _pillar = go.AddComponent<MeshRenderer>();
            _pillar.sharedMaterial = _pillarMat;
            _pillar.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _pillar.receiveShadows = false;
        }
        var t = _pillar.transform;
        t.position = transform.position;
        t.rotation = Quaternion.identity;
        t.localScale = Vector3.one;
        t.localScale = new Vector3(pillarRadius / t.lossyScale.x, pillarHeight / t.lossyScale.y, pillarRadius / t.lossyScale.z);
        _pillar.enabled = true;
        StepPillar(0f);
    }

    private void StepPillar(float dt)
    {
        if (_pillarAge < 0f) return;
        _pillarAge += dt;
        float k = _pillarAge / pillarTime;
        if (!_smoked) { _smoked = true; Smoke(); }
        if (k >= 1f) { _pillarAge = -1f; if (_pillar != null) _pillar.enabled = false; return; }
        if (_pillar == null) return;
        if (_pillarBlock == null) _pillarBlock = new MaterialPropertyBlock();
        Vector3 p = transform.position;
        _pillarBlock.SetVector(PillarId, new Vector4(p.x, p.y, p.z, pillarRadius));
        _pillarBlock.SetVector(BurnId, new Vector4(pillarHeight, k, Time.time, 0f));
        _pillar.SetPropertyBlock(_pillarBlock);
    }

    private static Mesh PillarMesh()
    {
        if (_pillarMesh != null) return _pillarMesh;
        const int N = 48;
        var v = new Vector3[(N + 1) * 2];
        var t = new int[N * 6];
        for (int i = 0; i <= N; i++)
        {
            float a = i * Mathf.PI * 2f / N;
            v[i * 2] = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            v[i * 2 + 1] = new Vector3(Mathf.Cos(a), 1f, Mathf.Sin(a));
        }
        for (int i = 0; i < N; i++)
        {
            int k = i * 2;
            t[i * 6] = k; t[i * 6 + 1] = k + 1; t[i * 6 + 2] = k + 2;
            t[i * 6 + 3] = k + 1; t[i * 6 + 4] = k + 3; t[i * 6 + 5] = k + 2;
        }
        _pillarMesh = new Mesh { name = "WardPillar", vertices = v, triangles = t };
        _pillarMesh.bounds = new Bounds(new Vector3(0f, 0.5f, 0f), new Vector3(2f, 1f, 2f));
        return _pillarMesh;
    }

    // The puff as the pillar shoots up: grey blobs bursting out low from its base, slowed by drag, then floating up
    // (negative gravity) and shrinking away in steps.
    private void Smoke()
    {
        if (_smoke == null) return;
        for (int i = 0; i < smokeCount; i++)
        {
            float a = Random.value * Mathf.PI * 2f, v = Random.Range(2.5f, 5f);
            var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            var p = new ParticleSystem.EmitParams
            {
                position = transform.position + dir * Random.Range(0.3f, pillarRadius) + Vector3.up * Random.Range(0.1f, 0.6f),
                velocity = dir * v + Vector3.up * Random.Range(0f, 0.3f),
                startColor = Random.value < 0.55f ? smokeGrey : smokeWhite,
                startSize = DITHER_DOT * 8f * Random.Range(0.8f, 1.3f),
                startLifetime = smokeTime * Random.Range(0.6f, 1f),
                applyShapeToPosition = false,
            };
            _smoke.Emit(p, 1);
        }
    }

    private const float DITHER_DOT = 0.09375f;

    private static Material _smokeMat;

    private ParticleSystem MakeSmoke()
    {
        if (_smokeMat == null) _smokeMat = Resources.Load<Material>("WardSmoke");
        if (_smokeMat == null) return null;
        var go = new GameObject("Smoke");
        go.transform.SetParent(transform, false);
        go.transform.rotation = Quaternion.identity;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false; main.playOnAwake = false;
        main.startSpeed = 0f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 200;
        main.gravityModifier = -0.12f;   // floats up once the drag has stopped it
        var emission = ps.emission; emission.enabled = false;
        var shape = ps.shape; shape.enabled = false;
        // Rolls out fast, then the drag stops it and it rises.
        var limit = ps.limitVelocityOverLifetime; limit.enabled = true; limit.limit = 100f; limit.dampen = 0f; limit.drag = 2.5f; limit.multiplyDragByParticleSize = false; limit.multiplyDragByParticleVelocity = false;
        var vel = ps.velocityOverLifetime;
        vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        var noise = ps.noise; noise.enabled = true; noise.strength = 0.3f; noise.frequency = 0.6f; noise.scrollSpeed = 0.2f;
        // Each puff swells a little and thins away (the shader dithers it by the alpha).
        var size = ps.sizeOverLifetime; size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(0.3f, 1f), new Keyframe(1f, 1.3f)));
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.35f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = _smokeMat;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.SetActiveVertexStreams(new List<ParticleSystemVertexStream> { ParticleSystemVertexStream.Position,
            ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV, ParticleSystemVertexStream.StableRandomX });
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return ps;
    }

    // One spark from somewhere on the ward, going up at `up` m/s with a little sideways drift.
    private void Spark(float up, float side, float life, float spread)
    {
        if (_motes == null) return;
        Vector3 half = Vector3.Scale(_box.size, transform.lossyScale) * spread;
        var p = new ParticleSystem.EmitParams
        {
            position = transform.position + new Vector3(Random.Range(-half.x, half.x), 0.05f, Random.Range(-half.z, half.z)),
            velocity = new Vector3(Random.Range(-side, side), up, Random.Range(-side, side)),
            startColor = Random.value < 0.6f ? moteLight : moteMid,
            startLifetime = life,
            applyShapeToPosition = false,
        };
        _motes.Emit(p, 1);
    }

    // Embers rising off the ward, built like the poison pool's motes (Lava.cs): square dither dots that waver and wink out.
    private ParticleSystem MakeMotes()
    {
        if (moteMaterial == null) return null;
        var go = new GameObject("Motes");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = Vector3.up * 0.05f;
        go.transform.rotation = Quaternion.identity;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        float life = 1.6f;
        var main = ps.main;
        main.duration = 5f; main.loop = true; main.prewarm = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
        main.startSpeed = 0f;
        main.startSize = 0.094f;   // one DITHER_DOT, as the pools
        main.startColor = new ParticleSystem.MinMaxGradient(moteLight, moteMid);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 600;
        var emission = ps.emission; emission.rateOverTime = moteRate;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        float d = Mathf.Max(_box.size.x, _box.size.z) * 0.75f;
        shape.scale = new Vector3(d, 0.01f, d);
        var vel = ps.velocityOverLifetime;
        vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
        float up = moteRise / life;
        vel.x = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
        vel.y = new ParticleSystem.MinMaxCurve(up * 0.6f, up * 1.2f);
        vel.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
        var noise = ps.noise; noise.enabled = true; noise.strength = 0.2f; noise.frequency = 0.8f; noise.scrollSpeed = 0.3f;
        var size = ps.sizeOverLifetime; size.enabled = true;
        var curve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.75f, 1f), new Keyframe(0.76f, 0.66f), new Keyframe(0.9f, 0.66f), new Keyframe(0.91f, 0f));
        for (int i = 0; i < curve.length; i++) { var kf = curve[i]; kf.inTangent = float.PositiveInfinity; kf.outTangent = float.PositiveInfinity; curve.MoveKey(i, kf); }
        size.size = new ParticleSystem.MinMaxCurve(1f, curve);
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = moteMaterial;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        ps.Play();
        return ps;
    }

    private void OnDrawGizmosSelected()
    {
        var b = GetComponent<BoxCollider>(); if (b == null) return;
        Gizmos.color = new Color(1f, 0.45f, 0.15f, 0.6f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(b.center + Vector3.up * (blastHeight * 0.5f - b.center.y), new Vector3(b.size.x, blastHeight, b.size.z));
    }
}
