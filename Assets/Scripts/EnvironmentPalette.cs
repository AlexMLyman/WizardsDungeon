using UnityEngine;

/// <summary>
/// Sets the one color every 1-bit environment tile is drawn in (see EnvironmentTile.shader), and the
/// color and strength of the light around torches and other GlowSources.
/// Put one in each level scene. Without one, tiles use the fallback color on their material.
/// </summary>
[ExecuteAlways]
public class EnvironmentPalette : MonoBehaviour
{
    private static readonly int EnvironmentColorId = Shader.PropertyToID("_EnvironmentColor");
    private static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");

    [SerializeField, ColorUsage(false)] private Color tileColor = new Color32(206, 198, 184, 255);

    [Header("Torch light")]
    [SerializeField, ColorUsage(false)] private Color glowColor = new Color32(255, 160, 80, 255);
    [SerializeField, Range(0f, 1f)] private float glowStrength = 0.7f;

    public Color TileColor
    {
        get => tileColor;
        set { tileColor = value; Apply(); }
    }

    private void OnEnable() => Apply();
    private void OnDisable()
    {
        Shader.SetGlobalVector(EnvironmentColorId, Vector4.zero);
        Shader.SetGlobalVector(GlowColorId, Vector4.zero);
    }

    private void OnValidate()
    {
        if (isActiveAndEnabled) Apply();
    }

    private void Apply()
    {
        // Sent as a vector, so the color space conversion has to be done here.
        bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
        Color c = linear ? tileColor.linear : tileColor;
        Shader.SetGlobalVector(EnvironmentColorId, new Vector4(c.r, c.g, c.b, 1f));

        // w is 1 + strength, so 0 can mean that no palette is active.
        Color g = linear ? glowColor.linear : glowColor;
        Shader.SetGlobalVector(GlowColorId, new Vector4(g.r, g.g, g.b, 1f + glowStrength));
    }
}
