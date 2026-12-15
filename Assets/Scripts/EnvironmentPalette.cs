using UnityEngine;

/// <summary>
/// Sets the one color every 1-bit environment tile is drawn in (see EnvironmentTile.shader).
/// Put one in each level scene. Without one, tiles use the fallback color on their material.
/// </summary>
[ExecuteAlways]
public class EnvironmentPalette : MonoBehaviour
{
    private static readonly int EnvironmentColorId = Shader.PropertyToID("_EnvironmentColor");

    [SerializeField, ColorUsage(false)] private Color tileColor = new Color32(206, 198, 184, 255);

    public Color TileColor
    {
        get => tileColor;
        set { tileColor = value; Apply(); }
    }

    private void OnEnable() => Apply();
    private void OnDisable() => Shader.SetGlobalVector(EnvironmentColorId, Vector4.zero);

    private void OnValidate()
    {
        if (isActiveAndEnabled) Apply();
    }

    private void Apply()
    {
        // Sent as a vector, so the color space conversion has to be done here.
        Color c = QualitySettings.activeColorSpace == ColorSpace.Linear ? tileColor.linear : tileColor;
        Shader.SetGlobalVector(EnvironmentColorId, new Vector4(c.r, c.g, c.b, 1f));
    }
}
