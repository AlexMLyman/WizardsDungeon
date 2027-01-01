using System.Collections;
using UnityEngine;

/// <summary>
/// Opens its Door once every torch in its list is lit (Alex, 2026-12-31). The door's plate has one socket per
/// torch; each torch lit fills the next socket with a small flame (FlameProp, so it takes the level's flame
/// color). Walking into it while it's still locked rattles it. Needs a trigger, like KeyDoor's.
/// </summary>
[RequireComponent(typeof(Door))]
public class TorchDoor : MonoBehaviour
{
    [Tooltip("The torches, braziers, lanterns or wall buttons that open it. Drag them in from the scene.")]
    [SerializeField] private Lightable[] torches;
    [Tooltip("The socket flames on the leaf, left to right, one per torch. Both faces of the door: a front and a back flame share an index by being children of one object.")]
    [SerializeField] private GameObject[] sockets;
    [SerializeField] private float popTime = 0.25f;
    [Tooltip("Pause after the last socket fills before it opens, so you see it fill.")]
    [SerializeField] private float openDelay = 0.5f;

    private Door _door;
    private int _shown;

    private void Awake()
    {
        _door = GetComponent<Door>();
        foreach (var s in sockets)
            if (s != null) s.SetActive(false);
    }

    private void OnEnable()
    {
        foreach (var t in torches)
            if (t != null) t.Lit += OnLit;
    }

    private void OnDisable()
    {
        foreach (var t in torches)
            if (t != null) t.Lit -= OnLit;
    }

    private void Start()
    {
        if (torches == null || torches.Length == 0)
            Debug.LogWarning($"{name}: no torches, so it never opens.", this);
        Refresh(instant: true); // torches that start lit count straight away
    }

    private void OnLit(Lightable _) => Refresh(instant: false);

    private int LitCount()
    {
        int n = 0;
        foreach (var t in torches)
            if (t != null && t.IsLit) n++;
        return n;
    }

    private void Refresh(bool instant)
    {
        int lit = Mathf.Min(LitCount(), sockets.Length);
        for (; _shown < lit; _shown++)
        {
            var s = sockets[_shown];
            if (s == null) continue;
            s.SetActive(true);
            if (!instant) StartCoroutine(Pop(s.transform));
        }
        if (torches.Length > 0 && LitCount() >= torches.Length && _door.IsShut)
        {
            if (instant) _door.Open();
            else StartCoroutine(OpenSoon());
        }
    }

    private IEnumerator Pop(Transform socket)
    {
        Vector3 size = Vector3.one;
        for (float t = 0f; t < popTime; t += Time.deltaTime)
        {
            float k = t / popTime;
            socket.localScale = size * (1f + 0.6f * Mathf.Sin(k * Mathf.PI) * (1f - k)); // flares up, settles
            yield return null;
        }
        socket.localScale = size;
    }

    private IEnumerator OpenSoon()
    {
        yield return new WaitForSeconds(openDelay);
        _door.Open();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (_door.IsShut && LitCount() < torches.Length && other.TryGetComponent(out PlayerStats _))
            _door.Rattle();
    }

    private void OnDrawGizmosSelected()
    {
        if (torches == null) return;
        Gizmos.color = new Color(1f, 0.6f, 0.2f);
        foreach (var t in torches)
            if (t != null) Gizmos.DrawLine(transform.position + Vector3.up * 1.5f, t.transform.position);
    }
}
