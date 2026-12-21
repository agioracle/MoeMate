# 依赖与素材来源

| 内容 | 来源 | 许可 / 处理 |
|---|---|---|
| MoeMate 代码、Orbit/Puff、动作/GLB 示例 | 本仓库源码与生成器 | MIT，保留 LICENSE |
| UniGLTF 0.128.3 | OpenUPM 的 `com.vrmc.gltf` 分发 | MIT，ThirdParty/UniGLTF-LICENSE.md |
| UniVRM 0.128.3 与 MToon | OpenUPM 的 `com.vrmc.vrm` 分发 | MIT，ThirdParty/UniVRM-LICENSE.txt |
| Unity 与官方包 | Unity 包管理器，根据 manifest 与锁文件解析 | 各包自带许可；不重新许可为 MIT |
| Newtonsoft.Json 集成 | Unity 官方 `com.unity.nuget.newtonsoft-json` 包 | 随包声明 |
| Letta Code 0.34.110 | npm 的 @letta-ai/letta-code 与上游 npm-shrinkwrap | Apache-2.0，应用包保留原 LICENSE 与依赖声明 |
| Node.js 22.23.4 | npm 的 node-bin-darwin-arm64 / node-darwin-x64 分发 | MIT 与 Node 合并许可，保留原 LICENSE |
| Git 2.56.1 / Dugite Native v2.56.1-1 | [GitHub Desktop 官方分发](https://github.com/desktop/dugite-native/releases/tag/v2.56.1-1)，固定二进制与源码摘要 | GPL-2.0；每套 Git 目录保留 COPYING 和 DUGITE-LICENSE.md；应用内 Sources 包含对应 Git 源码及 Dugite 构建脚本 |
| Letta 的间接依赖 | 固定 Letta 分发的依赖树，分别解析 darwin-arm64 / darwin-x64 | 各自许可原样保留；应用内 THIRD-PARTY-PACKAGES.json 列出包名、版本和路径 |
| macOS 系统字体与系统框架 | 运行系统提供 | 不在仓库中分发字体文件或系统 SDK |

本地 VRM 归档由 `Tools/dependencies.py` 从固定上游归档重建。脚本校验下载摘要、保留运行代码和许可并剔除未使用样例。无需从任何其他应用工程提取依赖。

自有样例的生成入口见 [开发指南](Development.md)。角色模型、服装、动作、声音和图像由用户导入时，权利仍属于相应作者；导入成功不代表获得再分发许可。内容包作者必须填写来源、作者和具体许可，并确认有打包权。

仓库不附带 Cubism Core、私有 SDK、商业角色或第三方角色包。贡献新的第三方依赖时应更新此表与对应许可，禁止以删除声明或修改文件名代替权属审核。

Letta、Node 和 Git 运行时只进入构建缓存和 macOS 应用的 Contents/Resources/LettaRuntime，不提交到源码仓库。Unity 构建钩子使用 Tools/bundle-letta-runtime.py 准备、核对架构、应用上游补丁、复制许可并嵌入。Git 作为独立子进程使用，其 GPL 许可保持不变，不重新许可为项目 MIT。Git 分发只保留 core 与 scalar，未分发可选 LFS/GCM。Sources/README.txt 说明对应源码版本与重建目录布局。详情见 [Letta 集成](Letta.md)。
