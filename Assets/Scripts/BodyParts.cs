using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Lets an enemy come apart when it's killed. Its sprite is cut into parts, held together by joints. A kill breaks
/// some of the joints, more for harder hits, and whatever is still joined flies off as one chunk. Which joints
/// break is random, starting near where it was hit, so kills rarely look the same.
/// </summary>
public class BodyParts : MonoBehaviour
{
    [System.Serializable]
    public struct Joint
    {
        public string name;
        [Tooltip("The two parts it holds together: their places in the sheet, counted from 0.")]
        public int a, b;
        [Tooltip("Where it is in the sprite, in pixels from the top left.")]
        public Vector2 at;
    }

    private Texture2D _sheet; // in this enemy's colors

    [Tooltip("One square per part in a row, each the size of the whole sprite with only that part drawn. Needs Read/Write on.")]
    [SerializeField] private Texture2D sheet;
    [SerializeField] private Joint[] joints;
    [Tooltip("Rolls along the floor and ends up the right way round to look at, instead of lying flat. -1 for none.")]
    [SerializeField] private int roundPart = -1;
    [Tooltip("Every part that flies off alone rolls and ends up facing the player, like Round Part. For slime blobs, which can't be seen lying flat.")]
    [SerializeField] private bool allRound = false;
    [Tooltip("With All Round: they never turn, in the air or along the floor, and sit the right way up where they stop.")]
    [SerializeField] private bool upright = false;

    [Header("How Far It Breaks Up")]
    [Tooltip("The launch speeds of the weakest and hardest hits, in m/s.")]
    [SerializeField] private Vector2 hitSpeeds = new Vector2(10f, 42f);
    [Tooltip("Joints broken by the weakest and hardest hits.")]
    [SerializeField] private Vector2 jointsBroken = new Vector2(3f, 6.5f);
    [Tooltip("Each kill can break up to this many joints more or fewer.")]
    [SerializeField] private float variation = 1f;
    [Tooltip("How often the joint nearest the hit is the first to go.")]
    [SerializeField, Range(0f, 1f)] private float breaksWhereHit = 0.7f;

    [Header("Chunks")]
    [Tooltip("Share of the hit's speed that each chunk gets.")]
    [SerializeField] private Vector2 shareOfSpeed = new Vector2(0.25f, 0.6f);
    [Tooltip("How hard chunks are pushed away from each other, in m/s.")]
    [SerializeField] private Vector2 outward = new Vector2(2f, 5f);
    [SerializeField] private Vector2 upward = new Vector2(2f, 6f);

    private class Cut
    {
        public Sprite[] sprites;
        public Rect[] areas; // the drawn part of each, in the sprite's own units
    }

    private static readonly Dictionary<Texture2D, Cut> Cuts = new Dictionary<Texture2D, Cut>();

    private void Start() => _sheet = TryGetComponent(out EnemyLook look) ? look.Recolor(sheet) : sheet;

