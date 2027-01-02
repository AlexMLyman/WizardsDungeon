using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A piece of an enemy that came apart (see BodyParts). Flies, bounces off walls and floors, slides and ends up lying
/// flat, or rolls if it's a head. It isn't a physics body, so nothing can trip over it.
/// </summary>
public class BodyChunk : MonoBehaviour
{
    private const float SplatSpeed = 7f, LieTime = 0.12f, SinkTime = 1.1f;
    private static int _count;

    private enum State { Flying, Sliding, Resting, Sinking }

    private State _state;
    private Vector3 _position, _velocity, _normal = Vector3.up, _shove, _scale;
    private float _radius, _reach, _gravity, _roll, _spin, _yaw, _lie, _sunk, _late, _lift;
    private bool _rolls, _flat, _upright;
    private int _splats, _marks;
    private LayerMask _level;
    private Stuffing _stuffing;
    private Material _material;
    private Transform _camera;
    private SpriteRenderer[] _renderers;

    public void Setup(List<Sprite> sprites, Rect area, SpriteRenderer source, Vector3 position, Vector3 velocity, float gravity,
        bool rolls, LayerMask level, Stuffing stuffing, bool upright = false)
    {
        _upright = upright;
        _camera = Camera.main != null ? Camera.main.transform : transform;
        _scale = source.transform.lossyScale;
        _position = position;
        _velocity = velocity;
        _gravity = gravity;
        _rolls = rolls;
        _level = level;
        _stuffing = stuffing;
        _late = Random.Range(0f, 0.4f);
        _material = source.sharedMaterial;
        _roll = source.transform.eulerAngles.z;
        _spin = Random.Range(200f, 620f) * (Random.value < 0.5f ? -1f : 1f) / (1f + sprites.Count * 0.35f); // big chunks turn slower
        _reach = Mathf.Max(area.width, area.height) * 0.5f * _scale.x;
        _radius = rolls ? _reach : Mathf.Clamp(Mathf.Min(area.width, area.height) * 0.5f * _scale.x, 0.12f, 0.35f);
        if (upright)
        {
            _roll = _spin = 0f;
            _radius = area.height * 0.5f * _scale.y; // sits on its bottom edge
        }
        _lift = 0.03f + _count++ % 16 * 0.006f; // so pieces lying over each other don't flicker

        foreach (Sprite sprite in sprites)
        {
            var r = new GameObject("Part").AddComponent<SpriteRenderer>();
            r.transform.SetParent(transform, false);
            r.transform.localPosition = -area.center;
            r.sprite = sprite;
            r.sharedMaterial = _material;
            r.color = source.color;
            r.flipX = source.flipX;
        }
        _renderers = GetComponentsInChildren<SpriteRenderer>();
        Pose();
    }

    private void LateUpdate()
    {
        if (_state == State.Sinking) _sunk += Time.deltaTime;
        float gone = (Time.time - _stuffing.remains.BodyUntil - _late) / Crumble.Time;
        if (gone >= 1f || _sunk > SinkTime)
        {
            Destroy(gameObject);
            return;
        }
        if (gone > 0f) foreach (SpriteRenderer r in _renderers) Crumble.Set(r, gone);
        switch (_state)
        {
            case State.Flying: Fly(); break;
            case State.Sliding: Slide(); break;
            case State.Sinking: _position.y -= 1.2f * Time.deltaTime; break;
        }
        if (!_rolls && (_state == State.Sliding || _state == State.Resting) && _lie < 1f)
        {
            float was = _lie;
            _lie = Mathf.Min(1f, _lie + Time.deltaTime / LieTime);
            _position += _shove * (_lie - was);
        }
        if (_flat != (_lie >= 1f)) SetFlat(_lie >= 1f);
        Pose();
    }

    // Lying flat, it needs its own place in the drawing order, or it flickers against others at the same height.
    private void SetFlat(bool flat)
    {
        _flat = flat;
        Material material = flat ? FlatOrder.Next(_material) : _material;
        foreach (SpriteRenderer r in _renderers)
        {
            r.sharedMaterial = material;
            r.sortingOrder = flat ? FlatOrder.Bodies : 0;
        }
    }

