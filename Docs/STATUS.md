# 项目全局状态看板（STATUS.md）

> **最后更新**：2026-12-13 03:26 (Asia/Shanghai)
> **当前阶段**：**Gate 2 v10 全部 3 项问题修毕验收通过，正式进入 Gate 3（战斗闭环 + `战意` 1–4 技 + 阿瑞斯雕像存档 + Era 1 敌兵 Batch 3 美术送审）**：① 水陆接壤处升级为无缝湿石苔藓咬边（`PROP_Shoreline_BankTrim`）+ 世界空间 7px 接触阴影与破碎碎浪反光，`WaterBand` 船帆严格最后合成零切穿；② 修复战船红帆缺口与残余黑边，`BuoyantWarShip` 锁定 `1/16` 整像素对齐并归零 Z 轴倾斜，船员（`-0.50,-1.5625`）与船头火（`+4.00,-0.875`）完全贴合零浮空零漂移；③ 火箭弹道移除 `hero.y` 强截停并逐矢探测真实地表/木架/水面高度。`15/15` EditMode 单测全绿、`0` Console 报错/警告、`0/202240 (0.00%)` Zero-Mixel。
> **最近健康提交**：`Gate 2 Final (v10): Kingdom Wet-Stone Shoreline, Pixel-Locked Crewed Trireme & Real-Terrain Fire Arrow Ballistics`

## 门禁进度总览（Human Gates 1–5）
| 门禁 | 内容 | 状态 | 备注 |
| :--- | :--- | :--- | :--- |
| **Gate 0** | 游戏与技术设计文档 + 美术圣经 + 主控提示词 | **已批准** | `DESIGN_DOC.md` v1.0 / `ART_BIBLE_AND_ASSETS.md` v2 |
| **Gate 1** | Era 1 全部静态/关键造型美术素材（Batch 1–5） | **Batch 1/2/4 已落地；Batch 3 制作送审中** | 20 套正式《王国》温泉关环境/建筑/雕像/战船/湿石岸线套件已实装；Batch 3（敌兵/精英）随 Gate 3 预审包提交签核 |
| **Gate 2** | Unity 6 工程 + 正式《王国》280u 活战场 + 载人战船齐射 | **已验收通过 (v10)** | 15/15 单测全绿 · 0 Console Errors · `0/202240 (0.00%)` Zero-Mixel · `SpearKnight16 v2` 待主理人确认后换入 |
| **Gate 3** | 战斗手感 + `战意` 1–4 技 + 雕像存档 + Era 1 敌兵 Batch 3 预审 | **进行中** | 开发期敌人与 Boss 伤害严格为 `1`（全 JSON 驱动）；未签核敌人静态美术绝不直接接入 Unity |
| **Gate 4** | 古羊皮纸世界地图闭环 + 坎尼 Boss 汉尼拔与战象 | 待启动 | 无 `ROLL` 键古骨骰 + 6 点连续硝烟条 |
| **Gate 5** | Era 2–4 逐时代扩展 + 滑铁卢通关结局 + Windows PC 出包 | 待启动 | 需 `craft-game-floors` 6 轴 `≥ 3` + 0 报错 |

## 环境与 `team` 工具探明结果
- **Unity Editor**：`6000.6.7f1`（位于 `C:\Program Files\Unity\Hub\Editor\6000.6.7f1`，避开 `6000.5.0–6000.5.2`，支持 `com.unity.pipeline`）
- **Unity CLI**：`C:\Users\Administrator\AppData\Local\Unity\bin\unity.exe`（Phase 2 启动前检查 auth/license/terms）
- **多模型协同表**：已读取 `~/.agents/team.md`（主 Agent Gemini 负责统筹+前端/审美/生图；`codex / gpt-6.2-sol` 负责常规后端；`codex / gpt-6.2-astra` 负责攻坚/深审；`dsh` 负责低成本批量/单测/跨厂第二意见）
- **本机像素流水线**：Windows PowerShell 5.1 + `.NET System.Drawing` 沙箱内原生可用

## 当前阻塞与下一步
- **阻塞**：无（Unity 6 Editor 端口 `7800` 已就绪，`com.unity.pipeline 1.1.0` + `com.unity.cinemachine 6.6.0` + URP `17.6.0` 全链路跑通）
- **下一步**：待主理人终审 **Gate 2 正式《王国》280u 活战场与海陆齐射实机表现**后，进入 **Gate 3**（Era 1 敌兵/精英 Batch 3 美术送审、完整受击/连击/顿帧/伤害=`1`、`战意` 1–4 格技能闭环、阿瑞斯雕像火盆点火 JSON 存档复活点）。
