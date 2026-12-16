using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// How a ghost dies: it swells for an instant, then its sprite comes apart into its own pixels, which swirl upwards and
/// turn to mist. A ring of mist pushes outwards, scraps of its cloak
/// flutter down and crumble, and its face screams wider and wider until nothing is left of it. Harder hits blow it all
/// further.
/// </summary>
public class MistBurst : MonoBehaviour
{
    private const float SwellTime = 0.08f, Swell = 1.15f, Brighten = 1.2f;
    private const float WindDrag = 3f, SwirlDrag = 1.6f;
    private const float ScrapFall = 1.1f, ScrapLies = 1.2f, ScrapLift = 0.03f, LieTime = 0.25f;

    // The scream sheet: the whole animation in a row, ending in a dithered fade. The first drawing is only the face, exactly
    // as it is on the Phantom's sprite, where its middle is at FaceOnSprite (pixels from the top left).
    private const int ScreamFrames = 11, ScreamWidth = 24, ScreamHeight = 28;
    private static readonly Vector2Int FaceOnSheet = new Vector2Int(12, 8), FaceOnSprite = new Vector2Int(18, 7);
    private const float ScreamTime = 0.66f, ScreamRise = 0.45f;

    private static readonly int BrightenId = Shader.PropertyToID("_Brighten");
    private static readonly Dictionary<Texture2D, Sprite[]> Sheets = new Dictionary<Texture2D, Sprite[]>();
    private static readonly Dictionary<Texture2D, Vector2[]> Places = new Dictionary<Texture2D, Vector2[]>(); // of scraps, from the middle of the sprite, in pixels

    private struct Pixel
    {
        public float side, height, depth; // from the middle of the sprite
        public float spin, spread, rise, life, wind;
        public Color color;
    }

    private class Scrap
    {
        public SpriteRenderer sprite;
        public Vector3 at, drift, floor;
        public float phase, speed, roll, spin, yaw, landedAt = -1f;
        public bool gone;
    }

    private Pixel[] _pixels;
    private Scrap[] _scraps;
    private SpriteRenderer _body, _scream;
    private Sprite[] _drawings, _screaming;
    private Vector2[] _places;
    private Stuffing _stuffing;
    private Material _material, _speck;
    private LayerMask _level;
    private Transform _camera;
    private Mesh _mesh;
    private Vector3[] _corners;
    private Color[] _colors;
    private Vector3 _middle, _side, _wind, _launch, _face;
    private Vector2 _markSize;
    private float _age, _pixelSize, _hardness, _lastLife;
    private bool _burst;

    /// <param name="scraps">One square per scrap in a row, each the size of the whole sprite with only that scrap drawn.</param>
    /// <param name="scream">Its face screaming. Can be null.</param>
    /// <param name="speck">A plain material for the pixels, which have their own colors.</param>
    /// <param name="markSize">Radius of the mark it leaves on a wall behind it, for soft and hard hits.</param>
    public static void Play(SpriteRenderer source, Vector3 launch, float hardness, Stuffing stuffing, Texture2D scraps, Texture2D scream, Material speck, Vector2 markSize, LayerMask level)
    {
        var m = new GameObject("Mist Burst").AddComponent<MistBurst>();
        m._camera = Camera.main.transform;
        m._middle = source.bounds.center;
        m._side = Vector3.ProjectOnPlane(m._camera.right, Vector3.up).normalized;
        m._hardness = hardness;
        m._launch = launch;
        m._stuffing = stuffing;
        m._material = source.sharedMaterial;
        m._speck = speck;
        m._markSize = markSize;
        m._level = level;
        m._drawings = Cut(scraps);
        m._places = Places[scraps];

        // How far it's blown, stopping short of walls.
        Vector3 way = Vector3.ProjectOnPlane(launch, Vector3.up);
        float far = Mathf.Lerp(1f, 4.5f, hardness);
        if (Physics.Raycast(m._middle, way, out RaycastHit wall, far + 0.6f, level, QueryTriggerInteraction.Ignore)) far = Mathf.Max(0f, wall.distance - 0.6f);
        m._wind = way.normalized * far;

        m._body = m.MakeSprite(source.sprite);
        m._body.flipX = source.flipX;
        m._body.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
        m._body.transform.localScale = source.transform.lossyScale;
        m.TakeApart(source, scream);
        m.Update(); // nothing is missing for a frame
    }

