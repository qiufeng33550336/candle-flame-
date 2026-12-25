#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

/// <summary>
/// GameOver 界面一键预览入口（和 WoodyDeathPreviewLauncher / CarEndingPreviewLauncher 相同做法）：
///   菜单：Tools/CFL/Game Over/预览非正常死亡界面 (Ctrl+Alt+G)
///         Tools/CFL/Game Over/预览正常结局界面 (Ctrl+Alt+H)
/// 设置 SessionState 标记 → 进入 Play 模式 → 临时挂一个 GameOverPreview 自动弹出界面，
/// 不改场景文件；如果已经在 Play 模式里，就直接弹出对应界面。
/// </summary>
[InitializeOnLoad]
public static class GameOverPreviewLauncher
{
    private const string PendingKey = "CFL.GameOverPreview.PendingKind";

    static GameOverPreviewLauncher()
    {
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

    [MenuItem("Tools/CFL/Game Over/预览非正常死亡界面 %&g", false, 40)]
    public static void PreviewAbnormalDeath()
    {
        Preview(GameOverKind.AbnormalDeath);
    }

    [MenuItem("Tools/CFL/Game Over/预览正常结局界面 %&h", false, 41)]
    public static void PreviewNormalEnding()
    {
        Preview(GameOverKind.NormalEnding);
    }

    private static void Preview(GameOverKind kind)
    {
        if (EditorApplication.isPlaying)
        {
            GameOverUI.Show(kind);
            return;
        }

        SessionState.SetString(PendingKey, kind.ToString());
        EditorApplication.EnterPlaymode();
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredPlayMode) return;

        string pending = SessionState.GetString(PendingKey, string.Empty);
        if (string.IsNullOrEmpty(pending)) return;
        SessionState.EraseString(PendingKey);

        GameOverKind kind;
        if (!Enum.TryParse(pending, out kind)) kind = GameOverKind.AbnormalDeath;

        var go = new GameObject("__GameOverPreview");
        var preview = go.AddComponent<GameOverPreview>();
        preview.Configure(kind);
        Debug.Log("[GameOverPreviewLauncher] 进入 Play 预览：" + kind);
    }
}
#endif
