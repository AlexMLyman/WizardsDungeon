using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A coffin that spawns zombies (Alex, 2027-01-01, after Gauntlet's generators). It stands shut and harmless until
/// something hits it; then the lid swings open and a zombie climbs out every few seconds, a few alive at most. Each
/// further hit cracks the wood and dims the grey grave-light inside; the last one smashes it like a barrel and the
/// spawning stops. Hits come in through IDamageable, on the Environment-layer collider under it.
/// </summary>
public class CoffinSpawner : MonoBehaviour, IDamageable
{
    private enum State { Closed, Opening, Open, Broken }

    [SerializeField] private SpriteRenderer sprite;
    [SerializeField] private Sprite closedSprite, ajarSprite;
    [Tooltip("Open, two shimmer frames for each number of hits taken since opening: 0 hits first, then 1, 2, 3.")]
    [SerializeField] private Sprite[] openSprites;
    [Tooltip("Seconds the lid shows ajar before it's open and spawning.")]
    [SerializeField, Min(0f)] private float openTime = 0.25f;
    [SerializeField, Min(0.05f)] private float shimmerTime = 0.2f;

    [Header("Spawning")]
    [SerializeField] private GameObject enemy;
    [Tooltip("Seconds between zombies. The first climbs out this long after it opens.")]
    [SerializeField, Min(0.5f)] private float spawnEvery = 4f;
    [Tooltip("At most this many of its own zombies alive at once.")]
    [SerializeField, Min(1)] private int maxAlive = 3;
    [Tooltip("How far in front of the coffin (toward the player) a zombie appears.")]
    [SerializeField, Min(0f)] private float spawnOut = 1.1f;
    [SerializeField] private GameObject spawnEffect;

    [Header("Breaking")]
    [Tooltip("Hits after the one that opens it. The last one smashes it.")]
    [SerializeField, Min(1)] private int hitsToBreak = 3;
    [Tooltip("A hit within this long of the last one doesn't count, so one blast doesn't take several at once.")]
    [SerializeField, Min(0f)] private float hitCooldown = 0.15f;
    [Tooltip("Splinters on each hit, and with the pieces when it smashes.")]
    [SerializeField] private GameObject hitEffect;
    [Tooltip("How much bigger the sprite jolts on a hit, settling over Jolt Time.")]
    [SerializeField, Min(1f)] private float joltPop = 1.12f;
    [SerializeField, Min(0.02f)] private float joltTime = 0.18f;

    private State _state = State.Closed;
    private int _hits;
    private float _t, _spawnT, _lastHit = -10f, _joltT = 10f;
    private Vector3 _spriteSize = Vector3.one;
    private readonly List<Enemy> _mine = new List<Enemy>();

    private void Awake()
    {
        if (sprite != null) _spriteSize = sprite.transform.localScale;
        Show(closedSprite);
    }

    public void TakeDamage(float damageAmount, Vector3 hitPoint, Vector3 hitDirection, float force)
    {
        if (_state == State.Broken || Time.time - _lastHit < hitCooldown) return;
        _lastHit = Time.time;
        _joltT = 0f;
        if (hitEffect != null) Instantiate(hitEffect, hitPoint, hitEffect.transform.rotation);
        if (_state == State.Closed) { _state = State.Opening; _t = 0f; Show(ajarSprite); return; }
        if (_state == State.Opening) return;
        _hits++;
        if (_hits >= hitsToBreak) Smash(hitDirection);
    }

    private void Update()
    {
        _t += Time.deltaTime;
        if (sprite != null)
        {
            _joltT += Time.deltaTime;
            sprite.transform.localScale = _spriteSize * Mathf.Lerp(joltPop, 1f, Mathf.Clamp01(_joltT / joltTime));
        }
        switch (_state)
        {
            case State.Opening:
                if (_t >= openTime) { _state = State.Open; _t = 0f; _spawnT = 0f; }
                break;
            case State.Open:
                if (openSprites != null && openSprites.Length > 0)
                {
                    int level = Mathf.Min(_hits, openSprites.Length / 2 - 1);
                    int frame = (int)(_t / shimmerTime) & 1;
                    Show(openSprites[Mathf.Min(openSprites.Length - 1, level * 2 + frame)]);
                }
                _spawnT += Time.deltaTime;
                if (_spawnT >= spawnEvery) { _spawnT = 0f; TrySpawn(); }
                break;
        }
    }

    private void TrySpawn()
    {
        _mine.RemoveAll(e => e == null || e.Health <= 0f);
        if (enemy == null || _mine.Count >= maxAlive) return;
        // Out the front: toward the player, on the floor.
        var cam = Camera.main;
        Vector3 toward = cam != null ? cam.transform.position - transform.position : transform.forward;
        toward.y = 0f;
        if (toward.sqrMagnitude < 0.01f) toward = transform.forward;
        Vector3 at = transform.position + toward.normalized * spawnOut;
        at.y = transform.position.y + enemy.transform.position.y;
        var go = Instantiate(enemy, at, Quaternion.LookRotation(toward.normalized), transform.parent);
        Physics.SyncTransforms();
        if (spawnEffect != null) Instantiate(spawnEffect, go.transform.position, Quaternion.identity);
        var brain = go.GetComponent<EnemyBrain>();
        if (brain != null) brain.Wake();
        var e = go.GetComponent<Enemy>();
        if (e != null) _mine.Add(e);
    }

    private void Smash(Vector3 direction)
    {
        _state = State.Broken;
        foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
        if (sprite != null)
        {
            sprite.transform.localScale = _spriteSize;
            Vector3 middle = sprite.bounds.center;
            SpritePieces.Shatter(sprite, transform.position.y, direction, 0f);
            if (hitEffect != null) Instantiate(hitEffect, middle, hitEffect.transform.rotation);
        }
        Destroy(gameObject);
    }

    private void Show(Sprite s) { if (sprite != null && s != null) sprite.sprite = s; }
}
