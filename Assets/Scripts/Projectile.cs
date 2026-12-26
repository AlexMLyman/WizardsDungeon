// Projectile.cs
using UnityEngine;

public class Projectile : MonoBehaviour
{
    [Header("Effects")]
    [Tooltip("The particle system to instantiate when this projectile hits a surface.")]
    [SerializeField] private GameObject hitEffect;

    [Header("Wobble")]
    [Tooltip("How far it strays off its line, in meters, at the middle of its flight (0 for a straight line). It always leaves the muzzle and lands where it was aimed.")]
    [SerializeField, Min(0f)] private float wobble = 0f;
    [Tooltip("Wobbles a second.")]
    [SerializeField, Min(0f)] private float wobbleRate = 6f;

    // Internal state
    private Vector3 _startPos;
    private Vector3 _endPos;
    private float _duration;
    private float _timer;
    private System.Action _onArrive;
    private float _phase;

    /// <summary>Called as it lands, before it's destroyed: where it started and where it landed.</summary>
    public event System.Action<Vector3, Vector3> Arrived;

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
        _phase = Random.value;
    }

    private void Update()
    {
        _timer += Time.deltaTime;

        if (_timer >= _duration)
        {
            // We've reached the destination.
            _onArrive?.Invoke();
            Arrived?.Invoke(_startPos, _endPos);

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
            Vector3 at = Vector3.Lerp(_startPos, _endPos, progress);
            if (wobble > 0f)
            {
                // A small corkscrew round the line, fading in from the muzzle and out at the target.
                Vector3 dir = (_endPos - _startPos).normalized;
                Vector3 side = Vector3.Cross(dir, Vector3.up);
                if (side.sqrMagnitude < 0.01f) side = Vector3.right;
                side.Normalize();
                Vector3 up = Vector3.Cross(side, dir);
                float a = (_timer * wobbleRate + _phase) * Mathf.PI * 2f;
                at += (side * Mathf.Sin(a) + up * Mathf.Cos(a)) * (wobble * Mathf.Sin(progress * Mathf.PI));
            }
            transform.position = at;
        }
    }
}