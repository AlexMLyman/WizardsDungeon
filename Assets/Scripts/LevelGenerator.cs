using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Fills a VoxelLevel with rooms stuck together, then adds torches, enemies, pickups and an exit. Each
/// big room gets its own layout (pit, balcony, platform...), and rooms can sit at different heights.
/// The same seed and settings always give the same level.
///
/// It writes ordinary blocks and objects, so a generated level can be edited by hand like any other.
/// Generating again replaces everything, including those edits.
/// </summary>
[RequireComponent(typeof(VoxelLevel), typeof(LevelNav))]
public class LevelGenerator : MonoBehaviour
{
    private const string RoomsName = "[Rooms]", ContentsName = "[Contents]";

    [Header("Layout")]
    public int seed = 1;
    [Tooltip("Rooms, not counting passages.")]
    [SerializeField, Range(3, 20)] private int roomCount = 7;
    [Tooltip("Adds this many cells to both sides of every big room.")]
    [SerializeField, Range(0, 4)] private int extraRoomSize = 0;
    [Tooltip("How often a small plain room takes the place of a big one, for a breather.")]
    [SerializeField, Range(0f, 1f)] private float smallRoomChance = 0.25f;
    [Tooltip("How often a low passage joins two rooms instead of a doorway.")]
    [SerializeField, Range(0f, 1f)] private float passageChance = 0.35f;
    [Tooltip("How often a passage has a ramp in it, so the next room is higher or lower.")]
    [SerializeField, Range(0f, 1f)] private float rampChance = 0.6f;
    [Tooltip("How often rooms that happen to touch get an extra doorway, which makes loops.")]
    [SerializeField, Range(0f, 1f)] private float loopChance = 0.6f;

    [Header("Locks")]
    [Tooltip("How often the way to the exit has a locked door in it, with its key in an earlier room.")]
    [SerializeField, Range(0f, 1f)] private float keyDoorChance = 0.6f;
    [Tooltip("Rooms that lock the player in until every enemy is dead.")]
    [SerializeField, Range(0, 4)] private int lockedRooms = 1;

    [Header("Blocks (index in the palette)")]
    [SerializeField] private int wallBlock = 0;
    [SerializeField] private int floorBlock = 1;
    [SerializeField] private int ceilingBlock = 2;
    [SerializeField] private int lavaBlock = 3;

    [Header("Contents")]
    [SerializeField] private GameObject enemy;
    [Tooltip("Other kinds of enemy to mix in. Every kind, including the one above, is equally likely.")]
    [SerializeField] private List<GameObject> moreEnemies = new List<GameObject>();
    [Tooltip("Height of an enemy's pivot above the floor.")]
    [SerializeField] private float enemyHeight = 1.25f;
    [Tooltip("Floor cells per enemy.")]
    [SerializeField, Min(1f)] private float cellsPerEnemy = 16f;
    [SerializeField] private GameObject torch;
    [SerializeField] private float torchHeight = 2.5f;
    [SerializeField] private GameObject exit;
    [SerializeField] private GameObject health;
    [Tooltip("Left in dead ends, along with health.")]
    [SerializeField] private GameObject treasure;
    [Tooltip("Left on perches and lava islands, beside the usual treasure. Empty uses the usual treasure.")]
    [SerializeField] private GameObject bigTreasure;

    [SerializeField] private GameObject key;
    [SerializeField] private GameObject keyDoor;
    [SerializeField] private GameObject fightGate;
    [Tooltip("Where an enemy disappears and reappears when it's brought back into a locked room.")]
    [SerializeField] private GameObject teleportEffect;

    [Header("Testing")]
    [Tooltip("Shows the seed on screen while playing, so good levels can be noted down.")]
    [SerializeField] private bool showSeed = true;

    private enum Layout { Small, Pillars, Balcony, Platform, Pit, Split, Gallery, Corner, Bridge, Island }

    // One room or passage. Cells inside it are counted from its own corner, and heights are in blocks.
    private class Plan
    {
        public RectInt rect;
        public bool passage;
        public Layout layout;
        public int floor;   // height of the room's main floor
        public int ceiling; // above the main floor
        public int[,] raise; // each cell's floor, above or below the main floor
        public bool[,] solid;
        public readonly List<(Vector2Int cell, Vector2Int climb)> ramps = new List<(Vector2Int, Vector2Int)>();
        public readonly HashSet<Vector2Int> onRamp = new HashSet<Vector2Int>();
        public readonly HashSet<Vector2Int> perch = new HashSet<Vector2Int>();    // only reached by mantling or jumping
        public readonly HashSet<Vector2Int> lava = new HashSet<Vector2Int>();
        public readonly HashSet<Vector2Int> noDoor = new HashSet<Vector2Int>();
        public readonly HashSet<Vector2Int> keepClear = new HashSet<Vector2Int>(); // nothing is placed here
        public readonly List<int> links = new List<int>();
        public readonly List<Vector2Int> doors = new List<Vector2Int>(); // level cells

        public Plan(int width, int depth)
        {
            rect = new RectInt(0, 0, width, depth);
            raise = new int[width, depth];
            solid = new bool[width, depth];
        }

