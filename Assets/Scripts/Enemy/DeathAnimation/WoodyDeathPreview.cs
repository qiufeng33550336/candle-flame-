using UnityEngine;

/// <summary>
/// 开发期预览驱动：由编辑器菜单「播放死亡动画预览」临时挂到场景里，
/// 进入 Play 模式后等场景稳定，再自动播放一次死亡动画。
/// 不属于游戏运行时逻辑，不会出现在 Add Component 菜单里。
/// </summary>
[AddComponentMenu("")]
[DisallowMultipleComponent]
public class WoodyDeathPreview : MonoBehaviour
{
    [InspectorName("开始前等待（秒）")]
    [Tooltip("进入 Play 后等多久再开始，给场景/相机初始化留一点时间。")]
    [Min(0f)]
    [SerializeField] private float startDelay = 0.6f;

    private void Start()
    {
        if (startDelay <= 0f)
            PlayNow();
        else
            Invoke(nameof(PlayNow), startDelay);
    }

    private void PlayNow()
    {
        var sequence = WoodyDeathSequence.Spawn(Camera.main);
        if (sequence == null)
        {
            Debug.LogError(
                "[WoodyDeathPreview] 播放失败：场景里没有可用的 MainCamera，" +
                "或 Resources/WoodyDeathSequence.prefab 没加载到。");
        }
    }
}