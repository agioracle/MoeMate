# Letta 本地 Agent 验收记录

本轮使用 Letta Code 0.34.110、Node.js 22.23.4、Git 2.56.1（Dugite Native v2.56.1-1）、Unity 6000.3.29f1，在 macOS Apple M1 Pro 上验证。真实模型为 Qwen 官方 Qwen3-4B 的 Q4_K_M GGUF，通过独立回环端口的 llama.cpp 提供 OpenAI 兼容接口。日常个人资料和现有 qwen2.5 配置保持原样。

## 人格双向同步

| 项目 | 结果 |
|---|---|
| 已有 Agent 本地人格更新 | 保留 Agent ID，提交 persona.md，当前会话使用新设定 |
| Agent 回写 | 真实模型调用 update_persona，内容同步到现有角色设置并保存 |
| 重启 | 服务重启后保留 Agent ID、同步基准和人格，模型继续使用新人格 |
| 多角色 | 第二角色人格与第一个角色独立 |
| 并发修改 | 本地和 Agent 同时修改时保留双方内容，明确选择本地或 Agent 版本 |
| 旧绑定迁移 | 没有 personaBase 的绑定保留原身份和扩展字段，不静默覆盖不同人格 |
| 本地写入失败 | 不推进同步基准，下一次可以重试 |
| 会话更新 | 官方 conversation_recompile 与一次性上下文通知共同更新人格，保留会话历史 |
| 通知恢复 | 待发送的人格变更通知跨客户端重启保留，成功回合后清除 |

真实模型的人格往返、隔离、重启和冲突选择测试已通过。小模型可能在回答中沿用历史设定，只有更新文件不足以保证行为切换，因此同步后显式重编译当前会话，并发送一次性变更上下文。

桌面验收比对本地人格与 Letta 实际提交的人格文件。模型可能省略测试用的字面标记，不以复述固定标记代替文件内容一致性验证。

## 内置运行时

macOS Universal 应用包含 darwin-arm64 和 darwin-x64 两份固定 Node/Letta/Git 运行时。构建脚本使用 npm 分发及 Letta 上游补丁，Dugite 使用固定摘要的官方二进制归档。保留原始许可和间接依赖声明；Git 对应源码与 Dugite 构建脚本归档随包提供。运行状态和凭据写入用户资料目录，应用资源只读。包内缺失或不兼容时不回退到系统 Git 或 npm 下载。

验收脚本 Tools/without-developer-tools.sh 用拒绝执行的替身屏蔽系统 Git、Node、npm、npx、xcrun、xcodebuild、clang、gcc、curl 和 wget；设置不存在的 DEVELOPER_DIR，苹果系统 Git 的负面对照确实失败，未更改本机 xcode-select。Seatbelt 禁止访问外部 IP，仅允许 localhost 的模型和服务；外部 IP 负面对照返回 EPERM。两套运行时均通过该环境中的真实 Letta 启动、复用、所有权冲突、重启、退出和真实模型闭环。测试宿主禁用 .NET IPv6 映射，以匹配沙箱的 localhost 规则；这是验收环境设置，不修改应用网络行为。

两套 Git 各 11 个 Mach-O 文件只链接 macOS 系统库，不引用 Xcode、Command Line Tools 或 Homebrew。arm64 Git 的最低系统版本为 11.0，x64 为 10.15，均低于应用的 macOS 12.0 要求。每套保留 148 个包内相对链接，归档保留链接；外部或不受支持的链接会被发行审计拒绝。Git core 与 scalar 随包提供，未分发可选 LFS/GCM。

源代码层仅保留准备和打包脚本，运行时、模型权重和构建缓存不进入 Git。应用约 1.2 GiB，保留 Letta 的完整依赖以维持 Universal 支持。

## 回归范围

