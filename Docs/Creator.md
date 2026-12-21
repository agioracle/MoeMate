# 创作者快速入门

在空目录解压 MoeMate-Creator.zip。命令行需要 Python 3.10 或以上，示例可离线使用。先在解压目录中运行以下命令。

```sh
python3 Tools/moepack.py build Samples/Props/pack.json ring.moepack --rights-confirmed
python3 Tools/moepack.py check ring.moepack
python3 Tools/moepack.py preview ring.moepack ring.svg
python3 Tools/moepack.py --root LibraryTest install ring.moepack --grant accessory
python3 Tools/moepack.py --root LibraryTest list
```

打开 ring.svg 检查点云轮廓。LibraryTest 与播放器的正式库隔离。在 MoeMate 中打开「衣橱 → 扩展包 → 导入」，选 ring.moepack，核对来源，确认类型并安装。点详情中的应用，角色头上应出现莓果圆环。更换角色时可独立应用。重复安装先移除原条目或增加版本号。

## 两种图形界面

- macOS 桌宠里打开「衣橱 → 扩展包 → 创建扩展包」，选素材，检查预览，填写包 ID、版本、作者、来源和许可。饰品选挂点，语音选触发事件。确认有权导出再保存。导出后进入安装前复查。
- Unity 6000.3 项目中将解压后的 Assets 和 Tools 合并到项目根目录，无需导入 VRM 插件。用 MoeMate → Creator Studio，选择素材类型，打开文件检查。骨骼数为已映射的人形关节，弹簧组按 VRM 版本读取。三角面按三角列表计算，≤ 80000 为低、≤ 120000 为中，以上为高。分档仅作预算提示。检查后修改过文件须重新选取。缩略图是采样点或波形，材质和动画效果请装回桌宠检查。

## 替换成自己的内容

复制 Samples/Props 或 Samples/Clothing，修改 pack.json。id 使用小写字母开头，可含数字、点、短横线，共 2 到 63 个字符。version 用三段数字。entry 是与清单同目录的文件名，主名为 1 到 80 个英文字母、数字、短横线或下划线。author、source、license 均须填写。自有作品也要明确说明授权范围。只有确有打包权时才传 --rights-confirmed。需要依赖时用命令行在清单添加 "requires":{"studio.base":"1.0.0"}，先安装依赖。

| kind | 示例或输入 | 用法 |
|---|---|---|
| accessory | Samples/Props/BerryRing.glb | 无蒙皮，bone 默认 Head，可选 Neck、Chest、Spine、Hips、左右手足或肩 |
| garment | Samples/Clothing/Capelet.glb | 使用标准人形关节名的蒙皮 GLB |
| motion | Samples/Motions/Greeting.vrma | VRMC_vrm_animation，应用后加入待机池 |
| model | 自有 VRM 0.x 或 1.0 | 内嵌资源，含 Hips 和 Head 映射 |
| voice | 自录 hello.wav | PCM16 单或双声道，8–48 kHz，不超过 10 秒和 2 MiB |

## 语音事件

macOS 桌宠内的本地制作和安装不需要 Python。Unity 创作面板和命令行仍需要 Python。单文件模式选择 WAV，导出时选事件。命令行单文件模式将文件主名设为下列事件之一，大小写须一致。

```text
hello head hand left right shoulder drag release food toy sleep wake dance seat walk idle bubbleOpen bubbleClose randomStream alarm alarmStream chat chatStream minecraft minecraftStream menuStartup menuOpen menuClose menuButton menuToggle menuSlider menuDropdown
```

需要多个事件或同一事件有多份样本时，复制 Samples/Voice/voices.json，在同级放入清单列出的自有 WAV。示例不附音频。选择「创建扩展包 → 语音」，打开 voices.json。检查文件数和规则数，确认来源、授权范围后保存。在复查页安装并应用到角色。停用包后引用会保留，启用可恢复。命令行制作时在 pack.json 中设 kind 为 voice，entry 为 voices.json。

清单版本为 1。每条规则需要 trigger 和 file。可选 weight 为 1 至 100 的整数，chance 为 0 至 100 的整数，volume 为 0 至 1，cooldown 为 0 至 86400 秒。enabled 和 layer 使用布尔值。可按 state、style 和 personality 筛选。最多 128 条规则，引用同目录内的文件，总计不超过 16 MiB。多文件包的唯一入口为 voices.mmv，要求内容引擎 1.1.0。旧单文件包保持原格式。

每包一种载荷。GLB 限 16 MiB，其余受总上限 256 MiB 约束。只接收内嵌数据。包为不压缩的 ZIP，仅含 manifest.json、入口文件和 preview.svg，请通过工具重建，手动修改会导致摘要或预览不匹配。SHA-256 只用于完整性检查。仅可再分发具有明确授权的内容；本仓库自有示例采用 MIT。
