# EpochOfWar（战神征途）— 分阶段实施计划（v1.0）

> **单一事实来源**：[DESIGN_DOC.md](DESIGN_DOC.md) · [ART_BIBLE_AND_ASSETS.md](ART_BIBLE_AND_ASSETS.md) · [tech_research_notes.md](tech_research_notes.md) · [UNITY_TEAM_MASTER_PROMPT.md](UNITY_TEAM_MASTER_PROMPT.md)
> **工程路径**：`C:\Users\Administrator\.gemini\antigravity\scratch\EpochOfWar`
> **Unity 版本**：Unity `6000.6.7f1`（URP 2D Render Graph · Windows PC Standalone · 键鼠优先 + `UnityEngine.InputSystem`）
> **严格人工把关红线**：
> - **必须送审**：所有**非动画静态/关键造型美术素材**与**前端界面**（背景/视差、地形地块与建筑套件、主角/敌兵/精英/Boss 模型、武器、航船、世界地图与战斗 HUD/弹窗）。
> - **团队自主调优（免逐项打断）**：造型过审后的**动作动画帧序列**，以及**技术/视觉参数**（人物像素高度、PPU、摄像机边界、Shader/水波数值等）。

---

## 团队分工矩阵（严格遵循 `~/.agents/team.md`）

| 角色 | 执行模型 / 工具 | 职责范围 | 产出与边界 |
| :--- | :--- | :--- | :--- |
| **总控 / 前端与美术统筹 / Unity 串行集成者** | **主 Agent（Antigravity / Gemini）** | 总体规划、Gate 1–5 美术生成与像素精修、前端 UI / Shader 审美、合并代码、`unity-cli` + `com.unity.pipeline` 编译/构建/跑测/截屏 | 独占 Unity Editor 进程，维护 `Docs/` 与 Git 还原点 |
| **常规后端与逻辑主力** | **`codex / gpt-6.2-sol`**（成本 5） | `Core`（JSON DataLoader、SaveManager 含消耗品快照回滚）、`WorldMap`（12 格生成/三段保底/阈值/加权骰/硝烟时钟）、`Combat`（战意/技能/命中/防刷钱）、`AI`（敌兵与关底精英状态机） | 仅修改分配的 `.asmdef` 目录，必要时用独立 Git Worktree |
| **后端攻坚与深度审查** | **`codex / gpt-6.2-astra`**（成本 9） | 复杂跨模块状态机、Boss 双阶段与战象协同架构、疑难物理/Render Graph Bug 根因排查、关键架构深审 | 精准指定文件路径，按需调用保护额度 |
| **批量工具 / 单测 / 跨厂第二意见** | **`dsh (DeepSeek V4.1 Flash)`**（成本 1） | EditMode/PlayMode 单元测试编写、JSON 数据表完整性校验、常规脚本批量生成、跨厂商代码/数据第二意见审查 | 低成本高频验证，只读审查严禁改文件 |

---

## 分阶段里程碑与五道强制闸门（Gates 1–5）

### Phase 0 · 工程骨架、追踪体系与数值策划 JSON 表（当前阶段）
- 初始化独立 Git 仓库 `EpochOfWar`、标准 Unity `.gitignore`、复制锁定视觉锚点到 `main-ref/`。
- 建立持久追踪文件：`Docs/STATUS.md`、`Docs/DECISIONS_LOG.md`、`Docs/ASSETS_TRACKER.md`。
- 在 `Assets/Resources/Data/` 落地全部 8 份外置 JSON 数据表（`eras` / `weapons` / `fervor_skills` / `enemies` / `bosses` / `items_and_relics` / `events` / `stages_era1`），强制满足 **开发期全部敌人与 Boss `attackDamage = 1`**、零硬编码红线。
- 落地 `Tools/PixelPipeline/`（.NET 零依赖原生像素处理、0° 笔直兵器绘制、Contact Sheet 质检拼图、自动化倒角 `_NormalMap` + `_MaskTex` 批处理管线）。

### Phase 1 · Gate 1：Era 1 古典时代静态/关键造型美术逐批把关（Batch 1 → Batch 5）
- **Batch 1**：Era 1 罗马主角 3 层静态模型（暗铁素体 + 血红无破洞披风，纯《王国》无黑线极简粗像素）、4 把严格 0° 笔直古典武器（短剑/长矛/战斧/反曲弓）、刀光与 `战意` 1–4 特效基准图 → **送主理人审图锁定**。
- **Batch 2**：温泉关 & 阿莱西亚 `16×16` Rule Tile 套件、双层可穿透木架/梯子/残拱门/哨塔/攻城塔、3 阶灰石《王国》风阿瑞斯雕像 + 独立旁侧熄灭/燃火石火盆 → **送主理人审图锁定**。
- **Batch 3**：温泉关塞琉古/东方敌兵阵营 + 精英「不死军百夫长」；阿莱西亚高卢蛮族阵营 + 精英「高卢部族战酋」；坎尼 Boss「汉尼拔·巴卡」+ 迦太基重甲战象静态模型 → **送主理人审图锁定**。
- **Batch 4**：Era 1 无缝视差背景层（`bg3..bg1`）、起伏三列桨战船 + 投石机 + 炮火硝烟粒子基准 → **送主理人审图锁定**。
- **Batch 5**：百年羊皮纸全球世界地图底图与图标/棋子/3 阶古骨骰/连续硝烟条；原创古铜黑铁阿瑞斯战斗 HUD 图集（含精雕战盔圆盾头像、4 段纯条状战意、2 道具槽、右上小巧金币、Boss 条）；营地行囊/铁匠铺/行商/事件卡片边框 → **送主理人审图锁定**。
- *自动延伸（免打断）*：每批静态造型过审后，团队立即自主展开动画帧表与批量 `_NormalMap`/`_MaskTex` 烘焙。

