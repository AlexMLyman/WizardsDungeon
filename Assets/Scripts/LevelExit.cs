using UnityEngine;

/// <summary>
/// The way out of a level. For now it only moves a LevelGenerator on to its next seed, so generated
/// levels can be played one after another. What really follows a level is still to be decided.
/// </summary>
[RequireComponent(typeof(Collider))]
public class LevelExit : MonoBehaviour
{
    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        var generator = FindAnyObjectByType<LevelGenerator>();
        if (generator != null) generator.RequestNextLevel();
    }
}