    private SpriteRenderer MakeSprite(Sprite sprite)
    {
        var r = new GameObject(sprite.name).AddComponent<SpriteRenderer>();
        r.transform.SetParent(transform);
        r.sprite = sprite;
        r.sharedMaterial = _material;
        return r;
    }

    private void TakeApart(SpriteRenderer source, Texture2D scream)
    {
        Sprite sprite = source.sprite;
        Rect area = sprite.textureRect;
        Color[] colors = sprite.texture.GetPixels((int)area.x, (int)area.y, (int)area.width, (int)area.height);
        int width = (int)area.width;
        _pixelSize = source.transform.lossyScale.x / sprite.pixelsPerUnit;
        float way = Random.value < 0.5f ? 1f : -1f;
        Color[] face = null;
        if (scream != null)
        {
            _screaming = CutScream(scream);
            face = scream.GetPixels(0, 0, ScreamWidth, ScreamHeight);
            _face = _side * ((FaceOnSprite.x + 0.5f - sprite.rect.width * 0.5f) * (source.flipX ? -1f : 1f)) + Vector3.up * (sprite.rect.height * 0.5f - FaceOnSprite.y - 0.5f);
            _face = _middle + _face * (_pixelSize * Swell);
        }
        var pixels = new List<Pixel>();
        for (int i = 0; i < colors.Length; i++)
        {
            if (colors[i].a < 0.5f) continue;
            if (face != null) // that part stays to scream
            {
                int x = i % width + (int)sprite.textureRectOffset.x - FaceOnSprite.x + FaceOnSheet.x;
                int y = i / width + (int)sprite.textureRectOffset.y - ((int)sprite.rect.height - 1 - FaceOnSprite.y) + ScreamHeight - 1 - FaceOnSheet.y;
                if (x >= 0 && x < ScreamWidth && y >= 0 && y < ScreamHeight && face[y * ScreamWidth + x].a > 0.5f) continue;
            }
            float side = (i % width + 0.5f + sprite.textureRectOffset.x - sprite.rect.width * 0.5f) * _pixelSize;
            var p = new Pixel
            {
                side = source.flipX ? -side : side,
                height = (i / width + 0.5f + sprite.textureRectOffset.y - sprite.rect.height * 0.5f) * _pixelSize,
                depth = Random.Range(-0.3f, 0.3f),
                spin = way * Random.Range(2.5f, 5.5f), spread = Random.Range(0.2f, 1f) * Mathf.Lerp(0.8f, 1.5f, _hardness),
                rise = Random.Range(0.3f, 2.4f), life = Random.Range(0.6f, 1.5f), wind = Random.Range(0.45f, 1f),
                color = colors[i].maxColorComponent < 0.1f ? _stuffing.dark : colors[i] // black would be invisible
            };
            _lastLife = Mathf.Max(_lastLife, p.life);
            pixels.Add(p);
        }
        _pixels = pixels.ToArray();
    }