        public void Ramp(int x, int z, Vector2Int climb)
        {
            var low = new Vector2Int(x, z);
            ramps.Add((low, climb));
            for (int i = -1; i <= 2; i++) keepClear.Add(low + climb * i); // including where you step on and off
            onRamp.Add(low);
            onRamp.Add(low + climb);
        }

        public bool IsOpen(Vector2Int cell) => rect.Contains(cell) && !solid[cell.x - rect.x, cell.y - rect.y];
        public int FloorAt(Vector2Int cell) => floor + raise[cell.x - rect.x, cell.y - rect.y];
        public bool CanHaveDoor(Vector2Int cell)
            => IsOpen(cell) && !onRamp.Contains(cell - rect.min) && !noDoor.Contains(cell - rect.min)
               && !perch.Contains(cell - rect.min) && !lava.Contains(cell - rect.min);
        public bool CanHoldThings(Vector2Int cell)
            => IsOpen(cell) && !keepClear.Contains(cell - rect.min) && !perch.Contains(cell - rect.min) && !lava.Contains(cell - rect.min);
    }

    private System.Random _random;
    private List<Plan> _plans;
    private Dictionary<Vector2Int, (int floor, int ceiling)> _open;
    private readonly HashSet<Vector2Int> _lava = new HashSet<Vector2Int>(); // level cells
    private int _exitIndex;
    private int _keyRoom; // -1 if this level has no key
    private Vector2Int _keyDoorCell;
    private readonly List<int> _locked = new List<int>(); // rooms that lock the player in
    private readonly List<Room> _rooms = new List<Room>();
    private bool _nextRequested;

    private static readonly Vector2Int[] Sides = { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down };

    // =====================================================================
    //  Running it
    // =====================================================================

    public void RequestNextLevel() => _nextRequested = true;

    private void Update()
    {
        // Not straight from the exit's trigger, because the exit itself gets replaced.
        if (!_nextRequested) return;
        _nextRequested = false;
        seed++;
        Generate();
        GetComponent<LevelNav>().Rebuild();
    }

    private void OnGUI()
    {
        if (showSeed) GUI.Label(new Rect(10f, Screen.height - 26f, 200f, 24f), $"Level seed {seed}");
    }

    public void Generate()
    {
        // A layout can paint itself into a corner, so try again with numbers that follow from the seed.
        _random = new System.Random(seed);
        int tries = 0;
        while (!TryLayout())
            if (++tries >= 200)
            {
                Debug.LogError($"LevelGenerator: no layout found for seed {seed}. Try fewer or smaller rooms.", this);
                return;
            }

        var level = GetComponent<VoxelLevel>();
        Clear(level);
        WriteBlocks(level);
        level.lookSeed = seed;
        ChooseWallStyles(level);
        level.Bake();
        AddRooms();
        AddContents(level);
    }

    private void Clear(VoxelLevel level)
    {
        level.ClearBlocks();
        foreach (var childName in new[] { VoxelLevel.SurfaceName, VoxelLevel.CollidersName, RoomsName, ContentsName })
        {
            Transform old = transform.Find(childName);
            if (old == null) continue;
            if (Application.isPlaying && childName == VoxelLevel.SurfaceName)
                foreach (var f in old.GetComponentsInChildren<MeshFilter>()) Destroy(f.sharedMesh);
            DestroyImmediate(old.gameObject); // at once, so nothing finds the old one by name below
        }
    }

    // =====================================================================
    //  Layout
    // =====================================================================

    private int Range(int min, int maxInclusive) => _random.Next(min, maxInclusive + 1);
    private bool Chance(float p) => _random.NextDouble() < p;

    private bool TryLayout()
    {
        var start = new Plan(4, 4) { ceiling = 2 };
        _plans = new List<Plan> { start };
        List<Layout> order = LayoutOrder();
        int rooms = 1;
        for (int i = 0; i < 600 && rooms < roomCount; i++)
        {
            // Mostly carry on from the newest room, for a clear way forward with a few branches.
            int from = Chance(0.65f) ? _plans.Count - 1 : Range(0, _plans.Count - 1);
            if (_plans[from].passage) continue;
            Vector2Int dir = Sides[Range(0, 3)];

            int before = _plans.Count;
            if (Chance(passageChance))
            {
                if (!TryAttach(from, dir, MakePassage(dir))) continue;
                from = _plans.Count - 1;
            }
            if (TryAttach(from, dir, MakeRoom(order[rooms - 1]))) rooms++;
            else if (_plans.Count > before) RemoveLast(); // a passage to nowhere
        }
        if (rooms < roomCount) return false;

        // The exit is the room that takes the most doorways to reach.
        var steps = StepsFromStart();
        _exitIndex = 0;
        for (int i = 0; i < _plans.Count; i++)
            if (!_plans[i].passage && steps[i] > steps[_exitIndex]) _exitIndex = i;
        if (steps[_exitIndex] < 3) return false;

        AddLoops();
        ChooseKeyDoor();
        ChooseLockedRooms();
        Carve();
        return true;
    }

