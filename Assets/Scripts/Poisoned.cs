using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A poisoned enemy, added to it by whatever poisoned it (PoisonCloud). The poison works for a while after the
/// last time it was in the cloud, taking a little health every tick (without staggering it, so it keeps
/// fighting) and slowed. It's tinted sickly green, and every tick it winces, flashes greener and gives off a
/// burst of bubbles; between ticks green bubbles float up off it and pop. Killed while poisoned, it melts into a
/// bubbling puddle (PoisonMelt).
/// </summary>
public class Poisoned : MonoBehaviour
{
    public struct Poison
    {
        public Color light, mid, dark;
        public Material material;
        public float tick;
        public float cloudDamage;   // each tick while it's still in the cloud
        public float afterDamage;   // each tick once it's out
        public float slow;   // the share of its speed it goes at while poisoned (1 for none)
        public float bubblesPerSecond;
        public Color tint;   // multiplied into its sprite while poisoned
    }

    private struct Bubble { public Vector3 at; public float age, life, rise, wobble, seed; public int size; }

    private const float PopTime = 0.07f;
    private const float Sick = 0.5f, Flash = 0.75f, FlashTime = 0.15f;
    private const float WinceSize = 0.4f;   // of a hit's jolt

    private SpriteRenderer _sprite;
    private float _flashAt = -1f;
    /// <summary>Its sprite's color before anything tinted it.</summary>
    public Color OwnColor { get; private set; } = Color.white;

    private Enemy _enemy;
    private Collider _body;
    private Poison _poison;
    private float _until, _inCloudUntil, _nextTick, _bubbleDebt;
    private readonly List<Bubble> _bubbles = new();
    private Camera _cam;

    /// <summary>Poisons an enemy, or keeps it poisoned, for at least the given time from now.</summary>
    public static Poisoned Apply(Enemy enemy, in Poison poison, float duration)
    {
        if (enemy == null || enemy.IsDead) return null;
        if (!enemy.TryGetComponent(out Poisoned poisoned))
        {
            poisoned = enemy.gameObject.AddComponent<Poisoned>();
            poisoned._enemy = enemy;
            poisoned._body = enemy.GetComponentInChildren<Collider>();
            poisoned._nextTick = Time.time + poison.tick;
            poisoned._sprite = enemy.GetComponentInChildren<SpriteRenderer>();
            // Frozen may have tinted it already.
            poisoned.OwnColor = enemy.TryGetComponent(out Frozen frozen) ? frozen.OwnColor : poisoned._sprite != null ? poisoned._sprite.color : Color.white;
        }
        poisoned._poison = poison;
        poisoned._until = Mathf.Max(poisoned._until, Time.time + duration);
        // The cloud checks once a tick; until its next check, it's taken to still be inside.
        poisoned._inCloudUntil = Time.time + poison.tick * 1.2f;
        return poisoned;
    }

    public bool Active => _enemy != null && !_enemy.IsDead && Poisoning;
    /// <summary>Whether the poison is still working, dead or not (Enemy asks as it dies).</summary>
    public bool Poisoning => Time.time <= _until;

    private void Update()
    {
        if (_cam == null) _cam = Camera.main;
        bool active = Active;
        if (!active && _bubbles.Count == 0) { Untint(); Destroy(this); return; }

        if (active)
        {
            if (Time.time >= _nextTick)
            {
                _nextTick += _poison.tick;
                if (_poison.slow < 1f) _enemy.Slow(_poison.slow, _poison.tick * 1.5f);
                _flashAt = Time.time;
                _enemy.Wince(WinceSize);
                _bubbleDebt += 3f;   // a burst with each sting
                _enemy.TakeDamageOverTime(Time.time <= _inCloudUntil ? _poison.cloudDamage : _poison.afterDamage);   // may kill it, and melt it
                if (this == null || _enemy == null) return;
                active = Active;
            }
            if (active) { Spawn(); Tint(); }
            else Untint();
        }
        Draw();
    }

