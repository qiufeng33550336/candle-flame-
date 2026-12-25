using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 开发期预览驱动：由编辑器菜单「Tools/CFL/Game Over/…」临时挂到场景里，
/// 进入 Play 后直接弹出对应类型的 GameOver 界面。
/// 只存在于本次 Play，不修改场景文件。
/// </summary>
[AddComponentMenu("")]
[DisallowMultipleComponent]
public class GameOverPreview : MonoBehaviour
{
    [InspectorName("预览类型")]
    [SerializeField] private GameOverKind kind = GameOverKind.AbnormalDeath;

    [InspectorName("开始前等待（秒）")]
    [Min(0f)]
    [SerializeField] private float startDelay = 0.35f;

    private GameObject backdrop;

    public void Configure(GameOverKind previewKind)
    {
        kind = previewKind;
    }

    private IEnumerator Start()
    {
        if (startDelay > 0f) yield return new WaitForSecondsRealtime(startDelay);

        // 正常结局预览：补一块黑底，模拟结局演出结束时的黑屏
        if (kind == GameOverKind.NormalEnding)
        {
            backdrop = new GameObject("__GameOverPreviewBackdrop");
            var canvas = backdrop.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32766;
            var imgGo = new GameObject("Black", typeof(RectTransform), typeof(Image));
            imgGo.transform.SetParent(backdrop.transform, false);
            var img = imgGo.GetComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0.94f);
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        GameOverUI.Show(kind);
        Debug.Log("[GameOverPreview] 已显示 GameOver 预览：" + kind);
    }
}
