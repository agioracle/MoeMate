# Letta 本地 Agent

MoeMate 使用固定版本 Letta Code 0.34.110 的 Local Backend 与 App Server。每个角色身份绑定独立 Agent，记忆由 Letta MemFS 管理，通过官方 write_memory_file 接口提交并刷新上下文。现有语音、动作、提醒和设置保存系统继续使用。

## 自动模式

在对话设置中启用 **本地 Agent / Local Agent**，保留原来的 OpenAI 兼容或 Anthropic 协议、完整模型 API 地址和模型名。MoeMate 使用包内运行时启动本地服务，并通过官方 connect_provider 接口复用模型配置。无需另外填写 Letta 地址或登录 Letta 账号。

macOS 应用内置 Node.js 22.23.4、Letta 0.34.110、Git 2.56.1 和对应依赖，Apple Silicon 与 Intel 运行时分别位于 Contents/Resources/LettaRuntime。首次使用无需安装或下载 Letta、Node.js、npm、Git 或 Xcode Command Line Tools。运行数据和凭据仍保存在个人资料目录，不写入应用包。应用内运行时缺失或版本不兼容时提示重新安装，不回退到系统 Git 或 npm 下载。

开发者构建时需要 npm、Python、Apple 构建工具和网络来准备固定依赖，完成准备后可复用缓存离线构建。Unity 的 macOS 构建钩子自动准备、嵌入和临时签名运行时。Editor 模式仍可使用原有自动安装路径；该开发模式需要开发者自行提供 Git。运行时与模型权重均不提交到源码仓库。模型服务需要用户自行提供。

包内 Git 来自 GitHub Desktop 的 Dugite Native v2.56.1-1，仅包含 Git core 和 scalar，不包含 Git LFS、Git Credential Manager 或它们的 .NET 依赖。服务显式设置包内 Git 的 PATH、GIT_EXEC_PATH、GIT_TEMPLATE_DIR 和 GIT_CONFIG_SYSTEM，保留相对链接、命令助手和模板目录。原始许可和对应 Git 源码、Dugite 构建脚本归档随应用分发，见 [第三方声明](ThirdParty.md)。

启用设置后以及下次应用启动时预启动服务。服务异常退出后，下次请求会自动重启。关闭 Agent 模式或退出应用时结束 MoeMate 自己启动的进程。应用崩溃后的孤立进程退出使用 Letta 上游的父进程检测。不同角色共用当前个人资料的服务，独立应用实例拥有各自服务与数据目录。

服务仅监听回环地址，使用随机认证令牌、稳定端口和个人资料目录的排他锁。不会终止或自动接管端口上的其他服务。若原端口被占用，显示冲突错误并保留绑定数据。

兼容首版手动模式。关闭 Local Agent，选择 API 的 Letta local 并填写 `ws://127.0.0.1:4500/ws`，可连接用户自行启动的服务。手动服务的生命周期由用户管理。

## 模型配置与凭据

自动模式将 OpenAI 完整地址的 `/chat/completions` 后缀或 Anthropic 地址的 `/v1/messages` 后缀转换成 Letta 所需的 base URL，保留路径前缀。通过 Letta 发现可用模型并精确匹配原模型名。切换模型后更新同一 Agent，保留身份与记忆。Provider 必须支持相应接口和工具调用。

普通对话和本地 Agent 共用当前个人资料中的 api-credentials.json，按完整 API 地址和协议分别持久保存密钥。界面统一标注 **API 密钥（本地保存）**，重启后自动复用，输入框只显示已保存提示、不回填明文。输入新密钥并保存会替换旧值；留空保留现有值。切换地址或协议不会向新服务发送原服务的密钥，返回原配置后可继续使用其已存密钥。

首次读取会将固定 Letta 版本 auth.json 中地址及协议匹配的旧 Provider 密钥迁移到统一凭据文件。“忘记密钥”删除该连接的已存值，并清理 Letta 中相应 Provider；凭据文件保留空记录以阻止旧 Provider 文件重新导入已删除的密钥。本地 Agent 显式使用统一凭据源，不再静默复用已遗忘的旧 Provider 密钥。

凭据文件以原子替换方式保存，不生成包含旧密钥的 .bak；macOS 文件权限为 0600。该文件和 Letta Provider 凭据仍是本机文件保存，不提供系统钥匙串加密。密钥不会写入 desktop.json、命令行、诊断日志或角色记忆。语音服务密钥仍保持原来的会话保存方式。

本地状态不代表模型推理离线。云端模型会收到请求上下文。切换自动 Agent 模式不会安装或改变用户的模型服务，也不会自动下载模型权重。

## 记忆与角色

角色 BindingKey 对应的 Agent 和主会话绑定保存在当前个人资料目录的 agents 子目录。Letta 状态位于 letta/config。保留两者即可在重启后恢复身份。角色人格与已有 Agent 的 persona.md 双向同步，保留原 Agent ID 和记忆。同步发生在保存设置、打开对话设置、发送请求前以及回复完成后。以绑定文件中的上次同步内容为基准，本地单独修改时提交到 Letta，Agent 单独修改时回写现有角色设置，并通过官方 conversation_recompile 和一次性人格变更上下文通知刷新当前会话人格，保留会话历史。设置面板已打开时同步更新未编辑的人格字段，保留用户尚未保存的输入。

双方同时修改时保留两个版本，设置中显示 Agent 版本，并提供“保留本地人格”和“采用 Agent 人格”。本地保存失败不会推进同步基准，下次可以重试。首次连接旧绑定且两边人格不同、又没有同步基准时同样进入冲突选择，不静默覆盖。离线编辑保存在本地，服务恢复后再次同步。更换模型不更换 Agent。

