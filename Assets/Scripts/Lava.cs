using UnityEngine;

/// <summary>
/// The surface of a lava pool. VoxelLevel adds these when it bakes; the numbers are in LavaSettings.
/// It's an ordinary solid collider, so shots hit it. The player and enemies check what they land on.
/// </summary>
public class Lava : MonoBehaviour
{
    public LavaSettings settings;

    public float SurfaceHeight => GetComponent<Collider>().bounds.max.y;

    // Motes drifting up off the surface, if the settings ask for them: one dither dot square, in the pool's colors,
    // wavering a little as they rise and winking out.
    private void Start()
    {
        if (settings == null || settings.moteRate <= 0f || settings.moteMaterial == null) return;
        Bounds b = GetComponent<Collider>().bounds;
        var go = new GameObject("Motes");
        go.transform.SetParent(transform, false);
        go.transform.position = new Vector3(b.center.x, b.max.y + 0.05f, b.center.z);
        go.transform.rotation = Quaternion.identity;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        float cells = b.size.x * b.size.z / 9f;
        float life = 2.2f;
        var main = ps.main;
        main.duration = 5f;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
        main.startSpeed = 0f;
        main.startSize = 0.094f;   // one DITHER_DOT
        main.startColor = new ParticleSystem.MinMaxGradient(settings.moteLight, settings.moteMid);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = Mathf.CeilToInt(settings.moteRate * cells * life * 1.5f) + 4;
        var emission = ps.emission;
        emission.rateOverTime = settings.moteRate * cells;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(b.size.x - 0.3f, 0.01f, b.size.z - 0.3f);
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        float up = settings.moteRise / life;
        vel.x = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
        vel.y = new ParticleSystem.MinMaxCurve(up * 0.6f, up * 1.2f);
        vel.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.15f;
        noise.frequency = 0.8f;
        noise.scrollSpeed = 0.3f;
        // Full size most of their life, then gone in a couple of steps.
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        var curve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.75f, 1f), new Keyframe(0.76f, 0.66f), new Keyframe(0.9f, 0.66f), new Keyframe(0.91f, 0f));
        for (int i = 0; i < curve.length; i++) { AnimationUtility_SetConstant(curve, i); }
        size.size = new ParticleSystem.MinMaxCurve(1f, curve);
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = settings.moteMaterial;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        ps.Play();
    }

    // Steps rather than slopes between keys.
    private static void AnimationUtility_SetConstant(AnimationCurve c, int i)
    {
        var k = c[i];
        k.inTangent = float.PositiveInfinity;
        k.outTangent = float.PositiveInfinity;
        c.MoveKey(i, k);
    }

    public void Splash(Vector3 position)
    {
        position.y = SurfaceHeight + 0.05f;
        if (settings.splash != null) Instantiate(settings.splash, position, settings.splash.transform.rotation);
    }
}
