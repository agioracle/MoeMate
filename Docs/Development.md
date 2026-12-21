# 开发指南

## 工作区

项目根目录直接包含 Assets、Packages 和 ProjectSettings，可由 Unity Hub 打开。Unity 版本固定在 ProjectSettings/ProjectVersion.txt；不要为整理目录更改主工程脚本后端。当前默认后端为 Mono。

```sh
bash Tools/native.sh
unity projects open "$PWD"
```

使用 Unity CLI 时按当前版本的 `unity commands --grep` 搜索命令。修改资源和场景优先使用 AssetDatabase 与 Editor 命令，保留 `.meta`。不要删除未知 GUID、重生成已有 GUID 或手工改写序列化场景标识。新功能与原生面板都需要同步检查中文、英文及控件尺寸。

## 扩展引擎

新增格式时实现 Core 的角色导入/会话接口，资源加载与渲染放在独立模块。注册 Unity 适配器并实现能力查询。保持 Core 无 Unity 类型，平台服务通过 Application 接口注入。不要要求二维后端伪装成人形 Animator，也不要在宿主中硬编码某个商业 SDK 的内部类型。

新增平台能力时提供可查询的支持状态与用户可理解的降级。独立窗口、文件选择、音频和原生面板不能因为某个平台无实现而抛出未处理异常。新服务默认关闭，错误与取消应可恢复。

## 导出模块和源码

```sh
python3 Tools/upm.py
python3 Tools/creator-sdk.py
python3 Tools/source.py --output Builds/Source
```

UPM 输出在 Builds/UPM；创作 SDK 是单独的归档；源码包包含固定源文件与依赖清单。导出不会包含 Library、Builds、Evidence、个人资料或私有 SDK。包版本变化时同步内部依赖和文档；不能以更换文件名代替 API 迁移方案。

## 自有样例生成

`Tools/mascot.py` 生成默认 Orbit VRM，`Tools/character-samples.py` 从同一自有几何生成带纹理的 VRM 0.x 样例。`motion-samples.py`、`prop-sample.py` 和 `garment.py` 生成动作、饰品和服装示例。修改生成逻辑后重新生成、校验 GLB/VRM，通过真实导入检查，并在审核来源后更新 ResourceInventory 中的摘要；不能批量信任未知素材。

[构建与测试](BuildAndTest.md)说明验证入口；[贡献规范](../CONTRIBUTING.md)说明命名、资源权属和提交要求。

## macOS Agent 运行时

macOS 构建钩子使用 npm、Python 和 curl 准备固定的 Node.js 22.23.4 / Letta 0.34.110 / Git 2.56.1 缓存，再将 arm64 与 x64 依赖、许可、Git 对应源码和清单嵌入应用 Resources。开发构建机需要 npm 与 Apple 构建工具，最终用户无需安装或下载 Letta、Node.js、npm、Git 或 Xcode Command Line Tools。

```sh
python3 Tools/bundle-letta-runtime.py prepare
```

缓存位于 Builds/LettaRuntime，版本一致且源码摘要匹配时可离线复用。不要将缓存加入 Git 或 Unity Assets。构建脚本对 Intel Node/Letta 依赖采用 npm 跨架构安装，对 Dugite 二进制和对应源码校验固定 SHA-256，并用 lipo 核对 Node 和 Git 架构。Git 内部相对链接必须保留，复制运行时或 app 时使用支持保留链接的工具。构建后使用 Tools/release.py audit 检查签名和 Universal 核心组件。正式发行仍需 Developer ID 与公证，见 [发行检查](Release.md)。