### Phase 2 · Gate 2：Unity 6 工程初始化、URP 2D Render Graph 光影、水面后处理与活战场导演
- 核验 `unity auth status` / `unity license status` / `unity terms`（遇需用户确认项走官方人类门禁），用 `unity-cli` 在 `6000.6.7f1` 初始化 URP 2D 工程并安装 `com.unity.pipeline`、`Cinemachine`、`InputSystem`、`2D Pixel Perfect`、`2D Tilemap Extras`。
- 在 `Assets/` 外建立 `AgentScripts/Build_*.cs`（<2s `script run` 免 Domain Reload）配置 Sorting Layers、Physics2D 碰撞矩阵、自动 `AssetPostprocessor`（`Point/Uncompressed/PPU=16` + 绑定 `_NormalMap`/`_MaskTex`）。
- 实现 `480×270` 整数缩放 + 高清 Overlay UI 画布、4 阶段 URP 2D Render Graph 阶梯量化光照、`_WaterShockwaves[8]` 镜面水后处理（通过 `validate-urp-render-graph-renderer-feature`）、`BattlefieldStageDirector`（战船浮力尾波 + 远海炮火闪光/滞留硝烟/像素安全震屏）。
- 实机截屏 + 遥测数据 + 跨模型 Critic 审查 → **Gate 2 主理人把关**。

### Phase 3 · Gate 3：战斗手感、战意 1–4 技能、雕像存档与 Era 1 长程立体双关
- 派 `codex / gpt-6.2-sol` 构建 `Core`、`Player`（3 层 ModularRig、`120ms` 输入缓冲、`100ms` 土狼时间、闪避/跳跃取消、分级顿帧、5 武器动作大类、水平/±30°/45° 远程瞄射）、`Combat`（`止伤/远程/淬火/断阵/战谕`、受击闪白、防刷钱、雕像火盆 JSON 存档与消耗品快照回滚）与 `AI`（塞琉古与高卢独立阵营 + 关底精英，全部 `damage = 1`）。
- 搭建长程多屏立体关 `Era1_Thermopylae` 与 `Era1_Alesia`（Rule Tile + 双层木架/梯子/跑酷/垂直跟随/底部 `KillZone` 坠亡/双雕像存档点/关底锁区精英）。
- 派 `dsh` 补齐 EditMode/PlayMode 自动化测试与跨厂代码审查 → 实机录屏/截屏 + 试玩 → **Gate 3 主理人把关**。

### Phase 4 · Gate 4：古羊皮纸世界地图全循环与 Era 1 原型 Boss【坎尼会战 · 汉尼拔】
- 派 `codex / gpt-6.2-sol` 完成 12 格轨道生成（偏好三段保底 + 节点上下限）、无 `ROLL` 键古骨骰 8 帧物理抛掷（`[1,2,2,3,3,4]`）、连续条状 `硝烟值`（满 6 强开 Boss）、铁匠铺升级、行商道具/6 槽被动遗物、随机事件与 `LoadoutUI` 行囊。
- 派 `codex / gpt-6.2-astra` 协同完成【前 216 坎尼会战 · 汉尼拔 + 二阶段迦太基重甲战象跨层冲阵】锁死 Boss 战及跨时代切装入 Era 2 闭环。
- 实机验证整套 Era 1 闭环 → **Gate 4 主理人把关**。

### Phase 5 · Gate 5：Era 2–4 逐时代扩展（中世纪 → 1453 君士坦丁堡 → 拿破仑滑铁卢）与 Windows PC 正式出包
- 沿用同一纪律逐时代过审静态造型资产 → 搭建通用长关与历史原型 Boss（阿金库尔 / 圣罗曼努斯门君士坦丁十一世 / 滑铁卢米歇尔·内伊 + 通关结局）。
- 跑通 `craft-game-floors` 6 轴 Visual Scorecard（全项 `≥ 3`）、0 Console Errors、全测试绿灯与 Windows PC `.exe` 独立构建实测 → **Gate 5 最终验收**。
