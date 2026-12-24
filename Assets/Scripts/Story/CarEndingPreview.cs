using System.Collections;
using UnityEngine;

/// <summary>
/// 编辑器菜单「播放车内结局预览」进入 Play 后，临时挂上的预览驱动：
/// 等场景初始化完，找到 CarEndingSequence 自动播放一次。
/// 只存在于本次 Play，不修改场景文件。
/// </summary>
[AddComponentMenu("")]
[DisallowMultipleComponent]
public class CarEndingPreview : MonoBehaviour
{
    [InspectorName("开始前等待（秒）")]
    [Min(0f)]
    [SerializeField] private float startDelay = 0f;

    private IEnumerator Start()
    {
        if (startDelay > 0f) yield return new WaitForSeconds(startDelay);
        CarEndingSequence sequence = FindObjectOfType<CarEndingSequence>(true);
        if (sequence == null)
        {
            Debug.LogError("[CarEndingPreview] 场景里找不到 CarEndingSequence，请先执行 Tools/CFL/Story/重新布置车内结局场景。");
            yield break;
        }
        sequence.PlayForPreview();
    }
}