两个角色拥有独立 Agent 和记忆目录。新会话可以沿用同一角色记忆。内置演示角色使用 demo 身份。清空聊天只清除界面缓存，不删除 Letta 会话和长期记忆。彻底删除记忆仍需在 Letta 中管理 Agent 和记忆历史。

## 提醒与任务生命周期

发送“40 秒后提醒我休息”，Agent 调用 start_timer，经验证后复用 ClockEntry 和 SettingsStore 保存。保存失败回滚，同一工具调用 ID 重试不会重复创建。既有提醒调度负责到时提示，模型停止后已保存提醒仍可运行。提醒列表属于当前 MoeMate 实例共享设置。

关闭聊天面板后当前请求继续，Stop 按钮取消。切换角色、发送新请求、关闭 Agent 模式和销毁宿主会结束当前请求。首版不提供并行后台任务列表。

活动回合中断线后显示失败，不自动重发用户消息。下一次请求会重启失效服务、恢复角色绑定、确认中止未完成回合，再开始新输入。已落盘副作用保留。此恢复机制不承诺续跑中断回合。

每次输入使用官方 terminal_consumer_id，结束事件按消费者匹配并发送 turn_finished_ack；待确认消费者随角色绑定保存。旧回合的结束通知可在取消确认或重连后迟到，不能据到达顺序结束当前请求。回复片段按 run_id 收集，避免旧回合文字混入新回复。

## 验证入口

Tools/check-letta.sh 使用 Unity 附带的 .NET 编译生产适配器和测试宿主。默认确定性 WebSocket fixture 需要 Node 的 ws 包，可通过 NODE_PATH 指定依赖。

```sh
NODE_PATH=/path/to/node_modules bash Tools/check-letta.sh
bash Tools/check-letta.sh --managed /path/to/prepared-runtime
bash Tools/check-letta.sh --real /path/to/prepared-runtime http://127.0.0.1:11440/v1/chat/completions qwen3:4b
python3 Tools/check-api-credentials.py --app /path/to/MoeMate.app --out Evidence/ApiCredentials
MOEMATE_NETWORK_SANDBOX=1 bash Tools/without-developer-tools.sh Evidence/offline-check bash Tools/check-letta.sh --real /path/to/app/Contents/Resources/LettaRuntime/darwin-arm64 http://127.0.0.1:11440/v1/chat/completions qwen3:4b
```

最后一项在 macOS 禁用系统开发工具和下载命令，并通过 Seatbelt 只允许本机 IP 网络。它不更改本机 xcode-select 配置，也不卸载用户工具；.NET 验收宿主使用 IPv4 以匹配沙箱 localhost 规则。模型须已在本机运行。

随包验收中的 prepared-runtime 应使用 Tools/bundle-letta-runtime.py prepare 生成的 darwin-arm64 或 darwin-x64 目录，同时包含 Node、Letta 和 Git。仅有 node_modules/node 和 node_modules/@letta-ai/letta-code 的 npm 安装目录只适合开发模式测试，仍需开发者提供 Git，不能代替随包验收。省略 managed 的运行时参数会测试开发模式自动下载。默认 fixture 是协议测试，不代表模型记忆质量。managed 使用真实 Letta 验证安装、服务复用、排他所有权、重启和退出清理。

real 使用真实模型生成随机私密项目代号，检查模型写入实际 MemFS 文件，停止并重启服务，然后在新会话中验证回忆。另测角色隔离、提醒落盘、活动请求取消和断线重连。模型和真实回答在本地 Evidence 中记录，不使用固定模型答案冒充推理。

check-api-credentials 使用包内 Node 启动本地 HTTP 认证 fixture，连续启动实际 macOS 应用三次，检查普通对话和真实 Letta 后端发出的认证请求。覆盖首次保存、重启复用、修改、忘记、删除后重启及重新配置，并核对文件权限、日志和普通设置中无密钥。全部使用合成测试密钥，不是付费云端或模型质量验收。

macOS Player 另提供 `-desktopTrace -instance <isolated-name> -motionCheck letta -lettaRuntime <prepared-runtime> -lettaModelEndpoint <loopback-chat-endpoint> -lettaModel <model>` 诊断入口，覆盖真实聊天展示、关闭面板后继续、提醒响铃、Stop 与后续请求。仅用于隔离个人资料，不指向日常资料。EditMode 覆盖配置兼容、地址转换和提醒持久化。

实际验收环境、结果与已知限制见 [验收记录](LettaValidation.md)。

## 上游边界

运行时使用 runtime_start、input、connect_provider、list_models、update_model、disconnect_provider、write_memory_file、external_tool_call_response、abort_message 和 turn_finished。仅开放 update_user_memory、update_persona、start_timer、list_reminders 四个角色工具，沿用 Letta 的 standard 授权握手自动允许这四个已启用的能力，其他工具请求停止并显示错误。

update_user_memory 和 update_persona 使用 Letta 官方提交接口更新当前角色的 human.md 和 persona.md，固定角色 ID 和路径，并保留版本历史。模型无需调用 Shell、Git 或通用文件写入工具。每次新回合由 Letta 编译已提交记忆。其他工具审批尚无桌面交互界面。Windows 提供配置开关与进程启动路径，本轮仅打包 macOS 运行时，Windows 发行仍需另行处理和真机验收。

参考 [App Server 生命周期](https://docs.letta.com/self-hosting/app-server/protocol-lifecycle)、[External Tools](https://docs.letta.com/self-hosting/app-server/external-tools)、[模型配置](https://docs.letta.com/configuration/models) 和 [Letta Code 源码](https://github.com/letta-ai/letta-code)。升级固定版本后重新运行这些验证。
