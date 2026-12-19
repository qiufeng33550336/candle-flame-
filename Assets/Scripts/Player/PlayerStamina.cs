using UnityEngine;

/// <summary>
/// 体力：满格能连续奔跑 maxSprintSeconds 秒；不跑时按 recoverSeconds 秒回满。
/// 只要体力不是 0 就能跑，不需要等回满。
/// </summary>
[DisallowMultipleComponent]
public class PlayerStamina : MonoBehaviour
{
    [Header("体力参数")]
    [InspectorName("最大奔跑秒数")]
    [Tooltip("满格体力能连续奔跑多少秒。")]
    [Min(0.01f)]
    [SerializeField] private float maxSprintSeconds = 5f;

    [InspectorName("恢复秒数")]
    [Tooltip("从空回满需要多少秒。回到 0 后只要回了一点点就能再跑。")]
    [Min(0.01f)]
    [SerializeField] private float recoverSeconds = 10f;

    [Header("运行时状态（只读，调试看）")]
    [InspectorName("当前体力比例")]
    [Tooltip("1 = 满格，0 = 空了。")]
    [SerializeField] private float current = 1f;

    /// <summary>0~1 的当前体力比例，给 HUD 用。</summary>
    public float Normalized => current;

    /// <summary>还能跑几秒。</summary>
    public float RemainingSprintSeconds => current * maxSprintSeconds;

    private void Awake()
    {
        current = 1f;
    }

    /// <summary>
    /// 想奔跑时调用：扣这一帧的体力并返回 true。
    /// 只要开始时体力不是 0 就算跑得动（哪怕是最后一帧）；是 0 就返回 false，不会扣成负数。
    /// </summary>
    public bool TrySprint(float deltaTime)
    {
        if (current <= 0f)
            return false;

        current -= deltaTime / maxSprintSeconds;
        if (current < 0f)
            current = 0f;

        return true;
    }

    /// <summary>不奔跑时调用：恢复体力。</summary>
    public void Recover(float deltaTime)
    {
        if (current >= 1f)
        {
            current = 1f;
            return;
        }

        current = Mathf.Min(1f, current + deltaTime / recoverSeconds);
    }
}
