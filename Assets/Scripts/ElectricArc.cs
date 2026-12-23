using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A jagged arc from a hit to a real surface nearby. It reaches out in a few quick steps, flashes when it
/// lands (throwing sparks off that surface), then dims and is gone. Its kinks change every 1/20 s so it
/// crackles. Both ends are real points in the world, so nothing sinks into the floor. Pooled.
/// Drawn as world pixels by ArcPixels: a core of dots along the path and a darker glow of bigger dots behind.
/// </summary>
public class ElectricArc : MonoBehaviour
{
    private const float StepTime = 1f / 30f, JagTime = 1f / 20f;
    private const int GrowSteps = 3;
    private const float FlashTime = 0.05f, HoldTime = 0.07f, DimTime = 0.06f;

    private static readonly Stack<ElectricArc> Pool = new();
    private static Transform _root;

    private Material _material;
    private float _width;
    private static readonly List<Vector3Int> Cells = new();
    private Vector3 _from, _to, _normal;
    private Vector3[] _points = new Vector3[16];
    private Vector3[] _drawn = new Vector3[16];
    private int _count;
    private float _age, _delay, _nextJag;
    private bool _landed;
    private Color _light, _mid, _dark;
    private ElectricSparks _sparks;
    private int _landingSparks;
    private System.Action _onLand;

    public static void Strike(Vector3 from, Vector3 to, Vector3 normal, float delay, Material material, ElectricColors colors,
                              float width, ElectricSparks sparks, int landingSparks, System.Action onLand = null)
    {
        ElectricArc arc = null;
        while (Pool.Count > 0 && arc == null) arc = Pool.Pop();   // ones from an unloaded scene are gone
        if (arc == null) arc = Create(material);
        arc.gameObject.SetActive(true);
        arc._material = material;
        arc.Begin(from, to, normal, delay, colors, width, sparks, landingSparks, onLand);
    }

    private static ElectricArc Create(Material material)
    {
        if (_root == null) _root = new GameObject("Electric Arcs").transform;
        var go = new GameObject("Arc");
        go.transform.SetParent(_root, false);
        return go.AddComponent<ElectricArc>();
    }

    private void Begin(Vector3 from, Vector3 to, Vector3 normal, float delay, ElectricColors colors, float width,
                       ElectricSparks sparks, int landingSparks, System.Action onLand)
    {
        _onLand = onLand;
        _from = from; _to = to; _normal = normal;
        _delay = delay; _age = 0f; _nextJag = 0f; _landed = false;
        _sparks = sparks; _landingSparks = landingSparks;
        ElectricPalette.Get(colors, out _light, out _mid, out _dark);
        _count = Mathf.Clamp(Mathf.RoundToInt(Vector3.Distance(from, to) / 0.22f) + 1, 4, _points.Length);
        _width = width;
    }

    private void Jag()
    {
        Vector3 along = _to - _from;
        float length = along.magnitude;
        Vector3 dir = along / Mathf.Max(length, 0.001f);
        float amount = Mathf.Min(0.22f, length * 0.12f);
        for (int i = 0; i < _count; i++)
        {
            float t = i / (_count - 1f);
            Vector3 p = _from + along * t;
            if (i > 0 && i < _count - 1)
            {
                Vector3 side = Vector3.ProjectOnPlane(Random.onUnitSphere, dir).normalized;
                p += side * (amount * Random.Range(0.3f, 1f) * Mathf.Sqrt(Mathf.Sin(Mathf.PI * t)));
            }
            _points[i] = p;
        }
    }

    private void Update()
    {
        _age += Time.deltaTime;
        float t = _age - _delay;
        if (t < 0f) return;
        if (t >= _nextJag) { Jag(); _nextJag = t + JagTime; }

        float grown = GrowSteps * StepTime;
        if (t < grown)
        {
            // Reaching out: a third of the way each step, with a bright tip.
            float reach = (Mathf.Floor(t / StepTime) + 1f) / GrowSteps;
            Draw(reach, _mid, _light, _dark);
            return;
        }
        if (!_landed)
        {
            _landed = true;
            if (_sparks != null && _landingSparks > 0) _sparks.Burst(_to + _normal * 0.05f, _normal, _landingSparks, 3.5f, 0.8f, 1f);
            var land = _onLand;
            _onLand = null;
            land?.Invoke();
        }
        float after = t - grown;
        if (after < FlashTime) Draw(1f, _light, _light, _mid);
        else if (after < FlashTime + HoldTime) Draw(1f, _mid, _mid, _dark);
        else if (after < FlashTime + HoldTime + DimTime) Draw(1f, _dark, _dark, Color.clear);
        else
        {
            gameObject.SetActive(false);
            Pool.Push(this);
        }
    }

    private void Draw(float reach, Color body, Color tip, Color glow)
    {
        float f = reach * (_count - 1);
        int whole = Mathf.Min(Mathf.FloorToInt(f), _count - 1);
        int n = 0;
        for (int i = 0; i <= whole; i++) _drawn[n++] = _points[i];
        if (whole < _count - 1 && f > whole) _drawn[n++] = Vector3.Lerp(_points[whole], _points[whole + 1], f - whole);
        if (n < 2) return;

        // Walk the path in half-dot steps and keep each grid cell it enters once: a connected staircase of dots.
        Cells.Clear();
        var last = new Vector3Int(int.MinValue, 0, 0);
        const float step = ArcPixels.Dot * 0.5f;
        for (int i = 0; i < n - 1; i++)
        {
            Vector3 a = _drawn[i], b = _drawn[i + 1];
            float len = Vector3.Distance(a, b);
            int steps = Mathf.Max(1, Mathf.CeilToInt(len / step));
            for (int s = 0; s <= steps; s++)
            {
                var c = ArcPixels.Cell(Vector3.Lerp(a, b, s / (float)steps));
                if (c != last) { Cells.Add(c); last = c; }
            }
        }
        float core = Mathf.Max(1f, Mathf.Round(_width / ArcPixels.Dot)) * ArcPixels.Dot;
        float halo = core + ArcPixels.Dot;
        int tipFrom = Cells.Count - 2;
        for (int i = 0; i < Cells.Count; i++)
        {
            Vector3 at = ArcPixels.Centre(Cells[i]);
            ArcPixels.Add(at, i >= tipFrom ? tip : body, core, false, _material);
            if (glow.a > 0f && (i & 1) == 0) ArcPixels.Add(at, glow, halo, true, _material);
        }
    }
}
