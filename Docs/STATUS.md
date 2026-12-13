# 项目全局状态看板（STATUS.md）

> **最后更新**：2026-12-13 19:30 (Asia/Shanghai)
> **当前阶段**：**Gate 3 温泉关全套敌兵动画（5 敌 376 帧 + 波斯冠不死军百夫长 9 动作精英）+ 主角第一时代全 4 把高帧武器动作（新增 180 帧）+ 冲刺位移增强与穿透绕背已全部接入 Unity 并通过 `61/61` 实机无头验证（主 Agent Gemini + `gpt-6.3-astra` + `gpt-6.2-sol` + `dsh` 四方协同）**：
> - **主角造型永久锁定**：维持当前 Unity 实机长矛主角外观（`CHAR_Hero_E1_Polearm_*`，`PPU=40`，不切换 `SpearKnight16 v2`），冲刺攻击位移增强 `2.15u → 3.15u`（`dashSpeed: 18.5`, `dashLungeSeconds: 0.17`），新增 `Player ↔ Enemy` / `Enemy ↔ Enemy` 穿透碰撞层以支持流畅冲刺绕背破盾；
> - **主角全 4 武器高帧动画落地**：保留原版长矛 16 张 PNG 零改动，新增罗马短剑（`OneHand` 84 帧含 24 帧三连斩）、青铜双刃战斧（`Heavy` 84 帧含 24 帧二段重劈+震地波）、古典反曲弓（`BowCrossbow` 12 帧拉弓射击）共 180 帧 + 13 张配对 Sobel 法线贴图，实机按 `Tab` 可实时切换近战武器并自动刷新动作与连击段数；
> - **不死军百夫长头盔史实重绘 & 温泉关 5 敌 376 帧动画入场**：将科林斯盔重绘为波斯风格紫金凹槽 *kidaris* 王冠 + 锤纹青铜半面罩 + 靛蓝面纱 + 苹果尾直矛；由主 Agent 与 `gpt-6.3-astra` 联合审稿并产出 30 张敌兵动画表 + 30 张法线贴图（376/376 独立帧，`0` 半透明噪点/`0` 纯黑/`0` 切边），`gpt-6.2-sol` 实现 2 阶段 9 动作精英 AI 与敌方弓手抛射箭矢，并在 `Gate2_Thermopylae_Sandbox.unity` 立体布防 16 组守军（关底第 7 屏为波斯冠不死军百夫长精英）；
> - **无头真实验证全绿**：`EpochStageWireUtility.WireGate3Foundation` 零报错落地 `weaponSets=4, shrines=3, enemies=16`；Unity 6.6 `EditMode` 单测 **`61 / 61` 全绿（`0` 失败，`0.23s`）**。
> **最近健康提交**：即将提交 `Gate 3 Playable Combat: Thermopylae 5-enemy 376f animations, Persian Immortal 9-move Elite, Hero 4-weapon 180f pack & 61/61 tests`

## 门禁进度总览（Human Gates 1–5）
| 门禁 | 内容 | 状态 | 备注 |
| :--- | :--- | :--- | :--- |
| **Gate 0** | 游戏与技术设计文档 + 美术圣经 + 主控提示词 | **已批准** | `DESIGN_DOC.md` v1.0 / `ART_BIBLE_AND_ASSETS.md` v2 |
| **Gate 1** | Era 1 全部静态/关键造型美术素材（Batch 1–5） | **Batch 1/2/3A/3B/4 已签核；Batch 5 待审** | Batch 3A/3B 静态造型已获批，不死军百夫长已重绘为波斯冠 V2；Batch 5（HUD + 羊皮纸地图）留待 Gate 4 前送审 |
| **Gate 2** | Unity 6 工程 + 正式《王国》280u 活战场 + 载人战船齐射 | **已验收通过 (`e3dda73`)** | 15/15 门禁单测 + `0/202,240 (0.00%)` Zero-Mixel + 3 项反馈全部实机修毕 |
| **Gate 3** | 战斗手感 + `战意` 1–4 技 + 雕像存档 + 温泉关实战 + 全武器动作 | **温泉关实机可玩版完成（待主理人检阅）** | **61/61 EditMode 单测全绿** · 温泉关 5 敌 376 帧 + 16 组布防 + 9 动作精英已实装 · 主角 4 武器（矛/短剑/双刃斧/反曲弓）与增强冲刺已接入；下一步可选补齐阿莱西亚高卢 5 敌动画或直进 Gate 4 |
| **Gate 4** | 古羊皮纸世界地图闭环 + 坎尼 Boss 汉尼拔与战象 | 待启动 | 无 `ROLL` 键古骨骰 + 6 点连续硝烟条 + Blasphemous×王国 HUD |
| **Gate 5** | Era 2–4 逐时代扩展 + 滑铁卢通关结局 + Windows PC 出包 | 待启动 | 需 `craft-game-floors` 6 轴 `≥ 3` + 0 报错 |

## 环境与 `team` 工具探明结果
- **Unity Editor**：`6000.6.7f1`（位于 `C:\Program Files\Unity\Hub\Editor\6000.6.7f1`，避开 `6000.5.0–6000.5.2`，支持 `com.unity.pipeline`）
- **Unity CLI**：`C:\Users\Administrator\AppData\Local\Unity\bin\unity.exe`（无头 BatchMode 绕开管理员弹窗，支持 `run` 与 `test --mode EditMode`）
- **多模型协同表**：已读取 `~/.agents/team.md`（主 Agent Gemini 负责统筹+前端/审美/生图/验收；`codex / gpt-6.2-sol` 负责常规后端与单测；`codex / gpt-6.3-astra` 负责高精度像素动画生成与联合深审；`dsh` 负责低成本批量/单测/跨厂第二意见）
- **本机像素流水线**：Windows PowerShell 5.1 + `.NET System.Drawing` + Python Pillow

## 当前阻塞与下一步
- **阻塞**：无（全链路无报错，`61/61` 单测通过）
- **下一步**：交付《Gate 3 敌兵联合审查 + 不死军波斯冠重绘 + 主角全武器高帧动作交付报告》请主理人实机试玩签核；确认后推进 **阿莱西亚（Batch 3B 高卢 5 敌）关卡动画** 或进入 **Gate 4（羊皮纸世界地图 + HUD + 坎尼 Boss 汉尼拔与战象）**。
