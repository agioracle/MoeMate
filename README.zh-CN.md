# MoeMate

MoeMate 是通用开源桌面角色引擎：用户可以导入自己的 VRM 和二维角色，在桌面中进行对话、动作、道具、提醒及多角色互动。

[English](README.md) · [首次使用](Docs/GettingStarted.md) · [完整操作指南](Docs/UserGuide.md) · [开发指南](Docs/Development.md)

<img src="Docs/Images/Characters.png" width="210" alt="Original VRM and 2D characters running together in MoeMate">

## 环境与启动

使用 Unity **6000.3.29f1**。macOS 原生桥接需要 Xcode Command Line Tools；构建需要对应的 Mac Build Support。Python 工具需要 3.10 或以上。系统音频采集要求 macOS 14.2 或以上。

```sh
git clone https://github.com/agioracle/MoeMate.git
cd MoeMate
bash Tools/native.sh
unity projects open "$PWD"
```

在 Unity 中打开 `Assets/Scenes/MoeMateDesktop.unity`。默认提供自有 Orbit VRM 和 Puff 二维角色。关闭当前工程的 Editor 后，运行 `bash Tools/rebuild.sh` 构建 `Builds/MoeMate.app`。没有 Unity CLI 时也可通过 Unity Hub 打开并使用 Build Settings。

右键角色打开径向菜单；一级「角色」入口管理导入和切换。鼠标移入角色窗口后，底部显示对话、喂食、玩耍、跳舞和倒计时快捷操作。

## 功能与边界

支持 VRM 0.x/1.0、VRMA 动作池、自主行为、表情和手部互动、角色饰品/服装/体型、独立角色会话、多角色编组、闹钟和计时器、系统音频舞蹈、云端/本地模型对话与语音。连接外部服务和系统采集均需用户主动启用。

内核、应用服务、存储、动作、Unity 宿主及渲染适配分别作为 UPM 模块提供。Cubism 使用独立后端接口，本仓库不附带 Cubism Core、授权 SDK 或外部角色素材。Windows 可构建入口与通用功能不等于 Windows 真机全部验收，详见[平台能力](Docs/Platforms.md)。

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
