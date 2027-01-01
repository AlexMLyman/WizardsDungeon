using UnityEngine;

/// <summary>
/// How lava looks and what it does. Give one to a block type in the BlockPalette and that block becomes
/// lava: VoxelLevel sinks its surface a little below the floor, lights the walls around it, and puts a
/// Lava collider on it. Changes to damage and bounce work while playing.
/// Poison pools (Alex, 2026-12-29) are the same block with Kind set to Poison: instead of throwing the player
/// back up, they let you wade through, slowly, poisoned while you're in and for a few seconds after.
/// Create via: Assets > Create > Retro Shooter > Lava Settings
/// </summary>
[CreateAssetMenu(fileName = "Lava", menuName = "Retro Shooter/Lava Settings")]
public class LavaSettings : ScriptableObject
{
    public enum Kind { Lava, Poison }
    [Tooltip("Lava throws the player back up. Poison lets them wade through, slowed and poisoned.")]
    public Kind kind = Kind.Lava;

    [Header("Touching it")]
    [Tooltip("Damage on landing in it (lava: every bounce; poison: on stepping in).")]
    [Min(0f)] public float damage = 15f;

    [Header("Poison only")]
    [Tooltip("Damage every second while in it, and for Linger Seconds after. Poison alone never kills (PlayerStats.Poison).")]
    [Min(0f)] public float tickDamage = 3f;
    [Min(0)] public int lingerSeconds = 3;
    [Tooltip("Share of walking speed while wading.")]
    [Range(0.1f, 1f)] public float wadeSpeed = 0.6f;

    [Header("Lava only")]
    [Tooltip("How far up it throws the player, in meters above the lava.")]
    [Min(0.5f)] public float bounceHeight = 3.5f;
    [Tooltip("Enemies, alive or dead, go under in this many seconds.")]
    [Min(0.05f)] public float sinkTime = 0.7f;
    [Tooltip("Particles thrown up by whatever falls in.")]
    public GameObject splash;

    [Header("Look")]
    public Material surface;
    [Tooltip("Light on the walls and floor around a pool. Rebuild the surface to see changes.")]
    [ColorUsage(false)] public Color glowColor = new Color32(255, 96, 32, 255);
    [Range(0f, 1f)] public float glowStrength = 0.8f;
    [Tooltip("How far past the edge of the pool the light reaches, in meters.")]
    [Min(0f)] public float glowReach = 4f;

    [Header("Motes (poison, Alex 2026-12-29)")]
    [Tooltip("Square motes drifting up off the surface, per 3 m cell per second. 0 for none.")]
    [Min(0f)] public float moteRate = 0f;
    [Tooltip("An unlit particle material, such as PixelSpeck.")]
    public Material moteMaterial;
    [ColorUsage(false)] public Color moteLight = new Color32(172, 236, 144, 255);
    [ColorUsage(false)] public Color moteMid = new Color32(88, 190, 52, 255);
    [Tooltip("How high they drift before they go out, in meters.")]
    [Min(0.1f)] public float moteRise = 1.4f;
}
