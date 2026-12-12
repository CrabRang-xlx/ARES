# 项目全局状态看板（STATUS.md）

> **最后更新**：2026-12-12 21:35 (Asia/Shanghai)
> **当前阶段**：**Gate 1 · Batch 1（DEC-010 全统一重甲原生像素动作引擎完成：借鉴 `gpt-6.3-astra` 工艺加厚重甲体格并统一重制 Idle/Run/DashAttack/Jump/JumpAttack 全部 5×12=60 帧 + 30f 连击 = 90 帧，0% 缩放漂移、100% 色板统一）已校验提交，待主理人最终锁版**
> **最近健康提交**：`Gate 1 Batch 1: unified heavy-armored 60f native-pixel Spear moveset (DEC-010)`

## 门禁进度总览（Human Gates 1–5）
| 门禁 | 内容 | 状态 | 备注 |
| :--- | :--- | :--- | :--- |
| **Gate 0** | 游戏与技术设计文档 + 美术圣经 + 主控提示词 | **已批准** | `DESIGN_DOC.md` v1.0 / `ART_BIBLE_AND_ASSETS.md` v2 |
| **Gate 1** | Era 1 全部静态/关键造型美术素材（Batch 1–5） | **进行中 (Batch 1)** | 仅非动画静态造型与 UI 须人工把关；动画与技术参数团队自主推进 |
| **Gate 2** | Unity 6 工程 + URP 2D 量化光影 + 水面波纹 + 活战场演出 | 待启动 | 已探测本机 Unity `6000.6.7f1` 与 `unity.exe` |
| **Gate 3** | 战斗手感 + `战意` 1–4 技 + 雕像存档 + 温泉关/阿莱西亚长关 | 待启动 | 开发期敌人与 Boss 伤害统一 `1` |
| **Gate 4** | 古羊皮纸世界地图闭环 + 坎尼 Boss 汉尼拔与战象 | 待启动 | 无 `ROLL` 键古骨骰 + 6 点连续硝烟条 |
| **Gate 5** | Era 2–4 逐时代扩展 + 滑铁卢通关结局 + Windows PC 出包 | 待启动 | 需 `craft-game-floors` 6 轴 `≥ 3` + 0 报错 |

## 环境与 `team` 工具探明结果
- **Unity Editor**：`6000.6.7f1`（位于 `C:\Program Files\Unity\Hub\Editor\6000.6.7f1`，避开 `6000.5.0–6000.5.2`，支持 `com.unity.pipeline`）
- **Unity CLI**：`C:\Users\Administrator\AppData\Local\Unity\bin\unity.exe`（Phase 2 启动前检查 auth/license/terms）
- **多模型协同表**：已读取 `~/.agents/team.md`（主 Agent Gemini 负责统筹+前端/审美/生图；`codex / gpt-6.2-sol` 负责常规后端；`codex / gpt-6.2-astra` 负责攻坚/深审；`dsh` 负责低成本批量/单测/跨厂第二意见）
- **本机像素流水线**：Windows PowerShell 5.1 + `.NET System.Drawing` 沙箱内原生可用

## 当前阻塞与下一步
- **阻塞**：无
- **下一步**：待主理人确认锁版 **Gate 1 · Batch 1** 后，启动 **Gate 1 · Batch 2**（Era 1 温泉关/阿莱西亚 `16×16` Rule Tiles、纵向双层脚手架/梯子/箭塔/罗马攻城塔模块化建筑件、以及 3 色阶平涂石雕阿瑞斯雕像 + 独立侧火盆）。
