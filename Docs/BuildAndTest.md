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

默认验证不启动长稳、性能比较、系统音频采集或生成音频。此类检查需要单独安排和相应用户授权。测试暂停后不得自动恢复长时间测试。
