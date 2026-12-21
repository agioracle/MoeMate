# VRMA 与角色动作池

## 快速试用

1. 选择角色，打开右键或菜单栏笑脸中的 **Motions / 动作**。将 [Greeting](../Samples/Motions/Greeting.vrma) 和 [Curious](../Samples/Motions/Curious.vrma) 依次导入 Idle。按 N 切换，或等待 10 秒。拖放单个 .vrma 和 ⇧⌘O 也指向 Idle。
2. 选择 Seat → Import VRMA… 添加 Greeting。将角色拖到普通窗口的上沿后松开，确认腿部仍保持坐姿。给 Sleep 添加 [Doze](../Samples/Motions/Doze.vrma)，按 S、W 检查睡眠和唤醒。Drag 与 Walk 可用 Curious 检查头部叠加。
3. 条目下的 Enabled 控制是否参与轮换，Move to first 置顶，Remove 仅移除本组引用。Reload files 重新读取源文件。菜单变更会重建当前角色的播放列表，顺序模式从首项开始。原文件需保留，动作跟随角色指纹保存，Orbit 使用独立配置。
4. 命令行也可以启动时导入。以下操作会将文件加入相应角色的待机池，测试时加上 `-desktopTrace` 使用隔离配置。

```sh
open -n "$PWD/Builds/MoeMate.app" --args -vrm "/absolute/path/character.vrm" -vrma "$PWD/Samples/Motions/Greeting.vrma"
```

## 设计与兼容范围

- [MotionPools](../Assets/MoeMate/Desktop/Characters/MotionPools.cs) 在活动角色范围内按路径复用解析结果。每个角色最多 32 个分组条目，组内按路径去重。同一文件可用于多个组。不可用文件会标记 unavailable，没有可用动作时保留程序动作。新增失败不会覆盖旧池。文件等待上限每项 5 秒，超时后忽略结果，操作系统仍可能阻塞底层读取。
- [VrmaClip](../Packages/com.moemate.motion/Runtime/VrmaClip.cs) 在工作线程读取自包含的 VRMC_vrm_animation 1.0 二进制 glTF。支持单动画、浮点 LINEAR 和 STEP 曲线，按父节点静止旋转和自身静止旋转转换到标准骨架。支持人体旋转、表情、视线及相对首帧的髋部升降。单文件最多 32 MiB，JSON 最多 4 MiB，池内最多 150 万个关键帧。仅导入可信文件。不支持外部缓冲、稀疏访问器、矩阵节点或 CUBICSPLINE。
- [MotionMixer](../Packages/com.moemate.vrm/Runtime/MotionMixer.cs) 按骨骼覆盖，未写入的关节保留程序姿势。含骨骼的待机动作会抑制内置招手等手势。表情按模型实际通道混合，睡眠优先闭眼。横向根位移由桌面窗口控制，坐窗保持锚点；选择趴窗时专用 [WindowLean](../Samples/Motions/WindowLean.vrma) 全身动画优先于坐窗池的身体轨道，支撑锚点平滑移至腹部下方，按动作后的头脚范围缩放居中，行走按实际位移同步步相，假定文件为一个完整步态周期。髋部升降限制在 ±0.18 个模型单位，尚未实现完整根运动和服饰防穿模。后续已加入 [动作与互动](UserGuide.md)。
- 待机、坐窗按定时器或 N 换片，拖动、行走、睡眠按每次进入换片。单片持续循环。切换从当前可见姿态混合，短片过渡最多为片长一半。动作首尾差异大时仍可能跳帧。样例由 [脚本](../Tools/motion-samples.py) 生成，仅含动作曲线。

## 验证


验证流程见 [构建与测试](BuildAndTest.md)。
