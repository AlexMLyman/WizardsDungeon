using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Stops flat things lying over each other from flickering. Each gets a material with its own place in the drawing
/// order, newest last, that doesn't write depth, so which one is on top never depends on their tiny height differences.
/// </summary>
public static class FlatOrder
{
    /// <summary>Sorting order for bodies: over splats (-9), under everything standing.</summary>
    public const int Bodies = -8;

    private const int Places = 512, FirstQueue = 3000; // far more places than flat things at once

    private static readonly Dictionary<Material, Material[]> Sets = new Dictionary<Material, Material[]>();
    private static int _next;

    /// <param name="material">One with the Custom/PickupFlash shader.</param>
    public static Material Next(Material material)
    {
        if (!Sets.TryGetValue(material, out Material[] set)) Sets[material] = set = new Material[Places];
        int place = _next++ % Places;
        if (set[place] == null)
        {
            set[place] = new Material(material) { renderQueue = FirstQueue + place };
            set[place].SetFloat("_ZWrite", 0f);
        }
        return set[place];
    }
}
