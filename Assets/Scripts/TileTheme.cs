using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The art and rules for a room's automatic tiles. Assign one to a block type in the BlockPalette.
/// VoxelLevel applies it whenever it rebuilds, so nothing is stored per face and a hand-painted
/// face always wins.
///
///   Floor edges : always drawn along walls and drops. Thickness changes gradually along a wall.
///   Floor patches : four corner pieces meeting at one point, or one whole tile. Never touching.
///   Walls : one repeating brick tile, with evenly spaced pillars and centred windows. Which kind of
///           window, and what else the walls have, comes from the room's WallStyle.
///
/// Directions name the side of the floor tile that the wall or drop is on.
/// Create via: Assets > Create > Retro Shooter > Tile Theme
/// </summary>
[CreateAssetMenu(fileName = "TileTheme", menuName = "Retro Shooter/Tile Theme")]
public class TileTheme : ScriptableObject
{
    public const int N = 1, E = 2, S = 4, W = 8;

    [Serializable]
    public class Sides
    {
        public Material north, east, south, west;

        public Material Get(int side) => side switch { N => north, E => east, S => south, W => west, _ => null };
    }

    [Serializable]
    public class Corners
    {
        public Material northEast, northWest, southEast, southWest;

        public Material Get(int mask) => mask switch
        {
            N | E => northEast, N | W => northWest, S | E => southEast, S | W => southWest, _ => null
        };
    }

    [Serializable]
    public struct WeightedMaterial
    {
        public Material material;
        [Min(0f)] public float weight;
    }

    /// <summary>
    /// Pieces that can sit in a wall, by their first row in the wall sheet. The small ones are one block
    /// high and take two rows; the rest are two blocks high and take four. The Mid ones are the small ones
    /// again, centred on the line between two blocks.
    /// </summary>
    public enum WallPiece
    {
        None = 0, SmallBarred = 2, SmallSlot = 10, SmallArched = 12, SmallArchedSlot = 14, SmallCross = 16, SmallRound = 18,
        SmallVent = 20, SmallGrate = 22, SmallHole = 24, Gate = 26, Drain = 28,
        Chapel = 30, Barred = 34, Arched = 38, ArrowSlit = 42, Round = 46, Vent = 50, Grate = 54,
        MidBarred = 58, MidSlot = 62, MidArched = 66, MidArchedSlot = 70, MidCross = 74, MidRound = 78,
        MidVent = 82, MidGrate = 86, MidHole = 90
    }

    /// <summary>One room's look. Everything in a room matches, and the next room is different.</summary>
    [Serializable]
    public class WallStyle
    {
        public string name;
        [Tooltip("In the middle of each bay, on one wall of the room.")]
        public WallPiece window;
        [Tooltip("Up by the ceiling, like a church. Otherwise windows are in the bottom two blocks, about eye level.")]
        public bool highWindows;
        [Tooltip("Standing on the floor in the middle of each bay, on the wall opposite the windows.")]
        public WallPiece atFloor;
        [Tooltip("Only used for rooms at least this many blocks high.")]
        [Min(1)] public int minHeight = 1;
    }

    [Header("Floor edges")]
    public Sides thinEdges = new Sides();
    public Sides mediumEdges = new Sides();
    public Sides thickEdges = new Sides();
    public Corners edgeCorners = new Corners();
    [Tooltip("How much of the edge is thin. Thin and thick stretches never touch.")]
    [Range(0f, 0.35f)] public float thinAmount = 0.25f;
    [Tooltip("How much of the edge is thick.")]
    [Range(0f, 0.35f)] public float thickAmount = 0.25f;

    [Header("Floor edges on opposite sides (one-cell-wide passages)")]
    public Material corridorNorthSouth;
    public Material corridorEastWest;
    [Tooltip("Dead ends, named for the side that is open.")]
    public Material openNorth, openEast, openSouth, openWest;
    public Material allSides;

    [Header("Ramps")]
    [Tooltip("Walking surface. Four tiles side by side: no rail, left rail, right rail, both rails.")]
    public Material ramp;
    [Tooltip("Exposed sides. Four tiles wide: low and high half rising left to right, then the same with " +
             "each tile's bricks flipped (used where the ramp climbs to the viewer's left). Two high, so the " +
             "bricks match at any height. Bricks are the Wall Sheet's own two brick tiles.")]
    public Material rampSide;

