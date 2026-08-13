using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(LevelBuilder))]
public class LevelBuilderEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        var lb = (LevelBuilder)target;
        bool hasLevel = lb.GeneratedRoot != null;
        bool baked = lb.IsBaked;

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Step 1 - Generate editable geometry", EditorStyles.boldLabel);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button(hasLevel ? "Re-Generate from Map" : "Generate", GUILayout.Height(28)))
            {
                if (!hasLevel || EditorUtility.DisplayDialog(
                        "Re-generate from map?",
                        "This rebuilds everything from the text map and discards any tweaks you made " +
                        "to the generated objects.\n\nContinue?",
                        "Re-generate", "Cancel"))
                    DoGenerate(lb);
            }

            using (new EditorGUI.DisabledScope(!hasLevel))
                if (GUILayout.Button("Clear All", GUILayout.Height(28), GUILayout.Width(80)))
                {
                    Undo.RegisterFullObjectHierarchyUndo(lb.gameObject, "Clear Level");
                    lb.ClearGenerated();
                    MarkDirty(lb);
                }
        }

        EditorGUILayout.HelpBox(
            "Every wall face, floor and ceiling is its own object. Select faces in the Scene view " +
            "and change materials, move them, or delete them. Add a DoNotMerge component to anything " +
            "that must stay separate after baking (doors, pushwalls, animated panels).",
            MessageType.None);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Step 2 - Bake", EditorStyles.boldLabel);

        using (new EditorGUILayout.HorizontalScope())
        {
            using (new EditorGUI.DisabledScope(!hasLevel || baked))
                if (GUILayout.Button("Bake / Merge", GUILayout.Height(28)))
                    DoBake(lb);

            using (new EditorGUI.DisabledScope(!baked))
                if (GUILayout.Button("Unbake", GUILayout.Height(28), GUILayout.Width(80)))
                {
                    Undo.RegisterFullObjectHierarchyUndo(lb.gameObject, "Unbake Level");
                    lb.Unbake();
                    MarkDirty(lb);
                }
        }

        if (baked)
        {
            EditorGUILayout.HelpBox(
                "Baked. Source faces are disabled, not deleted - Unbake restores them with your " +
                "tweaks intact.", MessageType.Info);

            if (GUILayout.Button("Strip Source Faces (permanent)"))
            {
                if (EditorUtility.DisplayDialog(
                        "Delete source faces?",
                        "This permanently deletes the disabled face objects. Unbake will no longer " +
                        "be able to restore your tweaks - the only way back is a fresh Generate.\n\n" +
                        "Do this only when the level is finished.",
                        "Delete", "Cancel"))
                {
                    Undo.RegisterFullObjectHierarchyUndo(lb.gameObject, "Strip Source Faces");
                    int n = lb.StripBakedSources();
                    Debug.Log($"LevelBuilder: deleted {n} source face object(s).", lb);
                    MarkDirty(lb);
                }
            }
        }
        else
        {
            EditorGUILayout.HelpBox(
                "Bake reads the CURRENT scene, not the text map - so every tweak from step 1 is " +
                "included. It merges into one mesh per material.", MessageType.None);
        }
    }

    private static void DoGenerate(LevelBuilder lb)
    {
        // Spawn entity prefabs so they keep their prefab link in the editor.
        var root = lb.Generate(prefab => (GameObject)PrefabUtility.InstantiatePrefab(prefab));
        if (root == null) return;

        Undo.RegisterCreatedObjectUndo(root, "Generate Level");
        Selection.activeGameObject = root;
        MarkDirty(lb);
    }

    private static void DoBake(LevelBuilder lb)
    {
        Undo.RegisterFullObjectHierarchyUndo(lb.gameObject, "Bake Level");
        var merged = lb.Bake();
        if (merged != null) Selection.activeGameObject = merged;
        MarkDirty(lb);
    }

    private static void MarkDirty(LevelBuilder lb)
    {
        EditorUtility.SetDirty(lb.gameObject);
        if (!Application.isPlaying)
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(lb.gameObject.scene);
    }

    [MenuItem("GameObject/Retro Shooter/Level Builder", false, 10)]
    private static void CreateLevelBuilder(MenuCommand cmd)
    {
        var go = new GameObject("Level Builder");
        go.AddComponent<LevelBuilder>();
        GameObjectUtility.SetParentAndAlign(go, cmd.context as GameObject);
        Undo.RegisterCreatedObjectUndo(go, "Create Level Builder");
        Selection.activeGameObject = go;
    }
}