    private void Fly()
    {
        _velocity.y -= _gravity * Time.deltaTime;
        _roll += _spin * Time.deltaTime;
        Vector3 step = _velocity * Time.deltaTime;
        // The sphere doesn't see anything it already touches, so the line catches those.
        if (!Physics.SphereCast(_position, _radius, _velocity, out RaycastHit hit, step.magnitude, _level, QueryTriggerInteraction.Ignore)
            && !Physics.Raycast(_position, _velocity, out hit, step.magnitude + 0.05f, _level, QueryTriggerInteraction.Ignore))
        {
            _position += step;
            if (_position.y < -200f) Destroy(gameObject);
            return;
        }
        if (hit.collider.TryGetComponent(out Lava lava))
        {
            lava.Splash(_position);
            _state = State.Sinking;
            return;
        }
        var breakable = hit.collider.GetComponentInParent<Breakable>();
        if (breakable != null && breakable.enabled)
        {
            breakable.Break(_velocity); // and flies on
            _position += step;
            return;
        }

        _position += _velocity.normalized * Mathf.Clamp(hit.distance - 0.01f, 0f, step.magnitude);
        float into = -Vector3.Dot(_velocity, hit.normal);
        Vector3 along = _velocity + hit.normal * into;
        if (hit.normal.y < 0.7f)
        {
            if (into > SplatSpeed && _splats++ < 1 && breakable == null && hit.collider.GetComponentInParent<Door>() == null)
            {
                WallSplat.Spawn(hit.point, hit.normal, Mathf.Lerp(0.3f, 0.6f, into / 30f), _stuffing, _material);
                _stuffing.Throw(hit.point + hit.normal * 0.1f, hit.normal, 7);
            }
            _velocity = along * 0.5f + hit.normal * Mathf.Min(into * (_rolls ? 0.4f : 0.2f), 6f);
            _spin *= 0.6f;
            return;
        }
        if (into > 3f)
        {
            if (_stuffing.gouts != null && _marks++ < 1 && breakable == null && Random.value < _stuffing.mess)
                WallSplat.Spawn(hit.point, hit.normal, Random.Range(0.3f, 0.5f), _stuffing, _material);
            _velocity = along * 0.7f + hit.normal * Mathf.Min(into * (_rolls ? 0.5f : 0.25f), 6f);
            _spin *= 0.5f;
            return;
        }
        _velocity = along + new Vector3(hit.normal.x, 0f, hit.normal.z) * 0.5f; // so it can't balance on an edge
        _state = State.Sliding;
        _normal = hit.normal;
        _yaw = FacingYaw();
        if (!_rolls) _shove = AwayFromWalls();
    }

    private void Slide()
    {
        _velocity *= Mathf.Exp(-(_rolls ? 1.3f : 6f) * Time.deltaTime);
        Vector3 step = _velocity * Time.deltaTime;
        if ((Physics.SphereCast(_position + Vector3.up * 0.05f, _radius, _velocity, out RaycastHit wall, step.magnitude + 0.02f, _level, QueryTriggerInteraction.Ignore)
            || Physics.Raycast(_position, _velocity, out wall, step.magnitude + 0.1f, _level, QueryTriggerInteraction.Ignore)) && wall.normal.y < 0.7f)
        {
            _velocity = Vector3.Reflect(_velocity, new Vector3(wall.normal.x, 0f, wall.normal.z).normalized) * 0.4f;
            return;
        }
        _position += step;
        if (_rolls && !_upright) _roll -= Vector3.Dot(step, Quaternion.Euler(0f, FacingYaw(), 0f) * Vector3.right) / _radius * Mathf.Rad2Deg;

        // Over an edge.
        if (!Physics.Raycast(_position, Vector3.down, out RaycastHit ground, _radius + 0.3f, _level, QueryTriggerInteraction.Ignore)
            || ground.collider.GetComponent<Lava>() != null)
        {
            _state = State.Flying;
            _lie = 0f;
            return;
        }
        _normal = ground.normal;
        _position.y = ground.point.y + _radius;
        if (_velocity.magnitude < 0.25f) _state = State.Resting;
    }

    // How far to move so that it doesn't lie halfway into a wall.
    private Vector3 AwayFromWalls()
    {
        Vector3 away = Vector3.zero;
        for (int i = 0; i < 8; i++)
        {
            Vector3 way = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;
            if (Physics.Raycast(_position, way, out RaycastHit hit, _reach, _level, QueryTriggerInteraction.Ignore) && hit.normal.y < 0.7f)
                away = Vector3.ClampMagnitude(away + hit.normal * (_reach - hit.distance) * 0.5f, _reach);
        }
        away.y = 0f;
        return away;
    }

    private float FacingYaw()
    {
        Vector3 away = _position - _camera.position;
        return Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg;
    }

    private void Pose()
    {
        Quaternion roll = Quaternion.Euler(0f, 0f, _roll);
        Quaternion standing = Quaternion.Euler(0f, _lie > 0f ? _yaw : FacingYaw(), 0f) * roll;
        Vector3 position = _position;
        if (_lie > 0f)
        {
            Quaternion lying = Quaternion.FromToRotation(Vector3.up, _normal) * Quaternion.Euler(90f, _yaw, 0f) * roll;
            standing = Quaternion.Slerp(standing, lying, _lie * _lie);
            position += (_normal * _lift - Vector3.up * _radius) * (_lie * _lie);
        }
        transform.SetPositionAndRotation(position, standing);
        transform.localScale = _scale;
    }
}
