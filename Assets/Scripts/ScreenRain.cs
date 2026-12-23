using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Rain on the screen itself, under the HUD: streaks of chunky pixels (the screen effects' own pixel size, 101
/// to the screen's height) falling down the view, and now and then a drop hitting the lens and fading. StormCall
/// shows it while its storm is overhead and sets how heavy it is. It slows with the game.
/// </summary>
public class ScreenRain : MonoBehaviour
{
    private const int High = 101;   // ScreenFeedback's pixels

    private struct Streak { public float x, y, speed; public int length; }
    private struct Bead { public int x, y; public float age, life; }

    private Texture2D _texture;
    private Color32[] _pixels;
    private int _wide;
    private RawImage _image;
    private readonly System.Collections.Generic.List<Streak> _streaks = new();
    private readonly System.Collections.Generic.List<Bead> _beads = new();
    private float _streakDebt, _beadDebt;
    private Color32 _light, _mid, _dark;

    /// <summary>0 for none, 1 for full.</summary>
    public float Strength { get; set; }
    public float StreaksPerSecond { get; set; } = 70f;
    public float BeadsPerSecond { get; set; } = 6f;
    public Texture2D Texture => _texture;

    public static ScreenRain Show(Color light, Color mid, Color dark)
    {
        var go = new GameObject("Screen Rain");
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -1;   // under the HUD
        var rain = go.AddComponent<ScreenRain>();
        rain._light = light; rain._mid = mid; rain._dark = dark;
        rain.Make();
        return rain;
    }

    private void Make()
    {
        _wide = Mathf.Max(1, Mathf.RoundToInt(High * (float)Screen.width / Mathf.Max(1, Screen.height)));
        _texture = new Texture2D(_wide, High, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        _pixels = new Color32[_wide * High];
        _image = new GameObject("Rain").AddComponent<RawImage>();
        _image.transform.SetParent(transform, false);
        _image.texture = _texture;
        _image.raycastTarget = false;
        var rect = _image.rectTransform;
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        _streakDebt += StreaksPerSecond * Strength * dt;
        while (_streakDebt >= 1f)
        {
            _streakDebt -= 1f;
            _streaks.Add(new Streak { x = Random.Range(0, _wide), y = High + Random.Range(0f, 12f), speed = Random.Range(160f, 240f), length = Random.Range(3, 7) });
        }
        _beadDebt += BeadsPerSecond * Strength * dt;
        while (_beadDebt >= 1f)
        {
            _beadDebt -= 1f;
            _beads.Add(new Bead { x = Random.Range(2, _wide - 2), y = Random.Range(2, High - 2), life = Random.Range(0.25f, 0.45f) });
        }

        System.Array.Clear(_pixels, 0, _pixels.Length);
        for (int i = _streaks.Count - 1; i >= 0; i--)
        {
            var s = _streaks[i];
            s.y -= s.speed * dt;
            if (s.y + s.length < 0f) { _streaks.RemoveAt(i); continue; }
            _streaks[i] = s;
            int x = (int)s.x, y = Mathf.FloorToInt(s.y);
            // Head at the bottom (it falls downwards), tail above it.
            for (int k = 0; k < s.length; k++)
            {
                var c = k == 0 ? _light : k < 2 ? _mid : _dark;
                c.a = (byte)(k == 0 ? 230 : k < 2 ? 200 : 150);
                Put(x, y + k, c);
            }
        }
        for (int i = _beads.Count - 1; i >= 0; i--)
        {
            var b = _beads[i];
            b.age += dt;
            if (b.age >= b.life) { _beads.RemoveAt(i); continue; }
            _beads[i] = b;
            float t = b.age / b.life;
            // A bright splash that spreads to a ring of four, dims and goes.
            if (t < 0.25f) Put(b.x, b.y, With(_light, 230));
            else
            {
                var c = t < 0.6f ? With(_mid, 200) : With(_dark, 140);
                int r = t < 0.6f ? 1 : 2;
                Put(b.x + r, b.y, c); Put(b.x - r, b.y, c); Put(b.x, b.y + r, c); Put(b.x, b.y - r, c);
            }
        }
        _texture.SetPixels32(_pixels);
        _texture.Apply(false);
    }

    private static Color32 With(Color32 c, byte a) { c.a = a; return c; }

    private void Put(int x, int y, Color32 c)
    {
        if (x < 0 || x >= _wide || y < 0 || y >= High) return;
        _pixels[y * _wide + x] = c;
    }

    private void OnDestroy()
    {
        if (_texture != null) Destroy(_texture);
    }
}
