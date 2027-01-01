using UnityEngine;

/// <summary>
/// Sets the one color every 1-bit environment tile is drawn in (see EnvironmentTile.shader), and the
/// color and strength of the light around torches and other GlowSources, and the level's flame color: torches,
/// braziers and lamps (FlameProp.shader) swap the 32 Rogues flame, wood and metal colors for the level's own.
/// Put one in each level scene. Without one, tiles use the fallback color on their material.
/// </summary>
[ExecuteAlways]
public class EnvironmentPalette : MonoBehaviour
{
    private static readonly int EnvironmentColorId = Shader.PropertyToID("_EnvironmentColor");
    private static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
    private static readonly int FlameFromId = Shader.PropertyToID("_FlameFrom");
    private static readonly int FlameToId = Shader.PropertyToID("_FlameTo");
    private static readonly int FlameSwapsId = Shader.PropertyToID("_FlameSwaps");

    public enum FlameLook { Orange, EerieBlue, HellishRed, GhostlyGreen, Custom }

    // The colors that change with the flame: the 32 Rogues flame (yellow), its glow (orange, two shades), the torch
    // wood (light, dark), the brazier and lamp metal, then the small bright core drawn into the torch and brazier
    // flames (Alex, 2026-12-31). Same order in every list below.
    private static readonly Color32[] SwapFrom =
    {
        new(250, 250, 130, 255), new(251, 155, 114, 255), new(225, 123, 80, 255),
        new(168, 65, 17, 255), new(129, 38, 17, 255),
        new(59, 105, 131, 255), new(23, 57, 74, 255), new(71, 33, 56, 255), new(116, 143, 147, 255), new(50, 60, 57, 255),
        new(255, 255, 230, 255),
    };

    // Wood and metal tinted toward the flame (Alex, 2026-12-30; ClaudeNotes/mockups/puzzle_doors/flames.png), and
    // flame, glow and core as in threetone.png. The last entry is the light the flame throws on the walls.
    private static readonly Color32[][] Looks =
    {
        new Color32[] { new(250, 250, 130, 255), new(251, 155, 114, 255), new(225, 123, 80, 255), new(168, 65, 17, 255), new(129, 38, 17, 255),
                        new(59, 105, 131, 255), new(23, 57, 74, 255), new(71, 33, 56, 255), new(116, 143, 147, 255), new(50, 60, 57, 255),
                        new(255, 255, 230, 255), new(255, 160, 80, 255) },
        new Color32[] { new(110, 160, 255, 255), new(60, 90, 230, 255), new(40, 60, 180, 255), new(92, 62, 70, 255), new(62, 42, 52, 255),
                        new(59, 105, 131, 255), new(23, 57, 74, 255), new(71, 33, 56, 255), new(116, 143, 147, 255), new(50, 60, 57, 255),
                        new(215, 235, 255, 255), new(110, 150, 255, 255) },
        new Color32[] { new(255, 130, 90, 255), new(215, 45, 40, 255), new(150, 25, 35, 255), new(84, 36, 30, 255), new(56, 22, 22, 255),
                        new(64, 56, 62, 255), new(36, 30, 36, 255), new(52, 26, 32, 255), new(104, 94, 100, 255), new(44, 40, 42, 255),
                        new(255, 228, 205, 255), new(230, 60, 50, 255) },
        new Color32[] { new(140, 235, 165, 255), new(60, 180, 100, 255), new(35, 130, 75, 255), new(60, 78, 46, 255), new(40, 54, 32, 255),
                        new(58, 104, 90, 255), new(26, 58, 50, 255), new(40, 50, 42, 255), new(118, 148, 128, 255), new(44, 58, 50, 255),
                        new(228, 255, 232, 255), new(120, 230, 150, 255) },
    };

    private static readonly Vector4[] FromBuffer = new Vector4[12];
    private static readonly Vector4[] ToBuffer = new Vector4[12];

    [SerializeField, ColorUsage(false)] private Color tileColor = new Color32(206, 198, 184, 255);

    [Header("Flames")]
    [Tooltip("The level's flame color. Torches, braziers and lamps have their wood and metal tinted to go with it, and their light on the walls takes it too.")]
    [SerializeField] private FlameLook flame = FlameLook.Orange;
    [Tooltip("Used when Flame is Custom: flame, glow and darker glow, wood light and dark, five metal shades, then the bright core. Switch to Custom from a preset to start from its colors.")]
    [SerializeField] private Color[] customFlame = new Color[0];

    [Header("Torch light")]
    [Tooltip("Used when Flame is Custom. The presets bring their own.")]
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
        Shader.SetGlobalFloat(FlameSwapsId, 0f);
    }

    private FlameLook _lastLook = FlameLook.Orange;

    private void OnValidate()
    {
        // Picking Custom starts from the colors of the look it was on, to be tuned from there.
        if (flame == FlameLook.Custom && customFlame.Length != SwapFrom.Length)
        {
            var from = Looks[(int)(_lastLook == FlameLook.Custom ? FlameLook.Orange : _lastLook)];
            customFlame = new Color[SwapFrom.Length];
            for (int i = 0; i < customFlame.Length; i++) customFlame[i] = from[i];
            glowColor = from[SwapFrom.Length];
        }
        _lastLook = flame;
        if (isActiveAndEnabled) Apply();
    }

    private void Apply()
    {
        // Sent as a vector, so the color space conversion has to be done here.
        bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
        Color c = linear ? tileColor.linear : tileColor;
        Shader.SetGlobalVector(EnvironmentColorId, new Vector4(c.r, c.g, c.b, 1f));

        // The swap is matched in sRGB, so these colors go as they are.
        bool custom = flame == FlameLook.Custom && customFlame.Length == SwapFrom.Length;
        Color32[] look = Looks[flame == FlameLook.Custom ? 0 : (int)flame];
        for (int i = 0; i < SwapFrom.Length; i++)
        {
            Color from = SwapFrom[i];
            Color to = custom ? customFlame[i] : look[i];
            FromBuffer[i] = new Vector4(from.r, from.g, from.b, 1f);
            ToBuffer[i] = new Vector4(to.r, to.g, to.b, 1f);
        }
        Shader.SetGlobalVectorArray(FlameFromId, FromBuffer);
        Shader.SetGlobalVectorArray(FlameToId, ToBuffer);
        Shader.SetGlobalFloat(FlameSwapsId, SwapFrom.Length);

        // w is 1 + strength, so 0 can mean that no palette is active.
        Color glow = flame == FlameLook.Custom ? glowColor : (Color)look[SwapFrom.Length];
        Color g = linear ? glow.linear : glow;
        Shader.SetGlobalVector(GlowColorId, new Vector4(g.r, g.g, g.b, 1f + glowStrength));
    }
}
