using UnityEngine;

/// <summary>
/// An enemy that died of poison, melting: a copy of its sprite, left where it stood, slumps into the floor (flattening
/// and spreading from its feet) as it turns green, bubbles rising off it, and leaves a low puddle of dots that
/// bubbles for a moment and dries up. Made by Poisoned.Melt as the enemy itself is removed.
/// </summary>
public class PoisonMelt : MonoBehaviour
{
    private const float SlumpTime = 0.7f, PuddleTime = 2.2f;

    private SpriteRenderer _copy;
    private Poisoned.Poison _poison;
    private Vector3 _start, _scale;
    private float _floor, _age, _puddleHalf, _bubbleAt;
    private Color _from;
    private Vector3 _puddleAt;
    private Camera _cam;

    public static void Play(SpriteRenderer source, in Poisoned.Poison poison)
    {
        var go = new GameObject(source.name + " melting");
        var melt = go.AddComponent<PoisonMelt>();
        melt._poison = poison;
        Transform t = source.transform;
        go.transform.SetPositionAndRotation(t.position, t.rotation);
        go.transform.localScale = t.lossyScale;
        melt._copy = go.AddComponent<SpriteRenderer>();
        melt._copy.sprite = source.sprite;
        melt._copy.sharedMaterial = source.sharedMaterial;
        melt._copy.flipX = source.flipX;
        melt._copy.color = source.color;
        melt._copy.sortingLayerID = source.sortingLayerID;
        melt._copy.sortingOrder = source.sortingOrder;
        melt._from = source.color;
        melt._start = t.position;
        melt._scale = t.lossyScale;
        melt._floor = Physics.Raycast(t.position + Vector3.up * 0.2f, Vector3.down, out RaycastHit ground, 6f, (1 << 0) | (1 << 3), QueryTriggerInteraction.Ignore)
            ? ground.point.y : source.bounds.min.y;
        // The puddle is about as wide as what's drawn of it, roughly (the sprite's bounds include its padding).
        melt._puddleHalf = Mathf.Clamp(source.bounds.extents.x * 0.35f, 0.3f, 1.2f);
        melt._puddleAt = new Vector3(t.position.x, melt._floor, t.position.z);
    }

    private void Update()
    {
        _age += Time.deltaTime;
        if (_cam == null) _cam = Camera.main;
        float k = Mathf.Clamp01(_age / SlumpTime);
        if (_copy != null)
        {
            if (k >= 1f) { Destroy(_copy); _copy = null; }
            else
            {
                // Slumps from its feet: flatter and a little wider, the floor staying put under it.
                float down = 1f - k * k, wide = 1f + 0.35f * k;
                transform.localScale = new Vector3(_scale.x * wide, _scale.y * down, _scale.z);
                transform.position = new Vector3(_start.x, _floor + (_start.y - _floor) * down, _start.z);
                _copy.color = Color.Lerp(_from, _from * _poison.tint * 0.85f, k);
            }
        }
        Puddle(k);
        if (_age >= SlumpTime + PuddleTime) Destroy(gameObject);
    }

    // A low mound of dots facing the camera, growing as it slumps, bubbling, then drying up from the edge.
    private void Puddle(float slump)
    {
        if (_cam == null || _poison.material == null) return;
        float dot = ArcPixels.Dot;
        float dry = Mathf.Clamp01((_age - SlumpTime) / PuddleTime);
        float half = _puddleHalf * Mathf.Lerp(0.3f, 1f, slump) * (1f - dry * 0.4f);
        Vector3 right = Vector3.ProjectOnPlane(_cam.transform.right, Vector3.up).normalized;
        Vector3 toward = Vector3.ProjectOnPlane(-_cam.transform.forward, Vector3.up).normalized;
        int n = Mathf.CeilToInt(half / dot);
        int frame = Mathf.FloorToInt(Time.time * 6f);
        for (int a = -n; a <= n; a++)
        {
            float across = Mathf.Abs(a) / (float)Mathf.Max(n, 1);
            int rows = across < 0.4f ? 3 : across < 0.75f ? 2 : 1;
            for (int r = 0; r < rows; r++)
            {
                if (ElectricBomb.Hash(a * 7 + r, frame / 4) < dry * (0.6f + across)) continue;   // drying up from the edge
                Color c = r == rows - 1 ? (ElectricBomb.Hash(a + 31 * r, frame) < 0.12f ? _poison.light : _poison.mid) : _poison.dark;
                ArcPixels.Add(_puddleAt + right * (a * dot) + Vector3.up * ((r + 0.5f) * dot) + toward * 0.05f, c, dot, false, _poison.material);
            }
        }
        // Bubbles welling up out of it and popping.
        if (dry < 0.8f && Time.time >= _bubbleAt)
        {
            _bubbleAt = Time.time + Random.Range(0.12f, 0.3f);
            _pop = _puddleAt + right * (Random.Range(-half, half) * 0.8f) + Vector3.up * (dot * 3f) + toward * 0.06f;
            _popAge = 0f;
        }
        if (_popAge < 0.25f)
        {
            _popAge += Time.deltaTime;
            Vector3 up = Vector3.up;
            float grow = _popAge < 0.18f ? 1f : 2f;
            Color c = _popAge < 0.18f ? _poison.mid : _poison.light;
            ArcPixels.Add(_pop + right * (dot * grow), c, dot, false, _poison.material);
            ArcPixels.Add(_pop - right * (dot * grow), c, dot, false, _poison.material);
            ArcPixels.Add(_pop + up * (dot * grow), c, dot, false, _poison.material);
            if (_popAge < 0.18f) ArcPixels.Add(_pop - up * dot, c, dot, false, _poison.material);
        }
    }

    private Vector3 _pop;
    private float _popAge = 1f;
}
