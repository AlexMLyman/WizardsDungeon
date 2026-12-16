using System.Collections.Generic;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEngine;

/// <summary>
/// Scene-view painting for a VoxelLevel. Activate from the tools overlay (top-left of the Scene
/// view) while a VoxelLevel is selected, or via "Start Painting" on the component.
///
/// MODES (F cycles Block / Face / Ramp / Wall; X toggles the erase/clear action within a mode; Shift = opposite)
///   BLOCK : place or erase whole blocks.
///   FACE  : stamp the current detail material onto a single face, or erase to revert that face
///           to the block type's default.
///   WALL  : put a window, gate or pillar on a wall, picked from the pictures in the panel. Erasing
///           leaves plain brick, including where the rules had put something. Small pieces go in the middle
///           of a block or on the line between two, whichever is nearer. Also under Tools > Paint Walls.
///
/// CONTROLS
///   Left click / drag ...... act (block: place/erase, plane-locked; face: paint/clear per face)
///   F ...................... toggle Block / Face mode
///   X ...................... toggle the erase/clear action
///   Shift (held) ........... temporarily use the opposite action
///   Ctrl/Cmd + click ....... (block mode) eyedropper the clicked block type
///   [  /  ] ................ lower / raise the build layer (Y)
///   ,  /  . ................ previous / next block (block mode) or face material (face mode)
///                            or wall piece (wall mode)
/// </summary>
[EditorTool("Voxel Paint", typeof(VoxelLevel))]
public class VoxelPaintTool : EditorTool
{
    private enum Mode { Block, Face, Ramp, Wall }
    private const int ModeCount = 4;

    private static Mode _mode = Mode.Block; // static so that Tools > Paint Walls can set it
    private bool _erase;   // sticky erase/clear action
    private int _rampDir;  // ramp climb direction 0..3

    // Stroke state.
    private bool _painting;
    private bool _strokeErase;
    private int _strokeAxis, _strokePlane, _undoGroup;
    private readonly HashSet<Vector3Int> _stroke = new HashSet<Vector3Int>();
    private readonly HashSet<(Vector3Int, int)> _faceStroke = new HashSet<(Vector3Int, int)>();

    public override GUIContent toolbarIcon => new GUIContent("Voxel", "Paint voxel blocks");