    private void Update()
    {
        _age += _burst || _age > 0f ? Time.deltaTime : 0.0001f;
        if (!_burst)
        {
            if (_age < SwellTime)
            {
                float t = _age / SwellTime;
                _body.transform.localScale = Vector3.one * (_pixelSize * _body.sprite.pixelsPerUnit * Mathf.Lerp(1f, Swell, t));
                var block = new MaterialPropertyBlock();
                _body.GetPropertyBlock(block);
                block.SetFloat(BrightenId, t * Brighten);
                _body.SetPropertyBlock(block);
                return;
            }
            Burst();
        }
        float age = _age - SwellTime;
        if (age < _lastLife) DrawPixels(age);
        else if (_mesh != null) { Destroy(_mesh); _mesh = null; }
        bool falling = false;
        foreach (Scrap scrap in _scraps)
        {
            if (!scrap.gone) Drop(scrap, age);
            falling |= !scrap.gone;
        }
        if (_scream != null) Scream(age / ScreamTime);
        if (_mesh == null && !falling && _scream == null) Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (_mesh != null) Destroy(_mesh);
    }

    private void Burst()
    {
        _burst = true;
        Destroy(_body.gameObject);

        int n = _pixels.Length;
        _corners = new Vector3[n * 4];
        _colors = new Color[n * 4];
        var triangles = new int[n * 6];
        for (int i = 0; i < n; i++)
        {
            int t = i * 6, v = i * 4;
            triangles[t] = v; triangles[t + 1] = v + 1; triangles[t + 2] = v + 2;
            triangles[t + 3] = v; triangles[t + 4] = v + 2; triangles[t + 5] = v + 3;
        }
        _mesh = new Mesh { vertices = _corners, colors = _colors, triangles = triangles };
        _mesh.MarkDynamic();
        gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
        gameObject.AddComponent<MeshRenderer>().sharedMaterial = _speck;

        ThrowMist();
        LeaveMark();

        if (_screaming != null)
        {
            _scream = MakeSprite(_screaming[0]);
            _scream.flipX = _body.flipX;
            _scream.transform.localScale = Vector3.one * _pixelSize;
            _scream.sortingOrder = 1; // over the mist
        }

        _scraps = new Scrap[_drawings.Length];
        for (int i = 0; i < _scraps.Length; i++)
        {
            SpriteRenderer r = MakeSprite(_drawings[i]);
            r.flipX = _body.flipX;
            r.transform.localScale = Vector3.one * _pixelSize;
            Vector2 place = _places[i] * _pixelSize;
            if (r.flipX) place.x = -place.x;
            _scraps[i] = new Scrap
            {
                sprite = r, phase = Random.value * 10f, speed = Random.Range(0.75f, 1.3f), roll = Random.Range(-50f, 50f), spin = Random.Range(-60f, 60f),
                at = _middle + _side * place.x + Vector3.up * place.y,
                drift = _side * (place.x * 2.5f + Random.Range(-0.9f, 0.9f)) + // mostly towards the side it was torn from
                    Random.insideUnitSphere * 0.5f + _wind * Random.Range(0.2f, 0.5f)
            };
        }
    }

    // A ring pushed outwards, and more of it blown the way it was hit.
    private void ThrowMist()
    {
        if (_stuffing.burst == null) return;
        var mist = Instantiate(_stuffing.burst, _middle, Quaternion.identity).GetComponent<ParticleSystem>();
        var main = mist.main;
        main.startColor = new ParticleSystem.MinMaxGradient(_stuffing.color, _stuffing.dark);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        int ring = Mathf.RoundToInt(Mathf.Lerp(12f, 18f, _hardness)), blown = Mathf.RoundToInt(Mathf.Lerp(3f, 12f, _hardness));
        var p = new ParticleSystem.EmitParams();
        for (int i = 0; i < ring; i++)
        {
            Vector3 way = Quaternion.Euler(0f, (i + Random.value * 0.6f) * 360f / ring, 0f) * Vector3.forward;
            p.position = _middle + way * 0.3f + Vector3.up * Random.Range(-0.5f, 0.3f);
            p.velocity = way * Random.Range(5f, 6.5f) * Mathf.Lerp(0.8f, 1.3f, _hardness);
            mist.Emit(p, 1);
        }
        for (int i = 0; i < blown; i++)
        {
            p.position = _middle + Random.insideUnitSphere * 0.4f;
            p.velocity = (_launch.normalized + Random.insideUnitSphere * 0.4f) * Random.Range(4f, Mathf.Lerp(6f, 14f, _hardness));
            mist.Emit(p, 1);
        }
    }

