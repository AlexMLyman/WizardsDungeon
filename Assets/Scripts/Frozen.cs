using UnityEngine;

/// <summary>
/// An enemy frozen solid, added to it by whatever froze it (IceBurst). It stops dead (Enemy.Freeze: no moving,
/// acting or staggering), tinted icy and encased in a block of ice (world pixels in front of it, sized to its
/// body: a faceted outline with a jagged top and glinting streaks across it), until it thaws:
/// the block flickers over the last moment, then cracks off in shards and it carries on, chilled: slowed for a
/// moment, its icy tint fading. Killed while frozen, it shatters, ice and all.
/// </summary>
public class Frozen : MonoBehaviour
{
    private const float ThawTime = 0.4f;

    private Enemy _enemy;
    private SpriteRenderer _sprite;
    private Collider _body;
    private Color _ownColor;
    /// <summary>Its sprite's color before anything tinted it.</summary>
    public Color OwnColor => _ownColor;
    private IceShards.Look _look;
    private Color _tint;
    private float _until, _seed, _thawSlow = 1f, _thawSlowTime, _chilledUntil = -1f;
    private bool _froze, _done;
    private Bounds _lastBounds;
    private Camera _cam;

    /// <summary>Freezes an enemy, or keeps it frozen, for at least the given time from now.</summary>
    /// <param name="thawSlow">The share of its speed it goes at for thawSlowTime after it thaws.</param>
    public static Frozen Apply(Enemy enemy, in IceShards.Look look, Color tint, float duration, float thawSlow = 1f, float thawSlowTime = 0f)
    {
        if (enemy == null || enemy.IsDead) return null;
        if (!enemy.TryGetComponent(out Frozen frozen))
        {
            frozen = enemy.gameObject.AddComponent<Frozen>();
            frozen._enemy = enemy;
            frozen._sprite = enemy.GetComponentInChildren<SpriteRenderer>();
            frozen._body = enemy.GetComponentInChildren<Collider>();
            // Poisoned may have tinted it already.
            frozen._ownColor = enemy.TryGetComponent(out Poisoned poisoned) ? poisoned.OwnColor : frozen._sprite != null ? frozen._sprite.color : Color.white;
            frozen._seed = Random.value * 10f;
            if (frozen._body != null) frozen._lastBounds = frozen._body.bounds;
        }
        frozen._look = look;
        frozen._tint = tint;
        frozen._thawSlow = thawSlow;
        frozen._thawSlowTime = thawSlowTime;
        frozen._until = Mathf.Max(frozen._until, Time.time + duration);
        if (!frozen._froze) frozen._froze = enemy.Freeze();
        if (frozen._froze) frozen.Tint(1f);
        return frozen;
    }

    private void Tint(float k)
    {
        if (_sprite != null) _sprite.color = Color.Lerp(_ownColor, _ownColor * _tint, k);
    }

    private void Update()
    {
        if (_cam == null) _cam = Camera.main;
        if (_enemy == null) { Destroy(this); return; }
        if (_body != null) _lastBounds = _body.bounds;

        if (_enemy.IsDead) { if (_chilledUntil >= 0f) End(); else Shatter(); return; }
        if (_chilledUntil >= 0f)
        {
            // Thawed and chilled: the tint fades as the slow wears off.
            float chill = (_chilledUntil - Time.time) / Mathf.Max(_thawSlowTime, 0.01f);
            if (chill <= 0f) { End(); return; }
            Tint(chill * 0.6f);
            return;
        }
        if (!_froze)
        {
            // It was mid-knockback: try again until it can be frozen, or the freeze runs out.
            if (Time.time > _until) { End(); return; }
            _froze = _enemy.Freeze();
            if (!_froze) return;
        }
        if (!_enemy.IsFrozen) { End(); return; }   // knocked out of the ice
        if (Time.time >= _until)
        {
            _enemy.Thaw();
            CrackOff();
            if (_thawSlow < 1f && _thawSlowTime > 0f)
            {
                _enemy.Slow(_thawSlow, _thawSlowTime);
                _chilledUntil = Time.time + _thawSlowTime;
                Tint(0.6f);
                return;
            }
            End();
            return;
        }

        // Thawing: the block flickers, and it flickers back to its own colors.
        float left = _until - Time.time;
        bool shown = left > ThawTime || (Time.frameCount / 3) % 2 == 0;
        Tint(shown ? 1f : 0.3f);
        if (shown) Block();
    }

