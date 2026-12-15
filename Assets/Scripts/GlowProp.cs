using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// A torch, lantern or brazier. Plays its flame frames and fakes its light, with no Light component:
/// EnvironmentTile.shader tints the tiles near `flame`, and a halo quad (GlowHalo.shader) sits around it.
/// Color and overall strength are set in one place, on EnvironmentPalette.
/// </summary>
[ExecuteAlways]
public class GlowProp : MonoBehaviour
{
    private const int MaxLights = 12; // same as MAX_GLOWS in EnvironmentTile.shader

    private static readonly int GlowPosId = Shader.PropertyToID("_GlowPos");
    private static readonly int GlowStrengthId = Shader.PropertyToID("_GlowStrength");
    private static readonly int GlowCountId = Shader.PropertyToID("_GlowCount");

    private static readonly List<GlowProp> All = new List<GlowProp>();
    private static readonly Vector4[] Positions = new Vector4[MaxLights];
    private static readonly float[] Strengths = new float[MaxLights];
    private static Vector3 _sortFrom;
    private static readonly System.Comparison<GlowProp> ByDistance =
        (a, b) => a.SqrDistance.CompareTo(b.SqrDistance);

    [Header("Light")]
    [Tooltip("Where the light comes from. The halo is usually on this object too.")]
    [SerializeField] private Transform flame;
    [Tooltip("How far the light reaches, in meters.")]
    [SerializeField, Min(0.1f)] private float radius = 4f;
    [SerializeField, Range(0f, 1f)] private float strength = 1f;
    [Tooltip("How much the reach wavers while playing.")]
    [SerializeField, Range(0f, 0.3f)] private float flicker = 0.06f;
    [SerializeField] private float flickerSpeed = 5f;

    [Header("Flame animation")]
    [SerializeField] private SpriteRenderer sprite;
    [SerializeField] private Sprite[] frames;
    [SerializeField] private float framesPerSecond = 10f;

    private float _phase, _waver = 1f;

    private Vector3 FlamePosition => flame != null ? flame.position : transform.position;
    private float SqrDistance => (FlamePosition - _sortFrom).sqrMagnitude;

    private void OnEnable()
    {
        _phase = Random.value * 100f; // so neighbours don't flicker together
        _waver = 1f;
        if (All.Count == 0) RenderPipelineManager.beginCameraRendering += Upload;
        All.Add(this);
    }

    private void OnDisable()
    {
        All.Remove(this);
        if (All.Count > 0) return;
        RenderPipelineManager.beginCameraRendering -= Upload;
        Shader.SetGlobalFloat(GlowCountId, 0f);
    }

    private void Update()
    {
        if (!Application.isPlaying) return;
        float t = Time.time + _phase;
        _waver = 1f + (Mathf.PerlinNoise(t * flickerSpeed, _phase) * 2f - 1f) * flicker;
        if (sprite != null && frames != null && frames.Length > 0)
            sprite.sprite = frames[(int)(t * framesPerSecond) % frames.Length];
    }

    // The shader takes a limited number of lights, so each camera gets the ones nearest to it. The
    // farthest fade out as the first one left out comes as close as they are, so nothing pops.
    private static void Upload(ScriptableRenderContext context, Camera camera)
    {
        _sortFrom = camera.transform.position;
        int count = Mathf.Min(All.Count, MaxLights);
        float cutoff = float.MaxValue;
        if (All.Count > MaxLights)
        {
            All.Sort(ByDistance);
            cutoff = Mathf.Sqrt(All[MaxLights].SqrDistance);
        }
        for (int i = 0; i < count; i++)
        {
            GlowProp g = All[i];
            Vector3 p = g.FlamePosition;
            Positions[i] = new Vector4(p.x, p.y, p.z, g.radius * g._waver);
            Strengths[i] = g.strength * Mathf.Clamp01((cutoff - Mathf.Sqrt(g.SqrDistance)) / 4f);
        }
        Shader.SetGlobalVectorArray(GlowPosId, Positions);
        Shader.SetGlobalFloatArray(GlowStrengthId, Strengths);
        Shader.SetGlobalFloat(GlowCountId, count);
    }
}