    public override void OnToolGUI(EditorWindow window)
    {
        if (!(window is SceneView)) return;
        var level = target as VoxelLevel;
        if (level == null) return;
        if (level.palette == null || level.palette.Count == 0)
        {
            Handles.BeginGUI();
            GUI.Label(new Rect(8, 8, 320, 20), "Assign a Block Palette with at least one block.");
            Handles.EndGUI();
            return;
        }

        Event e = Event.current;
        HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));
        HandleKeys(level, e);

        bool sampleMode = _mode == Mode.Block && (e.control || e.command);
        bool eraseIntent = _painting ? _strokeErase : (_erase ^ e.shift);

        DrawHud(level, eraseIntent, sampleMode);

        if (_mode == Mode.Block)      BlockModeGUI(level, e, eraseIntent, sampleMode);
        else if (_mode == Mode.Face)  FaceModeGUI(level, e, eraseIntent);
        else if (_mode == Mode.Wall)  WallModeGUI(level, e, eraseIntent);
        else                          RampModeGUI(level, e, eraseIntent);

        if (e.type == EventType.MouseMove || e.type == EventType.MouseDrag)
            SceneView.RepaintAll();
    }

    // ==================================================================
    //  BLOCK MODE
    // ==================================================================
    private void BlockModeGUI(VoxelLevel level, Event e, bool eraseMode, bool sampleMode)
    {
        bool haveCursor;
        Vector3Int cursor;
        if (_painting)
            haveCursor = RayToPlaneCell(level, e.mousePosition, _strokeAxis, _strokePlane, out cursor);
        else
        {
            haveCursor = TryGetTarget(level, e.mousePosition, out var place, out var erase, out _, out _);
            cursor = eraseMode ? erase : place;
        }

        if (haveCursor)
        {
            Handles.zTest = UnityEngine.Rendering.CompareFunction.LessEqual;
            Handles.color = eraseMode ? new Color(1f, 0.35f, 0.25f, 1f)
                          : sampleMode ? new Color(0.4f, 0.7f, 1f, 1f)
                                       : new Color(0.4f, 1f, 0.5f, 1f);
            DrawCellWire(level, cursor);
            DrawLayerGrid(level, cursor);
        }

        if (e.alt || e.button != 0) return;

        if (e.type == EventType.MouseDown)
        {
            if (sampleMode)
            {
                if (TryGetTarget(level, e.mousePosition, out _, out var erase, out bool overVox, out _) && overVox)
                {
                    int b = level.GetBlock(erase);
                    if (b >= 0) { level.currentBlock = b; EditorUtility.SetDirty(level); }
                }
                e.Use();
            }
            else if (TryGetTarget(level, e.mousePosition, out var place, out var erase, out _, out var normal)
                     && normal != Vector3Int.zero)
            {
                _painting = true;
                _strokeErase = eraseMode;
                _stroke.Clear();
                _strokeAxis = AxisOf(normal);
                Vector3Int startCell = _strokeErase ? erase : place;
                _strokePlane = startCell[_strokeAxis];
                _undoGroup = Undo.GetCurrentGroup();
                ApplyBlock(level, startCell, _strokeErase);
                e.Use();
            }
        }
        else if (e.type == EventType.MouseDrag && _painting)
        {
            if (RayToPlaneCell(level, e.mousePosition, _strokeAxis, _strokePlane, out var cell))
                ApplyBlock(level, cell, _strokeErase);
            e.Use();
        }
        else if (e.type == EventType.MouseUp && _painting)
        {
            _painting = false;
            Undo.CollapseUndoOperations(_undoGroup);
            e.Use();
        }
    }

    private void ApplyBlock(VoxelLevel level, Vector3Int cell, bool erase)
    {
        if (_stroke.Contains(cell)) return;
        _stroke.Add(cell);

        Undo.RegisterCompleteObjectUndo(level, erase ? "Erase Block" : "Place Block");
        bool changed = erase ? level.RemoveBlock(cell) : level.SetBlock(cell, level.currentBlock);
        if (changed) AfterEdit(level);
    }

    // ==================================================================
    //  FACE MODE
    // ==================================================================
    private void FaceModeGUI(VoxelLevel level, Event e, bool clearMode)
    {
        bool haveFace = FaceTarget(level, e.mousePosition, out Vector3Int cell, out Vector3Int normal, out int face);

        if (haveFace)
        {
            Handles.zTest = UnityEngine.Rendering.CompareFunction.LessEqual;
            bool canPaint = clearMode || level.CurrentFaceMaterial() != null;
            Color c = clearMode ? new Color(1f, 0.35f, 0.25f, 1f)
                    : canPaint  ? new Color(0.4f, 1f, 0.5f, 1f)
                                : new Color(1f, 0.8f, 0.2f, 1f); // amber: no material selected
            DrawFaceHighlight(level, cell, normal, c);
        }

        if (e.alt || e.button != 0) return;

        if (e.type == EventType.MouseDown && haveFace)
        {
            _painting = true;
            _strokeErase = clearMode;
            _faceStroke.Clear();
            _undoGroup = Undo.GetCurrentGroup();
            ApplyFace(level, cell, face, _strokeErase);
            e.Use();
        }
        else if (e.type == EventType.MouseDrag && _painting)
        {
            if (haveFace) ApplyFace(level, cell, face, _strokeErase);
            e.Use();
        }
        else if (e.type == EventType.MouseUp && _painting)
        {
            _painting = false;
            Undo.CollapseUndoOperations(_undoGroup);
            e.Use();
        }
    }

    private void ApplyFace(VoxelLevel level, Vector3Int cell, int face, bool clear)
    {
        var key = (cell, face);
        if (_faceStroke.Contains(key)) return;
        _faceStroke.Add(key);

        Undo.RegisterCompleteObjectUndo(level, clear ? "Clear Face" : "Paint Face");
        bool changed = clear
            ? level.ClearFaceOverride(cell, face)
            : level.SetFaceOverride(cell, face, level.CurrentFaceMaterial());
        if (changed) AfterEdit(level);
    }

    // ==================================================================
    //  WALL MODE
    // ==================================================================
    private enum WallTool { Piece, Pillar, Reset }

    private static readonly (string name, WallTool tool, TileTheme.WallPiece piece)[] WallChoices =
    {
        ("Barred window", WallTool.Piece, TileTheme.WallPiece.Barred),
        ("Arched window", WallTool.Piece, TileTheme.WallPiece.Arched),
        ("Arrow slit", WallTool.Piece, TileTheme.WallPiece.ArrowSlit),
        ("Grate", WallTool.Piece, TileTheme.WallPiece.Grate),
        ("Vent", WallTool.Piece, TileTheme.WallPiece.Vent),
        ("Chapel window", WallTool.Piece, TileTheme.WallPiece.Chapel),
        ("Round window", WallTool.Piece, TileTheme.WallPiece.Round),
        ("Gate", WallTool.Piece, TileTheme.WallPiece.Gate),
        ("Drain", WallTool.Piece, TileTheme.WallPiece.Drain),
        ("Pillar, the full height of the wall", WallTool.Pillar, TileTheme.WallPiece.None),
        ("Small barred window", WallTool.Piece, TileTheme.WallPiece.SmallBarred),
        ("Small slot", WallTool.Piece, TileTheme.WallPiece.SmallSlot),
        ("Small arched window", WallTool.Piece, TileTheme.WallPiece.SmallArched),
        ("Small arched slot", WallTool.Piece, TileTheme.WallPiece.SmallArchedSlot),
        ("Small cross window", WallTool.Piece, TileTheme.WallPiece.SmallCross),
        ("Small round window", WallTool.Piece, TileTheme.WallPiece.SmallRound),
        ("Small vent", WallTool.Piece, TileTheme.WallPiece.SmallVent),
        ("Small grate", WallTool.Piece, TileTheme.WallPiece.SmallGrate),
        ("Hole", WallTool.Piece, TileTheme.WallPiece.SmallHole),
        ("Plain brick", WallTool.Piece, TileTheme.WallPiece.None),
        ("Undo painting: back to what the rules put there", WallTool.Reset, TileTheme.WallPiece.None),
    };
    private const int WallChoicesPerRow = 10;
    private const float ThumbWidth = 32f, ThumbHeight = 64f, ThumbGap = 6f;

    private static int _wallChoice;
    private float _strokeHeight; // keeps a dragged row of small pieces level

    [MenuItem("Tools/Paint Walls")]
    private static void PaintWalls()
    {
        var level = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInParent<VoxelLevel>() : null;
        if (level == null) level = Object.FindFirstObjectByType<VoxelLevel>();
        if (level == null)
        {
            EditorUtility.DisplayDialog("Paint Walls", "This scene has no Voxel Level to paint on.", "OK");
            return;
        }
        Selection.activeGameObject = level.gameObject;
        _mode = Mode.Wall;
        // The tool only becomes available once the selection has changed.
        EditorApplication.delayCall += () => { ToolManager.SetActiveTool<VoxelPaintTool>(); SceneView.RepaintAll(); };
    }

    private void WallModeGUI(VoxelLevel level, Event e, bool erase)
    {
        var choice = WallChoices[_wallChoice];
        bool overPanel = HudRect.Contains(e.mousePosition);
        Vector3Int cell = default, normal = default;
        int face = -1;
        bool haveWall = !overPanel && FaceTarget(level, e.mousePosition, out cell, out normal, out face) && level.CanPaintWall(cell, face);

        TileTheme.WallPiece piece = choice.piece;
        float height = 0f;
        if (haveWall && !erase && TileTheme.BetweenBlocks(piece) != TileTheme.WallPiece.None)
        {
            height = _painting ? _strokeHeight : HeightOnWall(level, e.mousePosition, cell, normal);
            cell.y = Mathf.FloorToInt(height);
            haveWall = level.CanPaintWall(cell, face);
            if (haveWall) level.SnapWallPiece(ref cell, face, ref piece, height);
        }

        if (haveWall)
        {
            bool removes = erase || choice.tool == WallTool.Reset || (choice.tool == WallTool.Piece && choice.piece == TileTheme.WallPiece.None);
            List<Vector3Int> cells = removes ? level.WallPieceOn(cell, face)
                : choice.tool == WallTool.Pillar ? level.WallColumn(cell, face)
                : level.WallPieceCells(cell, face, TileTheme.BlocksHigh(piece));
            Handles.zTest = UnityEngine.Rendering.CompareFunction.LessEqual;
            bool between = !removes && piece != choice.piece; // outline one block, across the line
            if (between) cells.RemoveAt(1);
            foreach (var c in cells)
                DrawFaceHighlight(level, c + (between ? Vector3.up * 0.5f : Vector3.zero), normal, removes ? new Color(1f, 0.35f, 0.25f, 1f) : new Color(0.4f, 1f, 0.5f, 1f));
        }

        if (e.alt || e.button != 0) return;

        if (e.type == EventType.MouseDown && haveWall)
        {
            _painting = true;
            _strokeErase = erase;
            _strokeHeight = height;
            _faceStroke.Clear();
            _undoGroup = Undo.GetCurrentGroup();
            ApplyWall(level, cell, face, piece, erase);
            e.Use();
        }
        else if (e.type == EventType.MouseDrag && _painting)
        {
            if (haveWall) ApplyWall(level, cell, face, piece, _strokeErase);
            e.Use();
        }
        else if (e.type == EventType.MouseUp && _painting)
        {
            _painting = false;
            Undo.CollapseUndoOperations(_undoGroup);
            e.Use();
        }
        else if (e.type == EventType.MouseDown && overPanel) e.Use();
    }

    private void ApplyWall(VoxelLevel level, Vector3Int cell, int face, TileTheme.WallPiece piece, bool erase)
    {
        // Once per column of wall in a stroke, so a small drag doesn't climb or redo the same piece.
        if (!_faceStroke.Add((new Vector3Int(cell.x, 0, cell.z), face))) return;

        Undo.RegisterCompleteObjectUndo(level, "Paint Wall");
        var choice = WallChoices[_wallChoice];
        bool changed = erase ? level.PaintWall(cell, face, TileTheme.WallPiece.None)
            : choice.tool == WallTool.Reset ? level.ResetWall(cell, face)
            : choice.tool == WallTool.Pillar ? level.PaintPillar(cell, face)
            : level.PaintWall(cell, face, piece);
        if (!changed) return;
        level.RebuildSurface(); // no blocks changed, so the colliders can stay
        EditorUtility.SetDirty(level);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(level.gameObject.scene);
    }

    private static Material WallSheet(VoxelLevel level)
    {
        for (int i = 0; i < level.palette.Count; i++)
        {
            TileTheme theme = level.palette.Get(i)?.theme;
            if (theme != null && theme.wallSheet != null) return theme.wallSheet;
        }
        return null;
    }

    // Two blocks of wall with the piece on it, cut from the wall sheet.
    private static void DrawWallChoices(VoxelLevel level)
    {
        Material sheet = WallSheet(level);
        if (sheet == null) { GUILayout.Label("No block in the palette has a theme with a wall sheet."); return; }
        for (int start = 0; start < WallChoices.Length; start += WallChoicesPerRow)
        {
            Rect line = GUILayoutUtility.GetRect(WallChoicesPerRow * (ThumbWidth + ThumbGap), ThumbHeight + ThumbGap);
            for (int i = start; i < Mathf.Min(start + WallChoicesPerRow, WallChoices.Length); i++)
            {
                var choice = WallChoices[i];
                var r = new Rect(line.x + (i - start) * (ThumbWidth + ThumbGap) + 3f, line.y + 3f, ThumbWidth, ThumbHeight);
                if (i == _wallChoice) EditorGUI.DrawRect(new Rect(r.x - 3f, r.y - 3f, r.width + 6f, r.height + 6f), new Color(0.45f, 1f, 0.55f));
                if (GUI.Button(r, new GUIContent(choice.tool == WallTool.Reset ? "Auto" : "", choice.name), GUI.skin.box)) _wallChoice = i;
                if (choice.tool == WallTool.Reset) continue;

                int low = choice.tool == WallTool.Pillar ? TileTheme.PillarRow(0, 2) : (int)choice.piece;
                int high = choice.tool == WallTool.Pillar ? TileTheme.PillarRow(1, 2)
                    : TileTheme.BlocksHigh(choice.piece) == 2 ? low + TileTheme.BrickCycle : 0;
                DrawWallTile(sheet, new Rect(r.x, r.y + ThumbWidth, ThumbWidth, ThumbWidth), low);
                DrawWallTile(sheet, new Rect(r.x, r.y, ThumbWidth, ThumbWidth), high + 1);
            }
        }
        GUILayout.Label(WallChoices[_wallChoice].name, EditorStyles.boldLabel);
    }

    private static void DrawWallTile(Material sheet, Rect at, int row)
        => GUI.DrawTextureWithTexCoords(at, sheet.mainTexture, new Rect(0f, row / (float)TileTheme.SheetRows, 1f, 1f / TileTheme.SheetRows), false);

    // ==================================================================
    //  RAMP MODE
    // ==================================================================
    private void RampModeGUI(VoxelLevel level, Event e, bool eraseMode)
    {
        bool have = RayToPlaneCell(level, e.mousePosition, 1, level.currentLayer, out Vector3Int anchor);

        if (have)
        {
            Handles.zTest = UnityEngine.Rendering.CompareFunction.LessEqual;
            Color c = eraseMode ? new Color(1f, 0.35f, 0.25f, 1f) : new Color(0.4f, 1f, 0.5f, 1f);
            DrawRampPreview(level, anchor, _rampDir, c);
        }

        if (e.alt || e.button != 0) return;

        if (e.type == EventType.MouseDown && have)
        {
            _painting = true;
            _strokeErase = eraseMode;
            _stroke.Clear();
            _undoGroup = Undo.GetCurrentGroup();
            ApplyRamp(level, anchor, _strokeErase);
            e.Use();
        }
        else if (e.type == EventType.MouseDrag && _painting)
        {
            if (RayToPlaneCell(level, e.mousePosition, 1, level.currentLayer, out var c2))
                ApplyRamp(level, c2, _strokeErase);
            e.Use();
        }
        else if (e.type == EventType.MouseUp && _painting)
        {
            _painting = false;
            Undo.CollapseUndoOperations(_undoGroup);
            e.Use();
        }
    }

    private void ApplyRamp(VoxelLevel level, Vector3Int anchor, bool erase)
    {
        if (_stroke.Contains(anchor)) return;
        _stroke.Add(anchor);

        Undo.RegisterCompleteObjectUndo(level, erase ? "Erase Ramp" : "Place Ramp");
        bool changed = erase ? level.RemoveRamp(anchor)
                             : level.SetRamp(anchor, level.currentBlock, _rampDir);
        if (changed) AfterEdit(level);
    }

    private static void DrawRampPreview(VoxelLevel level, Vector3Int anchor, int dir, Color color)
    {
        var v = level.RampCornersWorld(anchor, dir); // L0,L1,B0,B1,T0,T1
        Color fill = color; fill.a = 0.25f;
        Handles.DrawSolidRectangleWithOutline(new[] { v[0], v[1], v[5], v[4] }, fill, color);
        Handles.color = color;
        Handles.DrawLines(new[]
        {
            v[0], v[2], v[2], v[4], v[4], v[0], // side A triangle
            v[1], v[3], v[3], v[5], v[5], v[1], // side B triangle
            v[0], v[1], v[2], v[3], v[4], v[5]  // connectors
        });
    }

    // ==================================================================
    //  Shared
    // ==================================================================
    private static void AfterEdit(VoxelLevel level)
    {
        if (level.IsBaked) level.Unbake();
        level.RebuildSurface();
        EditorUtility.SetDirty(level);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(level.gameObject.scene);
    }

    private static int AxisOf(Vector3Int n) => n.x != 0 ? 0 : (n.y != 0 ? 1 : 2);

    private void HandleKeys(VoxelLevel level, Event e)
    {
        if (e.type != EventType.KeyDown) return;
        bool handled = true;
        switch (e.keyCode)
        {
            case KeyCode.F: _mode = (Mode)(((int)_mode + 1) % ModeCount); break;
            case KeyCode.X: _erase = !_erase; break;
            case KeyCode.LeftBracket:  level.currentLayer--; break;
            case KeyCode.RightBracket: level.currentLayer++; break;
            case KeyCode.Comma:
                if (_mode == Mode.Wall) _wallChoice = Mathf.Max(0, _wallChoice - 1);
                else if (_mode == Mode.Face) level.currentFaceMaterial = Mathf.Max(0, level.currentFaceMaterial - 1);
                else level.currentBlock = Mathf.Max(0, level.currentBlock - 1);
                break;
            case KeyCode.Period:
                if (_mode == Mode.Wall) _wallChoice = Mathf.Min(WallChoices.Length - 1, _wallChoice + 1);
                else if (_mode == Mode.Face) level.currentFaceMaterial = Mathf.Min(Mathf.Max(0, level.palette.FaceCount - 1), level.currentFaceMaterial + 1);
                else level.currentBlock = Mathf.Min(level.palette.Count - 1, level.currentBlock + 1);
                break;
            case KeyCode.R:
                if (_mode == Mode.Face)
                {
                    if (FaceTarget(level, e.mousePosition, out var rc, out _, out var rf))
                    {
                        Undo.RegisterCompleteObjectUndo(level, "Rotate Face");
                        if (level.RotateFace(rc, rf)) AfterEdit(level);
                    }
                }
                else if (_mode == Mode.Ramp) { _rampDir = (_rampDir + 1) & 3; }
                else handled = false; // Block mode: leave R as the Scale shortcut
                break;
            default: handled = false; break;
        }
        if (handled) { e.Use(); EditorUtility.SetDirty(level); SceneView.RepaintAll(); }
    }

    // ---- targeting ----
    private static bool TryGetTarget(VoxelLevel level, Vector2 mouse,
        out Vector3Int place, out Vector3Int erase, out bool overVoxel, out Vector3Int normal)
    {
        place = erase = normal = default;
        overVoxel = false;
        if (!ToLocalRay(level, mouse, out Vector3 o, out Vector3 d)) return false;

        if (VoxelRaycast(level, o, d, 512, out Vector3Int hit, out Vector3Int n))
        {
            erase = hit; place = hit + n; normal = n; overVoxel = true; return true;
        }
        if (Mathf.Abs(d.y) > 1e-6f)
        {
            float t = (level.currentLayer - o.y) / d.y;
            if (t > 0f)
            {
                Vector3 p = o + d * t;
                place = new Vector3Int(Mathf.FloorToInt(p.x), level.currentLayer, Mathf.FloorToInt(p.z));
                erase = place; normal = new Vector3Int(0, 1, 0); return true;
            }
        }
        return false;
    }

    private static bool FaceTarget(VoxelLevel level, Vector2 mouse,
        out Vector3Int cell, out Vector3Int normal, out int face)
    {
        cell = normal = default; face = -1;
        if (!ToLocalRay(level, mouse, out Vector3 o, out Vector3 d)) return false;
        if (!VoxelRaycast(level, o, d, 512, out cell, out normal)) return false;
        if (normal == Vector3Int.zero) return false;
        face = VoxelLevel.FaceIndex(normal);
        return face >= 0;
    }

    // How far up the mouse is on the wall it points at, in blocks.
    private static float HeightOnWall(VoxelLevel level, Vector2 mouse, Vector3Int cell, Vector3Int normal)
    {
        ToLocalRay(level, mouse, out Vector3 o, out Vector3 d);
        int axis = AxisOf(normal);
        float plane = cell[axis] + (normal[axis] > 0 ? 1f : 0f);
        float height = o.y + d.y * (plane - o[axis]) / d[axis];
        return Mathf.Clamp(height, cell.y, cell.y + 0.999f); // rounding mustn't move it to the next block
    }

    private static bool RayToPlaneCell(VoxelLevel level, Vector2 mouse, int axis, int plane, out Vector3Int cell)
    {
        cell = default;
        if (!ToLocalRay(level, mouse, out Vector3 o, out Vector3 d)) return false;
        float od = axis == 0 ? o.x : axis == 1 ? o.y : o.z;
        float dd = axis == 0 ? d.x : axis == 1 ? d.y : d.z;
        if (Mathf.Abs(dd) < 1e-6f) return false;
        float t = (plane + 0.5f - od) / dd;
        if (t <= 0f) return false;
        Vector3 p = o + d * t;
        cell = new Vector3Int(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y), Mathf.FloorToInt(p.z));
        if (axis == 0) cell.x = plane; else if (axis == 1) cell.y = plane; else cell.z = plane;
        return true;
    }

    private static bool ToLocalRay(VoxelLevel level, Vector2 mouse, out Vector3 o, out Vector3 d)
    {
        Ray world = HandleUtility.GUIPointToWorldRay(mouse);
        Matrix4x4 w2l = level.transform.worldToLocalMatrix;
        o = w2l.MultiplyPoint(world.origin) / level.cellSize;
        d = w2l.MultiplyVector(world.direction);
        if (d.sqrMagnitude < 1e-8f) { d = Vector3.forward; return false; }
        d.Normalize();
        return true;
    }

    private static bool VoxelRaycast(VoxelLevel level, Vector3 o, Vector3 d, int maxSteps,
        out Vector3Int hit, out Vector3Int normal)
    {
        hit = default; normal = default;
        Vector3Int v = new Vector3Int(Mathf.FloorToInt(o.x), Mathf.FloorToInt(o.y), Mathf.FloorToInt(o.z));
        if (level.Has(v)) { hit = v; normal = Vector3Int.zero; return true; }

        Vector3Int step = new Vector3Int(Sign(d.x), Sign(d.y), Sign(d.z));
        Vector3 tMax = new Vector3(BoundT(o.x, d.x), BoundT(o.y, d.y), BoundT(o.z, d.z));
        Vector3 tDelta = new Vector3(
            d.x != 0 ? Mathf.Abs(1f / d.x) : Mathf.Infinity,
            d.y != 0 ? Mathf.Abs(1f / d.y) : Mathf.Infinity,
            d.z != 0 ? Mathf.Abs(1f / d.z) : Mathf.Infinity);

        for (int i = 0; i < maxSteps; i++)
        {
            int axis = (tMax.x < tMax.y && tMax.x < tMax.z) ? 0 : (tMax.y < tMax.z ? 1 : 2);
            if (step[axis] == 0) return false;
            if (axis == 0) { v.x += step.x; tMax.x += tDelta.x; normal = new Vector3Int(-step.x, 0, 0); }
            else if (axis == 1) { v.y += step.y; tMax.y += tDelta.y; normal = new Vector3Int(0, -step.y, 0); }
            else { v.z += step.z; tMax.z += tDelta.z; normal = new Vector3Int(0, 0, -step.z); }
            if (level.Has(v)) { hit = v; return true; }
        }
        return false;
    }

    private static int Sign(float f) => f > 0f ? 1 : (f < 0f ? -1 : 0);

    private static float BoundT(float origin, float dir)
    {
        if (dir == 0f) return Mathf.Infinity;
        float cell = Mathf.Floor(origin);
        float next = dir > 0f ? cell + 1f : cell;
        return (next - origin) / dir;
    }

    // ---- drawing ----
    private static void DrawCellWire(VoxelLevel level, Vector3Int cell)
    {
        Vector3 c = level.transform.TransformPoint(level.CellToLocalCenter(cell));
        Vector3 size = level.transform.TransformVector(Vector3.one * level.cellSize);
        Handles.DrawWireCube(c, size);
    }

    private static void DrawFaceHighlight(VoxelLevel level, Vector3 cell, Vector3Int d, Color color)
    {
        Vector3 n = ((Vector3)d).normalized;
        Vector3 center = (cell + Vector3.one * 0.5f) * level.cellSize + n * (level.cellSize * 0.5f);
        Vector3 refUp = Mathf.Abs(d.y) == 1 ? Vector3.forward : Vector3.up;
        Vector3 right = Vector3.Cross(refUp, n).normalized * (level.cellSize * 0.5f);
        Vector3 up = Vector3.Cross(n, right.normalized).normalized * (level.cellSize * 0.5f);
        var t = level.transform;
        Vector3[] verts =
        {
            t.TransformPoint(center - right - up),
            t.TransformPoint(center + right - up),
            t.TransformPoint(center + right + up),
            t.TransformPoint(center - right + up),
        };
        Color fill = color; fill.a = 0.25f;
        Handles.DrawSolidRectangleWithOutline(verts, fill, color);
    }

    private static void DrawLayerGrid(VoxelLevel level, Vector3Int around)
    {
        const int R = 6;
        var prev = Handles.color;
        Handles.color = new Color(1f, 1f, 1f, 0.10f);
        var pts = new List<Vector3>();
        float cs = level.cellSize;
        for (int i = -R; i <= R; i++)
        {
            pts.Add(level.transform.TransformPoint(new Vector3((around.x - R) * cs, around.y * cs, (around.z + i) * cs)));
            pts.Add(level.transform.TransformPoint(new Vector3((around.x + R) * cs, around.y * cs, (around.z + i) * cs)));
            pts.Add(level.transform.TransformPoint(new Vector3((around.x + i) * cs, around.y * cs, (around.z - R) * cs)));
            pts.Add(level.transform.TransformPoint(new Vector3((around.x + i) * cs, around.y * cs, (around.z + R) * cs)));
        }
        Handles.DrawLines(pts.ToArray());
        Handles.color = prev;
    }

    private static Rect HudRect => _mode == Mode.Wall
        ? new Rect(8, 8, WallChoicesPerRow * (ThumbWidth + ThumbGap) + 18f, 310f) : new Rect(8, 8, 330, 176);

    private void DrawHud(VoxelLevel level, bool eraseIntent, bool sampleMode)
    {
        Handles.BeginGUI();
        GUILayout.BeginArea(HudRect, GUI.skin.box);

        string modeName = _mode == Mode.Wall ? "WALL" : _mode == Mode.Face ? "FACE" : _mode == Mode.Ramp ? "RAMP" : "BLOCK";
        string action = sampleMode ? "SAMPLE"
                      : (eraseIntent ? (_mode == Mode.Face ? "CLEAR" : "ERASE")
                                     : (_mode == Mode.Face || _mode == Mode.Wall ? "PAINT" : "PLACE"));
        var style = new GUIStyle(EditorStyles.boldLabel);
        style.normal.textColor = eraseIntent ? new Color(1f, 0.45f, 0.35f) : new Color(0.45f, 1f, 0.55f);

        using (new GUILayout.HorizontalScope())
        {
            GUILayout.Label($"{modeName}  ·  {action}", style);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Mode (F)", GUILayout.Width(80)))
                _mode = (Mode)(((int)_mode + 1) % ModeCount);
        }

        if (_mode == Mode.Wall)
        {
            DrawWallChoices(level);
            GUILayout.Label("Small pieces snap to the middle of a block or the line between two.");
            GUILayout.Label("Click a wall · Shift or X: plain brick · , . next · F mode");
            GUILayout.EndArea();
            Handles.EndGUI();
            return;
        }

        if (_mode == Mode.Face)
        {
            var fm = level.CurrentFaceMaterial();
            if (level.palette.FaceCount == 0)
                GUILayout.Label("No face materials in palette. Add some to faceMaterials.");
            else
                GUILayout.Label($"Face mat {level.currentFaceMaterial}: {(fm != null ? fm.name : "(none)")}");
        }
        else
        {
            var bt = level.palette.Get(level.currentBlock);
            GUILayout.Label($"Block {level.currentBlock}: {(bt != null ? bt.name : "-")}");
            if (_mode == Mode.Ramp)
            {
                string[] dn = { "+X east", "+Z north", "-X west", "-Z south" };
                GUILayout.Label($"Ramp dir: {dn[_rampDir & 3]}");
            }
        }

        GUILayout.Label($"Build layer Y = {level.currentLayer}");
        GUILayout.Label("F mode · X erase/clear · Shift = opposite");
        GUILayout.Label(_mode == Mode.Face ? "[ ] layer · , . mat · R rotate"
                      : _mode == Mode.Ramp ? "[ ] layer · , . block · R dir"
                                           : "[ ] layer · , . block · Ctrl sample");

        GUILayout.EndArea();
        Handles.EndGUI();
    }
}