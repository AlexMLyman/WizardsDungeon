using UnityEngine;

/// <summary>
/// What a thrown potion does when it shatters: FireBlast, and later ice and poison. ThrownPotion spawns one
/// where it broke and calls Begin.
/// </summary>
public abstract class PotionBurst : MonoBehaviour
{
    private static FirstPersonController _player;

    /// <summary>
    /// Potions never hurt the player, but one that breaks close by throws them back: up to this far, and up at
    /// this speed, at the middle, falling off to nothing at the radius. Not through walls.
    /// </summary>
    protected static void PushPlayer(Vector3 centre, float radius, float distance, float lift, LayerMask walls)
    {
        if (_player == null) _player = FindAnyObjectByType<FirstPersonController>();
        if (_player == null || distance <= 0f) return;
        Vector3 body = _player.transform.position + Vector3.up * 0.9f;
        Vector3 off = body - centre;
        float d = off.magnitude;
        if (d >= radius || Physics.Linecast(centre, body, walls, QueryTriggerInteraction.Ignore)) return;
        float k = 1f - d / radius;
        Vector3 away = new Vector3(off.x, 0f, off.z);
        if (away.sqrMagnitude < 0.01f) away = -_player.transform.forward;
        away.Normalize();
        _player.Shove(away * (distance * k), lift * k);
        _player.KnockCamera(away, k);
        _player.ShakeFromHit(k);
    }

    /// <param name="point">Where it broke, on the surface or enemy it hit.</param>
    /// <param name="normal">The surface's normal there (up when it hit an enemy).</param>
    public abstract void Begin(Vector3 point, Vector3 normal);
}
