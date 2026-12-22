# MoeMate

MoeMate 是通用开源桌面角色引擎：用户可以导入自己的 VRM 和二维角色，在桌面中进行对话、动作、道具、提醒及多角色互动。

[English](README.md) · [首次使用](Docs/GettingStarted.md) · [完整操作指南](Docs/UserGuide.md) · [开发指南](Docs/Development.md)

<img src="Docs/Images/Characters.png" width="210" alt="Original VRM and 2D characters running together in MoeMate">

## Mac 下载 — v0.1.0 预览版

[下载 macOS Universal DMG](https://github.com/agioracle/MoeMate/releases/download/v0.1.0/MoeMate-v0.1.0-macOS-universal.dmg) · [发行说明](https://github.com/agioracle/MoeMate/releases/tag/v0.1.0) · [SHA-256 校验文件](https://github.com/agioracle/MoeMate/releases/download/v0.1.0/SHA256SUMS)

需要 **macOS 12 或更新版本**，支持 Apple Silicon 和 Intel Mac。系统音频采集需要 macOS 14.2 或更新版本。安装包内置 Node.js、Letta 和 Git 运行时，运行应用无需安装 Unity 或开发工具。

**未公证预览版：** v0.1.0 使用 ad-hoc 签名，尚未采用 Apple Developer ID 发行签名，也未通过 Apple 公证。实测安装包未通过 Gatekeeper 发行检查，macOS 可能阻止打开。签名状态和验证范围详见发行说明。

1. 下载并打开 DMG。
2. 将 **MoeMate.app** 拖到磁盘映像中的 **Applications** 快捷方式。
3. 推出磁盘映像，然后从 Applications 打开 MoeMate；上述预览版限制仍然适用。

## 从源码运行

使用 Unity **6000.3.29f1**。macOS 原生桥接需要 Xcode Command Line Tools；构建需要对应的 Mac Build Support。Python 工具需要 3.10 或以上。系统音频采集要求 macOS 14.2 或以上。

```sh
git clone https://github.com/agioracle/MoeMate.git
cd MoeMate
bash Tools/native.sh
unity projects open "$PWD"
```

在 Unity 中打开 `Assets/Scenes/MoeMateDesktop.unity`。默认提供自有 Orbit VRM 和 Puff 二维角色。关闭当前工程的 Editor 后，运行 `bash Tools/rebuild.sh` 构建 `Builds/MoeMate.app`。没有 Unity CLI 时也可通过 Unity Hub 打开并使用 Build Settings。

右键角色打开径向菜单；一级「角色」入口管理导入和切换。鼠标移入角色窗口后，底部显示对话、喂食、玩耍、跳舞和倒计时快捷操作。

macOS 人形角色可在「设置 → 窗口与坐窗 → 窗沿姿态」选择「趴窗」，再拖到窗口上沿松开；已吸附时也能切换。趴窗播放全身横卧在窗口顶部的专用动画，复用坐窗吸附与窗口跟随，拖动时释放姿态，选择随窗口设置保存。

## 功能与边界

支持 VRM 0.x/1.0、VRMA 动作池、自主行为、表情和手部互动、角色饰品/服装/体型、独立角色会话、多角色编组、闹钟和计时器、系统音频舞蹈、云端/本地模型对话与语音。连接外部服务和系统采集均需用户主动启用。

内核、应用服务、存储、动作、Unity 宿主及渲染适配分别作为 UPM 模块提供。Cubism 使用独立后端接口，本仓库不附带 Cubism Core、授权 SDK 或外部角色素材。Windows 可构建入口与通用功能不等于 Windows 真机全部验收，详见[平台能力](Docs/Platforms.md)。

macOS 构建内置 Letta、Node.js 与 Git，首次使用无需安装或下载这些依赖、npm 或 Xcode Command Line Tools。模型服务由用户提供。人格双向同步、配置、重启记忆与验证边界见 [Letta 集成](Docs/Letta.md)。

## 文档

- [首次使用与角色导入](Docs/GettingStarted.md)
- [日常互动、动作、对话与设置](Docs/UserGuide.md)
- [配置、个人资料与恢复](Docs/Configuration.md)
- [架构与模块边界](Docs/Architecture.md)
- [开发、构建及测试](Docs/Development.md)
- [创作者与内容包](Docs/Creator.md)
- [角色后端接口](Docs/Adapters.md) · [VRMA](Docs/VRMA.md)
- [故障排查](Docs/Troubleshooting.md) · [发行检查](Docs/Release.md)

自有代码和示例采用 [MIT](LICENSE)。第三方依赖保持各自许可，用户导入内容的版权属于原权利人。仓库不包含个人角色库、密钥、构建产物或历史取证资料。贡献代码或素材前请阅读 [CONTRIBUTING](CONTRIBUTING.md)。

人形角色内置 10 种程序化待机姿态。设置中的悬停摸头和伸手互动默认关闭，按角色保存；角色 → 管理角色库 → 模型适配展示实际能力和适配提示。心形、星光和音符反馈复用现有效果设置，见[使用指南](Docs/UserGuide.md)。
