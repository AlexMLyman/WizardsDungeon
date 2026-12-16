using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[CustomEditor(typeof(LevelGenerator))]
public class LevelGeneratorEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var generator = (LevelGenerator)target;

        EditorGUILayout.Space();
        using (new EditorGUI.DisabledScope(Application.isPlaying))
        {
            if (GUILayout.Button("Generate", GUILayout.Height(28))) Run(generator, generator.seed);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Previous Seed")) Run(generator, generator.seed - 1);
                if (GUILayout.Button("Next Seed")) Run(generator, generator.seed + 1);
            }
        }
        EditorGUILayout.HelpBox(
            "Generating replaces the whole level, including anything you changed by hand. To keep a level " +
            "you like, save the scene under another name and remove this component.\n" +
            "While playing, the exit moves on to the next seed.", MessageType.None);
    }

    private static void Run(LevelGenerator generator, int seed)
    {
        int painted = generator.GetComponent<VoxelLevel>().PaintedWallCount;
        if (painted > 0 && !EditorUtility.DisplayDialog("Replace painted walls?",
                $"This level has walls painted by hand ({painted} blocks). Generating removes them. This can be undone.", "Generate", "Cancel")) return;
        Undo.RegisterFullObjectHierarchyUndo(generator.gameObject, "Generate Level");
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player != null) Undo.RecordObject(player.transform, "Generate Level");
        generator.seed = seed;
        generator.Generate();
        EditorUtility.SetDirty(generator);
        EditorSceneManager.MarkSceneDirty(generator.gameObject.scene);
    }
}
