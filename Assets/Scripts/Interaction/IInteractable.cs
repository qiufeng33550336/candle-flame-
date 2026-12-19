/// <summary>
/// 可交互物的统一接口：玩家看着它按互动物键，PlayerInteraction 会调 OnInteract。
/// 具体实现继承 InteractableBase。
/// </summary>
public interface IInteractable
{
    void OnInteract();
    bool IsInteractable { get; }

    /// <summary>同一物体上有多个可交互组件时，数值大的优先被选中。</summary>
    int InteractPriority { get; }
}
