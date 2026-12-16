using UnityEditor;
using UnityEditor.EditorTools;
using UnityEngine;

[CustomEditor(typeof(VoxelLevel))]
public class VoxelLevelEditor : Editor
{
    private void OnEnable()  { Undo.undoRedoPerformed += OnUndoRedo; }
    private void OnDisable() { Undo.undoRedoPerformed -= OnUndoRedo; }

    private void OnUndoRedo()
    {
        var lb = target as VoxelLevel;
        if (lb != null) { lb.RebuildSurface(); SceneView.RepaintAll(); }
    }

    public override void OnInspectorGUI()
    {
        var lb = (VoxelLevel)target;

        DrawPropertiesExcluding(serializedObject, "m_Script", "currentBlock", "currentFaceMaterial");
        serializedObject.ApplyModifiedProperties();

        if (lb.palette != null && lb.palette.Count > 0)
        {
            int idx = Mathf.Clamp(lb.currentBlock, 0, lb.palette.Count - 1);
            int picked = EditorGUILayout.Popup("Current Block", idx, lb.palette.Names());
            if (picked != lb.currentBlock)
            {
                Undo.RecordObject(lb, "Change Current Block");
                lb.currentBlock = picked;
                EditorUtility.SetDirty(lb);
            }
        }

        if (lb.palette != null && lb.palette.FaceCount > 0)
        {
            int idx = Mathf.Clamp(lb.currentFaceMaterial, 0, lb.palette.FaceCount - 1);
            int picked = EditorGUILayout.Popup("Current Face Material", idx, lb.palette.FaceNames());
            if (picked != lb.currentFaceMaterial)
            {
                Undo.RecordObject(lb, "Change Current Face Material");
                lb.currentFaceMaterial = picked;
                EditorUtility.SetDirty(lb);
            }
        }
        else
        {
            EditorGUILayout.HelpBox(
                "To use Face paint mode, add materials to the palette's 'faceMaterials' list.",
                MessageType.None);
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField(
            $"Blocks: {lb.BlockCount}   ·   Overrides: {lb.OverrideCount}   ·   Rotations: {lb.RotationCount}   ·   Painted walls: {lb.PaintedWallCount}   ·   Ramps: {lb.RampCount}",
            EditorStyles.miniBoldLabel);

        EditorGUILayout.Space();
        if (GUILayout.Button("Start Painting (Scene view)", GUILayout.Height(28)))
            ToolManager.SetActiveTool<VoxelPaintTool>();
        if (GUILayout.Button("Paint Walls: windows, gates, pillars"))
            EditorApplication.ExecuteMenuItem("Tools/Paint Walls");
        EditorGUILayout.HelpBox(
            "F cycles Block / Face / Ramp / Wall · X erase/clear · Shift = opposite · [ ] layer · , . cycle.\n" +
            "Ramp mode lays a 2-long wedge (~27 degrees, 2:1) climbing the current direction; R rotates it. " +
            "Ramps use the current block's materials and get convex mesh colliders on Bake.",
            MessageType.None);

        EditorGUILayout.Space();
        using (new EditorGUILayout.HorizontalScope())
        {
            using (new EditorGUI.DisabledScope(lb.IsBaked))
                if (GUILayout.Button("Bake (add colliders)", GUILayout.Height(26)))
                {
                    Undo.RegisterFullObjectHierarchyUndo(lb.gameObject, "Bake Voxel Level");
                    lb.Bake();
                    MarkDirty(lb);
                }
            using (new EditorGUI.DisabledScope(!lb.IsBaked))
                if (GUILayout.Button("Unbake / Edit", GUILayout.Height(26), GUILayout.Width(120)))
                {
                    Undo.RegisterFullObjectHierarchyUndo(lb.gameObject, "Unbake Voxel Level");
                    lb.Unbake();
                    MarkDirty(lb);
                }
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Rebuild Surface")) { lb.RebuildSurface(); MarkDirty(lb); }
            if (GUILayout.Button("Shuffle Look"))
            {
                Undo.RecordObject(lb, "Shuffle Look");
                lb.lookSeed = Random.Range(1, 100000);
                lb.RebuildSurface();
                MarkDirty(lb);
            }
            if (GUILayout.Button("Clear Blocks"))
            {
                if (EditorUtility.DisplayDialog("Clear all blocks?",
                        "Delete every placed block and face override? This can be undone.", "Clear", "Cancel"))
                {
                    Undo.RegisterCompleteObjectUndo(lb, "Clear Blocks");
                    lb.ClearBlocks();
                    lb.ClearGenerated();
                    MarkDirty(lb);
                }
            }
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Import", EditorStyles.boldLabel);
        if (GUILayout.Button("Import From Text Map"))
        {
            Undo.RegisterCompleteObjectUndo(lb, "Import Voxel Level");
            lb.ImportFromCharMap();
            MarkDirty(lb);
        }
        EditorGUILayout.HelpBox(
            "Fills this level from the [WALLS] section of the Import Map: each wall cell becomes a " +
            "column Import Height tall, a starting point you then build upward from.\n" +
            "An optional [HEIGHT] section lowers the ceiling: a digit is that cell's height in blocks, " +
            "and '.' uses Import Height.",
            MessageType.None);
    }

    private static void MarkDirty(VoxelLevel lb)
    {
        EditorUtility.SetDirty(lb);
        if (!Application.isPlaying)
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(lb.gameObject.scene);
        SceneView.RepaintAll();
    }

    [MenuItem("GameObject/Retro Shooter/Voxel Level", false, 11)]
    private static void CreateVoxelLevel(MenuCommand cmd)
    {
        var go = new GameObject("Voxel Level");
        go.AddComponent<VoxelLevel>();
        int environment = LayerMask.NameToLayer("Environment");
        if (environment >= 0) go.layer = environment;
        GameObjectUtility.SetParentAndAlign(go, cmd.context as GameObject);
        Undo.RegisterCreatedObjectUndo(go, "Create Voxel Level");
        Selection.activeGameObject = go;
    }
}