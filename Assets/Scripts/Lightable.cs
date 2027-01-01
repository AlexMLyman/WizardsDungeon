using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A torch, brazier or lamp that can start out unlit. The player's shots light it (Weapon.ResolveHitscan finds it
/// through its collider, which must be on the Environment layer) and so do fire grenades (FireBlast); enemy shots
/// don't. Once lit it stays lit. Puzzle doors will listen to Lit (Alex, 2026-12-30).
/// While unlit, its GlowSource is off, its flame object (the halo) is hidden and the sprite shows the unlit frame.
/// Wall buttons are Lightables too (Alex, 2027-01-01): "lit" means pressed. They set Lit Sprite (the pressed frame),
/// Flash Sprite (shown for a moment as it goes in) and Pop, so the press reads from across a room.
/// </summary>
[ExecuteAlways]
public class Lightable : MonoBehaviour
{
    private static readonly List<Lightable> All = new List<Lightable>();

    [SerializeField] private bool startLit = true;
    [SerializeField] private GlowSource glow;
    [Tooltip("Hidden while unlit: the halo quad, and anything else that belongs to the flame.")]
    [SerializeField] private GameObject flame;
    [SerializeField] private SpriteRenderer sprite;
    [SerializeField] private Sprite unlitSprite;
    [Tooltip("Shown once lit, for sprites that don't animate (a button's pressed frame). Empty: keep the sprite as set.")]
    [SerializeField] private Sprite litSprite;
    [Tooltip("Shown for Flash Time as it's lit, before Lit Sprite (a button's white flash). Optional.")]
    [SerializeField] private Sprite flashSprite;
    [SerializeField, Min(0f)] private float flashTime = 0.1f;
    [Tooltip("How much bigger the sprite swells as it's lit, settling back over Flare Time. 1: no pop.")]
    [SerializeField, Min(1f)] private float pop = 1f;

    [Header("Catching")]
    [Tooltip("Seconds the flare lasts when it catches.")]
    [SerializeField, Min(0.01f)] private float flareTime = 0.6f;
    [Tooltip("How much brighter than usual it burns at the start of the flare.")]
    [SerializeField, Min(1f)] private float flareLevel = 2.5f;

    private bool _lit;

    public bool IsLit => _lit;

    /// <summary>Fires once, when it catches.</summary>
    public event Action<Lightable> Lit;

    private void OnEnable()
    {
        All.Add(this);
        Show(startLit);
    }

    private void OnDisable() => All.Remove(this);

    private void OnValidate()
    {
        if (!Application.isPlaying && isActiveAndEnabled) Show(startLit);
    }

    /// <summary>Lights every one within radius of the point, for fire grenades.</summary>
    public static void LightWithin(Vector3 point, float radius)
    {
        float r2 = radius * radius;
        for (int i = All.Count - 1; i >= 0; i--)
        {
            Lightable l = All[i];
            if (!l._lit && (l.FlamePoint - point).sqrMagnitude <= r2) l.Light();
        }
    }

    private Vector3 FlamePoint => flame != null ? flame.transform.position : transform.position;

    public void Light()
    {
        if (_lit || !Application.isPlaying) return;
        Show(true);
        StartCoroutine(Flare());
        Lit?.Invoke(this);
    }

    private void Show(bool lit)
    {
        _lit = lit;
        if (glow != null) glow.enabled = lit;
        if (flame != null) flame.SetActive(lit);
        if (!lit && sprite != null && unlitSprite != null) sprite.sprite = unlitSprite;
        if (lit && sprite != null && litSprite != null) sprite.sprite = litSprite;
    }

    // Burns bright for a moment as it catches, then settles. A button flashes and pops instead.
    private IEnumerator Flare()
    {
        Vector3 size = sprite != null ? sprite.transform.localScale : Vector3.one;
        if (sprite != null && flashSprite != null) sprite.sprite = flashSprite;
        bool flashing = flashSprite != null;
        for (float t = 0f; t < flareTime; t += Time.deltaTime)
        {
            float k = t / flareTime, ease = 1f - (1f - k) * (1f - k);
            if (glow != null) glow.Level = Mathf.Lerp(flareLevel, 1f, ease);
            if (flashing && t >= flashTime) { flashing = false; if (litSprite != null) sprite.sprite = litSprite; }
            if (sprite != null && pop > 1f) sprite.transform.localScale = size * Mathf.Lerp(pop, 1f, ease);
            yield return null;
        }
        if (glow != null) glow.Level = 1f;
        if (sprite != null)
        {
            sprite.transform.localScale = size;
            if (litSprite != null) sprite.sprite = litSprite;
        }
    }
}