    private void LeaveMark()
    {
        if (!Physics.Raycast(_middle, _launch, out RaycastHit hit, Mathf.Lerp(1.5f, 8f, _hardness), _level, QueryTriggerInteraction.Ignore)) return;
        if (hit.normal.y > 0.7f || hit.collider.GetComponent<Lava>() != null || hit.collider.GetComponentInParent<Breakable>() != null || hit.collider.GetComponentInParent<Door>() != null) return;
        WallSplat.Spawn(hit.point, hit.normal, Mathf.Lerp(_markSize.x, _markSize.y, _hardness), _stuffing, _material);
    }

    private void DrawPixels(float age)
    {
        float blown = 1f - Mathf.Exp(-WindDrag * age), turned = 1f - Mathf.Exp(-SwirlDrag * age);
        Vector3 right = _camera.right * 0.5f, up = _camera.up * 0.5f, into = Vector3.Cross(_side, Vector3.up);
        Color mist = _stuffing.color;
        for (int i = 0; i < _pixels.Length; i++)
        {
            Pixel p = _pixels[i];
            float t = Mathf.Clamp01(age / p.life);
            float out_ = 1f + p.spread * 1.6f * turned, angle = p.spin * turned, sin = Mathf.Sin(angle), cos = Mathf.Cos(angle);
            float side = p.side * Swell * out_, depth = p.depth * out_;
            Vector3 at = _middle + _side * (side * cos - depth * sin) + into * (side * sin + depth * cos)
                + Vector3.up * (p.height * Swell + p.rise * age) + _wind * (blown * p.wind);
            float size = _pixelSize * (t < 0.1f ? 1.2f : t < 0.55f ? 1.7f : Mathf.Ceil((1f - t) * 8f) / 8f * 3.4f);
            if (t >= 1f) size = 0f;
            int v = i * 4;
            _corners[v] = at - right * size - up * size;
            _corners[v + 1] = at - right * size + up * size;
            _corners[v + 2] = at + right * size + up * size;
            _corners[v + 3] = at + right * size - up * size;
            _colors[v] = _colors[v + 1] = _colors[v + 2] = _colors[v + 3] = Color.Lerp(p.color, mist, t * 1.6f - 0.2f).linear; // sprites do this themselves, meshes don't
        }
        _mesh.vertices = _corners;
        _mesh.colors = _colors;
        _mesh.RecalculateBounds();
    }

    private void Scream(float t)
    {
        if (t >= 1f) { Destroy(_scream.gameObject); _scream = null; return; }
        _scream.sprite = _screaming[(int)(t * ScreamFrames)];
        Vector3 at = _face + Vector3.up * (ScreamRise * t) + _wind * (0.2f * t), toCamera = _camera.position - at;
        _scream.transform.SetPositionAndRotation(at + toCamera.normalized * Mathf.Min(0.5f, toCamera.magnitude * 0.3f), Quaternion.LookRotation(-Vector3.ProjectOnPlane(toCamera, Vector3.up)));
    }

