using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Gives an enemy poses for attacking, and its own mix of colors (skin, shirt and so on) picked at random. Poses are
/// drawings in a row on one sheet: standing, winding up, and (optional) lunging. Recolored copies are made once per mix and shared.
/// </summary>
public class EnemyLook : MonoBehaviour
{
    [System.Serializable]
    public struct Option
    {
        [Tooltip("What each of the colors becomes, in the same order.")]
        public Color[] to;
    }

    [System.Serializable]
    public struct Swap
    {
        public string name;
        [Tooltip("Colors as drawn on the sheet.")]
        public Color[] from;
        public Option[] options;
    }

    [System.Serializable]
    public struct Kind
    {
        public string name;
        public float health;
        [Tooltip("Times the chase speed on EnemyBrain.")]
        public float speed;
        [Tooltip("What comes out of it, instead of the colors on Enemy.")]
        public Color stuffing, darkStuffing;
    }

    [SerializeField] private SpriteRenderer sprite;
    [Tooltip("The drawings in a row, Size pixels wide each, feet on the bottom row. Any rows above Size are spare room for raised arms. Needs Read/Write on.")]
    [SerializeField] private Texture2D poses;
    [SerializeField] private int size = 32;
    [Tooltip("How many pixels are as tall as the enemy's own scale. 0 is the same as Size. The pack's sprites are 32, so drawings with extra room around them need 32 here to keep their pixels the same size as everyone else's.")]
    [SerializeField] private int pixelsPerUnit = 0;
    [Tooltip("Middle of its feet, in pixels from the left of each drawing. It then turns, squashes and mirrors around its feet, and leans only as far as it can without anything going into the floor. 0 is for drawings with the feet in the middle.")]
    [SerializeField] private float feetAt = 0f;
    [Tooltip("Optional drawing to use once it's dead and thrown whole, the same size as a pose. For one whose poses have something that shouldn't outlive it, like a flame. Needs Read/Write on.")]
    [SerializeField] private Texture2D dead;
    [Tooltip("Optional flash on its weapon as a windup stops following the player: three square drawings in a row, shown one after another.")]
    [SerializeField] private Texture2D glint;
    [Tooltip("Where the flash is on the windup drawing, in pixels from its top left.")]
    [SerializeField] private Vector2 glintAt;
    [SerializeField] private Swap[] swaps;
    [Tooltip("What each option of the first swap means, in the same order, so that its color tells the player how tough it is. Leave empty if they're all alike.")]
    [SerializeField] private Kind[] kinds;

    private static readonly Dictionary<(Texture2D, int), Texture2D> Recolored = new Dictionary<(Texture2D, int), Texture2D>();
    private static readonly Dictionary<Sprite, Sprite> Bodies = new Dictionary<Sprite, Sprite>();
    private static readonly Dictionary<Texture2D, Sprite[]> Poses = new Dictionary<Texture2D, Sprite[]>();

    private EnemyBrain _brain;
    private Sprite[] _poses;
    private int[] _picked;
    private SpriteRenderer _glint;
    private Sprite[] _glints;
    private const float GlintFrame = 0.05f;

    private void Awake()
    {
        _brain = GetComponent<EnemyBrain>();
        Pick();

        Texture2D sheet = Recolor(poses);
        if (!Poses.TryGetValue(sheet, out _poses) || _poses[0] == null)
        {
            _poses = new Sprite[sheet.width / size];
            int unit = pixelsPerUnit > 0 ? pixelsPerUnit : size;
            for (int i = 0; i < _poses.Length; i++)
            {
                int height = i == 0 ? size : sheet.height;
                float feet = LeansFromFeet ? feetAt : size * 0.5f, floor = LeansFromFeet ? EmptyRows(sheet, i) : 0f;
                _poses[i] = Sprite.Create(sheet, new Rect(i * size, 0, size, height), new Vector2(feet / size, (floor + unit * 0.5f) / height), unit, 0, SpriteMeshType.FullRect);
            }
            Poses[sheet] = _poses;
        }
        sprite.sprite = _poses[0];
        if (LeansFromFeet)
        {
            _edges = new Vector2[_poses.Length][];
            _leans = new Vector2[_poses.Length];
            for (int i = 0; i < _poses.Length; i++) FindEdge(sheet, i);
        }
        if (glint != null) MakeGlint();
    }

    public bool LeansFromFeet => feetAt > 0f;

