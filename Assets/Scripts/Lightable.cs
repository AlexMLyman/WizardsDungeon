using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A torch, brazier or lamp that can start out unlit. The player's shots light it (Weapon.ResolveHitscan finds it
/// through its collider, which must be on the Environment layer) and so do fire grenades (FireBlast); enemy shots
/// don't. Once lit it stays lit. Puzzle doors will listen to Lit (Alex, 2026-12-30).
/// While unlit, its GlowSource is off, its flame object (the halo) is hidden and the sprite shows the unlit frame.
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
    }

    // Burns bright for a moment as it catches, then settles.
    private IEnumerator Flare()
    {
        if (glow == null) yield break;
        for (float t = 0f; t < flareTime; t += Time.deltaTime)
        {
            float k = t / flareTime;
            glow.Level = Mathf.Lerp(flareLevel, 1f, 1f - (1f - k) * (1f - k));
            yield return null;
        }
        glow.Level = 1f;
    }
}
