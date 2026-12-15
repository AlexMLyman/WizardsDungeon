using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One room of a VoxelLevel: which floor cells it covers, what it is for, and where its doorways are.
/// This is what level layout and enemies have in common. LevelGenerator adds these, and they can be
/// added by hand under any VoxelLevel that has a LevelNav.
/// </summary>
public class Room : MonoBehaviour
{
    public enum Role { Fight, Start, Exit, Passage }

    public Role role;
    [Tooltip("Floor rectangles in cells (x, z). A big room can be made of several.")]
    public List<RectInt> areas = new List<RectInt>();
    [Tooltip("Cells where a doorway passes through this room's walls.")]
    public List<Vector2Int> doors = new List<Vector2Int>();

    public bool Contains(Vector3Int cell)
    {
        foreach (var a in areas)
            if (a.Contains(new Vector2Int(cell.x, cell.z))) return true;
        return false;
    }

    private void OnDrawGizmosSelected()
    {
        var level = GetComponentInParent<VoxelLevel>();
        if (level == null) return;
        float s = level.cellSize;
        Gizmos.matrix = level.transform.localToWorldMatrix;
        Gizmos.color = role == Role.Start ? Color.green : role == Role.Exit ? Color.red : Color.cyan;
        foreach (var a in areas)
            Gizmos.DrawWireCube(new Vector3(a.center.x * s, 0.1f, a.center.y * s), new Vector3(a.width * s, 0.1f, a.height * s));
        foreach (var d in doors)
            Gizmos.DrawWireCube(new Vector3((d.x + 0.5f) * s, 0.1f, (d.y + 0.5f) * s), new Vector3(s, 0.1f, s));
    }
}
