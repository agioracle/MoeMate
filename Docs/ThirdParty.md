# 依赖与素材来源

| 内容 | 来源 | 许可 / 处理 |
|---|---|---|
| MoeMate 代码、Orbit/Puff、动作/GLB 示例 | 本仓库源码与生成器 | MIT，保留 LICENSE |
| UniGLTF 0.128.3 | OpenUPM 的 `com.vrmc.gltf` 分发 | MIT，ThirdParty/UniGLTF-LICENSE.md |
| UniVRM 0.128.3 与 MToon | OpenUPM 的 `com.vrmc.vrm` 分发 | MIT，ThirdParty/UniVRM-LICENSE.txt |
| Unity 与官方包 | Unity 包管理器，根据 manifest 与锁文件解析 | 各包自带许可；不重新许可为 MIT |
| Newtonsoft.Json 集成 | Unity 官方 `com.unity.nuget.newtonsoft-json` 包 | 随包声明 |
| macOS 系统字体与系统框架 | 运行系统提供 | 不在仓库中分发字体文件或系统 SDK |

本地 VRM 归档由 `Tools/dependencies.py` 从固定上游归档重建。脚本校验下载摘要、保留运行代码和许可并剔除未使用样例。无需从任何其他应用工程提取依赖。

自有样例的生成入口见 [开发指南](Development.md)。角色模型、服装、动作、声音和图像由用户导入时，权利仍属于相应作者；导入成功不代表获得再分发许可。内容包作者必须填写来源、作者和具体许可，并确认有打包权。

仓库不附带 Cubism Core、私有 SDK、商业角色或第三方角色包。贡献新的第三方依赖时应更新此表与对应许可，禁止以删除声明或修改文件名代替权属审核。