    // Goes through every big layout before using one twice, with a few small rooms in between.
    private List<Layout> LayoutOrder()
    {
        var order = new List<Layout>();
        var bag = new List<Layout>();
        while (order.Count < roomCount)
        {
            if (order.Count > 0 && order[order.Count - 1] != Layout.Small && Chance(smallRoomChance))
            {
                order.Add(Layout.Small);
                continue;
            }
            if (bag.Count == 0)
                for (var l = Layout.Pillars; l <= Layout.Island; l++) bag.Add(l);
            int pick = Range(0, bag.Count - 1);
            order.Add(bag[pick]);
            bag.RemoveAt(pick);
        }

        // Every level gets at least one room with lava. The last entry is never used, because the start is a room too.
        int used = roomCount - 1;
        if (order.FindIndex(0, used, l => l == Layout.Bridge || l == Layout.Island) < 0)
            order[Range(0, used - 1)] = Chance(0.5f) ? Layout.Bridge : Layout.Island;
        return order;
    }

    // ---- layouts ----
    // Each is drawn one way round, then turned and mirrored at random. Every raised or sunken floor has
    // a ramp, except a perch, which is there to be mantled.

    private Plan MakeRoom(Layout layout)
    {
        int e = extraRoomSize;
        Plan p;
        int w, d;
        Vector2Int east = Vector2Int.right, north = Vector2Int.up, west = Vector2Int.left;
        switch (layout)
        {
            case Layout.Pillars: // a tall hall with four pillars
                p = new Plan(w = Range(8, 9) + e, d = Range(6, 7) + e) { ceiling = 3 };
                foreach (int x in new[] { 2, w - 3 })
                    foreach (int z in new[] { 1, d - 2 })
                    {
                        p.solid[x, z] = true;
                        p.noDoor.Add(new Vector2Int(x, z == 1 ? 0 : d - 1)); // the gap behind it
                    }
                break;

            case Layout.Balcony: // a ledge along one long wall
                p = new Plan(w = Range(7, 9) + e, d = Range(7, 8) + e) { ceiling = Range(2, 3) };
                Raise(p, 0, d - 2, w - 1, d - 1, 1);
                p.Ramp(0, d - 4, north);
                break;

            case Layout.Platform: // an island in the middle with a ramp at each end
                p = new Plan(w = Range(9, 10) + e, d = 7 + e) { ceiling = 3 };
                Raise(p, 3, 2, w - 4, d - 3, 1);
                p.Ramp(1, d / 2, east);
                p.Ramp(w - 2, d / 2, west);
                break;

            case Layout.Pit: // a sunken middle with a ramp out at opposite corners
                p = new Plan(w = Range(9, 10) + e, d = Range(7, 8) + e) { ceiling = 2 };
                Raise(p, 2, 2, w - 3, d - 3, -1);
                p.Ramp(3, 2, west);
                p.Ramp(w - 4, d - 3, east);
                break;

            case Layout.Split: // half the room is a floor higher, up a wide ramp
                p = new Plan(w = Range(8, 9) + e, d = Range(6, 7) + e) { ceiling = 3 };
                int half = w - w / 2;
                Raise(p, half, 0, w - 1, d - 1, 1);
                p.Ramp(half - 2, d / 2 - 1, east);
                p.Ramp(half - 2, d / 2, east);
                break;

            case Layout.Gallery: // a walkway round three walls, looking down on the middle
                p = new Plan(w = Range(8, 9) + e, d = Range(7, 8) + e) { ceiling = 3 };
                Raise(p, 0, 0, 0, d - 1, 1);
                Raise(p, w - 1, 0, w - 1, d - 1, 1);
                Raise(p, 0, d - 1, w - 1, d - 1, 1);
                p.Ramp(w / 2, d - 3, north);
                break;

            case Layout.Corner: // L-shaped, with a perch to mantle onto
                p = new Plan(w = Range(8, 9) + e, d = Range(7, 8) + e) { ceiling = 2 };
                for (int x = w - 4; x < w; x++)
                    for (int z = d - 3; z < d; z++) p.solid[x, z] = true;
                Raise(p, 0, d - 1, 1, d - 1, 1);
                p.perch.Add(new Vector2Int(0, d - 1));
                p.perch.Add(new Vector2Int(1, d - 1));
                break;

            case Layout.Bridge: // lava from wall to wall, with one way over
                p = new Plan(w = Range(9, 10) + e, d = 8 + e) { ceiling = 3 };
                for (int x = w / 2 - 1; x <= w / 2 + 1; x++)
                    for (int z = 0; z < d; z++)
                        if (z < d / 2 - 1 || z > d / 2) p.lava.Add(new Vector2Int(x, z));
                break;

            case Layout.Island: // a pool to walk round, with something worth jumping for in the middle
                p = new Plan(w = Range(9, 10) + e, d = Range(7, 8) + e) { ceiling = 2 };
                for (int x = 2; x <= w - 3; x++)
                    for (int z = 2; z <= d - 3; z++)
                    {
                        bool shore = x == 2 || x == w - 3 || z == 2 || z == d - 3;
                        (shore ? p.lava : p.perch).Add(new Vector2Int(x, z));
                    }
                break;

            default:
                p = new Plan(w = Range(4, 5), d = Range(4, 5)) { ceiling = 2 };
                if (w == 5 && d == 5) p.solid[2, 2] = true;
                break;
        }
        p.layout = layout;
        return Turn(p, Chance(0.5f), Chance(0.5f), Chance(0.5f));
    }

