using UnityEngine;

/// <summary>
/// 测试用的可交互物：挂到物体上，按 F 只会往 Console 打一行日志。
/// 正式的交互物请写子类重写 OnInteract()。
/// 记得给物体（或子物体）加一个 Collider，不然射线打不到。
/// </summary>
public class SimpleInteractable : InteractableBase
{
}
