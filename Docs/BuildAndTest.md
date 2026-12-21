# 构建与测试

## 可移植内核与内容工具

```sh
bash Tools/check-portable.sh
python3 Tools/check-distribution.py
```

需要 .NET 8 SDK 和 Python 3.10+。前者验证模块边界、可移植 API 和内容工具；后者验证八个 UPM 包、许可证、可重复导出，以及在空目录解压的 Creator SDK 快速入门。GitHub Actions 执行这些不依赖 Unity 许可证的检查。

## macOS 原生桥接

```sh
bash Tools/native.sh
bash Tools/check-native.sh
bash Tools/check-system-tools.sh
```

需要 Xcode Command Line Tools。桥接编译为 arm64/x86_64 通用 bundle；原生检查使用隔离窗口和本地临时目录。不要将它们解释为 Windows 或物理设备验收。

## Unity 与独立应用

打开项目后运行 EditMode 的 MoeMate.Tests 和 PlayMode 的 MoeMate.PlayTests。默认 PlayMode 样例来自仓库内的 Orbit、OrbitClassic、VRMA 和 GLB，不依赖旁边的工程、个人角色库或下载的模型。

```sh
unity projects open "$PWD"
unity command test run --mode editor --filter MoeMate
unity command test run --mode playmode --async-tests true --filter MoeMate.PlayTests
```

CLI 选项可能随版本变化，以 `unity command test run --help` 为准；异步提交必须查询最终结果，不能把返回任务 ID 当作通过。若 Pipeline 在 PlayMode 切换时断开，先确认无在途运行，再关闭该工程 Editor，运行 `python3 Tools/check-unity.py --mode playmode --out Evidence/UnityPlay`。该入口使用 Unity CLI 调用内置批测试器，并校验独立 NUnit XML。EditMode 对应 `--mode editor`。Editor 历史 Console 计数与本轮新增错误分别记录。

关闭本工程的 Editor 后，可在空白工作区执行：

```sh
bash Tools/rebuild.sh
```

该入口编译原生桥接、通过 Unity CLI 构建 macOS 独立应用并执行配置与透明窗口冒烟。已有 Editor 正在占用主工程时，使用干净源码副本进行批构建。不要通过结束其他工程 Editor 来释放锁。

`Tools/check-player.sh -vrm "/absolute/path/to/owned-avatar.vrm"` 可验证用户自有模型。`check-library.py`、`check-dialogue-lifecycle.py`、`check-instances.py` 等明确场景只在需要时运行，参数见各工具的 `--help`。诊断数据放在被忽略的 Evidence 中，不能上传个人路径、服务凭据或外部模型图像。

`python3 Tools/check-stage-transparency.py --app Builds/MoeMate.app --out Evidence/StageTransparencyRun` 验证大小屏透明切换。独立实例覆盖小屏、大屏、屏保、返回小屏和连续快速切换，同时检查渲染输出与该实例自身窗口截图的 alpha、尺寸恢复，避免仅凭相机背景值判定通过。需要 macOS 图形会话和窗口截图权限；工具不更改系统权限。原生回归另行模拟缩放后渲染层重置和替换，验证透明状态恢复。

默认验证不启动长稳、性能比较、系统音频采集或生成音频。此类检查需要单独安排和相应用户授权。测试暂停后不得自动恢复长时间测试。

## 默认动作与悬停回归

`python3 Tools/check-companion-polish.py --app Builds/MoeMate.app --out Evidence/CompanionPolishRun` 启动三个隔离 macOS Player，使用自有 VRM 1.0、VRM 0.x 和 Puff 二维样例。场景通过宿主输入契约提供受控输入，记录渲染画面、原生窗口覆盖、停留触发、菜单/拖动中断、Q 版恢复、粒子和持久化；这不是 OS 鼠标事件注入或跨平台真机验收。新增 EditMode 检查覆盖停留/冷却/重触发、旧配置和角色隔离；PlayMode 使用真实导入模型验证头手命中、IK、中断和新待机姿态。


`python3 Tools/check-hover-pointer.py --app Builds/MoeMate-CompanionPolish.app --out Evidence/PointerCheck` 使用系统指针在本次隔离 Player 的头、手区域真实停留；不替换 `IDesktopInput`。它检查停留延迟、到期不重复和伸手跟随，只截图自己的窗口。`--model vrm0` 或 `--model flat` 可换自有样例，`--interactive` 保留隔离窗口用于原生菜单和拖动复验。运行前等待输入空闲，检测到用户输入或锁屏时停止；仅在指针仍位于测试位置时恢复原位置，不请求或更改系统权限。菜单和拖动仍需在该窗口用原生 UI 操作验证，不能把受控输入回归当作这部分的替代。

菜单暂停后的释放在 PlayMode 中单独验证：即使 `AvatarFrame.Delta` 为零，先前的悬停接触也必须解除。原生 AppKit 回归检查舞蹈浏览器阻止互动但不暂停播放，避免把两种状态混为一谈。
