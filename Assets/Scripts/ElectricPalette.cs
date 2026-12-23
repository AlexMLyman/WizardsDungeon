using UnityEngine;

public enum ElectricColors { Violet, BlueWhite, Red }

/// <summary>The three tones (light, middle, dark) of each electricity color set, shared by the bolt, its arcs and its sparks.</summary>
public static class ElectricPalette
{
    public static void Get(ElectricColors colors, out Color light, out Color mid, out Color dark)
    {
        switch (colors)
        {
            case ElectricColors.BlueWhite:
                light = new Color32(240, 250, 255, 255); mid = new Color32(96, 204, 255, 255); dark = new Color32(30, 72, 200, 255); break;
            case ElectricColors.Red:
                light = new Color32(255, 236, 228, 255); mid = new Color32(255, 72, 60, 255); dark = new Color32(140, 16, 40, 255); break;
            default:
                light = new Color32(255, 232, 255, 255); mid = new Color32(226, 92, 255, 255); dark = new Color32(104, 28, 160, 255); break;
        }
    }
}
