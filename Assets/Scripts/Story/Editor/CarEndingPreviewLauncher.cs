#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 一键预览入口。
/// 菜单：Tools/CFL/Story/播放车内结局预览 (Enter Play Mode)
///
/// 与 WoodyDeathPreviewLauncher 相同的做法：设置 SessionState 标记 → 进入 Play 模式 →
/// 在 Play 场景里临时挂一个 CarEndingPreview 自动播放，不改场景文件。
/// 如果已经在 Play 模式，就直接播放当前场景里的 CarEndingSequence。
/// </summary>
[InitializeOnLoad]
public static class CarEndingPreviewLauncher
{
    private const string PendingKey = "CFL.CarEndingPreview.Pending";

    static CarEndingPreviewLauncher()
    {
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

    [MenuItem("Tools/CFL/Story/播放车内结局预览 (Enter Play Mode)", false, 30)]
    public static void Preview()
    {
        if (EditorApplication.isPlaying)
        {
            CarEndingSequence sequence = Object.FindObjectOfType<CarEndingSequence>(true);
            if (sequence != null)
            {
                sequence.PlayForPreview();
                return;
            }
            var driver = new GameObject("__CarEndingPreview");
            driver.AddComponent<CarEndingPreview>();
            return;
        }

        if (Object.FindObjectOfType<CarEndingSequence>(true) == null)
        {
            Debug.LogError("[CarEndingPreview] 当前场景里找不到 CarEndingSequence。\n" +
                           "先打开 Assets/Scenes/SampleScene.unity，或执行 Tools/CFL/Story/重新布置车内结局场景。");
            return;
        }

        if (SceneManager.GetActiveScene().isDirty)
            EditorSceneManager.SaveOpenScenes();

        SessionState.SetBool(PendingKey, true);
        EditorApplication.EnterPlaymode();
    }

    [MenuItem("Tools/CFL/Story/选中车内结局对象", false, 31)]
    public static void SelectSequence()
    {
        CarEndingSequence sequence = Object.FindObjectOfType<CarEndingSequence>(true);
        if (sequence == null)
        {
            Debug.LogWarning("[CarEndingPreview] 当前场景里没有 CarEndingSequence。");
            return;
        }
        Selection.activeGameObject = sequence.gameObject;
        EditorGUIUtility.PingObject(sequence.gameObject);
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredPlayMode) return;
        if (!SessionState.GetBool(PendingKey, false)) return;

        SessionState.SetBool(PendingKey, false);
        var driver = new GameObject("__CarEndingPreview");
        driver.AddComponent<CarEndingPreview>();
        Debug.Log("[CarEndingPreview] 预览开始：车内结局对话即将自动播放。");
    }
}
#endif
