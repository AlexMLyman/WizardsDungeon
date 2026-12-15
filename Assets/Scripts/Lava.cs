using UnityEngine;

/// <summary>
/// The surface of a lava pool. VoxelLevel adds these when it bakes; the numbers are in LavaSettings.
/// It's an ordinary solid collider, so shots hit it. The player and enemies check what they land on.
/// </summary>
public class Lava : MonoBehaviour
{
    public LavaSettings settings;

    public float SurfaceHeight => GetComponent<Collider>().bounds.max.y;

    public void Splash(Vector3 position)
    {
        position.y = SurfaceHeight + 0.05f;
        if (settings.splash != null) Instantiate(settings.splash, position, settings.splash.transform.rotation);
    }
}
