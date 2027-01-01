using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The mark left where stuffing hits a wall or floor: a ragged blot of square pixels that drips down walls, stays
/// a while, then breaks up. Drawn in code, so every one is different. Pixels with nothing behind them are left out.
/// </summary>
public class WallSplat : MonoBehaviour
{
    private const float PixelSize = 3f / 32f;  // half a wall pixel
    private const float Lift = 0.013f;         // off the wall, but under bodies lying on it
    private const float DripTime = 0.9f, FadeTime = 1.2f;
    private const int Most = 180, AtAllCosts = 320, SortingOrder = -9; // over dressing, under everything else

    private static readonly List<WallSplat> Splats = new List<WallSplat>();

    private Texture2D _texture;
    private Sprite _sprite;
    private int _width, _height, _centerY; // in pixels
    private bool _floor;
    private Color32[] _pixels;
    private bool[] _wall;
    private Color32 _color, _dark;
    private Remains _remains;
    private Vector3 _normal;
    private float _size;

    /// <param name="size">Radius of the blot in meters.</param>
    public static void Spawn(Vector3 point, Vector3 normal, float size, Stuffing stuffing, Material material)
    {
        if (Mathf.Max(Mathf.Abs(normal.x), Mathf.Abs(normal.z), normal.y) < 0.99f) return; // only flat walls and floors
        if (!SurfaceMarks.AllowedAt(point)) return; // not on braziers and the like
        if (normal.y > 0.99f)
        {
            if (Random.value > stuffing.floorMarks) return;
            size *= Mathf.Lerp(0.6f, 1f, stuffing.floorMarks);
        }
        foreach (WallSplat other in Splats) // it wouldn't show inside a bigger one
            if (size < other._size && other._normal == normal && (other.transform.position - point).sqrMagnitude < other._size * other._size * 0.2f) return;
        int staying = 0;
        foreach (WallSplat s in Splats) if (s._remains.BodyUntil > Time.time) staying++;
        if (staying >= Most) Remains.EndOldest();
        if (Splats.Count >= AtAllCosts) Splats[0].BreakUp();
        var splat = new GameObject("Wall Splat").AddComponent<WallSplat>();
        splat.Setup(point, normal, size, stuffing, material);
    }