- Unity EditMode 共 138 项全部通过。
- 协议测试覆盖人格往返、冲突选择、旧绑定迁移、失败重试、一次性通知、记忆提交、授权续跑、提醒去重、取消和断线恢复。
- 同一资料重启复测曾暴露旧回合 cancelled 事件迟到、误结束下一回合的问题。现使用官方 terminal_consumer_id / terminal_consumer_ids 关联每次输入和结束事件，持久化待确认消费者，发送 turn_finished_ack，并按 run_id 隔离回复。确定性 fixture 会在重建客户端后注入旧回合结束事件和迟到文字，验证确认旧事件且不污染新回复；真实模型回归也通过。
- 随包准备的运行时在真实 Qwen3 下重新验证了跨重启新会话记忆、角色隔离、提醒落盘、取消和强制终止服务后的恢复。
- macOS Player 使用全新隔离资料和受限 PATH，验证包内运行时路径、人格实际文件往返、关闭面板后继续、提醒响铃、Stop 丢弃迟到回复和下一轮恢复。同一资料在修复取消竞态后复测通过，只有一个原 Agent，未在个人资料内下载运行时。包内 Git 对实际记忆仓库的提交历史和 fsck 验证通过。
- 实际交付 ZIP 使用 ditto 解压后，签名、架构、Git 相对链接、对应源码摘要、执行权限及完整应用目录摘要与原应用一致。解压后的 Apple Silicon 原生应用和 Rosetta 下的 Intel 完整应用均以全新资料通过真实模型桌面验收，分别选择 darwin-arm64 / darwin-x64 运行时，资料目录没有 Node/npm 安装树或运行时下载。首次运行后应用资源摘要保持不变。
- macOS 构建成功，零错误、零警告。应用、包内 Node 与其他 Mach-O 文件使用开发临时签名，release.py audit 核对签名及架构。

模型 SHA-256 为 `7485fe6f11af29433bc51cab58009521f205840f5b4ae3a32fa7f92e8534fdf5`，与官方模型仓库匹配。

## 边界

真实推理使用单个 4B 模型，属于受控功能验收，不代表所有模型的记忆或人格表达质量。OpenAI/Anthropic 付费云端和真实 Intel Mac 尚未验收，Intel 运行时验证使用 Rosetta。Windows 运行时没有随包分发。

最终用户无需安装或下载 Letta、Node.js、npm、Git 或 Xcode Command Line Tools，模型服务仍由用户提供。本轮在已有开发工具的 Mac 上通过禁用系统工具和禁止外部 IP 网络完成依赖隔离验收，未另装全新 macOS。尚未完成 Developer ID 签名、公证或 Gatekeeper 干净系统分发验证。

一次同时进行模型回归和压缩归档的 Apple Silicon 桌面复测记录了 Audio HAL underrun；该次提醒播放和全部断言仍通过。随后单独运行的解压版 Apple Silicon 和 Intel 桌面验收均未出现该日志。它不属于 Letta 启动或 Git 依赖失败，不能据此宣称长时间音频稳定性已验证。

断线恢复可安全开始后续回合，不自动重发或续跑中断请求。已保存提醒不会因取消而撤销。同步失败时本地配置保留，服务恢复后重试。

详细日志、结果和构建记录位于本地 Evidence/LettaGitAcceptance 与 Evidence/LettaGitUnity，不进入源码发行包。早先不含 Git 的验证保留在 Evidence/LettaBundledAcceptance 与 Evidence/LettaBundledUnity。配置与复现步骤见 [Letta 集成](Letta.md)。

交付产物为 Builds/MoeMate-Letta-Git.app 和 Builds/MoeMate-Letta-Git-macOS-universal.zip，附带 .zip.sha256 校验文件。应用约 1.2 GiB，ZIP 约 388 MiB；依赖版本、签名与归档摘要见本地 Evidence/LettaGitAcceptance/delivery-audit.json，完整验收矩阵见 summary.json。该产物使用开发临时签名，尚非已公证的公开发行版本。

## 统一 API 密钥持久保存补充验收

普通对话与本地 Agent 已共用个人资料内按地址、协议区分的凭据文件。新增八项 EditMode 测试，总计 146 项全部通过，覆盖重启、修改、留空保留、忘记、地址/协议/资料隔离、旧 Letta 密钥迁移、旧密钥不复活、无备份残留、保存失败和损坏文件保护。最终 review 新增测试先复现了版本号溢出及旧凭据结构错误导致的异常，修复后完整回归通过；损坏的统一凭据文件保持不覆盖，损坏的旧配置允许重新输入有效密钥。21 项 Letta 协议检查继续通过，Windows 条件编译通过。

重新构建的 macOS 应用零错误、零警告。Tools/check-api-credentials.py 用本地 HTTP 认证 fixture 和合成密钥，连续启动实际应用三次，并调用真实 Letta 后端。11 次认证请求覆盖普通对话和 Agent 的首次保存、重启复用、替换、删除后不使用旧值、再次重启及重新配置。全部通过；密钥未进入 desktop.json 或日志，凭据文件权限为 0600，无旧值 .bak。另通过 Letta 官方 Provider 接口验证显式删除不再复用旧凭据。

该验证属于认证与持久化闭环，不是付费云端或模型推理质量验证。记录位于本地 Evidence/PersistentApiKeys，最终 review 的记录位于其 Review 子目录，更新后的开发应用为 Builds/MoeMate-Persistent-API-Reviewed.app；此前 ZIP 不包含本节后续修改。