    // Swings from side to side as it falls, then lies there a moment.
    private void Drop(Scrap s, float age)
    {
        Transform t = s.sprite.transform;
        if (s.landedAt < 0f)
        {
            float swing = age * 4.5f * s.speed + s.phase, loose = Mathf.Min(age * 2.5f, 1f);
            float fall = ScrapFall * s.speed * (0.4f + Mathf.Abs(Mathf.Cos(swing))) * loose * Time.deltaTime;
            Vector3 drift = s.drift * (1f - Mathf.Exp(-WindDrag * age));
            if (Physics.Raycast(s.at, drift, out RaycastHit wall, drift.magnitude + 0.2f, _level, QueryTriggerInteraction.Ignore)) drift = drift.normalized * Mathf.Max(0f, wall.distance - 0.2f);
            Vector3 at = s.at + drift + _side * (Mathf.Sin(swing) * 0.25f * loose);
            Vector3 away = at - _camera.position;
            s.yaw = Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg;
            t.SetPositionAndRotation(at, Quaternion.Euler(0f, s.yaw, (s.roll + s.spin * age) * loose + Mathf.Sin(swing) * 40f * loose));
            // From above, because it can swing into the side of a pit.
            if (Physics.Raycast(at + Vector3.up * 0.6f, Vector3.down, out RaycastHit floor, 0.75f + fall, _level, QueryTriggerInteraction.Ignore))
            {
                s.landedAt = age;
                s.at = floor.point + floor.normal * ScrapLift;
                s.floor = floor.normal;
                if (floor.collider.GetComponent<Lava>() != null) Finish(s);
                return;
            }
            s.at.y -= fall;
            if (s.at.y < _middle.y - 30f) Finish(s);
            return;
        }

        float lying = age - s.landedAt, down = Mathf.Clamp01(lying / LieTime);
        Quaternion flat = Quaternion.FromToRotation(Vector3.up, s.floor) * Quaternion.Euler(90f, s.yaw, 0f);
        t.rotation = Quaternion.Slerp(t.rotation, flat, down * down);
        t.position = Vector3.Lerp(t.position, s.at, down * down);
        if (down >= 1f && s.sprite.sortingOrder == 0)
        {
            s.sprite.sharedMaterial = FlatOrder.Next(_material);
            s.sprite.sortingOrder = FlatOrder.Bodies;
        }
        float gone = (lying - ScrapLies) / Crumble.Time;
        if (gone >= 1f) Finish(s);
        else if (gone > 0f) Crumble.Set(s.sprite, gone);
    }

    private static void Finish(Scrap s)
    {
        s.gone = true;
        Destroy(s.sprite.gameObject);
    }

    // One unit to a pixel.
    private static Sprite[] CutScream(Texture2D sheet)
    {
        if (Sheets.TryGetValue(sheet, out Sprite[] drawings) && drawings[0] != null) return drawings;
        drawings = new Sprite[ScreamFrames];
        var pivot = new Vector2((FaceOnSheet.x + 0.5f) / ScreamWidth, 1f - (FaceOnSheet.y + 0.5f) / ScreamHeight);
        for (int i = 0; i < ScreamFrames; i++)
            drawings[i] = Sprite.Create(sheet, new Rect(i * ScreamWidth, 0, ScreamWidth, ScreamHeight), pivot, 1f, 0, SpriteMeshType.FullRect);
        return Sheets[sheet] = drawings;
    }

    // One unit to a pixel, each trimmed to what's drawn so that it turns around its own middle.
    private static Sprite[] Cut(Texture2D sheet)
    {
        if (Sheets.TryGetValue(sheet, out Sprite[] drawings) && drawings[0] != null) return drawings;
        int size = sheet.height;
        drawings = new Sprite[sheet.width / size];
        var places = new Vector2[drawings.Length];
        Color32[] pixels = sheet.GetPixels32();
        for (int i = 0; i < drawings.Length; i++)
        {
            int x0 = size, y0 = size, x1 = 0, y1 = 0;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    if (pixels[y * sheet.width + i * size + x].a == 0) continue;
                    x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x + 1);
                    y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y + 1);
                }
            drawings[i] = Sprite.Create(sheet, new Rect(i * size + x0, y0, x1 - x0, y1 - y0), new Vector2(0.5f, 0.5f), 1f, 0, SpriteMeshType.FullRect);
            places[i] = new Vector2(x0 + x1 - size, y0 + y1 - size) * 0.5f;
        }
        Places[sheet] = places;
        return Sheets[sheet] = drawings;
    }
}