    private void Setup(Vector3 point, Vector3 normal, float size, Stuffing stuffing, Material material)
    {
        Splats.Add(this);
        _remains = stuffing.remains;
        _color = stuffing.color;
        _normal = normal;
        _size = size;
        _dark = stuffing.dark;

        _floor = normal.y > 0.99f;
        int reach = Mathf.CeilToInt(size / PixelSize * 1.75f) + 2; // as far as the longest streak
        _width = reach * 2;
        _centerY = reach + (_floor ? 0 : 16); // room to drip
        _height = _centerY + reach;
        _pixels = new Color32[_width * _height];

        Quaternion rotation = Quaternion.LookRotation(-normal, _floor ? Vector3.forward : Vector3.up);
        Vector3 right = rotation * Vector3.right, up = rotation * Vector3.up;
        // Line its pixels up with the wall's.
        point += right * (Mathf.Round(Vector3.Dot(point, right) / PixelSize) * PixelSize - Vector3.Dot(point, right));
        point += up * (Mathf.Round(Vector3.Dot(point, up) / PixelSize) * PixelSize - Vector3.Dot(point, up));
        transform.SetPositionAndRotation(point + normal * Lift, rotation);

        FindWall(point, normal, right, up);
        Draw(size / PixelSize);

        _texture = new Texture2D(_width, _height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        Upload();
        _sprite = Sprite.Create(_texture, new Rect(0, 0, _width, _height), new Vector2(0.5f, _centerY / (float)_height), 1f / PixelSize, 0, SpriteMeshType.FullRect);
        var r = gameObject.AddComponent<SpriteRenderer>();
        r.sprite = _sprite;
        r.sharedMaterial = FlatOrder.Next(material);
        r.sortingOrder = SortingOrder;
        StartCoroutine(Live(size / PixelSize));
    }

    private void FindWall(Vector3 point, Vector3 normal, Vector3 right, Vector3 up)
    {
        _wall = new bool[_width * _height];
        VoxelLevel level = LevelNav.Current != null ? LevelNav.Current.GetComponent<VoxelLevel>() : null;
        for (int y = 0; y < _height; y++)
            for (int x = 0; x < _width; x++)
            {
                Vector3 p = point + right * ((x + 0.5f - _width * 0.5f) * PixelSize) + up * ((y + 0.5f - _centerY) * PixelSize);
                _wall[y * _width + x] = level == null || (IsBlock(level, p - normal * 0.1f) && !IsBlock(level, p + normal * 0.1f));
            }
    }

    private static bool IsBlock(VoxelLevel level, Vector3 point)
    {
        Vector3Int cell = Vector3Int.FloorToInt(level.transform.InverseTransformPoint(point) / level.cellSize);
        return level.Has(cell) && !level.IsLava(cell);
    }

    private void Draw(float radius)
    {
        float seed = Random.value * 100f;
        int reach = Mathf.CeilToInt(radius);
        for (int y = -reach; y <= reach; y++)
            for (int x = -reach; x <= reach; x++)
            {
                float angle = Mathf.Atan2(y, x);
                // Wobbles around the circle, the same on both sides of where the angle wraps.
                float ragged = Mathf.PerlinNoise(seed + Mathf.Cos(angle) * 1.7f, seed + Mathf.Sin(angle) * 1.7f);
                float distance = Mathf.Sqrt(x * x + y * y);
                if (distance < radius * Mathf.Lerp(0.3f, 0.95f, ragged)) Set(x, y, distance);
            }
        // Streaks flung outwards, each ending in a drop.
        int streaks = Random.Range(9, 14);
        for (int i = 0; i < streaks; i++)
        {
            float angle = (i + Random.value * 0.8f) / streaks * Mathf.PI * 2f, length = radius * Random.Range(0.9f, 1.75f);
            var way = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            for (float d = radius * 0.4f; d < length; d += 0.7f)
                if (d < length * 0.7f || Random.value < 0.35f) Set(Mathf.RoundToInt(way.x * d), Mathf.RoundToInt(way.y * d), d);
            int ex = Mathf.RoundToInt(way.x * length), ey = Mathf.RoundToInt(way.y * length);
            Set(ex, ey, length);
            if (Random.value < 0.5f) { Set(ex + 1, ey, length); Set(ex, ey - 1, length); Set(ex + 1, ey - 1, length); }
        }
    }

    // Measured from the middle of the blot.
    private void Set(int x, int y, float distance)
    {
        x += _width / 2;
        y += _centerY;
        if (x < 0 || y < 0 || x >= _width || y >= _height || !_wall[y * _width + x]) return;
        _pixels[y * _width + x] = Mathf.PerlinNoise(x * 0.35f, y * 0.35f) > 0.55f ? _color : _dark;
    }

    private void Upload()
    {
        _texture.SetPixels32(_pixels);
        _texture.Apply(false);
    }

    private IEnumerator Live(float radius)
    {
        int drips = _floor ? 0 : Mathf.Clamp(Mathf.RoundToInt(radius * Random.Range(0.35f, 0.7f)), 1, 5);
        var at = new Vector2Int[drips];
        var left = new int[drips];
        for (int i = 0; i < drips; i++)
        {
            int x = _width / 2 + Mathf.RoundToInt(Random.Range(-0.6f, 0.6f) * radius), y = 0;
            while (y < _centerY && _pixels[y * _width + x].a == 0) y++; // the bottom of the blot there
            at[i] = new Vector2Int(x, y);
            left[i] = Random.Range(3, Mathf.Clamp(Mathf.RoundToInt(radius * 1.8f), 5, 16));
        }
        for (int step = 0; step < 16 && !_floor; step++)
        {
            for (int i = 0; i < drips; i++)
                if (left[i]-- > 0 && --at[i].y >= 0) Set(at[i].x - _width / 2, at[i].y - _centerY, 0f);
            Upload();
            yield return new WaitForSeconds(DripTime / 16f);
        }

        float late = Random.Range(-0.5f, 0.5f);
        while (Time.time < _remains.SplatsUntil + late) yield return new WaitForSeconds(0.2f); // it can be brought forward
        BreakUp();
    }

    private void BreakUp()
    {
        Splats.Remove(this);
        StopAllCoroutines();
        StartCoroutine(Crumble());
    }

    private IEnumerator Crumble()
    {
        for (int step = 8; step > 0; step--)
        {
            for (int i = 0; i < _pixels.Length; i++)
                if (Random.Range(0, step) == 0) _pixels[i] = default;
            Upload();
            yield return new WaitForSeconds(FadeTime / 8f);
        }
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        Splats.Remove(this);
        Destroy(_sprite);
        Destroy(_texture);
    }
}