    private const float MostDip = 1.2f; // pixels that a lean may push towards the floor, before Dip lifts it back out
    private static readonly Dictionary<Sprite, (Vector2[] edge, Vector2 leans)> Edges = new Dictionary<Sprite, (Vector2[], Vector2)>();
    private Vector2[][] _edges; // for each pose, the bottom of what's drawn, in pixels from its feet
    private Vector2[] _leans;   // how far each can lean right and left
    private int _pose;

    // Blank rows under the drawing.
    private int EmptyRows(Texture2D sheet, int pose)
    {
        for (int y = 0; y < sheet.height; y++)
            for (int x = 0; x < size; x++)
                if (sheet.GetPixel(pose * size + x, y).a > 0f) return y;
        return 0;
    }

    private void FindEdge(Texture2D sheet, int pose)
    {
        if (!Edges.TryGetValue(_poses[pose], out var found))
        {
            var edge = new List<Vector2>();
            int floor = EmptyRows(sheet, pose);
            for (int x = 0; x < size; x++)
                for (int y = floor; y < sheet.height; y++)
                {
                    if (sheet.GetPixel(pose * size + x, y).a == 0f) continue;
                    edge.Add(new Vector2(x - feetAt, y - floor));
                    edge.Add(new Vector2(x + 1 - feetAt, y - floor));
                    break;
                }
            found.edge = edge.ToArray();
            while (found.leans.x < 45f && Dip(found.edge, -found.leans.x - 1f, Vector2.one) <= MostDip) found.leans.x++;
            while (found.leans.y < 45f && Dip(found.edge, found.leans.y + 1f, Vector2.one) <= MostDip) found.leans.y++;
            Edges[_poses[pose]] = found;
        }
        _edges[pose] = found.edge;
        _leans[pose] = found.leans;
    }

    private static float Dip(Vector2[] edge, float degrees, Vector2 scale)
    {
        float sin = Mathf.Sin(degrees * Mathf.Deg2Rad), cos = Mathf.Cos(degrees * Mathf.Deg2Rad), lowest = 0f;
        foreach (Vector2 p in edge) lowest = Mathf.Min(lowest, p.x * scale.x * sin + p.y * scale.y * cos);
        return -lowest;
    }

    /// <summary>The same lean, or as far that way as this pose can go without a weapon or foot going into the floor.</summary>
    public float LimitLean(float degrees)
    {
        if (!LeansFromFeet) return degrees;
        Vector2 most = _leans[_pose];
        return sprite.flipX ? Mathf.Clamp(degrees, -most.y, most.x) : Mathf.Clamp(degrees, -most.x, most.y);
    }

    /// <summary>How far into the floor a lean would put it at this scale, in its parent's units.</summary>
    public float Dip(float degrees, Vector2 scale) => Dip(_edges[_pose], sprite.flipX ? -degrees : degrees, scale) / (pixelsPerUnit > 0 ? pixelsPerUnit : size);

    private void MakeGlint()
    {
        int unit = pixelsPerUnit > 0 ? pixelsPerUnit : size, side = glint.height;
        if (!Poses.TryGetValue(glint, out _glints) || _glints[0] == null)
        {
            _glints = new Sprite[glint.width / side];
            for (int i = 0; i < _glints.Length; i++)
                _glints[i] = Sprite.Create(glint, new Rect(i * side, 0, side, side), new Vector2(0.5f, 0.5f), unit, 0, SpriteMeshType.FullRect);
            Poses[glint] = _glints;
        }
        _glint = new GameObject("Glint").AddComponent<SpriteRenderer>();
        _glint.transform.SetParent(sprite.transform, false);
        _glint.gameObject.layer = sprite.gameObject.layer;
        _glint.sharedMaterial = sprite.sharedMaterial;
        _glint.sortingLayerID = sprite.sortingLayerID;
        _glint.sortingOrder = sprite.sortingOrder + 1;
        Vector2 pivot = _poses[Mathf.Min(1, _poses.Length - 1)].pivot;
        _glint.transform.localPosition = new Vector3((glintAt.x + 0.5f - pivot.x) / unit, (poses.height - glintAt.y - 0.5f - pivot.y) / unit, -0.01f);
        _glint.enabled = false;
    }

    private void Pick()
    {
        if (_picked != null) return;
        _picked = new int[swaps.Length];
        for (int i = 0; i < swaps.Length; i++) _picked[i] = Random.Range(0, swaps[i].options.Length);
    }

    /// <summary>The kind it turned out to be. False if this enemy has no kinds. Safe to call from another script's Awake.</summary>
    public bool TryGetKind(out Kind kind)
    {
        Pick();
        bool has = kinds != null && kinds.Length > 0 && _picked.Length > 0;
        kind = has ? kinds[Mathf.Min(_picked[0], kinds.Length - 1)] : default;
        return has;
    }

