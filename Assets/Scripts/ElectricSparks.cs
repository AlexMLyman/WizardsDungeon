using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Sparks that fly, fall and bounce off the level, crackling between the light and middle tones before
/// going dark. Each bounce may pop a tiny zap (the Zaps sub-emitter). One copy of each sparks prefab is made
/// per scene and every hit adds its sparks to it, so hits never create particle systems of their own.
/// </summary>
public class ElectricSparks : MonoBehaviour
{
    [SerializeField] private ParticleSystem sparks;
    [Tooltip("Sub-emitter that pops on a bounce. Optional.")]
    [SerializeField] private ParticleSystem zaps;

    private static readonly Dictionary<ElectricSparks, ElectricSparks> Shared = new();
    private ElectricColors _colors;
    private bool _colored;

    /// <summary>This scene's copy of the given sparks prefab, in the given colors.</summary>
    public static ElectricSparks For(ElectricSparks prefab, ElectricColors colors)
    {
        if (prefab == null) return null;
        if (!Shared.TryGetValue(prefab, out var live) || live == null)
        {
            live = Instantiate(prefab);
            live.name = prefab.name + " (shared)";
            Shared[prefab] = live;
        }
        live.SetColors(colors);
        return live;
    }

    private void Awake()
    {
        sparks.Play(true);
    }

    private void SetColors(ElectricColors colors)
    {
        if (_colored && colors == _colors) return;
        _colored = true;
        _colors = colors;
        ElectricPalette.Get(colors, out Color light, out Color mid, out Color dark);
        // Hard steps, no blending: crackles light/middle, settles on middle, then goes dark.
        var g = new Gradient { mode = GradientMode.Fixed };
        g.SetKeys(
            new[]
            {
                new GradientColorKey(light, 0.08f), new GradientColorKey(mid, 0.15f), new GradientColorKey(light, 0.22f),
                new GradientColorKey(mid, 0.3f), new GradientColorKey(light, 0.36f), new GradientColorKey(mid, 0.62f),
                new GradientColorKey(dark, 1f),
            },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        var col = sparks.colorOverLifetime;
        col.enabled = true;
        col.color = g;
        if (zaps != null)
        {
            var main = zaps.main;
            main.startColor = new ParticleSystem.MinMaxGradient(light, mid);
        }
    }

    /// <summary>
    /// Throws count sparks from position, mostly along direction (spread 0 is a tight jet, 1 is any way at
    /// all), at up to speed m/s, plus up to lift m/s upwards.
    /// </summary>
    public void Burst(Vector3 position, Vector3 direction, int count, float speed, float spread, float lift)
    {
        var e = new ParticleSystem.EmitParams { position = position, applyShapeToPosition = false };
        Vector3 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.up;
        for (int i = 0; i < count; i++)
        {
            Vector3 v = Vector3.Slerp(dir, Random.onUnitSphere, spread * Random.value).normalized;
            e.velocity = v * (speed * Random.Range(0.45f, 1f)) + Vector3.up * (lift * Random.Range(0.3f, 1f));
            sparks.Emit(e, 1);
        }
    }
}