    private static void Raise(Plan p, int x0, int z0, int x1, int z1, int by)
    {
        for (int x = x0; x <= x1; x++)
            for (int z = z0; z <= z1; z++) p.raise[x, z] = by;
    }

    private static Plan Turn(Plan p, bool flipX, bool flipZ, bool swap)
    {
        int w = p.rect.width, d = p.rect.height;
        Vector2Int Dir(Vector2Int v)
        {
            v = new Vector2Int(flipX ? -v.x : v.x, flipZ ? -v.y : v.y);
            return swap ? new Vector2Int(v.y, v.x) : v;
        }
        Vector2Int Cell(Vector2Int c)
        {
            c = new Vector2Int(flipX ? w - 1 - c.x : c.x, flipZ ? d - 1 - c.y : c.y);
            return swap ? new Vector2Int(c.y, c.x) : c;
        }

        var turned = new Plan(swap ? d : w, swap ? w : d) { layout = p.layout, ceiling = p.ceiling };
        for (int x = 0; x < w; x++)
            for (int z = 0; z < d; z++)
            {
                Vector2Int c = Cell(new Vector2Int(x, z));
                turned.raise[c.x, c.y] = p.raise[x, z];
                turned.solid[c.x, c.y] = p.solid[x, z];
            }
        foreach (var r in p.ramps)
        {
            Vector2Int low = Cell(r.cell);
            turned.Ramp(low.x, low.y, Dir(r.climb));
        }
        foreach (var c in p.perch) turned.perch.Add(Cell(c));
        foreach (var c in p.lava) turned.lava.Add(Cell(c));
        foreach (var c in p.noDoor) turned.noDoor.Add(Cell(c));
        return turned;
    }

    private Plan MakePassage(Vector2Int dir)
    {
        bool sloped = Chance(rampChance), up = Chance(0.5f);
        int length = sloped ? Range(4, 5) : Range(2, 4);
        var p = new Plan(dir.x != 0 ? length : 1, dir.x != 0 ? 1 : length) { passage = true, ceiling = 1 };
        if (!sloped) return p;

        // One flat cell, two of ramp, then flat again at the new height.
        Vector2Int first = dir.x + dir.y > 0 ? Vector2Int.zero : p.rect.max - Vector2Int.one;
        for (int i = up ? 3 : 1; i < length; i++)
        {
            Vector2Int c = first + dir * i;
            p.raise[c.x, c.y] = up ? 1 : -1;
        }
        Vector2Int low = first + dir * (up ? 1 : 2);
        p.Ramp(low.x, low.y, up ? dir : -dir);
        return p;
    }

    // ---- joining them up ----

    // Puts a new room on one side of an existing one, with a wall one cell thick between them, and at
    // whatever height makes the floors meet at the doorway.
    private bool TryAttach(int from, Vector2Int dir, Plan added)
    {
        Plan old = _plans[from];
        RectInt a = old.rect, r = added.rect;
        int margin = added.passage || old.passage ? 1 : 2; // how far the two sides must overlap
        if (dir.x != 0)
        {
            r.x = dir.x > 0 ? a.xMax + 1 : a.xMin - 1 - r.width;
            r.y = Slide(a.yMin, a.height, r.height, margin);
        }
        else
        {
            r.y = dir.y > 0 ? a.yMax + 1 : a.yMin - 1 - r.height;
            r.x = Slide(a.xMin, a.width, r.width, margin);
        }

        var walls = new RectInt(r.x - 1, r.y - 1, r.width + 2, r.height + 2);
        foreach (var p in _plans) if (walls.Overlaps(p.rect)) return false;

        added.rect = r;
        List<Vector2Int> spots = DoorSpots(old, added, dir);
        if (spots.Count == 0) return false;
        Vector2Int door = spots[Range(0, spots.Count - 1)];
        added.floor = old.FloorAt(door - dir) - (added.FloorAt(door + dir) - added.floor);
        if (Mathf.Abs(added.floor) > 3) return false;

        _plans.Add(added);
        Link(from, _plans.Count - 1, door);
        return true;
    }

    // Wall cells between two rooms where a doorway would be usable from both sides, away from corners.
    private static List<Vector2Int> DoorSpots(Plan a, Plan b, Vector2Int dir)
    {
        var along = new Vector2Int(Mathf.Abs(dir.y), Mathf.Abs(dir.x));
        bool Usable(Plan p, Vector2Int cell)
            => p.CanHaveDoor(cell) && (p.passage || (p.IsOpen(cell + along) && p.IsOpen(cell - along)));
        List<Vector2Int> spots = SharedWall(a.rect, b.rect);
        spots.RemoveAll(c => !Usable(a, c - dir) || !Usable(b, c + dir));
        return spots;
    }

    // Where a side of one length can start so that it still touches the other.
    private int Slide(int start, int length, int size, int margin)
    {
        int min = start - size + 1 + margin, max = start + length - 1 - margin;
        return Range(Mathf.Min(min, max), Mathf.Max(min, max));
    }

    private void Link(int a, int b, Vector2Int door)
    {
        _plans[a].links.Add(b);
        _plans[b].links.Add(a);
        _plans[a].doors.Add(door);
        _plans[b].doors.Add(door);
    }