    /// <summary>Replaces the sprite with flying chunks. The caller removes the enemy.</summary>
    public void Break(SpriteRenderer source, Vector3 hitPoint, Vector3 launch, float gravity, LayerMask level, Stuffing stuffing)
    {
        Cut cut = GetCut(_sheet != null ? _sheet : sheet);
        float size = sheet.height;

        // The sprite may not turn around the middle of its drawing, which is what the parts are measured from.
        Vector3 off = new Vector2(source.sprite.rect.width * 0.5f - source.sprite.pivot.x, size * 0.5f - source.sprite.pivot.y) / source.sprite.pixelsPerUnit;

        // Nearest the hit first, or any order.
        Vector3 hit = source.transform.InverseTransformPoint(hitPoint);
        if (source.flipX) hit.x = -hit.x;
        hit -= off;
        if (source.flipX) off.x = -off.x;
        var order = new List<Joint>(joints);
        for (int i = order.Count - 1; i > 0; i--)
        {
            int swap = Random.Range(0, i + 1);
            (order[i], order[swap]) = (order[swap], order[i]);
        }
        if (Random.value < breaksWhereHit)
        {
            int nearest = 0;
            float best = float.MaxValue;
            for (int i = 0; i < order.Count; i++)
            {
                float away = (new Vector2(order[i].at.x / size - 0.5f, 0.5f - order[i].at.y / size) - (Vector2)hit).sqrMagnitude;
                if (away < best) { best = away; nearest = i; }
            }
            (order[0], order[nearest]) = (order[nearest], order[0]);
        }

        float hardness = Mathf.InverseLerp(hitSpeeds.x, hitSpeeds.y, launch.magnitude);
        float wanted = Mathf.Lerp(jointsBroken.x, jointsBroken.y, hardness) + Random.Range(-variation, variation);
        int broken = Mathf.Clamp(Mathf.RoundToInt(wanted), 1, order.Count);

        // Parts still joined end up with the same number.
        int parts = cut.sprites.Length;
        var chunk = new int[parts];
        for (int i = 0; i < parts; i++) chunk[i] = i;
        for (int i = broken; i < order.Count; i++)
        {
            int from = chunk[order[i].b], to = chunk[order[i].a];
            for (int p = 0; p < parts; p++) if (chunk[p] == from) chunk[p] = to;
        }

        // The middle of what's drawn. The sprite itself can have a lot of empty room around it.
        Rect all = cut.areas[0];
        foreach (Rect a in cut.areas) all = Rect.MinMaxRect(Mathf.Min(all.xMin, a.xMin), Mathf.Min(all.yMin, a.yMin), Mathf.Max(all.xMax, a.xMax), Mathf.Max(all.yMax, a.yMax));
        Vector3 middle = source.transform.TransformPoint(source.flipX ? -all.center.x : all.center.x, all.center.y, 0f) + source.transform.TransformVector(off);
        for (int id = 0; id < parts; id++)
        {
            var sprites = new List<Sprite>();
            Rect area = default;
            for (int p = 0; p < parts; p++)
            {
                if (chunk[p] != id) continue;
                Rect a = cut.areas[p];
                area = sprites.Count == 0 ? a : Rect.MinMaxRect(Mathf.Min(area.xMin, a.xMin), Mathf.Min(area.yMin, a.yMin), Mathf.Max(area.xMax, a.xMax), Mathf.Max(area.yMax, a.yMax));
                sprites.Add(cut.sprites[p]);
            }
            if (sprites.Count == 0) continue;
            if (source.flipX) area.x = -area.xMax;

            Vector3 at = source.transform.TransformPoint((Vector3)area.center + off), apart = at - middle;
            Vector3 velocity = launch * Random.Range(shareOfSpeed.x, shareOfSpeed.y)
                + apart.normalized * Random.Range(outward.x, outward.y) + Random.insideUnitSphere * 1.5f;
            velocity.y = Mathf.Max(velocity.y, 0f) + Random.Range(upward.x, upward.y);
            // It can reach into a wall beside it.
            if (Physics.SphereCast(middle, 0.35f, apart, out RaycastHit wall, apart.magnitude, level, QueryTriggerInteraction.Ignore)) at = middle + apart.normalized * wall.distance;
            if (Physics.Linecast(middle, at, level, QueryTriggerInteraction.Ignore)) at = middle; // the middle was already touching one

            bool rolls = sprites.Count == 1 && (allRound || sprites[0] == (roundPart >= 0 ? cut.sprites[roundPart] : null));
            new GameObject("Chunk").AddComponent<BodyChunk>().Setup(sprites, area, source, at, velocity, gravity, rolls, level, stuffing, rolls && upright);
        }
        if (stuffing.gouts != null) Splatter.Kill(middle, launch, hardness, stuffing, source.sharedMaterial, level);
        else stuffing.Throw(middle, launch + Vector3.up * launch.magnitude * 0.3f, 8 + broken * 4);
    }

    private static Cut GetCut(Texture2D sheet)
    {
        if (Cuts.TryGetValue(sheet, out Cut cut) && cut.sprites[0] != null) return cut;
        int size = sheet.height, count = sheet.width / size;
        cut = new Cut { sprites = new Sprite[count], areas = new Rect[count] };
        Color32[] pixels = sheet.GetPixels32();
        for (int i = 0; i < count; i++)
        {
            cut.sprites[i] = Sprite.Create(sheet, new Rect(i * size, 0, size, size), new Vector2(0.5f, 0.5f), size, 0, SpriteMeshType.FullRect);
            int x0 = size, y0 = size, x1 = 0, y1 = 0;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    if (pixels[y * sheet.width + i * size + x].a == 0) continue;
                    x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x + 1);
                    y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y + 1);
                }
            cut.areas[i] = Rect.MinMaxRect(x0 / (float)size - 0.5f, y0 / (float)size - 0.5f, x1 / (float)size - 0.5f, y1 / (float)size - 0.5f);
        }
        return Cuts[sheet] = cut;
    }
}
