using UnityEngine;

/// <summary>Breaks a sprite up pixel by pixel. Its material needs the Custom/PickupFlash shader.</summary>
public static class Crumble
{
    public const float Time = 1.2f;
    private const float Steps = 8f;

    private static readonly int CrumbleId = Shader.PropertyToID("_Crumble");
    private static MaterialPropertyBlock _block;

    /// <param name="amount">0 is whole, 1 is gone.</param>
    public static void Set(SpriteRenderer r, float amount)
    {
        _block ??= new MaterialPropertyBlock();
        r.GetPropertyBlock(_block);
        _block.SetVector(CrumbleId, new Vector4(Mathf.Ceil(amount * Steps) / Steps, r.sprite.texture.width, r.sprite.texture.height));
        r.SetPropertyBlock(_block);
    }
}
