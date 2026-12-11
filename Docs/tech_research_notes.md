# 技术调研备忘录（Unity 6 URP 2D × Emberwick 多 Pass 管线 × `team` 多 Agent 协同）

> 本文档固化前期所有已验证的技术调研结论，作为后续**改写多 Agent 提示词**、**编写正式设计文档**与**工程落地**的统一技术基线，防止跨轮次或上下文压缩丢失关键细节。

---

## 1. 像素美术防“AI 味”硬性技术护栏（核心视觉铁律）

结合《王国：两位君主》（大场景/天空/水面）、《渎神 Blasphemous》（人物造型与冷冽厚重像素质感）、《死亡细胞》（动作模组流畅度）以及 `@xikhar` 的 **Emberwick / `pixelcore`** 规则：

- **固定低分虚拟分辨率 + 整数放大**：原生虚拟渲染分辨率锁定在 **`640×360`（16:9 整数缩放，与《渎神》和 Emberwick 同级）**，全画面严格统一像素栅格尺寸（**Zero Mixels**）。
- **人物美术铁律 = 《渎神（Blasphemous）》写实冷峻像素标准**：
  - **写实修长比例（6–7 头身，约 64–72 逻辑像素高，占屏高约 18–20%）**：严禁 3.5 头身 Q 版卡通大头或廉价喜剧表情/胡子脸！
  - **冷冽金属高光 + 干涸血红织物**：角色装甲以冷银灰、做旧黑铁、氧化青铜的硬朗点状高光塑造宗教史诗厚重感，配低饱和暗绯红破损披风/腰带，兵器修长锋利（具冷峻神圣杀意），所有敌兵同样保持修长阴郁、覆面/战盔剪影的压迫感。
  - **动作驱动 = 《死亡细胞》级丝滑帧节奏**：以《渎神》的人物造型与像素体量，跑《死亡细胞》级高速取消、涂抹帧（Smear Frames）与流畅衔接。
- **场景与大氛围铁律 = 《王国：两位君主》无黑线厚涂像素**：
  - 天空、云层、远景峭壁、建筑与水面保持无粗漫画黑边、干净负空间与分时代锁定色板（约 64–72 色色阶），避免杂乱碎石噪点与廉价灰度渐变。
- **Unity `TextureImporter` 强制规范**（通过 `AssetPostprocessor` 自动执行）：
  - `textureType = TextureImporterType.Sprite`
  - `filterMode = FilterMode.Point`
  - `textureCompression = TextureImporterCompression.Uncompressed`（保护法线向量与色阶，防止色带压缩失真）
  - `mipmapEnabled = false`
  - `spriteMeshType = SpriteMeshType.FullRect`
  - 全项目统一基准 `Pixels Per Unit (PPU)`（如 `16` 或 `32`）。

---

## 2. 《死亡细胞》级流体动作与打击手感管线

### 2.1 动画与法线受光生产路线
- **高帧率极简剪影 + 逐帧法线贴图（`_NormalMap`）**：借鉴 Motion Twin 的 3D-to-2D 零抗锯齿光栅化思路（或模块化/骨骼分件 + 自动化逐帧烘焙），为角色与关键敌人同步生成 **Albedo + `_NormalMap` + 自发光 `_MaskTex`**，通过 Sprite Editor 的 Secondary Textures 挂载，使平涂像素角色在火盆、斩击与体积光下呈现动态立体高光与边缘轮廓光。
- **Pose-to-Pose 动画节奏 + 涂抹帧（Smear Frames）**：
  - 攻击严格区分 **蓄力前摇（Anticipation）→ 极速爆发帧（Active + 宽幅拉伸涂抹弧光）→ 惯性收招（Recovery）**。
  - 次级程序化运动：披风摆动/残影拖尾、击中微弹退、受击白色/血红闪帧（Hit Flash）均由代码/Shader 实时驱动，不死绑在静态贴图上。