    [Header("Floor patches")]
    [Range(0f, 1f)] public float patchDensity = 0.2f;
    [Tooltip("A patch covers the corners of four floor tiles that meet at a point. Each of the four " +
             "picks its own set, so patches come out irregular. Pieces are named for the corner of " +
             "their own tile that they sit in.")]
    public List<Corners> cornerPatches = new List<Corners>();
    [Range(0f, 1f)] public float centerPatchDensity = 0.08f;
    public List<WeightedMaterial> centerPatches = new List<WeightedMaterial>();

    [Header("Walls")]
    [Tooltip("One column of 128 tiles, 16 px each. The brick courses swap every block going up, so each " +
             "piece has two versions. From the bottom: bricks, small barred window, pillar base, pillar shaft, " +
             "pillar top, then the rest in the order of WallPiece (two-block pieces are four rows: bottom, then top). " +
             "The top tile must stay black: wall outlines use it.")]
    public Material wallSheet;
    public bool pillars = true;
    public bool windows = true;
    [Tooltip("LevelGenerator gives each room one of these. Walls outside any room get only bricks and pillars.")]
    public List<WallStyle> wallStyles = new List<WallStyle>();
    [Tooltip("Materials to paint on single walls in Face mode, such as windows. Each texture is two " +
             "tiles high, so the bricks match at any height (see Wall Sheet). " +
             "Also add them to the BlockPalette's Face Materials.")]
    public List<Material> wallPaint = new List<Material>();

    [Header("Ceiling")]
    [Tooltip("One repeating tile for the underside of blocks. Lower its Shade to make it recede.")]
    public Material ceiling;

    public const int SheetRows = 128; // levels built with another number are rebuilt, see VoxelLevel.SurfaceIsOutdated
    public const int BrickCycle = 2; // blocks before the brick courses repeat going up
    private const int PillarBaseRow = 4, PillarShaftRow = 6, PillarTopRow = 8;

    /// <summary>Which of the two versions of a brick tile fits a block's y.</summary>
    public static int BrickVersion(int layer) => (layer % BrickCycle + BrickCycle) % BrickCycle;

    /// <summary>Floor tile with at least one edge. line and along locate it on its wall.</summary>
    public Material FloorEdge(int mask, int side, int line, int along, int seed)
    {
        switch (mask)
        {
            case E | W: return corridorNorthSouth;
            case N | S: return corridorEastWest;
            case E | S | W: return openNorth;
            case N | S | W: return openEast;
            case N | E | W: return openSouth;
            case N | E | S: return openWest;
            case N | E | S | W: return allSides;
            case N: case E: case S: case W: break;
            default: return edgeCorners.Get(mask);
        }

        // Smooth noise: a step along the wall changes it by at most 1/3 and the gap between the
        // thin and thick ranges is never smaller than 0.3, so thickness ramps instead of jumping.
        const int period = 3;
        int k = Mathf.FloorToInt(along / (float)period);
        float a = Roll(new Vector3Int(k, side, line), seed, 1);
        float b = Roll(new Vector3Int(k + 1, side, line), seed, 1);
        float n = Mathf.Lerp(a, b, (along - k * period) / (float)period);
        if (n < thinAmount) return thinEdges.Get(side);
        if (n > 1f - thickAmount) return thickEdges.Get(side);
        return mediumEdges.Get(side);
    }

    public Material CenterPatch(float roll)
    {
        float total = 0f;
        foreach (var w in centerPatches) if (w.material != null) total += w.weight;
        roll *= total;
        Material last = null;
        foreach (var w in centerPatches)
        {
            if (w.material == null || w.weight <= 0f) continue;
            last = w.material;
            if ((roll -= w.weight) < 0f) break;
        }
        return last;
    }

    public enum WallFeature { Bricks, Pillar, Centre }

