using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Rebuilds the walls of open voxel levels after the wall sheet has grown, because where each tile is on
/// the sheet is stored in the built surface. Blocks, paint and colliders aren't touched.
/// </summary>
[InitializeOnLoad]
public static class VoxelSurfaceUpdater
{
    static VoxelSurfaceUpdater()
    {
        EditorSceneManager.sceneOpened += (scene, mode) => UpdateLevels(scene);
        EditorApplication.delayCall += () =>
        {
            for (int i = 0; i < SceneManager.sceneCount; i++) UpdateLevels(SceneManager.GetSceneAt(i));
        };
    }

    private static void UpdateLevels(Scene scene)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || !scene.isLoaded) return;
        foreach (var root in scene.GetRootGameObjects())
            foreach (var level in root.GetComponentsInChildren<VoxelLevel>(true))
            {
                if (!level.SurfaceIsOutdated()) continue;
                level.RebuildSurface();
                EditorUtility.SetDirty(level);
                EditorSceneManager.MarkSceneDirty(scene);
                Debug.Log($"Rebuilt the walls of '{level.name}' for the new wall sheet. Save the scene to keep it.", level);
            }
    }
}