    private void UnlinkNewest(int a, int b)
    {
        _plans[a].links.Remove(b);
        _plans[b].links.Remove(a);
        _plans[a].doors.RemoveAt(_plans[a].doors.Count - 1);
        _plans[b].doors.RemoveAt(_plans[b].doors.Count - 1);
    }

    private void RemoveLast()
    {
        int last = _plans.Count - 1;
        UnlinkNewest(_plans[last].links[0], last);
        _plans.RemoveAt(last);
    }

    // Wall cells with room a on one side and room b on the other. Empty if they don't touch.
    private static List<Vector2Int> SharedWall(RectInt a, RectInt b)
    {
        var cells = new List<Vector2Int>();
        if (a.xMax + 1 == b.xMin || b.xMax + 1 == a.xMin)
        {
            int x = a.xMax + 1 == b.xMin ? a.xMax : b.xMax;
            for (int i = Mathf.Max(a.yMin, b.yMin); i < Mathf.Min(a.yMax, b.yMax); i++) cells.Add(new Vector2Int(x, i));
        }
        else if (a.yMax + 1 == b.yMin || b.yMax + 1 == a.yMin)
        {
            int y = a.yMax + 1 == b.yMin ? a.yMax : b.yMax;
            for (int i = Mathf.Max(a.xMin, b.xMin); i < Mathf.Min(a.xMax, b.xMax); i++) cells.Add(new Vector2Int(i, y));
        }
        return cells;
    }

    // How many doorways away each room is.
    private int[] StepsFromStart()
    {
        var steps = new int[_plans.Count];
        for (int i = 1; i < steps.Length; i++) steps[i] = -1;
        var queue = new Queue<int>();
        queue.Enqueue(0);
        while (queue.Count > 0)
        {
            int i = queue.Dequeue();
            foreach (int n in _plans[i].links)
                if (steps[n] < 0) { steps[n] = steps[i] + 1; queue.Enqueue(n); }
        }
        return steps;
    }

    private void AddLoops()
    {
        for (int a = 0; a < _plans.Count; a++)
            for (int b = a + 1; b < _plans.Count; b++)
            {
                if (_plans[a].passage || _plans[b].passage || _plans[a].links.Contains(b)) continue;
                Vector2Int dir = DirectionTo(_plans[a].rect, _plans[b].rect);
                var spots = DoorSpots(_plans[a], _plans[b], dir);
                spots.RemoveAll(c => _plans[a].FloorAt(c - dir) != _plans[b].FloorAt(c + dir));
                if (spots.Count == 0 || !Chance(loopChance)) continue;
                Link(a, b, spots[spots.Count / 2]);
                if (StepsFromStart()[_exitIndex] < 3) UnlinkNewest(a, b); // too much of a shortcut
            }
    }

    // The rooms from the start to the exit by the shortest way.
    private List<int> PathToExit()
    {
        var steps = StepsFromStart();
        var path = new List<int> { _exitIndex };
        while (path[0] != 0) path.Insert(0, NeighborNearerStart(path[0], steps));
        return path;
    }

    private int NeighborNearerStart(int room, int[] steps) => _plans[room].links.Find(n => steps[n] == steps[room] - 1);

    // Rooms that can be reached from the start without going through one doorway.
    private HashSet<int> ReachWithout(int a, int b)
    {
        var reached = new HashSet<int> { 0 };
        var queue = new Queue<int>();
        queue.Enqueue(0);
        while (queue.Count > 0)
        {
            int i = queue.Dequeue();
            foreach (int n in _plans[i].links)
                if (!(i == a && n == b) && !(i == b && n == a) && reached.Add(n)) queue.Enqueue(n);
        }
        return reached;
    }

    // Locks a doorway that there's no way around, and puts the key on the near side of it, best of all in
    // a side room or somewhere that takes a jump to reach.
    private void ChooseKeyDoor()
    {
        _keyRoom = -1;
        if (!Chance(keyDoorChance)) return;
        List<int> path = PathToExit();
        float best = -1f;
        for (int i = 0; i + 1 < path.Count; i++)
        {
            int a = path[i], b = path[i + 1];
            HashSet<int> near = ReachWithout(a, b);
            if (near.Contains(_exitIndex)) continue; // a loop goes round it
            for (int r = 1; r < _plans.Count; r++)
            {
                if (_plans[r].passage || !near.Contains(r)) continue;
                float score = (path.Contains(r) ? 0f : 4f) + (_plans[r].perch.Count > 0 ? 2f : 0f) + (r != a ? 1f : 0f)
                    + (float)_random.NextDouble();
                if (score <= best) continue;
                best = score;
                _keyRoom = r;
                _keyDoorCell = _plans[a].doors[_plans[a].links.IndexOf(b)];
            }
        }
    }

    private void ChooseLockedRooms()
    {
        _locked.Clear();
        List<int> path = PathToExit();
        for (int n = 0; n < lockedRooms; n++)
        {
            int pick = -1;
            float best = -1f;
            for (int i = 1; i < _plans.Count; i++)
            {
                Plan p = _plans[i];
                if (p.passage || p.layout == Layout.Small || i == _exitIndex || _locked.Contains(i)) continue;
                if (_keyRoom >= 0 && p.doors.Contains(_keyDoorCell)) continue; // one door to a doorway
                if (p.links.Exists(l => _locked.Contains(l))) continue;
                float score = (path.Contains(i) ? 2f : 0f) + (p.links.Count > 1 ? 1f : 0f) + (float)_random.NextDouble();
                if (score <= best) continue;
                best = score;
                pick = i;
            }
            if (pick < 0) return;
            _locked.Add(pick);
        }
    }

