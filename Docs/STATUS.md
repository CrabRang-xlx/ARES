# 项目全局状态看板（STATUS.md）

> **最后更新**：2026-12-12 19:31 (Asia/Shanghai)
> **当前阶段**：**Gate 1 · Batch 1（Era 1 罗马长矛全套 70 帧传统逐帧动作组：30f 三连击 + 40f 待机/奔跑/冲刺/跳跃/跳跃下劈）已交付校验，待确认后正式推进 Batch 2**
> **最近健康提交**：`Phase 0 + Gate 1 Batch 1 (pending Director sign-off)`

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
- **下一步**：提交 Phase 0 初始 Git 仓库 + 产出 **Gate 1 · Batch 1** 生产级像素 PNG 与 Contact Sheet 供主理人把关。
