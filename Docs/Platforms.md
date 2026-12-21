# 平台能力与验收边界

| 能力 | macOS | Windows / 其他宿主 |
|---|---|---|
| 可移植状态、存储、内容与动作数据 | 支持 | 支持，通过可移植检查 |
| VRM / 原始二维适配器 | Unity 渲染 | Unity 构建路径，真机另验 |
| 透明桌宠、原生径向菜单和侧边面板 | 原生实现 | Windows 提供对应入口与降级，不能视为 macOS UI 等价验收 |
| 系统音频分析 | macOS 14.2+ CoreAudio 路径；授权后启用 | 按平台实现与能力状态处理 |
| macOS 系统朗读 | 支持已安装系统语音 | 不可用时选择本地或云端语音服务 |
| Cubism | 后端边界，需授权 SDK | 同样需要授权后端，未包含 SDK |
| 正式签名与商店发行 | Developer ID/公证待独立验收 | Windows 真机与发行签名待独立验收 |

用户拒绝系统权限时，应维持普通角色显示、手动互动及手动跳舞，不修改系统权限数据库。音频采集用于节奏信息，不自动保存或上传系统声音。

设备热插拔、蓝牙、休眠唤醒、驱动失败、IME、多屏 DPI 和物理显示同步需要真实环境。逻辑测试、临时聚合端点与编译成功均不能代替这些验收。云端模型和本地推理服务需要用户自己的服务环境，回环服务只用于客户端回归。

主工程使用 Mono。IL2CPP 是需要完整反射、裁剪、AOT 和平台服务验证的候选路径；不能为消除单一退出告警直接替换默认后端。当前 Mono 退出线程告警保留为已知问题。

## Windows 开发入口

在 Windows 上通过 Unity Hub 安装匹配的 Editor 和 Windows Build Support，打开 MoeMateDesktop 场景，在 Build Profiles 中选择 Windows Standalone。不要运行 macOS 的 native.sh。批构建可在关闭该工程 Editor 后，通过 Unity CLI 调用 `MoeMate.Editor.WindowsBuild.Run`，目标为 `StandaloneWindows64`，输出为 Builds/Windows/MoeMate.exe。该入口同时可用于安装了 Windows 模块的 macOS 交叉构建；真机检查仍需单列。
