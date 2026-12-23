using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ice drawn as world pixels through ArcPixels: crystal spikes (Spike), and bursts of shards that fly, fall,
/// bounce off the floor and walls and melt away (Burst, which makes one of these to run them). Used by the ice
/// potion's spikes and by enemies killed while frozen.
/// </summary>
public class IceShards : MonoBehaviour
{
    public struct Look
    {
        public Color light, mid, dark;
        public Material material;
    }

    private struct Shard { public Vector3 at, velocity; public float age, life; public Color color; public bool big; }

    private const float Gravity = 16f;
    private static readonly LayerMask Surfaces = (1 << 0) | (1 << 3);

    private readonly List<Shard> _shards = new();
    private Look _look;

    /// <summary>Shards thrown out from a point, mostly up and out, at about this speed.</summary>
    public static void Burst(in Look look, Vector3 at, int count, float speed, Vector3 spread)
    {
        if (look.material == null || count <= 0) return;
        var go = new GameObject("Ice Shards");
        var shards = go.AddComponent<IceShards>();
        shards._look = look;
        for (int i = 0; i < count; i++)
        {
            Vector3 start = at + Vector3.Scale(Random.insideUnitSphere, spread);
            Vector3 v = (Random.onUnitSphere + Vector3.up * 0.8f).normalized * (speed * Random.Range(0.4f, 1f));
            float pick = Random.value;
            shards._shards.Add(new Shard
            {
                at = start, velocity = v, life = Random.Range(0.8f, 1.6f),
                color = pick < 0.3f ? look.light : pick < 0.75f ? look.mid : look.dark,
                big = Random.value < 0.3f
            });
        }
    }

    private void Update()
    {
        float dot = ArcPixels.Dot;
        for (int i = _shards.Count - 1; i >= 0; i--)
        {
            var s = _shards[i];
            s.age += Time.deltaTime;
            if (s.age >= s.life) { _shards.RemoveAt(i); continue; }
            s.velocity += Vector3.down * (Gravity * Time.deltaTime);
            Vector3 step = s.velocity * Time.deltaTime;
            if (Physics.Raycast(s.at, step, out RaycastHit hit, step.magnitude + 0.02f, Surfaces, QueryTriggerInteraction.Ignore))
            {
                // Skitters off whatever it hits.
                s.velocity = Vector3.Reflect(s.velocity, hit.normal) * 0.4f;
                s.at = hit.point + hit.normal * 0.03f;
            }
            else s.at += step;
            _shards[i] = s;
            // Melts away at the end: drawn every other frame, then not at all.
            if (s.age > s.life * 0.75f && (Time.frameCount + i) % 2 == 0) continue;
            ArcPixels.Add(s.at, s.color, s.big ? dot * 2f : dot, false, _look.material);
        }
        if (_shards.Count == 0) Destroy(gameObject);
    }

    /// <summary>
    /// A crystal spike standing at baseAt along axis: a ribbon of dots facing the camera, tapering to a point,
    /// its sides lit and shadowed so it reads as faceted. grow 0 to 1 as it shoots up out of the floor.
    /// </summary>
    public static void Spike(in Look look, Camera cam, Vector3 baseAt, Vector3 axis, float length, float halfWidth, float grow, float seed)
    {
        if (cam == null || look.material == null || grow <= 0f) return;
        float dot = ArcPixels.Dot;
        Vector3 side = Vector3.Cross(axis, cam.transform.forward);
        if (side.sqrMagnitude < 0.0001f) side = cam.transform.right;
        side.Normalize();
        // The lit side faces up and towards the camera's right, the same for every spike.
        if (Vector3.Dot(side, cam.transform.right + Vector3.up * 0.3f) < 0f) side = -side;
        Vector3 toward = -cam.transform.forward;
        int rows = Mathf.Max(2, Mathf.RoundToInt(length * grow / dot));
        // Now and then a glint runs up the lit edge.
        float glint = Mathf.Repeat(Time.time * 0.9f + seed, 3f) * rows;
        for (int j = 0; j < rows; j++)
        {
            float t = j / (float)rows;
            float w = halfWidth * (1f - t);
            int hi = Mathf.RoundToInt(w), lo = -hi;
            for (int k = lo; k <= hi; k++)
            {
                Color c;
                if (k == hi && Mathf.Abs(j - glint) < 1.5f) c = look.light;
                else if (k > 0) c = k == hi ? look.light : look.mid;   // the lit face
                else if (k == 0) c = look.mid;
                else c = look.dark;                                     // the shadowed face
                if (j == rows - 1) c = look.light;                     // the tip
                Vector3 at = baseAt + axis * ((j + 0.5f) * dot) + side * (k * dot) + toward * (k > 0 ? 0.01f : 0f);
                ArcPixels.Add(at, c, dot, false, look.material);
            }
        }
    }
}