    private static Vector2Int DirectionTo(RectInt a, RectInt b)
        => a.xMax < b.xMin ? Vector2Int.right : b.xMax < a.xMin ? Vector2Int.left
            : a.yMax < b.yMin ? Vector2Int.up : Vector2Int.down;

    // Works out the floor and ceiling height of every open cell.
    private void Carve()
    {
        _open = new Dictionary<Vector2Int, (int, int)>();
        _lava.Clear();
        foreach (Plan p in _plans)
        {
            foreach (var c in p.rect.allPositionsWithin)
            {
                if (!p.IsOpen(c)) continue;
                int floor = p.FloorAt(c);
                int ceiling = !p.passage ? p.floor + p.ceiling : floor + (p.onRamp.Contains(c - p.rect.min) ? 2 : 1);
                _open[c] = (floor, ceiling);
                if (p.lava.Contains(c - p.rect.min)) _lava.Add(c);
            }
            foreach (var door in p.doors)
                foreach (var side in Sides)
                    if (p.IsOpen(door + side)) _open[door] = (p.FloorAt(door + side), p.FloorAt(door + side) + 1);
        }
    }

    // =====================================================================
    //  Writing it into the scene
    // =====================================================================

    private void WriteBlocks(VoxelLevel level)
    {
        // Every open cell and the walls around it are solid wherever an open cell next to them would
        // otherwise see out of the level.
        var columns = new HashSet<Vector2Int>();
        foreach (var c in _open.Keys)
            for (int x = -1; x <= 1; x++)
                for (int z = -1; z <= 1; z++) columns.Add(new Vector2Int(c.x + x, c.y + z));

        foreach (var c in columns)
        {
            int low = int.MaxValue, high = int.MinValue;
            for (int x = -1; x <= 1; x++)
                for (int z = -1; z <= 1; z++)
                    if (_open.TryGetValue(new Vector2Int(c.x + x, c.y + z), out var near))
                    {
                        low = Mathf.Min(low, near.floor);
                        high = Mathf.Max(high, near.ceiling);
                    }

            bool isOpen = _open.TryGetValue(c, out var cell);
            for (int y = low - 1; y <= high; y++)
            {
                if (isOpen && y >= cell.floor && y < cell.ceiling) continue;
                // Anything that shows a side is wall: ledges, pit edges and the wall over a doorway.
                int block = isOpen && y == cell.floor - 1 && _lava.Contains(c) ? lavaBlock : y == low - 1 ? floorBlock : y == high ? ceilingBlock : wallBlock;
                level.SetBlock(new Vector3Int(c.x, y, c.y), block);
            }
        }

        foreach (var p in _plans)
            foreach (var r in p.ramps)
            {
                Vector2Int c = r.cell + p.rect.min;
                int dir = System.Array.IndexOf(VoxelLevel.RampDirs, new Vector3Int(r.climb.x, 0, r.climb.y));
                level.SetRamp(new Vector3Int(c.x, p.FloorAt(c), c.y), floorBlock, dir);
            }
    }

    // One look per room, going through them all before using one twice. The start is always the first.
    // It has its own random numbers so that adding a style doesn't change the layout of every seed.
    private void ChooseWallStyles(VoxelLevel level)
    {
        TileTheme theme = level.palette != null ? level.palette.Get(wallBlock)?.theme : null;
        if (theme == null || theme.wallStyles.Count == 0) return;
        var random = new System.Random(seed * 31 + 7);
        var styles = new int[_plans.Count];
        var bag = new List<int>();
        for (int i = 0; i < _plans.Count; i++)
        {
            Plan p = _plans[i];
            if (p.passage) continue;
            if (i > 0)
            {
                bool Fits(int s) => p.ceiling >= theme.wallStyles[s].minHeight;
                if (!bag.Exists(Fits))
                    for (int s = 0; s < theme.wallStyles.Count; s++) bag.Add(s);
                List<int> fitting = bag.FindAll(Fits);
                if (fitting.Count > 0) styles[i] = fitting[random.Next(fitting.Count)];
                bag.Remove(styles[i]);
            }
            level.SetWallStyle(p.rect, styles[i], WindowsFace(p, random));
        }
    }

    // Windows go on just one wall: the one with the fewest doorways, then the longest.
    private static Vector3Int WindowsFace(Plan p, System.Random random)
    {
        Vector2Int best = Sides[0];
        double bestScore = double.MinValue;
        foreach (var side in Sides)
        {
            double score = (side.x != 0 ? p.rect.height : p.rect.width) + random.NextDouble() * 0.5;
            foreach (var door in p.doors)
                if (p.rect.Contains(door - side)) score -= 100;
            if (score > bestScore) { bestScore = score; best = side; }
        }
        return new Vector3Int(-best.x, 0, -best.y); // into the room
    }

