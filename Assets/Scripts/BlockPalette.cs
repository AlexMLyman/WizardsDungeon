using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Block types for the voxel editor. Each block textures its top, bottom, and four sides
/// independently. Empty slots fall back: bottom -> side -> top, side overrides -> side.
///
/// faceMaterials is a separate flat list of "detail" materials you can stamp onto individual
/// block faces with the Face paint mode (posters, switches, cracks, etc.). Drag any material in,
/// including the tile materials you already use for blocks.
/// Create via: Assets > Create > Retro Shooter > Block Palette
/// </summary>
[CreateAssetMenu(fileName = "BlockPalette", menuName = "Retro Shooter/Block Palette")]
public class BlockPalette : ScriptableObject
{
    public enum Facing { North, East, South, West } // +Z, +X, -Z, -X

    [Serializable]
    public class BlockType
    {
        public string name = "Block";
        [Tooltip("Optional single char, used when importing from a text map.")]
        public string symbol = "#";

        public Material top;
        [Tooltip("Default material for all four vertical sides.")]
        public Material side;
        [Tooltip("Falls back to Side, then Top, if empty.")]
        public Material bottom;

        [Tooltip("Optional. Adds automatic floor edges, floor patches and patterned walls.")]
        public TileTheme theme;

        [Tooltip("Optional. Makes this block lava: its top is sunk below the floor, and it burns whatever lands in it.")]
        public LavaSettings lava;

        [Tooltip("Makes this block's top slippery ice (Alex, 2026-12-29): level with the floor, but the player keeps sliding on it. How slippery is FirstPersonController's Ice Grip.")]
        public bool ice;

        [Header("Optional per-side overrides")]
        public Material north, east, south, west;

        public Material Top => top != null ? top : side;
        public Material Bottom => bottom != null ? bottom : (side != null ? side : top);
        public Material Side(Facing f)
        {
            Material m = f switch
            {
                Facing.North => north,
                Facing.East  => east,
                Facing.South => south,
                Facing.West  => west,
                _            => null
            };
            return m != null ? m : side;
        }
    }

    public List<BlockType> blocks = new List<BlockType>();

    [Header("Detail materials for the Face paint mode")]
    public List<Material> faceMaterials = new List<Material>();

    public int Count => blocks.Count;
    public BlockType Get(int i) => (i >= 0 && i < blocks.Count) ? blocks[i] : null;

    public int FaceCount => faceMaterials.Count;
    public Material FaceMaterial(int i) => (i >= 0 && i < faceMaterials.Count) ? faceMaterials[i] : null;

    public int IndexOfSymbol(char c)
    {
        for (int i = 0; i < blocks.Count; i++)
            if (!string.IsNullOrEmpty(blocks[i].symbol) && blocks[i].symbol[0] == c) return i;
        return -1;
    }

    public string[] Names()
    {
        var n = new string[blocks.Count];
        for (int i = 0; i < blocks.Count; i++)
            n[i] = string.IsNullOrEmpty(blocks[i].name) ? ("Block " + i) : $"{i}: {blocks[i].name}";
        return n;
    }

    public string[] FaceNames()
    {
        var n = new string[faceMaterials.Count];
        for (int i = 0; i < faceMaterials.Count; i++)
            n[i] = faceMaterials[i] != null ? $"{i}: {faceMaterials[i].name}" : $"{i}: (none)";
        return n;
    }
}