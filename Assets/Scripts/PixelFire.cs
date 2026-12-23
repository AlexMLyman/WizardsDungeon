using UnityEngine;

/// <summary>
/// Pixel flames drawn as world pixels through ArcPixels: a column of dots facing the camera, wide at the base
/// and tapering to a swaying tip, hot at the bottom and dark at the top, flickering frame to frame. Used by the
/// fire potion's flames and by enemies on fire.
/// </summary>
public static class PixelFire
{
    public struct Look
    {
        public Color light, mid, dark;
        public Material material;
        public float flicker;   // frames a second
        public float sway;      // how far the tip sways, in dots
    }

    public static int Frame(in Look look) => Mathf.FloorToInt(Time.time * look.flicker);

    /// <summary>One flame standing at baseAt. size 1 is a full flame; it shrinks to nothing at 0.</summary>
    public static void Column(in Look look, Camera cam, Vector3 baseAt, float height, float halfWidth, float seed, float size)
    {
        if (size <= 0.02f || cam == null || look.material == null) return;
        Vector3 right = Vector3.ProjectOnPlane(cam.transform.right, Vector3.up);
        if (right.sqrMagnitude < 0.0001f) return;
        right.Normalize();
        Vector3 toward = Vector3.ProjectOnPlane(-cam.transform.forward, Vector3.up).normalized;
        float dot = ArcPixels.Dot;
        int frame = Frame(look);
        int salt = Mathf.FloorToInt(seed * 1000f);
        float flick = 0.8f + 0.35f * ElectricBomb.Hash(salt, frame);
        int rows = Mathf.Max(2, Mathf.RoundToInt(height * size * flick / dot));
        float phase = seed + Time.time * 7f;
        for (int j = 0; j < rows; j++)
        {
            float t = j / (float)rows;
            float w = halfWidth * Mathf.Pow(1f - t, 0.75f) * Mathf.Lerp(0.6f, 1f, size);
            float sway = Mathf.Sin(phase + j * 0.45f) * look.sway * t * t;
            int lo = Mathf.RoundToInt(sway - w), hi = Mathf.RoundToInt(sway + w);
            for (int k = lo; k <= hi; k++)
            {
                float h = ElectricBomb.Hash(salt + j * 97 + (k + 64), frame);
                float edge = w > 0.5f ? Mathf.Abs(k - sway) / w : 1f;
                if (edge > 0.6f && h < (edge - 0.6f) * 1.6f) continue;   // ragged sides
                float v = (1f - t) * 1.1f - edge * 0.35f + (h - 0.5f) * 0.3f;
                Color c = v > 0.62f ? look.light : v > 0.3f ? look.mid : look.dark;
                // Hotter dots sit a hair nearer the camera, so the core shows through the edge.
                Vector3 at = baseAt + Vector3.up * ((j + 0.5f) * dot) + right * (k * dot) + toward * (v * 0.03f);
                ArcPixels.Add(at, c, dot, false, look.material);
            }
        }
        // Now and then a bit of the tip breaks off.
        if (ElectricBomb.Hash(salt + 5, frame) < 0.35f)
            ArcPixels.Add(baseAt + Vector3.up * ((rows + 1.5f + 2f * ElectricBomb.Hash(salt + 9, frame)) * dot)
                + right * (Mathf.Sin(phase + rows * 0.45f) * look.sway * dot), look.dark, dot, false, look.material);
    }
}