### 2.2 打击手感（Game Feel）必配指标
- **顿帧（Hitstop）**：轻击 2–4 帧、重击/破盾/斩杀 5–8 帧，仅冻结攻防双方与刀光特效（或极低 `timeScale`），同时保留镜头微震与火花爆发。
- **分级镜头震动（Pixel-Safe Camera Shake / Cinemachine Impulse）**：
  - **远景大炮/舰队齐射**：炮口闪光 → 随距离延迟抵达的低频沉重镜头摇晃（Trauma Shake）+ 同步触发水面同心冲击波纹；
  - **早期火枪/近距爆炸**：短促高频定向后坐力抖动；
  - **近战招架/重斩/神权终结**：沿攻击矢量的定向微震（与 Hitstop 联动）。
  - *像素防闪烁约束*：镜头震动偏移必须做整像素吸附或后缩放阶段叠加，避免引起像素边缘亚像素抖动（Sub-pixel Shimmer）。
- **输入宽容度**：**输入缓冲（Input Buffering，约 100–150ms）**、**土狼时间（Coyote Time，约 80–120ms）**、**闪避/跳跃取消后摇窗口（Cancel Window）**，保证像《死亡细胞》一样指哪打哪、零黏滞感。
- **物理架构（Unity 6 规范）**：严格使用 `Physics2D` / `Rigidbody2D.linearVelocity`（禁用已废弃的 `.velocity`），配合单向平台（`PlatformEffector2D`）与多层垂直关隘（悬崖/残墙/双层木架梯道），闪避无敌帧期间忽略敌人碰撞层实现丝滑穿身。

---

## 3. Emberwick 7 层深度与 11-Pass 光影 → Unity 6 URP 2D Render Graph 映射

### 3.0 视觉与场景搭建双铁律（已确认锁定）
- **画风与角色标准 = `v4`**：严格统一低分粗像素栅格（`480×270` 整数缩放）、无黑线极简剪影，严禁 AI 细碎五官与高分噪点。
- **立体关卡标准 = `v3` + 严禁“丢整张大图贴图敷衍”**：
  - 关卡必须用 **Unity 2D Tilemap + Rule Tiles（自动拼边）** 搭配 **像素对齐的模块化结构套件 Prefab** 真正搭出来（崖壁/石阶/残门/单向木架平台/可攀爬梯子/带实时点光源与粒子的火盆/Shader 随风飘动的战旗）。
  - 所有地形 Tilemap 自动合并 `CompositeCollider2D` 与 `CompositeShadowCaster2D`；垂直平台用 `PlatformEffector2D` 实现自由上跳与下穿，确保任意多时代关卡都能快速拼装、真实受光、精确碰撞，绝不做“整图贴片 + 隐形空气墙”。

### 3.1 7 层显式深度栈 + 战场演出导演系统（Battlefield Stage Director）
背景与底带不是死图片，而是由统一的 **时间轴/事件驱动导演系统（`BattlefieldStageDirector`）** 与 **世界微物理耦合系统** 控制的活舞台：
1. **`sky`（实时 Shader 天空 + 动态天气状态机）**：支持平滑切换晴暮 / 灰烬风暴 / 暴雨（联动雨滴像素线、水面涟漪密度与环境光压暗）/ 阿瑞斯血月日蚀 / 闪电瞬间照亮 `bg3..bg1` 剪影。
2. **`bg3`（极远巨构与远程炮火层）**：卡利德罗莫斯峭壁、远方城邦/战舰/炮阵，支持**脚本化演出事件**（如远处大炮/投石机齐射：炮口强瞬时闪光 → 随风飘散的像素硝烟团 → 延迟低频炮声 + 镜头微震 → 炮弹/火箭弧线划过天空，甚至衔接到 `play` 层的红圈预警落点）。
3. **`bg2`（中远景动态战火层）**：林线、燃烧攻城塔、硝烟粒子与远方交战剪影。
4. **`bg1`（近景建筑与氛围层）**：残门、飘动战旗、火盆、热泉蒸汽缕。
5. **`play`（v3 级多层垂直战斗主平面）**：Tilemap + 模块化木架/梯道/残墙 + 角色/敌人 + 2D 动态光与斩击特效；**火炮与早期火枪（火绳枪/手铳）物理反馈规范**：开火瞬间触发 1–2 帧高亮度 `Point Light 2D` 炮口/枪口闪光（同时照亮周边剪影与水面反光）+ 后坐力微退 + 火星飞溅 + 随场景风场飘散缓消的体积感像素硝烟团。
6. **`era_bottom_band`（模块化时代底带 · 约占屏底 24–28% · 动态实体与微物理耦合）**：
   - **第一关温泉关**：爱琴海浅滩镜面水带，支持**战船驶过 + 浮力微物理**（正弦波浪上下起伏 + 轻微船身纵摇/横摇 + 像素尾波白沫 + 船体与船头火盆同步镜面反射）。
   - **冲击波→水面波纹实时耦合**：维护一个 Shader 全局环形冲击波缓冲（`_WaterShockwaves[8]`，含 `(worldX, startTime, radius, strength)`）——每当远处/近处大炮轰鸣、早期火枪齐射、炸药落地或主角释放阿瑞斯重劈震地时，水体后处理 Shader 自动在对应水平位置震出向外扩散的像素级同心冲击波纹与短时抖动。
   - **后续时代可插拔替换**：泥泞积水战壕（炮击震起泥浆水花与波纹）、血色泥潭、雨夜护城河、焦土裂隙等。
