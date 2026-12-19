using UnityEngine.InputSystem;

/// <summary>
/// 记住最近一次让玩家动作产生输入的设备是手柄还是键鼠。
/// 交互提示的按键图标（F / A）看 LastWasGamepad。
/// 只有玩家会用到的动作（Move / Look / Sprint / Interact）会来上报；
/// 按了没绑定的键不会切换提示。
/// </summary>
public static class InputDeviceTracker
{
    /// <summary>最近一次输入是不是来自手柄。默认 false（还没输入时先按键鼠显示）。</summary>
    public static bool LastWasGamepad { get; private set; }

    /// <summary>某个动作读到了输入后调这个：看它当前的 activeControl 是绑在哪个设备上。</summary>
    public static void Notify(InputAction action)
    {
        var control = action != null ? action.activeControl : null;
        if (control != null)
            LastWasGamepad = control.device is Gamepad;
    }
}
