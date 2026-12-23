using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 保证「打包后先看到主菜单」：把 MainMenu.unity 放在构建场景列表第一位，
/// 并把游戏场景 SampleScene 留在后面。其它场景原样保留（弃用的 New Scene 从构建列表移除），不乱动。
/// </summary>
[InitializeOnLoad]
internal static class CflMenuBuildSettings
{
    private const string MenuScene = "Assets/Scenes/MainMenu.unity";
    private const string GameScene = "Assets/Scenes/SampleScene.unity";
    private const string LegacyGameScene = "Assets/Scenes/New Scene.unity";

    static CflMenuBuildSettings()
    {
        EditorApplication.delayCall += Ensure;
    }

    private static void Ensure()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MenuScene) == null) return;

        var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        bool changed = false;

        // 弃用的 New Scene 从构建列表移除，避免它继续被误加载。
        for (int i = list.Count - 1; i >= 0; i--)
        {
            if (list[i].path == LegacyGameScene)
            {
                list.RemoveAt(i);
                changed = true;
            }
        }

        int gameIndex = list.FindIndex(s => s.path == GameScene);
        if (gameIndex < 0)
        {
            list.Add(new EditorBuildSettingsScene(GameScene, true));
            changed = true;
        }
        else if (!list[gameIndex].enabled)
        {
            list[gameIndex] = new EditorBuildSettingsScene(GameScene, true);
            changed = true;
        }

        int menuIndex = list.FindIndex(s => s.path == MenuScene);
        if (menuIndex < 0)
        {
            list.Insert(0, new EditorBuildSettingsScene(MenuScene, true));
            changed = true;
        }
        else if (menuIndex != 0 || !list[menuIndex].enabled)
        {
            var menu = new EditorBuildSettingsScene(MenuScene, true);
            list.RemoveAt(menuIndex);
            list.Insert(0, menu);
            changed = true;
        }

        if (!changed) return;

        EditorBuildSettings.scenes = list.ToArray();
        Debug.Log("CFL：已把 MainMenu 排到构建场景第一位，SampleScene 放在后面。");
    }
}
