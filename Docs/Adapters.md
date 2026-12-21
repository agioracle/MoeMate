# 角色适配器接入约定

[Core 契约](../Packages/com.moemate.core/Runtime/Avatar.cs)不引用 Unity。当前 [VRM 实现](../Packages/com.moemate.vrm/Runtime/VrmImporter.cs)依赖 UniVRM，[宿主](../Assets/MoeMate/Desktop/Companion.cs)在启动时组装 AvatarSlot 和应用服务。保留 VRM 能力，不要求二维角色具备 Animator。

1. 新增独立 asmdef，引用 MoeMate.Core 与适配器自己的 SDK。Unity 接入包通过 UnityHost.AvatarFactory 注册 IAvatarImporter；非 Unity 宿主可显式组装应用宿主。当前桌面入口支持 VRM、.moe2d 和 .model3.json，后者需要授权 Cubism 后端。Probe 只做快速识别，LoadAsync 校验真实格式。失败抛出能向用户解释的错误。可用性、可选服务与注册生命周期见 [平台能力](Platforms.md)。
2. 二维适配器实现 ILayered2DImporter。LoadModelAsync 接受 IModelResources 和 model3.json 的相对路径。资源提供者负责限制模型目录、解析实际路径、拒绝越界链接和远端 URI、限制纹理及总预算。解码 .moc3、纹理、蒙版、动作、表情、physics、pose、HitAreas 的职责留给未来适配器。已有 ModelResources、Model3Importer 以及独立二维示例，接入方式和限制见 [架构与模块](Architecture.md)。
3. 返回隐藏的 IAvatarSession。Info 提供稳定指纹、来源、作者、许可、可选缩略图、警告、能力标记及 Channel 列表。Channel 描述参数、部件、表情、动作、命中区域和锚点的 ID、范围和默认值。映射依据模型声明，不能假设作者一定使用标准 ID。
4. 宿主在主线程提交候选并释放旧会话，取消或过期结果会被丢弃。适配器在返回前发生异常时负责清理所有已分配资源。Dispose 要可重复调用，不应抛异常。ApplyFrame 每帧接受秒、增量、屏幕方向注视、眨眼、口型、缩放、拖动与坐姿意图。视口以左下为原点。坐姿高度是从下边缘量起的归一化锚点。
5. Set 写入公开通道，Play 和 Stop 控制动作组、索引、循环与淡化，HitTest 和 TryAnchor 输出区域及锚点。优先采用实际像素蒙版，缺失时回退到适配器命中。用 Support 明确实际支持程度。动作会话可实现 Motion 包的 IAvatarMotionBank，原 VRM IMotionBank 作为兼容别名保留；Bind 后可通过 Play 播放 Idle、Drag、Seat、Walk、Sleep 的零基索引。未绑定或索引越界返回 Missing。参见 [VRMA](VRMA.md)。
6. 接入时运行相同的切换、坏包、取消、表情复位、透明命中和释放用例。确认删除可选适配器后，核心和 VRM 版本仍能编译。Cubism 还需单独验证渲染管线、运行时导入和发行许可。

## 悬停与适配提示

Core 的 `HoverOptions` 和 `HoverResponse` 管理角色级开关、停留、冷却及离区重触发，不依赖 Unity。`AvatarInfo.Interactions` 是独立于通用 `Feature` 的增量能力声明，旧适配器默认不参与悬停。`Warnings` 使用可本地化的提示文本。VRM 在完成运行时导入后，根据实际眼部绑定、手臂链和表情声明能力，不以存在一个 ExpressionKey 代替绑定可用性。Q 版能力表示支持比例调整，不保证所有外部服装的视觉效果。

适配器的 `HitTest` 可返回 `head` / `face`、`left`、`right`。桌面宿主经能力检查后，将激活的语义区域放入 `AvatarFrame.HoverRegion`；空值表示释放。`Touching` 仍只表示按住互动，优先于悬停。适配器负责相应的表现和中断；二维角色可以用表情回应，无需实现人形 IK。多角色共享帧不会传播悬停。未声明的能力保持不可用，模型适配菜单提供降级提示。

默认动作和悬停实现为本项目独立编写。Mate-Engine 的跟随分层、手部距离判断、渐入渐出和互动互斥机制用于行为参考；未引入其受限代码、动画或音画资源，也未增加 Animator、SDK 或原生 ABI 依赖。


平台可选实现 UnityHost 的 `IDesktopInteractionInput.InteractionBlocked`，在不暂停动画的面板中单独阻止悬停。旧 `IDesktopInput` 实现继续使用 `Paused` 降级，不要求增加成员。macOS 复用现有 71 个浮点值的原生输入数组，在索引 69 的输入标志增加 16 位；现有动画暂停值和低四位不变，未更改原生函数签名或数组长度。适配器在零动画增量收到悬停释放时也应清理接触，不能把输入取消依赖于动画时间推进。
