using System.Collections.Generic;
using UnityEngine;

/// <summary>The sprites offered by the Dressing window (see DressingWindow).</summary>
public class DressingSet : ScriptableObject
{
    [Tooltip("Flat decorations, laid on the surface.")]
    public List<Sprite> sprites = new List<Sprite>();
    [Tooltip("Upright prefabs such as torches. On a wall they hang in front of it.")]
    public List<GameObject> props = new List<GameObject>();
}
