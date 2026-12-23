using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Cuts a sprite into square pieces that fly apart, fall to the floor and shrink away. They have no
/// colliders: each one looks once for the wall and floor it will reach.
/// </summary>
public class SpritePieces : MonoBehaviour
{
    private const int Columns = 3, Rows = 4;
    private const float Gravity = 22f, LieTime = 0.9f, ShrinkTime = 0.25f;
    private const float Drag = 4f; // how fast carried pieces slow down, per second

    private class Piece
    {
        public Transform transform;
        public Vector3 position, velocity;
        public float travel, floor, roll, spin;
        public bool landed;
    }

    private static readonly Dictionary<Sprite, Sprite[]> Cuts = new Dictionary<Sprite, Sprite[]>();

    private readonly List<Piece> _pieces = new List<Piece>();
    private Vector3 _scale;
    private float _age, _drag;

    public static void Shatter(SpriteRenderer source, float floor, Vector3 direction, float carry)
    {
        var pieces = new GameObject(source.name + " pieces").AddComponent<SpritePieces>();
        pieces.Setup(source, floor, direction, carry);
    }

    private void Setup(SpriteRenderer source, float floor, Vector3 direction, float carry)
    {
        _drag = carry > 0f ? Drag : 0f;
        _scale = source.transform.lossyScale;
        Vector3 middle = source.bounds.center;
        direction.y = 0f;
        direction = Vector3.ClampMagnitude(direction, 1f);
        int walls = LayerMask.GetMask("Environment");

        foreach (Sprite cut in Cut(source.sprite))
        {
            var r = new GameObject("Piece").AddComponent<SpriteRenderer>();
            r.transform.SetParent(transform, false);
            r.sprite = cut;
            r.sharedMaterial = source.sharedMaterial;
            r.color = source.color;
            r.transform.localScale = _scale;

            // Where this square was in the whole sprite.
            Vector2 offset = (cut.rect.center - source.sprite.rect.position - source.sprite.pivot) / source.sprite.pixelsPerUnit;
            var p = new Piece { transform = r.transform, position = source.transform.TransformPoint(offset) };
            Vector3 outward = p.position - middle;
            p.velocity = outward * Random.Range(3f, 6f) + direction * (carry > 0f ? carry * Drag * Random.Range(0.6f, 1.15f) : Random.Range(1.5f, 5f)) + Random.insideUnitSphere * 1.5f;
            p.velocity.y = Random.Range(2f, 5f) + outward.y * 3f;

            Vector3 flat = new Vector3(p.velocity.x, 0f, p.velocity.z);
            p.travel = Breakable.FreeDistance(p.position, 0.1f, flat, 15f, carry > 0f);
            Vector3 end = p.position + Vector3.ClampMagnitude(carry > 0f ? flat / Drag : flat * 0.6f, p.travel);
            p.floor = Physics.Raycast(end + Vector3.up * 0.1f, Vector3.down, out RaycastHit ground, 10f, walls, QueryTriggerInteraction.Ignore)
                ? ground.point.y : floor;
            p.floor += cut.rect.height / cut.pixelsPerUnit * _scale.y * 0.4f;
            p.spin = Random.Range(-400f, 400f);
            _pieces.Add(p);
        }
        Pose();
    }

    private void LateUpdate()
    {
        _age += Time.deltaTime;
        if (_age > LieTime + ShrinkTime)
        {
            Destroy(gameObject);
            return;
        }
        foreach (Piece p in _pieces)
        {
            if (p.landed) continue;
            p.velocity.y -= Gravity * Time.deltaTime;
            float slowed = Mathf.Exp(-_drag * Time.deltaTime);
            p.velocity.x *= slowed;
            p.velocity.z *= slowed;
            Vector3 step = p.velocity * Time.deltaTime;
            Vector3 flat = new Vector3(step.x, 0f, step.z);
            // Rounding can leave travel a hair below zero; a negative travel would send the piece backwards, twice
            // as far each frame, until it was off at infinity (the "Invalid worldAABB" errors).
            if (flat.magnitude > p.travel) flat = flat.normalized * Mathf.Max(0f, p.travel);
            p.travel = Mathf.Max(0f, p.travel - flat.magnitude);
            p.position += new Vector3(flat.x, step.y, flat.z);
            p.roll += p.spin * Time.deltaTime;
            if (p.position.y > p.floor) continue;

            p.position.y = p.floor;
            if (p.velocity.y < -4f) // one low bounce
            {
                p.velocity = new Vector3(p.velocity.x * 0.4f, -p.velocity.y * 0.3f, p.velocity.z * 0.4f);
                p.spin *= 0.4f;
            }
            else p.landed = true;
        }
        Pose();
    }

    private void Pose()
    {
        Quaternion facing = Camera.main != null ? Quaternion.Euler(0f, Camera.main.transform.eulerAngles.y, 0f) : Quaternion.identity;
        float size = 1f - Mathf.Clamp01((_age - LieTime) / ShrinkTime);
        foreach (Piece p in _pieces)
        {
            p.transform.SetPositionAndRotation(p.position, facing * Quaternion.Euler(0f, 0f, p.roll));
            p.transform.localScale = _scale * size;
        }
    }

    // Squares covering just the drawn part of the sprite, on whole pixels.
    private static Sprite[] Cut(Sprite sprite)
    {
        if (Cuts.TryGetValue(sprite, out var cuts) && cuts[0] != null) return cuts;

        Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
        foreach (Vector2 v in sprite.vertices)
        {
            min = Vector2.Min(min, v);
            max = Vector2.Max(max, v);
        }
        Vector2 corner = sprite.rect.position + sprite.pivot;
        Vector2Int from = Vector2Int.FloorToInt(corner + min * sprite.pixelsPerUnit), to = Vector2Int.CeilToInt(corner + max * sprite.pixelsPerUnit);
        from = Vector2Int.Max(from, Vector2Int.RoundToInt(sprite.rect.min));
        to = Vector2Int.Min(to, Vector2Int.RoundToInt(sprite.rect.max));

        cuts = new Sprite[Columns * Rows];
        for (int i = 0; i < cuts.Length; i++)
        {
            int c = i % Columns, r = i / Columns;
            int x0 = from.x + (to.x - from.x) * c / Columns, x1 = from.x + (to.x - from.x) * (c + 1) / Columns;
            int y0 = from.y + (to.y - from.y) * r / Rows, y1 = from.y + (to.y - from.y) * (r + 1) / Rows;
            cuts[i] = Sprite.Create(sprite.texture, new Rect(x0, y0, x1 - x0, y1 - y0), new Vector2(0.5f, 0.5f), sprite.pixelsPerUnit, 0, SpriteMeshType.FullRect);
        }
        return Cuts[sprite] = cuts;
    }
}
