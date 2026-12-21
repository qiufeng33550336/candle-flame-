#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>开发期自检入口：打开测试场景、临时挂上 EnemyTestAutoPlay、进入 Play 模式。</summary>
public static class EnemyTestAutoPlayLauncher
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/EnemyTestScene.unity", OpenSceneMode.Single);
        var go = new GameObject("__AutoPlayDriver");
        go.AddComponent<EnemyTestAutoPlay>();
        EditorApplication.EnterPlaymode();
    }
}
#endif
