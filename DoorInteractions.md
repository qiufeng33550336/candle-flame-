# SampleScene 门交互

## 接入与操作

- `SampleScene/HouseInteractions` 上的 `CorridorDoors` 明确绑定 7 扇室内门和入口左右两扇门，共 9 个可动门扇。
- 室内门采用实际可见的 `f0ceb…/01_01_0.*` MeshRenderer。原 `woodenDoor…/DoorBone.*` 是空层级，不用于交互；`02_02_0.*` 是门框，保持固定。
- 瞄准门扇，按 F（已有输入映射也支持手柄 A）立即开关；打开后瞄准打开的门扇关门。默认 0.8 秒平滑转动 90°，从玩家所在侧向外打开，关闭沿原轨迹返回。转动中重复交互不重启动画。
- 门轴在把手对侧边缘；入口双扇门各绕外侧门轴旋转。运行时绑定可见模型，停用模型原碰撞体，由跟随门轴的 BoxCollider 负责交互和阻挡。沿用现有 CharacterController 避让逻辑。
- 复用预制体：`Assets/Interactions/Prefabs/InteractionDoor.prefab`。若需要重新绑定当前这套模型，在打开 SampleScene 后执行 `Tools/Interactions/Configure SampleScene Doors` 并保存场景。模型层级变化时工具会报错，避免把空层级当门。
- 原房屋预制体、FBX、公共玩家及输入配置未修改。

## 已执行验证

2026-12-24，正式工程 Unity 2022.3.51f1c1：

- Unity 脚本编译及场景接入批处理成功退出，代码无编译错误。
- 正式 SampleScene 批处理 Play：发现并绑定全部 9 扇可见门；逐扇从两侧开关，共 18 组全部通过。
- 每组检查真实 `PlayerInteraction` 射线选中、`OnInteract → InteractionController → Swing` 分发、远离观察者打开、90° 终点、可见模型与碰撞体同步、原门口中心射线无遗留阻挡、打开后可再次选中并关闭、回到初始姿态、转动中重复调用不改变目标。
- 原模型碰撞体均已停用，运行日志无 `Interior door mesh could not be resolved`、门绑定警告或托管异常。
- 自动验证在初始化后暂停其他游戏脚本，将玩家胶囊移远并程序化调用交互入口，以隔离剧情和移动对逐门检查的影响。没有模拟真实键盘 F / 手柄 A，也没有进行画面观感、完整角色通行、角色挡门或剧情联动的人工 Play 验收。
- 临时验证脚本已移除。完整自动验证输出和 Unity 日志保留在工作区 `交互验证/门交互/`，不属于仓库文件。
