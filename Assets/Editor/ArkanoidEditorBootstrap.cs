#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

internal static class ArkanoidEditorBootstrap
{
    private const string SessionKey = "ArkanoidEditorBootstrap.Initialized";
    private const string SampleScenePath = "Assets/Scenes/SampleScene.unity";

    [InitializeOnLoadMethod]
    private static void Initialize()
    {
        if (SessionState.GetBool(SessionKey, false))
        {
            return;
        }

        SessionState.SetBool(SessionKey, true);
        EditorApplication.delayCall += EnsureArkanoidSceneVisible;
    }

    private static void EnsureArkanoidSceneVisible()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            return;
        }

        if (!File.Exists(SampleScenePath))
        {
            return;
        }

        Scene activeScene = SceneManager.GetActiveScene();
        if (!activeScene.IsValid() || activeScene.path != SampleScenePath)
        {
            activeScene = EditorSceneManager.OpenScene(SampleScenePath, OpenSceneMode.Single);
        }

        ArkanoidGameManager manager = Object.FindAnyObjectByType<ArkanoidGameManager>();
        if (manager == null)
        {
            GameObject managerObject = new GameObject("Arkanoid_GameManager");
            manager = managerObject.AddComponent<ArkanoidGameManager>();
        }

        manager.EditorForceBuildPreview();
        EditorSceneManager.MarkSceneDirty(activeScene);
    }
}
#endif
