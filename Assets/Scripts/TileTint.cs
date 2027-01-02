using UnityEngine;

/// <summary>
/// Tints a sprite the level's tile colour (EnvironmentPalette), for set dressing drawn in white that must read as part
/// of the scenery: off-white on black means you can't interact with it (Alex, 2027-01-01: the decorative pentagram).
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class TileTint : MonoBehaviour
{
    private void Start()
    {
        var palette = FindAnyObjectByType<EnvironmentPalette>();
        if (palette != null) GetComponent<SpriteRenderer>().color = palette.TileColor;
    }
}