7. **`fg / fgNear`（极近景边缘点缀）**：仅在边角做高视差暗剪影，绝不遮挡战斗平面与底带演出。

### 3.2 四阶段 URP 2D Render Graph 管线（对标 Emberwick 11-Pass）
| 阶段 | 对标 Emberwick | Unity 6 URP 2D 具体实现 |
| :--- | :--- | :--- |
| **1. Surfaces** | Albedo + Surface/Mask (2 passes) | 低分 Point RenderTexture（`480×270` 或 `640×360`）输出颜色 + `_NormalMap` + `_MaskTex` |
| **2. Light** | Volumetric Shafts + Point Lights + Rim (3 passes) | `Global Light 2D`（低环境光 0.1–0.25）+ `Point/Spot Light 2D`（火盆/刀光，严控 Target Sorting Layers）+ `Composite Shadow Caster 2D`（Tilemap 合并遮挡体防掉帧）+ 自定义 **阶梯量化光照 Shader Graph（Posterize/Floor）** + 2D 斜向体积光柱（God Rays）+ 轮廓光分离；用 Unity 6 **Light Batching Debugger** 控合批 |
| **3. Composition** | 7 层合成 + 空气雾 + 底带反射 (3 passes) | 分层空气透视雾着色 + 自定义 **URP `ScriptableRendererFeature`（Render Graph Fullscreen Pass）** 渲染底部时代水面/环境倒影 |
| **4. Finish** | Pixel Bloom + Grading + Vignette (3 passes) | 锁定像素网格的局部 Bloom（仅触发高自发光火焰与阿瑞斯血金刀光）+ 分时代 Color Grading + 轻度边缘暗角 |

---

## 4. 《王国：两位君主》2D 像素水面后处理 Shader 规范（URP Render Graph）

- **挂载方式**：在 Unity 6 URP 2D 中使用自定义 **`ScriptableRendererFeature`（Render Graph API）** 或 Fullscreen Pass，在 `play` 层与透明战斗特效渲染完成后、UI 渲染前抓取当前低分画布颜色（确保**火光和血金刀光弧线也会被实时倒映**，不仅仅是静态 Opaque 背景！）。
- **核心片元算法**：
  1. **像素栅格对齐**：先对屏幕 UV 执行 `pixelUV = floor(uv * _VirtualRes) / _VirtualRes`，杜绝亚像素模糊闪烁。
  2. **水面锚点镜像翻转**：由摄像机世界坐标实时传入水面水平线屏幕坐标 `_WaterLineY`，仅对 `uv.y < _WaterLineY` 区域生效，计算镜像坐标 `reflY = 2.0 * _WaterLineY - pixelUV.y`。
  3. **分层像素波纹扰动**：按离岸深度 `depth = _WaterLineY - pixelUV.y` 递增水平正弦波 + 像素化噪点偏移（`distortX` 同样对齐整数像素步进），叠加随机圆形雨滴涟漪环。
  4. **火光拉丝与波峰闪点**：提取高亮度采样区（火盆、血金刀光）沿垂直方向做像素化水平抖动拉伸；叠加稀疏 `1px` 高光碎波点与暗色水体吸收渐变 + 浅滩岸线过渡。
  5. **性能与验证**：严格使用 Unity 官方 `validate-urp-render-graph-renderer-feature` 规范审查资源绑定与 Pass 生命周期，零 GC 分配。

