using UnityEngine;

/// <summary>
/// Put this on any generated face (or an object containing them) to exclude it from the Bake
/// step. The object stays a separate, active GameObject after merging.
///
/// Use it for anything that needs its own transform or renderer at runtime: sliding doors,
/// secret pushwalls, animated panels, faces with a scrolling material, etc.
/// </summary>
[DisallowMultipleComponent]
public class DoNotMerge : MonoBehaviour
{
}
