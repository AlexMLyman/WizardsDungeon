// Projectile.cs
using UnityEngine;

public class Projectile : MonoBehaviour
{
    [Header("Effects")]
    [Tooltip("The particle system to instantiate when this projectile hits a surface.")]
    [SerializeField] private GameObject hitEffect;

    // Internal state
    private Vector3 _startPos;
    private Vector3 _endPos;
    private float _duration;
    private float _timer;
    private System.Action _onArrive;

    // onArrive lets Weapon defer the actual damage/force application (already resolved via an
    // instant raycast at fire time) until the visual tracer catches up to that result - otherwise
    // enemies flinch the instant you pull the trigger, before the tracer even reaches them.
    public void Initialize(Vector3 start, Vector3 end, float speed, System.Action onArrive = null)
    {
        _startPos = start;
        _endPos = end;
        _onArrive = onArrive;

        float distance = Vector3.Distance(start, end);
        _duration = distance / speed; // Calculate travel time
    }

    private void Update()
    {
        _timer += Time.deltaTime;

        if (_timer >= _duration)
        {
            // We've reached the destination.
            _onArrive?.Invoke();

            // Use our own hitEffect prefab.
            if (hitEffect != null)
            {
                Instantiate(hitEffect, _endPos, Quaternion.LookRotation(_endPos - _startPos));
            }
            Destroy(gameObject);
        }
        else
        {
            // Still travelling, move along the path
            float progress = _timer / _duration;
            transform.position = Vector3.Lerp(_startPos, _endPos, progress);
        }
    }
}