    private void AddRooms()
    {
        Transform root = NewChild(RoomsName);
        _rooms.Clear();
        for (int i = 0; i < _plans.Count; i++)
        {
            Plan p = _plans[i];
            var role = i == 0 ? Room.Role.Start : i == _exitIndex ? Room.Role.Exit
                : p.passage ? Room.Role.Passage : Room.Role.Fight;
            var go = new GameObject(p.passage || i == 0 ? $"{role} {i}" : $"{role} {i} ({p.layout})");
            go.transform.SetParent(root, false);
            go.transform.localPosition = Vector3.up * (p.floor * GetComponent<VoxelLevel>().cellSize);
            var room = go.AddComponent<Room>();
            _rooms.Add(room);
            room.role = role;
            room.areas.Add(p.rect);
            room.doors.AddRange(p.doors);
        }
    }

    private void AddContents(VoxelLevel level)
    {
        Transform root = NewChild(ContentsName);
        if (_keyRoom >= 0) PlaceDoor(keyDoor, _keyDoorCell, root, level);
        for (int i = 0; i < _plans.Count; i++)
        {
            Plan p = _plans[i];
            if (p.passage) continue;
            AddTorches(p, root, level);
            if (i == 0) { PlacePlayer(p, level); continue; }

            // Everything goes as far as it can from the doorways and from what is already there.
            var taken = new List<Vector2Int>(p.doors);
            GameObject Put(GameObject prefab, float height)
            {
                Vector2Int cell = FarthestCell(p, taken);
                taken.Add(cell);
                return PutAt(prefab, cell, height);
            }
            GameObject PutAt(GameObject prefab, Vector2Int cell, float height)
                => Spawn(prefab, World(level, cell, p.FloorAt(cell) * level.cellSize + height), Quaternion.identity, root);

            if (i == _exitIndex) Put(exit, 0f);
            if (i == _keyRoom && p.perch.Count == 0) Put(key, PivotHeight(key));

            int enemies = Mathf.Max(1, Mathf.RoundToInt(OpenCells(p) / cellsPerEnemy));
            var placed = new List<Enemy>();
            var kinds = new System.Random(seed * 17 + i);
            for (int n = 0; n < enemies; n++)
            {
                int kind = kinds.Next(moreEnemies.Count + 1);
                GameObject e = Put(kind > 0 && moreEnemies[kind - 1] != null ? moreEnemies[kind - 1] : enemy, enemyHeight);
                if (e != null) placed.Add(e.GetComponent<Enemy>());
            }
            if (_locked.Contains(i)) AddGates(i, placed, root, level);

            // Something for looking into dead ends, and a potion halfway along.
            bool deadEnd = p.links.Count == 1 && i != _exitIndex;
            if (deadEnd || i == _plans.Count / 2) Put(health, PivotHeight(health));
            if (p.perch.Count > 0) // a reward for mantling, or for jumping over lava
            {
                var spots = new List<Vector2Int>(p.perch);
                for (int n = 0; n < 2 && spots.Count > 0; n++) // the two nearest the middle
                {
                    int best = 0;
                    for (int s = 1; s < spots.Count; s++)
                        if (FromMiddle(p, spots[s]) < FromMiddle(p, spots[best])) best = s;
                    GameObject reward = n == 1 ? treasure : i == _keyRoom ? key : bigTreasure != null ? bigTreasure : treasure;
                    PutAt(reward, spots[best] + p.rect.min, PivotHeight(reward));
                    spots.RemoveAt(best);
                }
            }
            else if (deadEnd) Put(treasure, PivotHeight(treasure));
        }
    }

    private GameObject PlaceDoor(GameObject prefab, Vector2Int cell, Transform root, VoxelLevel level)
    {
        bool alongX = _open.ContainsKey(cell + Vector2Int.right) && _open.ContainsKey(cell + Vector2Int.left);
        return Spawn(prefab, World(level, cell, _open[cell].floor * level.cellSize), Quaternion.Euler(0f, alongX ? 90f : 0f, 0f), root);
    }

    // A gate in every doorway. The one you come in by stands open until you're inside.
    private void AddGates(int index, List<Enemy> enemies, Transform root, VoxelLevel level)
    {
        Plan p = _plans[index];
        int wayIn = p.links.IndexOf(NeighborNearerStart(index, StepsFromStart()));
        var gates = new List<Door>();
        for (int i = 0; i < p.doors.Count; i++)
        {
            GameObject go = PlaceDoor(fightGate, p.doors[i], root, level);
            if (go == null) return;
            var door = go.GetComponent<Door>();
            if (i == wayIn) door.SetStartsOpen(true);
#if UNITY_EDITOR
            if (!Application.isPlaying) UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(door);
#endif
            gates.Add(door);
        }
        _rooms[index].gameObject.AddComponent<LockedRoom>().Setup(gates, enemies, teleportEffect);
    }

    private static float FromMiddle(Plan p, Vector2Int cell)
        => (cell * 2 + Vector2Int.one - p.rect.size).sqrMagnitude;

    private static int OpenCells(Plan p)
    {
        int n = -p.lava.Count;
        foreach (bool s in p.solid) if (!s) n++;
        return n;
    }

