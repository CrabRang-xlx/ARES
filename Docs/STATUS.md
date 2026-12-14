# 项目全局状态看板（STATUS.md）

> **最后更新**：2026-12-14 19:38 (Asia/Shanghai)
> **当前阶段**：**Era 2 去同质化全面重构 · Phase 1 地基与体验急救全部验收封版（`175 / 175` EditMode 单测全绿、`0` CS 错误、`0` CS 警告），并已生成 Phase 2 奥尔良 V2（Codex 零混合像素工艺）首批 9 项审图板待导演拍板**：
> - **Phase 1 急救与架构升级（已落盘 & 3 场景全重建）**：
>   1. **阿金库尔 Boss 行走平移 Bug 彻底根治**：`AgincourtBossController.Clip.Play` 去重防重置（每帧不再强制回第 0 帧）+ 补齐 P1 骑乘小跑 / P2 步战行走平滑切换与 `5.8s` 多拍慢节奏电影级开场演出（`BossIntroDirector.extendedMultiBeatIntro`）；
>   2. **Era 2 静态火盆全部升级为活火**：奥尔良 / 阿卡 / 阿金库尔三关所有火盆、篝火与大锅接入 `VFX_BrazierFire_16f_Sheet.png` `14fps` `AnimatedSpriteLoop2D` + 摇曳暖光；
>   3. **彻底清除 Era 2 全部投石机**：仅 Era 1 保留投石机，Era 2 三关 `enableCatapultSalvos = false`、`catapultAnchors = []`；
>   4. **Era 2 四武器差异化手感实装**：手半长剑（前摇/命中后 0.15s 快速闪避取消）、破甲长戟（收招/冲刺距离 +25%、破防撬盾）、碎甲战锤（J3/下劈 2.0u 震地碎盾冲击波）、绞盘重钢弩（单目标轻甲穿透 + 机关/弱点触发）；
>   5. **模块化反同质化底层合约落盘**：`ModularCombatContracts.cs`（严守 `DEC-005` 伤害锁 `1`、`IWeakPointTarget`、`IInteractiveMechanism`、`EncounterSignalBus`）、`ModularEnemyActor.cs`（强制 Telegraph-before-Hitbox、0 百分比减伤盾牌）、`TheaterDirector.cs`（事件驱动活远景与底部戏台导演）。
> - **Era 3 既有封版资产完整保留**（`0fb5762` 狄奥多西三重断墙 `7/7 PASS` + `e5e598e` 金角湾铁链港 `7/7 PASS`，待 Era 2 重构完成且导演设计完 Boss 战后推进）。
> **最近健康提交**：`Phase 1: Era 2 Overhaul Foundations — Boss Walk/Intro Fix, Live Animated Bonfires, Zero Era 2 Catapults, 4-Weapon Identity & Modular Architecture (175/175 tests, 0 CS warnings)`

## 门禁进度总览（Human Gates 1–6）
| 门禁 | 内容 | 状态 | 备注 |
| :--- | :--- | :--- | :--- |
| **Gate 0** | 游戏与技术设计文档 + 美术圣经 + 主控提示词 | **已批准** | `DESIGN_DOC.md` v1.0 / `ART_BIBLE_AND_ASSETS.md` v2 / `AGENTS.md` |
| **Gate 1** | Era 1 静态/关键造型美术把关 | **全部通过** | 含新版 5 层单太阳坎尼远景、迦太基箭塔、12 帧主角持弓慢步、方案 C 字体 |
| **Gate 2** | Unity 6 工程 + 正式《王国》280u 温泉关活战场 | **已验收通过 (`e3dda73`)** | 已接入 HUD 主动战具槽 + 战后返图跳转 |
| **Gate 3** | 温泉关 + 阿莱西亚（7.5u 护城河/画外齐射/3A 友军投石机/高台大雕像） | **全部完成（`7/7` GPU QA）** | 已接入 HUD 主动战具槽 + 战后返图跳转 |
| **Gate 4** | **前 216 坎尼会战 8 屏终局 + 古羊皮纸世界地图完整闭环** | **全部完成（`151/151` 单测 · `12/12` 精装 UI + `15/15` 战斗 GPU QA）** | 严守 `DEC-005`（全敌/Boss 伤害锁 `1`）与精装 Artisan UI 套件 |
| **Gate 5** | **Era 2「中世纪」全部三关（奥尔良 7 屏 + 阿卡烈焰城堡 7 屏 + 1415 阿金库尔 8 屏 2 阶段 Boss）+ 精装中世纪世界地图闭环** | **全部完成（`163/163` 单测 · `22/22` 实机 GPU QA）** | 全部 `293` 张 Codex 纯手绘零混像素资产，零 AI 磨皮 |
| **Gate 6** | **Era 3「文艺复兴 · 1453 君士坦丁堡」**（**6A 狄奥多西三重断墙 `7/7 PASS` + 6B 金角湾铁链港 `7/7 PASS` 均已封版**；仅余 **6C 圣罗曼努斯门终战 Boss 君士坦丁十一世** 待 Codex 20:11 额度刷新后推进） | **进行中（6A & 6B 完成）** | 累计 `249` 张 Codex 零混像素资产，0 警告 |

## 当前阻塞与下一步
- **当前审图门禁（Phase 2 美术把关）**：Era 2 去同质化重构 **Phase 1 已 100% 封版提交（`175/175` 单测全绿、`0` 警告、`3` 个 Era 2 场景已重建并实机验证）**；**Phase 2 奥尔良 V2（9 项 Codex 零混合像素审图板）**已产出，等待导演审图通过后再生成 12/16 帧全套动画与法线并重构 `Era2_RainSiegeBridge.unity`。
- **后续路线**：Phase 2 奥尔良 V2（攻城冲车掩体 + 断桥追逐 + 3 层高塔攀登 + 4 新敌兵 + 滚油门楼长精英 + 河滩活体搏杀） -> Phase 3 阿卡 V2（3.5 屏真垂直悬崖 Z 字攀登 + 火笼竖井 + 希腊火燃烧海面） -> Phase 4 阿金库尔前 6 屏重构（开阔泥地 + 清晰视觉指引可走下路泥壕 + 强风/拒马抉择；Boss 招式与 Era 3 Boss 战留给导演亲自设计）。
