using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Where enemies can walk, read straight from the VoxelLevel's blocks. All enemies share one map of
/// distances to the player, worked out again only when the player steps into another cell, so many
/// enemies can chase through doorways for almost nothing. Floors at different heights are joined
/// only by ramps: enemies don't climb or jump off ledges.
/// </summary>
[RequireComponent(typeof(VoxelLevel))]
public class LevelNav : MonoBehaviour
{
    public static LevelNav Current { get; private set; }

    /// <summary>The room the player is in, or the last one while they are in a doorway.</summary>
    public Room PlayerRoom { get; private set; }

    private static readonly Vector3Int[] Sides =
        { Vector3Int.right, Vector3Int.left, new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1) };

    private const float MaxStep = 0.6f; // bigger height differences are drops or walls

    private readonly HashSet<Vector3Int> _floor = new HashSet<Vector3Int>();
    private readonly HashSet<Vector3Int> _lava = new HashSet<Vector3Int>(); // the cells above it
    // Both cells of each ramp, with its low end and the way it climbs.
    private readonly Dictionary<Vector3Int, (Vector3Int low, Vector3Int climb)> _ramps =
        new Dictionary<Vector3Int, (Vector3Int, Vector3Int)>();
    private readonly Dictionary<Vector3Int, int> _toPlayer = new Dictionary<Vector3Int, int>();
    private readonly Queue<Vector3Int> _queue = new Queue<Vector3Int>();
    private readonly List<Vector3Int> _edge = new List<Vector3Int>();
    private Room[] _rooms;
    private VoxelLevel _level;
    private Transform _player;
    private Vector3Int _playerCell;

    private void Awake()
    {
        Current = this;
        Rebuild();
    }

    private void OnDestroy()
    {
        if (Current == this) Current = null;
    }

    /// <summary>Call after the blocks or rooms change while playing.</summary>
    public void Rebuild()
    {
        _level = GetComponent<VoxelLevel>();
        _rooms = GetComponentsInChildren<Room>();
        _floor.Clear();
        _lava.Clear();
        _ramps.Clear();
        _toPlayer.Clear();
        PlayerRoom = null;
        foreach (var block in _level.Cells)
        {
            Vector3Int above = block + Vector3Int.up;
            if (!_level.Has(above) && !_level.IsRampCell(above)) (_level.IsLava(block) ? _lava : _floor).Add(above);
        }
        foreach (var low in _level.RampAnchors)
        {
            Vector3Int climb = VoxelLevel.RampDirs[_level.RampDirOf(low) & 3];
            _ramps[low] = _ramps[low + climb] = (low, climb);
        }
    }

    private void Update()
    {
        if (_player == null)
        {
            var go = GameObject.FindGameObjectWithTag("Player");
            if (go == null) return;
            _player = go.transform;
        }

        Vector3Int cell = CellAt(_player.position);
        if (_toPlayer.Count > 0 && cell == _playerCell) return;
        _playerCell = cell;
        Room room = RoomAt(_player.position);
        if (room != null) PlayerRoom = room;

        if (_lava.Contains(cell)) return; // in mid-air over it, so they keep heading for where the player was
        _toPlayer.Clear();
        if (!IsWalkable(cell)) return;
        _toPlayer[cell] = 0;
        _queue.Enqueue(cell);
        SpreadOut();

        // If the player is on a ledge with no ramp, or across some lava, enemies gather as near as they can get.
        _edge.Clear();
        foreach (var c in _toPlayer.Keys) _edge.Add(c);
        foreach (var c in _edge)
            foreach (var d in Sides)
            {
                Vector3Int below = c + d + Vector3Int.down;
                if (_floor.Contains(below) && _toPlayer.TryAdd(below, _toPlayer[c] + 1)) _queue.Enqueue(below);

                Vector3Int across = c + d;
                int width = 1;
                for (; _lava.Contains(across); across += d) width++;
                if (width > 1 && _floor.Contains(across) && _toPlayer.TryAdd(across, _toPlayer[c] + width)) _queue.Enqueue(across);
            }
        SpreadOut();
    }

    private void SpreadOut()
    {
        while (_queue.Count > 0)
        {
            Vector3Int c = _queue.Dequeue();
            foreach (var d in Sides)
                if (TryWalk(c, d, out Vector3Int n) && _toPlayer.TryAdd(n, _toPlayer[c] + 1)) _queue.Enqueue(n);
        }
    }

    private bool IsWalkable(Vector3Int cell) => _floor.Contains(cell) || _ramps.ContainsKey(cell);

    // The cell you get to by walking one cell in a direction, which may be up or down a ramp.
    private bool TryWalk(Vector3Int c, Vector3Int d, out Vector3Int next)
    {
        next = c + d;
        if (_ramps.TryGetValue(c, out var ramp))
        {
            bool atLow = c == ramp.low;
            if (d == ramp.climb) { if (!atLow) next += Vector3Int.up; }
            else if (d == -ramp.climb) { if (atLow) return _floor.Contains(next); }
            else return _ramps.TryGetValue(next, out var twin) && twin.climb == ramp.climb && twin.low == ramp.low + d;
            return IsWalkable(next);
        }
        if (_floor.Contains(next)) return true;
        if (_ramps.TryGetValue(next, out ramp)) return next == ramp.low && d == ramp.climb;
        next += Vector3Int.down;
        return _ramps.TryGetValue(next, out ramp) && next != ramp.low && d == -ramp.climb;
    }

    public Room RoomAt(Vector3 position)
    {
        Vector3Int cell = CellAt(position);
        foreach (var r in _rooms) if (r != null && r.Contains(cell)) return r;
        return null;
    }

    /// <summary>
    /// The farthest point along the way to the player that can be walked to in a straight line.
    /// False if there is no way there.
    /// </summary>
    public bool TryStepToPlayer(Vector3 from, float radius, out Vector3 point)
    {
        point = from;
        Vector3Int c = CellAt(from);
        if (!_toPlayer.TryGetValue(c, out int steps)) return false;

        point = Center(c, from.y); // squares it up first if it can't go straight to the next cell
        for (int i = 0; i < 8 && steps > 0; i++)
        {
            bool closer = false;
            foreach (var d in Sides)
            {
                if (!TryWalk(c, d, out Vector3Int to) || !_toPlayer.TryGetValue(to, out int n) || n >= steps) continue;
                c = to;
                steps = n;
                closer = true;
                break;
            }
            if (!closer) break;
            Vector3 next = Center(c, from.y);
            if (!IsClear(from, next, radius)) break;
            point = next;
        }
        return true;
    }

    /// <summary>Can something this wide walk straight from a to b without meeting a wall or a drop?</summary>
    public bool IsClear(Vector3 a, Vector3 b, float radius)
    {
        a = transform.InverseTransformPoint(a);
        b = transform.InverseTransformPoint(b);
        float height = HeightIn(CellAt(transform.TransformPoint(a)), a.x, a.z);
        // Something knocked against a wall or an edge starts out not fitting, and must be able to leave.
        bool fitted = Fits(a, height, radius);
        a.y = b.y = 0f;
        int samples = Mathf.CeilToInt(Vector3.Distance(a, b) / 0.4f);
        for (int i = 1; i <= samples; i++)
        {
            Vector3 p = Vector3.Lerp(a, b, i / (float)samples);
            if (!TryGround(p.x, p.z, height, out height)) return false;
            if (Fits(p, height, radius)) fitted = true;
            else if (fitted) return false;
        }
        return true;
    }

    public bool IsOverLava(Vector3 position) => _lava.Contains(CellAt(position));

    /// <summary>Height of the floor, ramp or lava under a position.</summary>
    public float GroundHeight(Vector3 position)
    {
        Vector3 local = transform.InverseTransformPoint(position);
        local.y = HeightIn(CellAt(position), local.x, local.z);
        return transform.TransformPoint(local).y;
    }

    private bool Fits(Vector3 p, float height, float r)
        => TryGround(p.x + r, p.z + r, height, out _) && TryGround(p.x + r, p.z - r, height, out _)
           && TryGround(p.x - r, p.z + r, height, out _) && TryGround(p.x - r, p.z - r, height, out _);

    // The ground at a point, if it is close enough to the given height to walk onto.
    private bool TryGround(float x, float z, float near, out float height)
    {
        float s = _level.cellSize;
        var cell = new Vector3Int(Mathf.FloorToInt(x / s), Mathf.FloorToInt((near + MaxStep) / s), Mathf.FloorToInt(z / s));
        if (!IsWalkable(cell)) cell.y--; // the top of a ramp still belongs to the layer below
        height = near;
        if (!IsWalkable(cell)) return false;
        height = HeightIn(cell, x, z);
        return Mathf.Abs(height - near) <= MaxStep;
    }

    private float HeightIn(Vector3Int cell, float x, float z)
    {
        float s = _level.cellSize;
        if (_lava.Contains(cell)) return (cell.y - VoxelLevel.LavaDepth) * s;
        if (!_ramps.TryGetValue(cell, out var ramp)) return cell.y * s;
        // Two cells long and one high, measured from the middle of the low cell.
        float along = (x / s - ramp.low.x - 0.5f) * ramp.climb.x + (z / s - ramp.low.z - 0.5f) * ramp.climb.z;
        return (ramp.low.y + Mathf.Clamp01((along + 0.5f) * 0.5f)) * s;
    }

    // The floor cell at or below a position, so jumping doesn't count as leaving it.
    private Vector3Int CellAt(Vector3 position)
    {
        Vector3 local = transform.InverseTransformPoint(position + Vector3.up * 0.2f) / _level.cellSize;
        var cell = Vector3Int.FloorToInt(local);
        if (_lava.Contains(cell + Vector3Int.up)) return cell + Vector3Int.up; // feet below the rim of a pool
        for (int i = 0; i < 5; i++)
        {
            Vector3Int c = cell + Vector3Int.down * i;
            if (IsWalkable(c) || _lava.Contains(c)) return c;
        }
        return cell;
    }

    private Vector3 Center(Vector3Int cell, float worldY)
    {
        Vector3 p = transform.TransformPoint(_level.CellToLocalCenter(cell));
        p.y = worldY;
        return p;
    }
}