    // The block of ice, in front of it and facing the camera, sized to its body (from the floor to the top of
    // it, a little over three quarters as wide): a thick faceted outline (lit top and left, shadowed right) with a
    // jagged top, a veil of dots across it and glinting streaks.
    private void Block()
    {
        if (_cam == null || _look.material == null) return;
        Bounds b = _lastBounds;
        float dot = ArcPixels.Dot;
        // Its body box stops short of its feet: from the floor.
        float floor = Physics.Raycast(transform.position + Vector3.up * 0.5f, Vector3.down, out RaycastHit ground, 3f, (1 << 0) | (1 << 3), QueryTriggerInteraction.Ignore)
            ? ground.point.y : b.min.y;
        float h = b.max.y - floor + dot * 3f, w = Mathf.Min(Mathf.Max(b.size.x, b.size.z), h * 0.75f) + dot * 2f;
        // In the sprite's own plane, a hair in front of it, so the two don't slide against each other.
        Transform face = _sprite != null ? _sprite.transform : _cam.transform;
        Vector3 ux = Vector3.ProjectOnPlane(face.right, Vector3.up).normalized, uy = Vector3.up;
        Vector3 toward = Vector3.ProjectOnPlane(-_cam.transform.forward, Vector3.up).normalized;
        // Its body's middle, moved onto the sprite's plane (the sprite's own middle is off to one side of what's drawn).
        Vector3 mid = b.center;
        if (_sprite != null)
        {
            Vector3 n = face.forward, p = _sprite.bounds.center;
            mid -= n * Vector3.Dot(mid - p, n);
        }
        Vector3 origin = new Vector3(mid.x, floor, mid.z) - ux * (w * 0.5f) + toward * 0.04f;
        int cols = Mathf.CeilToInt(w / dot), rows = Mathf.CeilToInt(h / dot);
        int salt = Mathf.FloorToInt(_seed * 1000f);
        for (int c = 0; c < cols; c++)
        {
            // A nearly flat top: a step down here and there.
            int top = rows - 1 - (ElectricBomb.Hash(salt + c / 4, 0) < 0.3f ? 1 : 0);
            for (int row = 0; row <= top; row++)
            {
                bool left = c == 0, right = c == cols - 1, bottom = row == 0, upper = row == top;
                bool inLeft = c == 1, inRight = c == cols - 2, inUpper = row == top - 1;
                Color col;
                if (left || upper) col = _look.light;
                else if (right) col = _look.dark;
                else if (bottom || inLeft || inUpper) col = _look.mid;
                else if (inRight) col = _look.dark;
                else
                {
                    int diag = (c + row) % 11;
                    if (diag <= 1 || (diag == 5 && (c + row) % 2 == 0)) col = _look.light;   // glinting streaks
                    else if ((c + row * 2) % 4 == 0) col = _look.mid;                     // the veil
                    else continue;
                }
                ArcPixels.Add(origin + ux * ((c + 0.5f) * dot) + uy * ((row + 0.5f) * dot), col, dot, false, _look.material);
            }
        }
    }

    // Thawed: the block cracks off.
    private void CrackOff()
    {
        if (_look.material != null) IceShards.Burst(_look, _lastBounds.center, 24, 3f, _lastBounds.extents * 0.5f);
    }

    // Killed while frozen: bursts into ice.
    private void Shatter()
    {
        if (_done) return;
        _done = true;
        IceShards.Burst(_look, _lastBounds.center, 45, 6f, _lastBounds.extents * 0.6f);
        Tint(0f);
        Destroy(this);
    }

    private void End()
    {
        _done = true;
        Tint(0f);
        Destroy(this);
    }

    // It can come apart and be gone in the same frame it's killed, before Update sees it.
    private void OnDestroy()
    {
        if (_done || _chilledUntil >= 0f || !gameObject.scene.isLoaded) return;
        if (_enemy == null || _enemy.IsDead) IceShards.Burst(_look, _lastBounds.center, 45, 6f, _lastBounds.extents * 0.6f);
    }
}
