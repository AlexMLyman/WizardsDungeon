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
    private readonly HashSet<Vector3Int> _shut = new HashSet<Vector3Int>(); // doorways with a shut door in them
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
    private bool _doorMoved;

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
        if (_toPlayer.Count > 0 && cell == _playerCell && !_doorMoved) return;
        _playerCell = cell;
        Room room = RoomAt(_player.position);
        if (room != null) PlayerRoom = room;

        // In mid-air over lava, or up against a shut door, so they keep heading for where the player was.
        if (_lava.Contains(cell) || _shut.Contains(cell)) return;
        _doorMoved = false;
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
                if (IsFloor(below) && _toPlayer.TryAdd(below, _toPlayer[c] + 1)) _queue.Enqueue(below);

                Vector3Int across = c + d;
                int width = 1;
                for (; _lava.Contains(across); across += d) width++;
                if (width > 1 && IsFloor(across) && _toPlayer.TryAdd(across, _toPlayer[c] + width)) _queue.Enqueue(across);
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

    private bool IsFloor(Vector3Int cell) => _floor.Contains(cell) && !_shut.Contains(cell);
    private bool IsWalkable(Vector3Int cell) => IsFloor(cell) || _ramps.ContainsKey(cell);

    // The cell you get to by walking one cell in a direction, which may be up or down a ramp.
    private bool TryWalk(Vector3Int c, Vector3Int d, out Vector3Int next)
    {
        next = c + d;
        if (_ramps.TryGetValue(c, out var ramp))
        {
            bool atLow = c == ramp.low;
            if (d == ramp.climb) { if (!atLow) next += Vector3Int.up; }
            else if (d == -ramp.climb) { if (atLow) return IsFloor(next); }
            else return _ramps.TryGetValue(next, out var twin) && twin.climb == ramp.climb && twin.low == ramp.low + d;
            return IsWalkable(next);
        }
        if (IsFloor(next)) return true;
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

    /// <summary>Doors call this so that enemies treat a shut one as a wall.</summary>
    public void SetShut(Vector3 doorway, bool shut)
    {
        Vector3Int cell = Vector3Int.FloorToInt(transform.InverseTransformPoint(doorway + Vector3.up * 0.2f) / _level.cellSize);
        if (shut ? _shut.Add(cell) : _shut.Remove(cell)) _doorMoved = true;
    }

    /// <summary>Is this over the room's own floor? Its doorways don't count.</summary>
    public bool IsInside(Room room, Vector3 position)
        => room.Contains(Vector3Int.FloorToInt(transform.InverseTransformPoint(position) / _level.cellSize));

    /// <summary>
    /// A free bit of floor in a room, about this far from the player, in sight of them if possible, and
    /// with a way to walk to them.
    /// </summary>
    public bool TryFindSpot(Room room, Vector3 player, float distance, out Vector3 spot)
    {
        spot = default;
        float best = float.MaxValue;
        foreach (var cell in _floor)
        {
            if (!room.Contains(cell) || !_toPlayer.ContainsKey(cell) || _ramps.ContainsKey(cell)) continue;
            Vector3 at = transform.TransformPoint(new Vector3(cell.x + 0.5f, cell.y, cell.z + 0.5f) * _level.cellSize);
            float away = Vector3.Distance(at, player), score = Mathf.Abs(away - distance) + Random.value * 2f;
            if (away < 4f) score += 50f; // only if there's nowhere else
            if (Physics.CheckSphere(at + Vector3.up * 1.2f, 1f, LayerMask.GetMask("Enemy"))) score += 20f;
            if (Physics.Linecast(player + Vector3.up * 1.5f, at + Vector3.up * 1.2f, LayerMask.GetMask("Environment"))) score += 10f;
            if (score >= best) continue;
            best = score;
            spot = at;
        }
        return best < float.MaxValue;
    }

    public bool IsOverLava(Vector3 position) => _lava.Contains(CellAt(position));

    /// <summary>Height of the floor, ramp or lava under a position.</summary>
    public float GroundHeight(Vector3 position)
    {
        Vector3 local = transform.InverseTransformPoint(position);
        local.y = HeightIn(CellAt(position), local.x, local.z);
        return transform.TransformPoint(local).y;
    }

    public const int GroundAcross = 9, GroundLayers = 4;

    /// <summary>
    /// Writes the floor of every cell around a position into a small texture, for effects that follow the ground:
    /// GroundAcross cells each way, with GroundLayers layers of them stacked up the texture. Red is the height above
    /// the bottom of the cell in its middle, green and blue how much that rises per meter along x and z, and alpha
    /// is 0 in cells without a floor. Returns the corner it starts from in the world, with the cell size in w.
    /// </summary>
    public Vector4 WriteGround(Vector3 position, Texture2D texture)
    {
        float s = _level.cellSize;
        Vector3Int first = CellAt(position) - new Vector3Int(GroundAcross / 2, 1, GroundAcross / 2);
        for (int y = 0; y < GroundLayers; y++)
            for (int z = 0; z < GroundAcross; z++)
                for (int x = 0; x < GroundAcross; x++)
                {
                    Vector3Int cell = first + new Vector3Int(x, y, z);
                    Color ground = Color.clear;
                    if (_floor.Contains(cell) || _lava.Contains(cell) || _ramps.ContainsKey(cell))
                    {
                        ground = new Color(HeightIn(cell, (cell.x + 0.5f) * s, (cell.z + 0.5f) * s) - cell.y * s, 0f, 0f, 1f);
                        if (_ramps.TryGetValue(cell, out var ramp)) { ground.g = ramp.climb.x * 0.5f; ground.b = ramp.climb.z * 0.5f; }
                    }
                    texture.SetPixel(x, y * GroundAcross + z, ground);
                }
        texture.Apply(false);
        Vector3 corner = transform.TransformPoint((Vector3)first * s);
        return new Vector4(corner.x, corner.y, corner.z, s);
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
