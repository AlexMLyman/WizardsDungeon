using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The potions the player carries, to throw as grenades (the Throw action: G, or the right bumper). They're a
/// stack: the last one picked up is thrown first (Alex, 2026-12-24); the HUD shows them, the next one leftmost. Works with
/// any weapon in hand. Each kind has its own limit. Picked up through Pickup's Potion field.
/// </summary>
public class PotionBag : MonoBehaviour
{
    [Serializable]
    public class Kind
    {
        public string name = "Fire";
        public Sprite icon;
        public ThrownPotion prefab;
    }

    [SerializeField] private List<Kind> kinds = new();
    [Tooltip("How many potions can be carried in all, any mix of kinds.")]
    [SerializeField, Min(1)] private int maxCarried = 5;
    [Tooltip("Potions to start with, by name, for testing.")]
    [SerializeField] private List<string> startWith = new();
    [Tooltip("For testing: always throws Infinite Kind, never using one up.")]
    [SerializeField] private bool infinite;
    [SerializeField] private string infiniteKind = "Poison";
    [Tooltip("Speed along the aim, m/s.")]
    [SerializeField] private float throwSpeed = 13f;
    [Tooltip("Extra upward speed, m/s, so it arcs.")]
    [SerializeField] private float throwLift = 3.5f;
    [Tooltip("Shortest time between throws.")]
    [SerializeField] private float throwGap = 0.5f;
    [Tooltip("Where it leaves from, from the camera: right, up, forward.")]
    [SerializeField] private Vector3 throwFrom = new Vector3(0.2f, -0.15f, 0.4f);

    private readonly List<Kind> _stack = new();   // the next to throw first
    private InputAction _throw;
    private CharacterController _body;
    private float _nextThrow;

    /// <summary>Called whenever a potion is added or thrown.</summary>
    public event Action Changed;

    /// <summary>The potion that will be thrown next, or null.</summary>
    public Kind Next => infinite ? Find(infiniteKind) ?? (kinds.Count > 0 ? kinds[0] : null) : _stack.Count > 0 ? _stack[0] : null;
    public int Count => _stack.Count;
    /// <summary>The potions carried, the next to throw first.</summary>
    public IEnumerable<Kind> Stack => _stack;
    public bool Infinite => infinite;
    public int MaxCarried => maxCarried;
    /// <summary>The first kind's bottle, for drawing an empty slot.</summary>
    public Sprite SlotIcon => kinds.Count > 0 ? kinds[0].icon : null;

    public int CountOf(Kind kind)
    {
        int n = 0;
        foreach (var k in _stack) if (k == kind) n++;
        return n;
    }

    private Kind Find(string name) => kinds.Find(k => k.name == name);

    public bool HasRoom(string name)
    {
        return Find(name) != null && _stack.Count < maxCarried;
    }

    public bool Add(string name)
    {
        if (!HasRoom(name)) return false;
        _stack.Insert(0, Find(name));
        Changed?.Invoke();
        return true;
    }

    private void Awake()
    {
        var input = GetComponent<PlayerInput>();
        _throw = input != null ? input.actions.FindAction("Throw") : null;
        _body = GetComponent<CharacterController>();
    }

    private void Start()
    {
        foreach (var name in startWith) Add(name);
    }

    private void Update()
    {
        if (Time.timeScale > 0f && _throw != null && _throw.WasPressedThisFrame()) TryThrow();
    }

    /// <summary>Throws the next potion, if there is one and it's not too soon.</summary>
    public bool TryThrow()
    {
        var kind = Next;
        if (kind == null || Time.time < _nextThrow) return false;
        var cam = Camera.main;
        if (cam == null) return false;
        if (!infinite) _stack.RemoveAt(0);
        _nextThrow = Time.time + throwGap;
        Transform eye = cam.transform;
        Vector3 from = eye.position + eye.right * throwFrom.x + eye.up * throwFrom.y + eye.forward * throwFrom.z;
        Vector3 velocity = eye.forward * throwSpeed + Vector3.up * throwLift;
        if (_body != null) velocity += _body.velocity;
        if (kind.prefab != null) Instantiate(kind.prefab, from, Quaternion.identity).Throw(eye.position, velocity);
        Changed?.Invoke();
        return true;
    }
}
