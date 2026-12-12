# 美术资产生产与主理人把关追踪表（ASSETS_TRACKER.md）

> 状态说明：`[ ] 待生产` · `[~] 待主理人把关` · `[x] 造型已锁定（可展开动画/法线）` · `[DONE] 含动画与法线全量就绪`

## Era 1 · 古典时代（罗马核心）

### Batch 1：主角静态造型、0° 兵器与战斗刀光（P0）
| 资产 ID | 类型 | 是否需主理人把关 | 目标路径 | 当前状态 |
| :--- | :--- | :---: | :--- | :---: |
| `CHAR_Hero_E1_Roman_Body` | 静态造型（Layer 1 素体） | **必审** | `Assets/Art/Era1/Hero/CHAR_Hero_E1_Roman_Body_idle.png` | `[~] 待主理人把关` |
| `CHAR_Hero_Cloak_Ares` | 静态造型（Layer 2 披风） | **必审** | `Assets/Art/Era1/Hero/CHAR_Hero_Cloak_Ares_idle.png` | `[~] 待主理人把关` |
| `WEP_E1_ClassicalSet` | 静态 0° 兵器（4 把） | **必审** | `Assets/Art/Era1/Weapons/WEP_E1_*.png` | `[~] 待主理人把关` |
| `VFX_Combat_Fervor` | 刀光与战意 1–4 基准图 | **必审** | `Assets/Art/Era1/VFX/VFX_E1_*.png` | `[~] 待主理人把关` |
| `CHAR_Hero_E1_Animations` | 传统逐帧动作库（长矛 30f 三连击 + 40f 待机/奔跑/冲刺/跳跃/下劈） | 实测校验中 | `Assets/Art/Era1/Hero/Anim/` | `[~] 长矛 70 帧已交付校验` |

### Batch 2：温泉关 & 阿莱西亚模块化地形套件 & 雕像火盆（P0）
| 资产 ID | 类型 | 是否需主理人把关 | 目标路径 | 当前状态 |
| :--- | :--- | :---: | :--- | :---: |
| `TILE_E1_Thermopylae` | `16×16` Rule Tile 套图 | **必审** | `Assets/Art/Era1/Tiles/TILE_E1_Thermopylae.png` | `[ ] 待生产` |
| `TILE_E1_Alesia` | `16×16` Rule Tile 套图 | **必审** | `Assets/Art/Era1/Tiles/TILE_E1_Alesia.png` | `[ ] 待生产` |
| `PROP_E1_VerticalKit` | 双层木架/梯子/拱门/哨塔/攻城塔 | **必审** | `Assets/Art/Era1/Props/PROP_E1_*.png` | `[ ] 待生产` |
| `PROP_Checkpoint_AresE1` | 灰石雕像 `48×64` + 旁侧火盆 `16×16` | **必审** | `Assets/Art/Era1/Props/PROP_Checkpoint_AresE1_*.png` | `[ ] 待生产` |

### Batch 3：Era 1 双阵营敌兵、关底精英与坎尼 Boss（P1）
| 资产 ID | 类型 | 是否需主理人把关 | 目标路径 | 当前状态 |
| :--- | :--- | :---: | :--- | :---: |
| `ENM_E1_Thermopylae_Set` | 塞琉古/东方 4 兵种 + 精英百夫长 | **必审** | `Assets/Art/Era1/Enemies/Thermopylae/` | `[ ] 待生产` |
| `ENM_E1_Alesia_Set` | 高卢蛮族 4 兵种 + 精英战酋 | **必审** | `Assets/Art/Era1/Enemies/Alesia/` | `[ ] 待生产` |
| `ENM_E1_Boss_Hannibal` | 坎尼 Boss 汉尼拔 + 迦太基重甲战象 | **必审** | `Assets/Art/Era1/Boss/Cannae/` | `[ ] 待生产` |

### Batch 4：Era 1 视差背景、航船与炮火硝烟（P1）
| 资产 ID | 类型 | 是否需主理人把关 | 目标路径 | 当前状态 |
| :--- | :--- | :---: | :--- | :---: |
| `BG_E1_Parallax` | 温泉关/阿莱西亚/坎尼 `bg3..bg1` | **必审** | `Assets/Art/Era1/Parallax/` | `[ ] 待生产` |
| `ACTOR_E1_Ships_Siege` | 三列桨战船 + 远海小船 + 投石机 | **必审** | `Assets/Art/Era1/Props/Actors/` | `[ ] 待生产` |
| `VFX_Stage_Shared` | 火球/风场硝烟/炮口闪光/雨尘 | **必审** | `Assets/Art/Era1/VFX/Stage/` | `[ ] 待生产` |

### Batch 5：前端正式 UI 图集（P1）
| 资产 ID | 类型 | 是否需主理人把关 | 目标路径 | 当前状态 |
| :--- | :--- | :---: | :--- | :---: |
| `UI_Map_Parchment` | 百年羊皮纸底图 + 图标/棋子/古骨骰/硝烟条 | **必审** | `Assets/Art/UI/WorldMap/` | `[ ] 待生产` |
| `UI_HUD_AresRelic` | 古铜战徽头像 + 血条 + 4 段战意条 + 2 道具槽 + 金币 + Boss 条 | **必审** | `Assets/Art/UI/HUD/` | `[ ] 待生产` |
| `UI_Modals_Camp` | 偏好/事件/铁匠铺/行商/行囊弹窗套件 | **必审** | `Assets/Art/UI/Modals/` | `[ ] 待生产` |

## Era 2–4（待 Era 1 全闭环通过 Gate 4 后逐批展开）
- Era 2（中世纪 · 阿金库尔）：`[ ] 待启动`
- Era 3（1453 君士坦丁堡 · 君士坦丁十一世）：`[ ] 待启动`
- Era 4（拿破仑战役 · 滑铁卢米歇尔·内伊）：`[ ] 待启动`