    private void PlacePlayer(Plan start, VoxelLevel level)
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null) return;
        Vector2 toDoor = start.doors[0] + new Vector2(0.5f, 0.5f) - start.rect.center;
        Vector3 facing = Mathf.Abs(toDoor.x) > Mathf.Abs(toDoor.y)
            ? new Vector3(Mathf.Sign(toDoor.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(toDoor.y));
        float s = level.cellSize;
        Vector3 at = level.transform.TransformPoint(new Vector3(start.rect.center.x * s, 0.05f, start.rect.center.y * s)) - facing * s;

        // A CharacterController ignores being moved from outside while it's on.
        var body = player.GetComponent<CharacterController>();
        if (body != null) body.enabled = false;
        player.transform.SetPositionAndRotation(at, Quaternion.LookRotation(facing));
        if (body != null) body.enabled = true;
        if (!Application.isPlaying) return;
        player.GetComponent<FirstPersonController>().FaceForward();
        if (player.TryGetComponent(out PlayerStats stats)) stats.DropKeys();
    }

    // A torch on each wall, or on two walls of a small room, as near the middle as there is clear wall.
    private void AddTorches(Plan p, Transform root, VoxelLevel level)
    {
        RectInt r = p.rect;
        int first = r.width >= r.height ? 1 : 0; // the long walls
        int placed = 0, most = OpenCells(p) > 30 ? 4 : 2;
        for (int k = 0; k < 4 && placed < most; k++)
        {
            Vector2Int side = Sides[(first + (k % 2) * 2 + k / 2) % 4];
            var along = new Vector2(Mathf.Abs(side.y), Mathf.Abs(side.x));
            // If the wall is an even number of cells long, its middle is between two.
            Vector2 middle = r.center + new Vector2(side.x * r.width, side.y * r.height) * 0.5f;
            int length = side.x != 0 ? r.height : r.width;
            for (int i = 0; i < length - 2; i++)
            {
                Vector2 wall = middle + along * ((i + 1) / 2 * (i % 2 == 0 ? 1 : -1));
                if (!IsClearWall(p, wall, side, along, out int floor)) continue;

                float s = level.cellSize;
                var outward = new Vector3(side.x, 0f, side.y);
                // One each side of a window or gate, never on top of it or against just one side.
                bool IsFree(float t)
                {
                    Vector2Int cell = Vector2Int.FloorToInt(wall + (Vector2)side * 0.5f + along * t);
                    return !level.HasLowWallPiece(new Vector3Int(cell.x, floor, cell.y), new Vector3Int(-side.x, 0, -side.y));
                }
                bool pair = !IsFree(-0.25f);
                if (pair == IsFree(0.25f)) continue;
                // To the middle of the next cell, whether this spot is in the middle of one or between two.
                float apart = length % 2 == 1 ? 1f : 1.5f;
                if (pair && (!IsFree(-apart) || !IsFree(apart))) continue;
                for (int t = pair ? -1 : 0; t <= 1; t += 2)
                {
                    Vector2 spot = wall + along * (t * apart);
                    Vector3 at = level.transform.TransformPoint(new Vector3(spot.x * s, floor * s + torchHeight, spot.y * s)) - outward * 0.3f;
                    Spawn(torch, at, Quaternion.LookRotation(outward), root);
                    placed++;
                }
                break;
            }
        }
    }

    // Solid for a cell either side, over level floor, with room overhead.
    private bool IsClearWall(Plan p, Vector2 wall, Vector2Int side, Vector2 along, out int floor)
    {
        floor = 0;
        for (float t = -1f; t <= 1f; t += 0.5f)
        {
            Vector2Int outside = Vector2Int.FloorToInt(wall + (Vector2)side * 0.5f + along * t), inside = outside - side;
            if (_open.ContainsKey(outside) || !p.IsOpen(inside) || p.onRamp.Contains(inside - p.rect.min)) return false;
            if (t > -1f && p.FloorAt(inside) != floor) return false;
            floor = p.FloorAt(inside);
        }
        return p.floor + p.ceiling - floor >= 2;
    }

    private Vector2Int FarthestCell(Plan p, List<Vector2Int> from)
    {
        Vector2Int best = p.rect.min;
        float bestScore = -1f;
        foreach (var c in p.rect.allPositionsWithin)
        {
            if (!p.CanHoldThings(c) || from.Contains(c)) continue;
            float score = 1000f;
            foreach (var f in from) score = Mathf.Min(score, (c - f).sqrMagnitude);
            score += (float)_random.NextDouble(); // so ties don't always go to the same corner
            if (score > bestScore) { bestScore = score; best = c; }
        }
        return best;
    }

    private static Vector3 World(VoxelLevel level, Vector2Int cell, float height)
        => level.transform.TransformPoint(new Vector3((cell.x + 0.5f) * level.cellSize, height, (cell.y + 0.5f) * level.cellSize));

    private static float PivotHeight(GameObject prefab) => prefab != null ? prefab.transform.position.y : 0f;

    private Transform NewChild(string childName)
    {
        var go = new GameObject(childName);
        go.transform.SetParent(transform, false);
        return go.transform;
    }

    private static GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent)
    {
        if (prefab == null) return null;
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            var linked = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(prefab, parent);
            linked.transform.SetPositionAndRotation(position, rotation);
            return linked;
        }
#endif
        return Instantiate(prefab, position, rotation, parent);
    }
}