    // Sickly green, flashing greener with each sting. Frozen's tint wins while it's frozen.
    private void Tint()
    {
        if (_sprite == null || _enemy.IsFrozen) return;
        float flash = _flashAt >= 0f ? 1f - Mathf.Clamp01((Time.time - _flashAt) / FlashTime) : 0f;
        _sprite.color = Color.Lerp(OwnColor, OwnColor * _poison.tint, Mathf.Lerp(Sick, Flash, flash));
    }

    private void Untint()
    {
        if (_sprite != null && _enemy != null && !_enemy.IsFrozen) _sprite.color = OwnColor;
    }

    /// <summary>Died of poison: its sprite melts into a puddle where it stood.</summary>
    public void Melt(SpriteRenderer sprite) => PoisonMelt.Play(sprite, _poison);

    // New bubbles from somewhere on its body, fewer as the poison wears off.
    private void Spawn()
    {
        float left = Mathf.Clamp01((_until - Time.time) / 1f);
        _bubbleDebt += _poison.bubblesPerSecond * Mathf.Lerp(0.4f, 1f, left) * Time.deltaTime;
        if (_bubbleDebt < 1f) return;
        Bounds b = _body != null ? _body.bounds : new Bounds(transform.position, Vector3.one);
        while (_bubbleDebt >= 1f)
        {
            _bubbleDebt -= 1f;
            Vector2 side = Random.insideUnitCircle * (b.extents.x * 0.6f);
            _bubbles.Add(new Bubble
            {
                at = new Vector3(b.center.x + side.x, Mathf.Lerp(b.min.y + b.size.y * 0.3f, b.max.y, Random.value), b.center.z + side.y),
                life = Random.Range(0.7f, 1.4f),
                rise = Random.Range(0.5f, 1.1f),
                wobble = Random.Range(0.04f, 0.1f),
                seed = Random.value * 10f,
                size = Random.value < 0.35f ? 2 : 1
            });
        }
    }

    // Each bubble: a little ring of dots facing the camera, a bright fleck on it, rising and swaying; then a
    // pop, a few bright dots flying apart, and it's gone.
    private void Draw()
    {
        float dot = ArcPixels.Dot;
        Vector3 right = _cam != null ? _cam.transform.right : Vector3.right, up = _cam != null ? _cam.transform.up : Vector3.up;
        for (int i = _bubbles.Count - 1; i >= 0; i--)
        {
            var b = _bubbles[i];
            b.age += Time.deltaTime;
            if (b.age >= b.life + PopTime) { _bubbles.RemoveAt(i); continue; }
            b.at += Vector3.up * (b.rise * Time.deltaTime);
            _bubbles[i] = b;
            if (_cam == null || _poison.material == null) continue;
            Vector3 c = b.at + right * (Mathf.Sin(b.age * 9f + b.seed) * b.wobble);
            if (b.age >= b.life)
            {
                float spread = (1.5f + 2f * (b.age - b.life) / PopTime) * b.size * dot;
                foreach (var d in Pop) ArcPixels.Add(c + (right * d.x + up * d.y) * spread, _poison.light, dot, false, _poison.material);
                continue;
            }
            var ring = b.size == 2 ? Big : Small;
            foreach (var d in ring) ArcPixels.Add(c + (right * d.x + up * d.y) * dot, _poison.mid, dot, false, _poison.material);
            ArcPixels.Add(c + (right * -1f + up * (b.size == 2 ? 1f : 0.5f)) * (dot * 0.9f) - _cam.transform.forward * 0.01f, _poison.light, dot, false, _poison.material);
        }
    }

    // Rings of dots, in dots from the middle.
    private static readonly Vector2[] Small = { new(1, 0), new(-1, 0), new(0, 1), new(0, -1) };
    private static readonly Vector2[] Big =
    {
        new(-1, 2), new(0, 2), new(1, 2), new(2, 1), new(2, 0), new(2, -1), new(1, -2), new(0, -2), new(-1, -2), new(-2, -1), new(-2, 0), new(-2, 1)
    };
    private static readonly Vector2[] Pop = { new(1, 1), new(-1, 1), new(1, -1), new(-1, -1) };
}
