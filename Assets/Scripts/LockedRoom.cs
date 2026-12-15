using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A room that locks the player in until its enemies are dead. The way in stands open until the player
/// is inside, and the other gates are shut from the start. When it locks, enemies that had wandered off
/// are brought back, and the last few come to the player if they haven't been seen for a while, so
/// nobody has to go looking for them.
/// </summary>
[RequireComponent(typeof(Room))]
public class LockedRoom : MonoBehaviour
{
    [SerializeField] private List<Door> gates = new List<Door>();
    [SerializeField] private List<Enemy> enemies = new List<Enemy>();
    [Tooltip("When this many or fewer are left, they come to the player if not seen for a while.")]
    [SerializeField, Min(1)] private int lastFew = 2;
    [Tooltip("Seconds without seeing any of them before that happens.")]
    [SerializeField, Min(1f)] private float unseenTime = 5f;
    [Tooltip("How far from the player they appear.")]
    [SerializeField] private float returnDistance = 8f;
    [Tooltip("Seconds between the last kill and the gates opening.")]
    [SerializeField] private float openDelay = 0.6f;
    [SerializeField] private GameObject teleportEffect;
    [SerializeField] private LayerMask wallLayers = 1 << 3;

    private enum State { Waiting, Locked, Done }

    private State _state;
    private Room _room;
    private Transform _player;
    private float _unseen, _openIn;

    public bool IsLocked => _state == State.Locked;

    public void Setup(List<Door> roomGates, List<Enemy> roomEnemies, GameObject effect)
    {
        gates = roomGates;
        enemies = roomEnemies;
        teleportEffect = effect;
    }

    private void Awake()
    {
        _room = GetComponent<Room>();
        _openIn = openDelay;
    }

    private void Update()
    {
        if (_state == State.Done || LevelNav.Current == null) return;
        if (_player == null)
        {
            var go = GameObject.FindGameObjectWithTag("Player");
            if (go == null) return;
            _player = go.transform;
        }

        enemies.RemoveAll(e => e == null || e.IsDead);
        if (enemies.Count == 0)
        {
            if ((_openIn -= Time.deltaTime) > 0f) return;
            _state = State.Done;
            foreach (var g in gates) if (g != null) g.Open();
            return;
        }

        if (_state == State.Waiting)
        {
            if (LevelNav.Current.IsInside(_room, _player.position)) Lock();
            return;
        }

        bool seen = false;
        foreach (var e in enemies)
        {
            if (!LevelNav.Current.IsInside(_room, e.transform.position)) Return(e); // knocked out through a gate, say
            seen |= !Physics.Linecast(_player.position + Vector3.up * 1.5f, e.transform.position, wallLayers, QueryTriggerInteraction.Ignore);
        }
        _unseen = seen || enemies.Count > lastFew ? 0f : _unseen + Time.deltaTime;
        if (_unseen < unseenTime) return;
        _unseen = 0f;
        foreach (var e in enemies) Return(e);
    }

    private void Lock()
    {
        _state = State.Locked;
        foreach (var g in gates) if (g != null) g.Shut();
        foreach (var e in enemies)
        {
            if (!LevelNav.Current.IsInside(_room, e.transform.position)) Return(e);
            if (e.TryGetComponent(out EnemyBrain brain)) brain.Wake();
        }
    }

    private void Return(Enemy e)
    {
        if (!e.TryGetComponent(out EnemyBrain brain)) return;
        if (!LevelNav.Current.TryFindSpot(_room, _player.position, returnDistance, out Vector3 spot)) return;
        Puff(e.transform.position);
        brain.Teleport(spot);
        Puff(e.transform.position);
    }

    private void Puff(Vector3 position)
    {
        if (teleportEffect != null) Instantiate(teleportEffect, position, Quaternion.identity);
    }
}