---

## 5. Unity 6 官方自动化控制与 `team` 多 Agent 协同工程体系

### 5.1 官方 `unity-cli` + `com.unity.pipeline` 闭环（优于第三方 Unity MCP）
已安装 Unity 官方插件（`using-unity` 含 33 个官方技能），构建期核心命令链如下：
- **项目与版本护栏**：始终显式传 `--project-path <full path>` 与 `--caller plugin --skill <name>`；避开不支持 Pipeline 的 `6000.5.0–6000.5.2`，选用 Unity 6 最新稳定版（如 `6000.6.x` / `6000.3+`）。
- **防后台冻结**：执行任何构建或 PlayMode 校验前先跑 `unity command editor set_auto_tick --enabled true`。
- **免 Domain Reload 极速自动化搭建（Builder Pattern）**：把场景/Prefab/Layer/Importer 构建脚本放在 **`Assets/` 目录之外**（如 `AgentScripts/Build_*.cs`），通过 `unity command script run --file AgentScripts/Build.cs --entry Build.All` 内存中编译执行（<2s，免 15–20s 重载）。
- **运行时热调手感**：在战斗手感/参数方法上标 `[MethodReload]`，Play Mode 中改完代码直接 `unity command script.methodreload reload` 秒级验证打击感。
- **自动化测试与视觉 Critic 截屏**：
  - 跑 EditMode / PlayMode 测试：`unity command test run --mode playmode --async-tests true` + `test status --detail failures`。
  - 实时截屏给视觉 Critic：`unity command capture game_view --output-path Screenshots/...png`（批处理无头模式下回退 `ScreenCapture.CaptureScreenshotAsTexture()`，**严禁在 headless 下使用易挂起的 `WaitForEndOfFrame`**）。
- **零报错门禁**：每轮结束跑 `unity command console status`（`consoleErrors == 0`、`compilationFailed == false`），禁止调用 `console clear`，用游标 `--since` 只读本轮日志；遇到 Safe Mode（`unity status --format json` -> `safeMode.compileErrors`）先修编译错误再连 Pipeline；遇到弹窗（`status: "blocked_by_dialog"`）立即暂停上报人工处理。
- **包管理与版本控制**：通过 `unity-package-management` 装包（绝不手改 `manifest.json`）；Git 提交必须忽略 `Library/`、`Temp/`、`obj/`、`Build/`，所有资产成对提交 `.meta`。

### 5.2 `team` 跨模型协同分工与 Unity 并发红线
- **单项目单 Editor 铁律**：同一 Unity 项目目录同一时刻只能被一个 Editor 打开（`Library/` 锁），多 Agent **严禁并发修改同一 `.unity` 场景或共享 `.prefab`**。
- **并行拆分策略**：
  - **Builder Subagents（写代码/资产）**：按互不重叠的文件边界分工——例如 `Core & Combat`、`Rendering & Shaders`、`Level & Verticality`、`AI & Bosses`、`Audio & UI`、`AgentScripts 自动化构建工具`，需要高并发修改时使用独立 **Git Worktree**。
  - **统一串行 Integrator（主 Agent）**：负责合并变更、调用 `unity-cli` 编译、跑 `AgentScripts` 建场景、跑 PlayMode 自动化测试与截屏，并做好每轮前后的 Git 还原点（劣化立即回滚）。
  - **Specialist Critic Subagents（跨模型第二意见）**：通过 `team` 派给**不同家模型（只读模式）**做交叉评审——分别专审「像素风格与 `MAIN_REF` 一致性（查 AI 味/mixels/黑线/色板）」、「动作手感与帧数据」、「URP 光影/水面/性能合批」和「代码架构与规范」。
- **官方品质完成门禁（`craft-game-floors` Visual Scorecard）**：每轮里程碑必须通过 **6 轴视觉与玩法评分（全项 `≥ 3`）+ 0 控制台报错 + PlayMode 运行态验证 + 实际可执行包 Build Proof**，所有进度、评分、回滚记录持续写入项目根目录 `STATUS.md` 与 `DECISIONS_LOG.md`，确保任意次上下文压缩后无缝接续。
