using System.Collections;
using UnityEngine;

/// <summary>
/// Opens its Door when the player comes up to it with a key, which uses the key up. Without one the door
/// rattles and a key appears in front of it for a moment. Needs a trigger that
/// reaches far enough for the door to be open by the time the player gets there.
/// </summary>
[RequireComponent(typeof(Door))]
public class KeyDoor : MonoBehaviour
{
    [Tooltip("A key sprite, off by default. Shown when the player has no key, and when they use one.")]
    [SerializeField] private Transform keyHint;
    [SerializeField] private float hintTime = 1.2f;
    [Tooltip("The kind of key it takes: gold for the wooden door, metal for the prison gate.")]
    [SerializeField] private KeyKind kind = KeyKind.Gold;

    private Door _door;
    private Vector3 _hintScale;
    private Coroutine _hint;

    private void Awake()
    {
        _door = GetComponent<Door>();
        if (keyHint == null) return;
        _hintScale = keyHint.localScale;
        keyHint.gameObject.SetActive(false);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!_door.IsShut || !other.TryGetComponent(out PlayerStats player)) return;
        bool opens = player.UseKey(kind);
        if (opens) _door.Open();
        else _door.Rattle();

        if (keyHint == null) return;
        if (_hint != null) StopCoroutine(_hint);
        _hint = StartCoroutine(ShowKey(other.transform.position, opens));
    }

    private IEnumerator ShowKey(Vector3 player, bool turning)
    {
        float side = Mathf.Sign(Vector3.Dot(player - transform.position, transform.forward));
        Vector3 position = keyHint.localPosition;
        position.z = Mathf.Abs(position.z) * side; // on the player's side of the door
        keyHint.localPosition = position;
        keyHint.gameObject.SetActive(true);
        float time = turning ? hintTime * 0.35f : hintTime;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float k = t / time;
            float size = Mathf.Min(1f, k * 6f) * Mathf.Min(1f, (1f - k) * 6f); // pops in and out
            keyHint.localScale = _hintScale * size;
            yield return null;
        }
        keyHint.gameObject.SetActive(false);
    }
}