    private void LateUpdate()
    {
        int pose = _brain == null ? 0 : (_brain.WindupProgress > 0f && !_brain.IsDucking) || _brain.IsRaised || _brain.IsAiming ? 1 : _brain.IsLunging || _brain.IsSlumped || _brain.JustThrew ? 2 : 0;
        if (pose >= _poses.Length) pose = 0;
        _pose = pose;
        if (sprite.sprite != _poses[pose]) sprite.sprite = _poses[pose];

        if (_glint == null) return;
        float since = _brain == null ? -1f : _brain.SinceAimLocked;
        int frame = Mathf.FloorToInt(since / GlintFrame);
        _glint.enabled = frame >= 0 && frame < _glints.Length;
        if (!_glint.enabled) return;
        _glint.sprite = _glints[frame];
        Vector3 at = _glint.transform.localPosition;
        _glint.transform.localPosition = new Vector3(Mathf.Abs(at.x) * (glintAt.x < _poses[1].pivot.x != sprite.flipX ? -1f : 1f), at.y, at.z);
    }

    /// <summary>
    /// For a body: stays in the pose it has now, cut down to what's drawn so that it turns around its own middle.
    /// Returns where that middle is. Nothing here changes the sprite afterwards.
    /// </summary>
    public Vector3 BecomeBody()
    {
        enabled = false;
        if (_glint != null) _glint.enabled = false;

        Sprite whole = sprite.sprite;
        if (dead != null)
        {
            if (!Poses.TryGetValue(dead, out Sprite[] only) || only[0] == null)
                Poses[dead] = only = new[] { Sprite.Create(dead, new Rect(0, 0, dead.width, dead.height), whole.pivot / new Vector2(dead.width, dead.height), whole.pixelsPerUnit, 0, SpriteMeshType.FullRect) };
            whole = only[0];
        }
        if (!Bodies.TryGetValue(whole, out Sprite body) || body == null)
        {
            RectInt area = Drawn(whole);
            body = Sprite.Create(whole.texture, new Rect(area.x, area.y, area.width, area.height), new Vector2(0.5f, 0.5f), whole.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            Bodies[whole] = body;
        }
        Vector2 middle = (body.rect.center - whole.rect.position - whole.pivot) / whole.pixelsPerUnit;
        if (sprite.flipX) middle.x = -middle.x;
        sprite.sprite = body;
        return sprite.transform.TransformPoint(middle);
    }

    private static RectInt Drawn(Sprite whole)
    {
        Texture2D sheet = whole.texture;
        Color32[] pixels = sheet.GetPixels32();
        var r = new RectInt((int)whole.rect.x, (int)whole.rect.y, (int)whole.rect.width, (int)whole.rect.height);
        int x0 = r.xMax, y0 = r.yMax, x1 = r.xMin, y1 = r.yMin;
        for (int y = r.yMin; y < r.yMax; y++)
            for (int x = r.xMin; x < r.xMax; x++)
            {
                if (pixels[y * sheet.width + x].a == 0) continue;
                x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x + 1);
                y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y + 1);
            }
        return new RectInt(x0, y0, x1 - x0, y1 - y0);
    }

    /// <summary>This sheet in this enemy's colors.</summary>
    public Texture2D Recolor(Texture2D sheet)
    {
        int mix = 0;
        for (int i = 0; i < swaps.Length; i++) mix = mix * swaps[i].options.Length + _picked[i];
        if (Recolored.TryGetValue((sheet, mix), out Texture2D made) && made != null) return made;

        var colors = new Dictionary<Color32, Color32>();
        for (int i = 0; i < swaps.Length; i++)
        {
            Color[] to = swaps[i].options[_picked[i]].to;
            for (int c = 0; c < swaps[i].from.Length && c < to.Length; c++) colors[swaps[i].from[c]] = to[c];
        }
        Color32[] pixels = sheet.GetPixels32();
        for (int i = 0; i < pixels.Length; i++)
            if (pixels[i].a > 0 && colors.TryGetValue(pixels[i], out Color32 color)) pixels[i] = color;
        made = new Texture2D(sheet.width, sheet.height, TextureFormat.RGBA32, false)
            { name = sheet.name + " " + mix, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
        made.SetPixels32(pixels);
        made.Apply(false); // kept readable, because BodyParts measures it
        Recolored[(sheet, mix)] = made;
        return made;
    }
}
