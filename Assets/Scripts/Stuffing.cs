using UnityEngine;

/// <summary>What comes out of an enemy: its colors, and the particles that carry them.</summary>
public struct Stuffing
{
    public GameObject burst;
    public float amount;
    public Color color, dark;
    public Remains remains; // of this kill
    public float mess; // how much Splatter throws, 1 for enemies that pop
    public float floorMarks; // share of its marks on the floor that are left, from 0 to 1
    public Texture2D gouts; // for Splatter; null for enemies that don't make a mess

    /// <summary>Specks to let out one at a time from something that moves. The caller emits them and removes it.</summary>
    public ParticleSystem Trail(Vector3 point)
    {
        if (burst == null) return null;
        var specks = Object.Instantiate(burst, point, Quaternion.LookRotation(Vector3.up)).GetComponent<ParticleSystem>();
        if (specks.TryGetComponent(out DestroyAfterTime timer)) Object.Destroy(timer);
        var main = specks.main;
        main.startColor = new ParticleSystem.MinMaxGradient(color, dark);
        main.startSpeedMultiplier *= 0.3f;
        return specks;
    }

    public void Throw(Vector3 point, Vector3 direction, int count)
    {
        if (burst == null || direction == Vector3.zero) return;
        var specks = Object.Instantiate(burst, point, Quaternion.LookRotation(direction)).GetComponent<ParticleSystem>();
        var main = specks.main;
        main.startColor = new ParticleSystem.MinMaxGradient(color, dark);
        specks.Emit(Mathf.Max(1, Mathf.RoundToInt(count * amount)));
    }
}
