using UnityEngine;

/// <summary>
/// 可交互物基类：把 IInteractable 的公共部分实现了。
/// 具体的门、蜡烛、袜子……各自写一个子类，重写 OnInteract() 就行。
/// </summary>
public abstract class InteractableBase : MonoBehaviour, IInteractable
{
    [Header("交互设置")]
    [InspectorName("可以交互")]
    [Tooltip("取消勾选后，玩家对着它也不会有提示、按 F 也不会触发。")]
    [SerializeField] protected bool canInteract = true;

    [InspectorName("交互优先级")]
    [Tooltip("同一个物体上挂了多个可交互组件时，数值大的优先。默认 0。")]
    [SerializeField] protected int interactPriority = 0;

    public virtual void OnInteract()
    {
        Debug.Log("交互了：" + name, this);
    }

    public bool IsInteractable => canInteract;
    public int InteractPriority => interactPriority;
}
