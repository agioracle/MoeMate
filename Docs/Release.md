# 发行检查

## 源码与权属

1. 运行仓库检查、模块检查与内容工具回归；确认无个人配置、日志、密钥、外部模型和临时构建。
2. 检查新增代码与资源的独立来源、许可、摘要和用途。MIT 仅覆盖本项目拥有的部分；第三方声明随相关产物分发。
3. 从干净检出执行构建；用真实独立应用验证角色导入、切换、失败恢复、面板、互动和退出。记录实际执行范围。
4. 导出 UPM、Creator SDK 和源码包，检查可重复性、归档完整性及解压后的快速入门。

## Letta 运行时

macOS 构建自动包含 Apple Silicon 与 Intel 两套 Node/Letta/Git 依赖。构建机需要 npm、Python、curl 与 Apple 构建工具准备缓存，最终用户无需安装或下载 Letta、Node.js、npm、Git 或 Xcode Command Line Tools。检查包内 manifest、THIRD-PARTY-PACKAGES.json、原始许可及 Git 对应源码归档，使用 Tools/release.py audit 验证应用签名、核心 Universal 二进制及两套 Node/Git 架构。保留 Git 目录内部相对链接，拒绝指向包外的链接。发行签名时需重新签署运行时内的 Mach-O 文件，再签署外层应用。构建脚本的临时签名不替代 Developer ID 和公证。

以全新个人资料，用 Tools/without-developer-tools.sh 禁用系统 Node/npm/Git、编译器和下载命令，设置 MOEMATE_NETWORK_SANDBOX=1 只允许本机模型网络。验证首次启动、记忆跨重启、角色隔离、人格往返、提醒、取消与断线恢复；确认实际 Node/Git 路径来自应用包，个人资料中未生成 runtime 或下载缓存。归档使用 ditto 保留链接，并对解压后的应用重复 audit 和启动检查。不要将个人 VRM 覆盖目录或模型权重加入应用。

## 二进制分发

macOS 本地 ad-hoc 签名只用于开发。公开发行前完成 Developer ID 签名、公证、staple、干净系统 Gatekeeper、安装升级卸载和用户资料保留检查。不要提供绕过系统保护的发行步骤。

Windows 本地跨平台构建不能代替真机：必须检查 DPI、IME、托盘、窗口命中、声音设备、睡眠恢复和驱动差异。授权 Cubism SDK、本地与云端真实服务、物理显示同步需要各自验收环境。

更新包应验证来源、完整性、版本、授权范围和回滚；完整性摘要不是作者授权证明。源文件或运行时改变后，旧二进制证据不能直接套用到新候选。

长稳、压力、性能与系统采集检查不属于默认功能回归；应单独记录场景、时长、环境和授权范围，不能用短时检查替代。
