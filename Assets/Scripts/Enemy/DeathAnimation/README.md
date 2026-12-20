# 死亡动画 3「人偶之握」

Woody（`模型资源/人偶/正常的/Woody (1).fbx`）抓住玩家肩膀 → 挥臂把镜头砸向一边 → 镜头翻滚倒地 → 黑屏。

“玩家”完全由相机代替，不需要 Player 模型/Animator；动画在运行时程序化生成。

## 快捷预览（先看这个）

Unity 顶部菜单：

**Tools → CFL → Death Animation → 播放死亡动画预览 (Enter Play Mode)**

- 点一下会自动进入 Play 模式；如果当前场景没有相机/地面/灯光，会在 Play 场景里临时补齐。
- 等 0.6 秒后 Woody 会自己冲过来演完整段；退出 Play 模式即可结束，不会修改场景文件。
- 想找资产本体：**Tools → CFL → Death Animation → 选中 WoodyDeathSequence 预制体**，
  它位于 `Assets/Scripts/Enemy/DeathAnimation/Resources/WoodyDeathSequence.prefab`。

## 怎么调用

```csharp
// 方式 1：直接生成并播放（推荐，场景里什么都不用摆）
WoodyDeathSequence.Spawn(Camera.main);

// 方式 2：场上已经有敌人，让这只敌人来演
WoodyDeathSequence.Spawn(Camera.main, enemy.transform);

// 方式 3：场景里放 Resources/WoodyDeathSequence.prefab 的实例
var seq = FindObjectOfType<WoodyDeathSequence>();
seq.Play(Camera.main);

// 方式 4：怪物已经抓到玩家，从怪物当前站位直接开演（不先瞬移回远处）
WoodyDeathSequence.Spawn(Camera.main, enemy.transform, true);
```

## 抓到玩家就死

`Enemy_` 会在 Awake 里自动给敌人挂 `Enemy_Catch`，不需要改预制体：

- 每帧比较敌人和玩家碰撞体的表面距离（`碰撞体表面间距` 默认 6）；
- 配合敌人 `stopDistance = 30`、双方胶囊半径 12.5，怪物走到停止距离时表面只差 5，刚好触发；
- 触发后调用 `WoodyDeathSequence.Spawn(玩家相机, 敌人, true)`：
  相机被接管、玩家输入被禁用，动画从怪物当前站位开始，播完停在黑屏。
- 想严格“撞上才算”：调小 `Enemy_Catch` 的 `碰撞体表面间距`（例如 0.5），玩家需要主动贴上去。
- `Enemy_Catch` 的 `抓住玩家时` 事件可接血量/音效/死亡 UI；
  `WoodyDeathSequence` 的 `黑屏完成时` 事件可接重开/读档。

- 重复调用 `Spawn` 会复用场上已有的实例。
- 播完会停在黑屏；需要恢复时调用 `ResetSequence()`（相机会回到原位，玩家控制恢复）。
- 黑屏完成、手打到镜头这两个时机可以在 Inspector 的 `事件` 里挂回调。
- 也可以把 `Resources/WoodyDeathSequence.prefab` 拖进场景，进入 Play 模式后
  右键组件 →「预览死亡动画（Play 模式）」。

## 调参

- 时间轴：冲过来 / 伸手 / 抓住 / 蓄力 / 挥击 / 倒地 / 黑屏。
- 站位：距离都是「模型高度 / 相机高度」的倍数，换模型或改缩放也能自动适配。
- 挥击：默认用人偶左手（画面右侧）从右往左扫；也可以勾「砸向画面右侧」反过来。
- 如果手臂够不到，优先调**小** `抓肩站位距离`（让人偶站近一点）或调**大** `前倾角度`；
  挥击够不到画面中央时，调小 `蓄力点横向` / `挥击终点横向`。

## 结构

- `WoodyDeathSequence.cs`：整套演出（程序化两骨 IK、镜头受击、黑屏）。
- `WoodyDeathPreview.cs`：编辑器预览用的临时驱动（进入 Play 后自动播放一次）。
- `Resources/WoodyDeathSequence.prefab`：可直接调用的资产，内含 Woody 模型。
- `Editor/WoodyDeathSequencePrefabBuilder.cs`：菜单 `Tools/CFL/Death Animation/Rebuild Woody Death Sequence Prefab`，
  用于从 FBX 重新生成预制体（会覆盖手动调过的参数）。
- `Editor/WoodyDeathPreviewLauncher.cs`：一键预览 / 定位预制体的菜单。

## 依赖

- 骨骼按 Mixamo 命名查找：`mixamorig:LeftArm` / `LeftForeArm` / `LeftHand` 等。
- 黑屏用运行时生成的 ScreenSpaceOverlay Canvas + Image（uGUI），不需要场景预摆 UI。