    /// <summary>
    /// What goes at position i of a straight wall. Openings (doorways, outside corners) get a
    /// pillar; long walls get evenly spaced pillars; the gaps between them have a centre, or two
    /// matching ones if they're an even number of cells wide, for a window or a gate.
    /// </summary>
    public WallFeature Feature(int i, int length, bool openStart, bool openEnd)
    {
        if (length < 3) return WallFeature.Bricks;
        int first = 0, last = length - 1;
        if (pillars)
        {
            if (openStart) { if (i == 0) return WallFeature.Pillar; first++; }
            if (openEnd) { if (i == last) return WallFeature.Pillar; last--; }
        }

        int n = last - first + 1;
        i -= first;
        if (pillars && n >= 7)
        {
            foreach (int step in PillarSteps)
            {
                // Pillars every `step` cells with equal margins at both ends.
                for (int count = n / step; count >= 1; count--)
                {
                    int rest = n - ((count - 1) * step + 1);
                    int margin = rest / 2;
                    if (rest % 2 != 0 || margin < 2 || margin > step) continue;
                    if (!HasCentre(margin) && (count == 1 || !HasCentre(step - 1))) continue; // nothing but pillars

                    int fromFirst = i - margin;
                    if (fromFirst < 0) return Centre(i, margin);
                    if (fromFirst > (count - 1) * step) return Centre(n - 1 - i, margin);
                    int inBay = fromFirst % step;
                    return inBay == 0 ? WallFeature.Pillar : Centre(inBay - 1, step - 1);
                }
            }
        }
        return Centre(i, n);
    }

    private static readonly int[] PillarSteps = { 4, 3, 5, 6 };

    private static bool HasCentre(int width) => width >= 3;

    private WallFeature Centre(int i, int width)
    {
        if (!windows || !HasCentre(width)) return WallFeature.Bricks;
        int at = width % 2 == 1 ? width / 2 : Mathf.RoundToInt((width - 2) / 3f);
        return i == at || i == width - 1 - at ? WallFeature.Centre : WallFeature.Bricks;
    }

    /// <summary>Which tile of the wall sheet to use, counted from the bottom of the sheet.</summary>
    /// <param name="layer">The block's y, which keeps the brick courses running evenly up the wall.</param>
    /// <param name="piece">What sits in the middle of a bay, starting at row pieceRow.</param>
    public int WallTile(WallFeature feature, WallPiece piece, int pieceRow, int layer, int row, int height)
    {
        int bricks = BrickVersion(layer);
        if (feature == WallFeature.Pillar)
            return PillarRow(row, height) + bricks;
        int part = row - pieceRow;
        bool isHere = feature == WallFeature.Centre && piece != WallPiece.None && part >= 0 && part < BlocksHigh(piece);
        return isHere ? (int)piece + part * BrickCycle + bricks : bricks;
    }

    /// <summary>Sheet row for one block of a pillar, before the brick version is added.</summary>
    public static int PillarRow(int row, int height) => row == 0 ? PillarBaseRow : row == height - 1 ? PillarTopRow : PillarShaftRow;
    public static bool IsPillarRow(int sheetRow) => sheetRow >= PillarBaseRow && sheetRow < PillarTopRow + BrickCycle;

    /// <summary>True if this sheet row is half of a two-block piece. partRow is 0 for its bottom half, 1 for its top.</summary>
    public static bool IsTwoBlockRow(int sheetRow, out int partRow)
    {
        partRow = (sheetRow - (int)WallPiece.Chapel) % (2 * BrickCycle) / BrickCycle;
        return sheetRow >= (int)WallPiece.Chapel;
    }

    public static int BlocksHigh(WallPiece piece) => piece >= WallPiece.Chapel ? 2 : 1;

    /// <summary>The same small piece centred on the line between two blocks. None if there isn't one.</summary>
    public static WallPiece BetweenBlocks(WallPiece piece) => piece switch
    {
        WallPiece.SmallBarred => WallPiece.MidBarred,
        WallPiece.SmallSlot => WallPiece.MidSlot,
        WallPiece.SmallArched => WallPiece.MidArched,
        WallPiece.SmallArchedSlot => WallPiece.MidArchedSlot,
        WallPiece.SmallCross => WallPiece.MidCross,
        WallPiece.SmallRound => WallPiece.MidRound,
        WallPiece.SmallVent => WallPiece.MidVent,
        WallPiece.SmallGrate => WallPiece.MidGrate,
        WallPiece.SmallHole => WallPiece.MidHole,
        _ => WallPiece.None
    };

    /// <summary>Repeatable 0..1 value, so the same seed always gives the same look.</summary>
    public static float Roll(Vector3Int c, int seed, int salt)
    {
        unchecked
        {
            uint h = (uint)seed * 374761393u + (uint)salt * 668265263u;
            h = (h ^ (uint)c.x) * 2654435761u; h ^= h >> 15;
            h = (h ^ (uint)c.y) * 2246822519u; h ^= h >> 13;
            h = (h ^ (uint)c.z) * 3266489917u; h ^= h >> 16;
            h *= 2654435761u; h ^= h >> 15;
            return (h & 0xFFFFFF) / 16777216f;
        }
    }
}
