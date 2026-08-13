// IDamageable.cs
using UnityEngine;

public interface IDamageable
{
    // Added a force parameter
    void TakeDamage(float damageAmount, Vector3 hitPoint, Vector3 hitDirection, float force);
}