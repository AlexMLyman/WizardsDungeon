using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Maps characters used in a level text map to materials (walls / floors / ceilings)
/// and prefabs (entities: player start, enemies, props).
/// Create one via: Assets > Create > Retro Shooter > Tile Palette
/// </summary>
[CreateAssetMenu(fileName = "TilePalette", menuName = "Retro Shooter/Tile Palette")]
public class TilePalette : ScriptableObject
{
    // World-space wall faces. North = +Z (the face bordering the cell ABOVE this one in the
    // text map), South = -Z (below), East = +X (right), West = -X (left).
    public enum Facing { North, East, South, West }

    [Serializable]
    public class WallTile
    {
        [Tooltip("Single character used in the [WALLS] section.")]
        public string symbol = "#";

        [Tooltip("Material used for any face without a specific override below.")]
        public Material material;

        [Header("Optional per-face overrides (leave empty to use Material)")]
        [Tooltip("+Z face: the side pointing toward the cell ABOVE this block in the text.")]
        public Material north;
        [Tooltip("+X face: the side pointing RIGHT.")]
        public Material east;
        [Tooltip("-Z face: the side pointing toward the cell BELOW this block in the text.")]
        public Material south;
        [Tooltip("-X face: the side pointing LEFT.")]
        public Material west;

        public Material Face(Facing f)
        {
            Material m = f switch
            {
                Facing.North => north,
                Facing.East  => east,
                Facing.South => south,
                Facing.West  => west,
                _            => null
            };
            return m != null ? m : material;
        }
    }

    [Serializable]
    public class SurfaceTile
    {
        [Tooltip("Single character used in the [FLOOR] and [CEILING] sections.")]
        public string symbol = "1";
        public Material material;
    }

    [Serializable]
    public class EntityTile
    {
        [Tooltip("Single character used in the [ENTITIES] section.")]
        public string symbol = "P";
        public GameObject prefab;
        [Tooltip("Height (metres) of the prefab pivot above the floor.")]
        public float yOffset = 0f;
    }

    [Header("Solid wall tiles  ([WALLS] section)")]
    public List<WallTile> wallTiles = new List<WallTile>();

    [Header("Floor / ceiling tiles  ([FLOOR] and [CEILING] sections)")]
    public List<SurfaceTile> surfaceTiles = new List<SurfaceTile>();

    [Header("Entities: player start, enemies, props  ([ENTITIES] section)")]
    public List<EntityTile> entities = new List<EntityTile>();

    [Header("Defaults for open cells when a FLOOR/CEILING cell is '.' (blank)")]
    public Material defaultFloor;
    public Material defaultCeiling;

    // '.' and ' ' always mean "open / nothing here".
    public static bool IsOpen(char c) => c == '.' || c == ' ';

    public bool IsWallSymbol(char c)
    {
        if (IsOpen(c)) return false;
        foreach (var w in wallTiles)
            if (!string.IsNullOrEmpty(w.symbol) && w.symbol[0] == c) return true;
        return false;
    }

    public WallTile GetWallTile(char c)
    {
        foreach (var w in wallTiles)
            if (!string.IsNullOrEmpty(w.symbol) && w.symbol[0] == c) return w;
        return null;
    }

    public Material GetSurfaceMaterial(char c)
    {
        if (IsOpen(c)) return null;
        foreach (var s in surfaceTiles)
            if (!string.IsNullOrEmpty(s.symbol) && s.symbol[0] == c) return s.material;
        return null;
    }

    public EntityTile GetEntity(char c)
    {
        if (IsOpen(c)) return null;
        foreach (var e in entities)
            if (!string.IsNullOrEmpty(e.symbol) && e.symbol[0] == c) return e;
        return null;
    }
}
