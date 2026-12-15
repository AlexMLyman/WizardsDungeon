using UnityEngine;

/// <summary>
/// How lava looks and what it does. Give one to a block type in the BlockPalette and that block becomes
/// lava: VoxelLevel sinks its surface a little below the floor, lights the walls around it, and puts a
/// Lava collider on it. Changes to damage and bounce work while playing.
/// Create via: Assets > Create > Retro Shooter > Lava Settings
/// </summary>
[CreateAssetMenu(fileName = "Lava", menuName = "Retro Shooter/Lava Settings")]
public class LavaSettings : ScriptableObject
{
    [Header("Touching it")]
    [Min(0f)] public float damage = 15f;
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
}
