# 第三、四时代美术资源交接指南（Unity 2022.3.62f1）

> 本文档面向模块二（关卡组装）与模块三（程序接入）队友。所有素材已按《第三、四时代关卡设计与验收（修订版 4.0）》P9–P14 规范补齐，并已通过 Unity `2022.3.62f1` 首次导入与 `PixelArtAssetPostprocessor` 自动化配置（Point 过滤、无压缩、法线自动绑定）。**本次仅交付美术资产与交接说明，未修改任何 C# 后端代码或既有场景。**

---

## 一、4 关实机合成参考图（摆场景直接对照）

- **III-Boss 圣罗曼努斯门（1453）**：`Docs/ArtPreviews/M1_Mockup_StRomanus.png`（配合既有 `Assets/Art/Era3/Hero/HiRes32/` 拜占庭主角）
- **IV-B 破碎铁桥与战壕（1815）**：`Docs/ArtPreviews/M2_Mockup_IronBridge.png`
- **IV-A 圣拉海农庄（1815）**：`Docs/ArtPreviews/M3_Mockup_LaHayeSainte.png`
- **IV-Boss 滑铁卢反斜坡（1815）**：`Docs/ArtPreviews/M4_Mockup_Waterloo.png`
- **四代主角 `HiRes32` 统一规格对照 + 全部 8 名第四时代角色贴地死亡基线**：`Docs/ArtPreviews/B4_Era4_Hero_And_FlatDeaths_Review.png`

---

## 二、程序接入速查规范（PPU / 切片网格 / 接地基线）

| 资产类别 | 存放目录 | PPU | 单帧/网格规格 | 接地基线 / 备注 |
| :--- | :--- | :---: | :--- | :--- |
| **第四时代主角（HiRes32）** | `Assets/Art/Era4/Hero/HiRes32/` | **32** | `800×360`（`4×3 = 12f`，单帧 `200×120`） | 与 Era 1–3 主角 100% 同规格，`bottom_y = 111`，站高 `81–83px` |
| **第四时代普通兵（线列/刺刀/掷弹）** | `Assets/Art/Era4/Enemies/` | **16** | `256×192`（`4×3 = 12f`，单帧 `64×64`） | 全动作脚底锁地，死亡终帧平躺贴地 |
| **第四时代旗手（FlagBearer）** | `Assets/Art/Era4/Enemies/` | **16** | `320×240`（`4×3 = 12f`，单帧 `80×80`） | 更大画布防止高举信号旗顶边裁切 |
| **精英 & Boss（君士坦丁十一世 / 铁桥指挥官 / 近卫军官 / 内伊元帅）** | `Era3/BossStRomanus/`、`Era4/Enemies/`、`Era4/BossWaterloo/` | **16** | `12f = 384×240`（`4×3`）、`16f = 384×320`（`4×4`），单帧 `96×80` | 君士坦丁十一世 `G_ = 74`，第四时代精英/Boss 全员终帧贴地躺平 |
| **视差三层背景（4 关×3 层）** | `StageStRomanus` / `StageIronBridge` / `StageLaHayeSainte` / `StageWaterloo` | **16** | `BG_Sky 640×304`、`BG3 640×220`、`BG2 640×160` | 独立三层拜耳抖色，`BG3/BG2` 顶部透明且左右像素级无缝循环 |
| **地形模块 / 静音机关 / 特效** | 各 `Stage*` 与 `Era4/VFX/` | **16** | 动画表为 `4×2=8f` / `4×3=12f`（见下表精确尺寸） | 全部配套同名 `*_NormalMap.png` 法线图，已自动绑定 Secondary Texture |
| **HUD 武器图标 & 世界地图件** | `Assets/Art/UI/`、`Assets/Art/UI/WorldMap/` | **16** | 武器图标 `48×48`；棋子/火漆印 `64×64`；军旗 `32×48` | 与 Era 1–3 UI 图标/世界地图件统一外描边与底座规格 |

> **提示（给模块三程序）**：所有动画序列图（`*_8f_Sheet.png` / `*_12f_Sheet.png` / `*_16f_Sheet.png`）在接入代码时，可直接把目录/规则加入 `Assets/Scripts/Editor/PixelArtAssetPostprocessor.cs` 的 `TryGetSheetSpec()` 中，实现自动切片（`4×2` / `4×3` / `4×4`）和 `Era4/Hero/HiRes32/` 的 `32 PPU` 切片。所有非 UI 精灵的 `Point` 过滤、无压缩和 `_NormalMap` 绑定已由现有后处理器自动生效。

---

## 三、静音可读机关状态对照（对应设计文档 P9–P14）

- **III-A 狄奥多西三重断墙（`StageTheodosian_V2`）**：`WhiteRope`（`Intact`/`Cut`）、`GroundWinchRope`（`Intact`/`Cut`）、`DropPlank` + `DropLinePreview_8f` + `TrenchDustBurst_8f`、`Counterweight`（`Hanging`/`Dropped`）、`StoneCoverBlock`、`CannonMuzzleCharge_12f`、`VictoryFlag_Raise_12f`、`ExitBeacon`（`Off`/`Lit_8f`）。
- **III-B 金角湾铁链港（`StageGoldenHorn_V2`）**：`DemoBuoy`、`DockHookBollard`（`Intact`/`Cut`）、`CargoShip`（`Deck`/`HullLower`）、`ShuttleBarge`、`Anchor`（`Locked`/`Released`，双锚 `1/2`→`2/2`）、`PontoonBridge`（`Submerged`/`Locked`）、`Fireship_12f` + `FireshipBowLine_8f`、`AdmiralFireline_12f`、`FlagshipFlag_Lower_12f`。
- **III-Boss 圣罗曼努斯门（`StageStRomanus` + `BossStRomanus`）**：`CityGate`（`Intact` / 55% 血 `Cracked` 坍塌缺口）、`GatehouseArch`、`BrokenStairs`、`UpperWalkway`、`Counterweight_Rig` + `GroundLock`（`Intact`/`Cut`）、`RockShadow_12f` + `FallingRock_12f`、君士坦丁十一世 6 套动画（含 `ShieldThrust_16f` 1.2s 金白盾缘发光预警）。
- **IV-B 破碎铁桥与战壕（`StageIronBridge`）**：`Deck`/`BrokenEdge`/`MudTrench`/`PierCap`/`SteelPlate`/`BlastBarrier`/`SideCatwalk`/`ShortLadder`、`Minecart_12f` + `BrakePin`（`Locked`/`Released`）、`Sling`（`Intact`/`Cut`）、`Winch`（`Locked`/`Ready`/`Turn_12f`）、`Drawbridge`（`Raised`/`Falling_12f`/`Flat`）、`FlagStand`（`Up`/`Down`）、`ExitBeacon`（`Off`/`Lit_8f`）。
- **IV-A 圣拉海农庄（`StageLaHayeSainte`）**：`WoodenCart` 三态（`Intact` 完好 / `Cracked` 裂纹断轮 / `Destroyed` 低矮残骸，静音一眼区分失效）、`StoneWall`/`LowWall`/`GranaryFloor`/`BarnRoof`/`FlagDais`、`CourtyardFlag`（`Up`/`Lower_12f`）、`BackDoor`（`Locked`/`Open`）、`EastFence`（`Closed`/`Lowered`）、`BarnExitGate`（`Closed`/`Open`）。
- **IV-Boss 滑铁卢（`StageWaterloo` + `BossWaterloo`）**：`MudSlope`、`Earthwork`、`FlagPole`（`Single`/`Double`/`Cut`）、`BgInfantryLine_12f`（背景纯演出线列兵齐射条）、内伊元帅 7 套动画（明确区分一阶段 `SingleFlagOrder_16f` 与 50% 血二阶段 `DoubleFlagOrder_16f` 交叉双旗）。
- **第四时代通用静音 VFX（`Era4/VFX`）**：`FlagTelegraph_Single_12f`、`FlagTelegraph_Double_12f`、`GroundSightline_8f`、`MuzzleFlash_8f`、`MusketTracer`、`DebrisWood_8f`（木车受击）、`DebrisStone_8f`（石墙/钢板受击）、`ArtilleryRing_12f`（1.4s 手雷/炮击预警圈）、`MudCrater`。

---

## 四、完整资产清单（共 165 张原图 + 145 张法线图 = 310 张 PNG）

### `Assets/Art/Era3/BossStRomanus`（6 项）
| 文件名 | 尺寸 (px) | 配套法线图 |
| :--- | :---: | :---: |
| `BOSS_E3_ConstantineXI_Death_16f_Sheet.png` | `384×320` | 有 (`_NormalMap`) |
| `BOSS_E3_ConstantineXI_Idle_12f_Sheet.png` | `384×240` | 有 (`_NormalMap`) |
| `BOSS_E3_ConstantineXI_RockfallCommand_12f_Sheet.png` | `384×240` | 有 (`_NormalMap`) |
| `BOSS_E3_ConstantineXI_ShieldThrust_16f_Sheet.png` | `384×320` | 有 (`_NormalMap`) |
| `BOSS_E3_ConstantineXI_Stagger_12f_Sheet.png` | `384×240` | 有 (`_NormalMap`) |
| `BOSS_E3_ConstantineXI_Walk_12f_Sheet.png` | `384×240` | 有 (`_NormalMap`) |

### `Assets/Art/Era3/StageGoldenHorn_V2`（14 项）
| 文件名 | 尺寸 (px) | 配套法线图 |
| :--- | :---: | :---: |
| `PROP_HornV2_Anchor_Locked.png` | `48×64` | 有 (`_NormalMap`) |
| `PROP_HornV2_Anchor_Released.png` | `48×64` | 有 (`_NormalMap`) |
| `PROP_HornV2_CargoShip_Deck.png` | `256×96` | 有 (`_NormalMap`) |
| `PROP_HornV2_CargoShip_HullLower.png` | `256×64` | 有 (`_NormalMap`) |
| `PROP_HornV2_DemoBuoy.png` | `48×32` | 有 (`_NormalMap`) |
| `PROP_HornV2_DockHookBollard_Cut.png` | `40×48` | 有 (`_NormalMap`) |
| `PROP_HornV2_DockHookBollard_Intact.png` | `40×48` | 有 (`_NormalMap`) |
| `PROP_HornV2_FlagshipFlag_Lower_12f_Sheet.png` | `256×384` | 有 (`_NormalMap`) |
| `PROP_HornV2_PontoonBridge_Locked.png` | `160×40` | 有 (`_NormalMap`) |
| `PROP_HornV2_PontoonBridge_Submerged.png` | `160×32` | 有 (`_NormalMap`) |
| `PROP_HornV2_ShuttleBarge.png` | `96×40` | 有 (`_NormalMap`) |
| `VFX_HornV2_AdmiralFireline_12f_Sheet.png` | `512×192` | 有 (`_NormalMap`) |
| `VFX_HornV2_Fireship_12f_Sheet.png` | `512×192` | 有 (`_NormalMap`) |
| `VFX_HornV2_FireshipBowLine_8f_Sheet.png` | `512×64` | 有 (`_NormalMap`) |

### `Assets/Art/Era3/StageStRomanus`（14 项）
| 文件名 | 尺寸 (px) | 配套法线图 |
| :--- | :---: | :---: |
| `BG2_StRomanus_BreachedWalls.png` | `640×160` | 无（天空/UI） |
| `BG3_StRomanus_CityDomes.png` | `640×220` | 无（天空/UI） |
| `BG_Sky_StRomanusDusk.png` | `640×304` | 无（天空/UI） |
| `PROP_StRomanus_BrokenStairs.png` | `96×64` | 有 (`_NormalMap`) |
| `PROP_StRomanus_CityGate_Cracked.png` | `128×144` | 有 (`_NormalMap`) |
| `PROP_StRomanus_CityGate_Intact.png` | `128×144` | 有 (`_NormalMap`) |
| `PROP_StRomanus_Counterweight_Rig.png` | `64×128` | 有 (`_NormalMap`) |
| `PROP_StRomanus_GatehouseArch.png` | `192×160` | 有 (`_NormalMap`) |
| `PROP_StRomanus_GroundLock_Cut.png` | `40×32` | 有 (`_NormalMap`) |
| `PROP_StRomanus_GroundLock_Intact.png` | `40×32` | 有 (`_NormalMap`) |
| `TILE_StRomanus_GateFloor.png` | `160×48` | 有 (`_NormalMap`) |
| `TILE_StRomanus_UpperWalkway.png` | `96×24` | 有 (`_NormalMap`) |
| `VFX_StRomanus_FallingRock_12f_Sheet.png` | `256×288` | 有 (`_NormalMap`) |
| `VFX_StRomanus_RockShadow_12f_Sheet.png` | `256×96` | 有 (`_NormalMap`) |

### `Assets/Art/Era3/StageTheodosian_V2`（14 项）
| 文件名 | 尺寸 (px) | 配套法线图 |
| :--- | :---: | :---: |
| `PROP_ConstV2_Counterweight_Dropped.png` | `48×48` | 有 (`_NormalMap`) |
| `PROP_ConstV2_Counterweight_Hanging.png` | `48×96` | 有 (`_NormalMap`) |
| `PROP_ConstV2_DropPlank.png` | `96×24` | 有 (`_NormalMap`) |
| `PROP_ConstV2_ExitBeacon_Lit_8f_Sheet.png` | `192×128` | 有 (`_NormalMap`) |
| `PROP_ConstV2_ExitBeacon_Off.png` | `48×64` | 有 (`_NormalMap`) |
| `PROP_ConstV2_GroundWinchRope_Cut.png` | `48×32` | 有 (`_NormalMap`) |
| `PROP_ConstV2_GroundWinchRope_Intact.png` | `48×32` | 有 (`_NormalMap`) |
| `PROP_ConstV2_StoneCoverBlock.png` | `40×44` | 有 (`_NormalMap`) |
| `PROP_ConstV2_VictoryFlag_Raise_12f_Sheet.png` | `256×384` | 有 (`_NormalMap`) |
| `PROP_ConstV2_WhiteRope_Cut.png` | `16×64` | 有 (`_NormalMap`) |
| `PROP_ConstV2_WhiteRope_Intact.png` | `16×64` | 有 (`_NormalMap`) |
| `VFX_ConstV2_CannonMuzzleCharge_12f_Sheet.png` | `256×192` | 有 (`_NormalMap`) |
| `VFX_ConstV2_DropLinePreview_8f_Sheet.png` | `256×128` | 有 (`_NormalMap`) |
| `VFX_ConstV2_TrenchDustBurst_8f_Sheet.png` | `512×128` | 有 (`_NormalMap`) |

### `Assets/Art/Era4/BossWaterloo`（7 项）
| 文件名 | 尺寸 (px) | 配套法线图 |
| :--- | :---: | :---: |
| `BOSS_E4_MarshalNey_Death_16f_Sheet.png` | `384×320` | 有 (`_NormalMap`) |
| `BOSS_E4_MarshalNey_DoubleFlagOrder_16f_Sheet.png` | `384×320` | 有 (`_NormalMap`) |
| `BOSS_E4_MarshalNey_Idle_12f_Sheet.png` | `384×240` | 有 (`_NormalMap`) |
| `BOSS_E4_MarshalNey_SaberCharge_16f_Sheet.png` | `384×320` | 有 (`_NormalMap`) |
| `BOSS_E4_MarshalNey_SingleFlagOrder_16f_Sheet.png` | `384×320` | 有 (`_NormalMap`) |
| `BOSS_E4_MarshalNey_Stagger_12f_Sheet.png` | `384×240` | 有 (`_NormalMap`) |
| `BOSS_E4_MarshalNey_Walk_12f_Sheet.png` | `384×240` | 有 (`_NormalMap`) |

### `Assets/Art/Era4/Enemies`（32 项）
| 文件名 | 尺寸 (px) | 配套法线图 |
| :--- | :---: | :---: |
| `ENM_E4_Bayonet_Attack_12f_Sheet.png` | `256×192` | 有 (`_NormalMap`) |
| `ENM_E4_Bayonet_Death_12f_Sheet.png` | `256×192` | 有 (`_NormalMap`) |
| `ENM_E4_Bayonet_Hurt_12f_Sheet.png` | `256×192` | 有 (`_NormalMap`) |
| `ENM_E4_Bayonet_Idle_12f_Sheet.png` | `256×192` | 有 (`_NormalMap`) |
| `ENM_E4_Bayonet_Walk_12f_Sheet.png` | `256×192` | 有 (`_NormalMap`) |
| `ENM_E4_Elite_BridgeCommander_Death_16f_Sheet.png` | `384×320` | 有 (`_NormalMap`) |
| `ENM_E4_Elite_BridgeCommander_FlagCommand_16f_Sheet.png` | `384×320` | 有 (`_NormalMap`) |
| `ENM_E4_Elite_BridgeCommander_Idle_12f_Sheet.png` | `384×240` | 有 (`_NormalMap`) |
| `ENM_E4_Elite_BridgeCommander_SaberSlash_16f_Sheet.png` | `384×320` | 有 (`_NormalMap`) |
| `ENM_E4_Elite_BridgeCommander_Stagger_12f_Sheet.png` | `384×240` | 有 (`_NormalMap`) |
| `ENM_E4_Elite_BridgeCommander_Walk_12f_Sheet.png` | `384×240` | 有 (`_NormalMap`) |
| `ENM_E4_Elite_GuardOfficer_Death_16f_Sheet.png` | `384×320` | 有 (`_NormalMap`) |
| `ENM_E4_Elite_GuardOfficer_GrenadeVolley_16f_Sheet.png` | `384×320` | 有 (`_NormalMap`) |
| `ENM_E4_Elite_GuardOfficer_Idle_12f_Sheet.png` | `384×240` | 有 (`_NormalMap`) |
| `ENM_E4_Elite_GuardOfficer_SaberStrike_12f_Sheet.png` | `384×240` | 有 (`_NormalMap`) |
| `ENM_E4_Elite_GuardOfficer_Stagger_12f_Sheet.png` | `384×240` | 有 (`_NormalMap`) |
| `ENM_E4_Elite_GuardOfficer_Walk_12f_Sheet.png` | `384×240` | 有 (`_NormalMap`) |
| `ENM_E4_FlagBearer_Death_12f_Sheet.png` | `320×240` | 有 (`_NormalMap`) |
| `ENM_E4_FlagBearer_Hurt_12f_Sheet.png` | `320×240` | 有 (`_NormalMap`) |
| `ENM_E4_FlagBearer_Idle_12f_Sheet.png` | `320×240` | 有 (`_NormalMap`) |
| `ENM_E4_FlagBearer_RaiseFlag_12f_Sheet.png` | `320×240` | 有 (`_NormalMap`) |
| `ENM_E4_FlagBearer_Walk_12f_Sheet.png` | `320×240` | 有 (`_NormalMap`) |
| `ENM_E4_Grenadier_Attack_12f_Sheet.png` | `256×192` | 有 (`_NormalMap`) |
| `ENM_E4_Grenadier_Death_12f_Sheet.png` | `256×192` | 有 (`_NormalMap`) |
| `ENM_E4_Grenadier_Hurt_12f_Sheet.png` | `256×192` | 有 (`_NormalMap`) |
| `ENM_E4_Grenadier_Idle_12f_Sheet.png` | `256×192` | 有 (`_NormalMap`) |
| `ENM_E4_Grenadier_Walk_12f_Sheet.png` | `256×192` | 有 (`_NormalMap`) |
| `ENM_E4_LineInfantry_Attack_12f_Sheet.png` | `256×192` | 有 (`_NormalMap`) |
| `ENM_E4_LineInfantry_Death_12f_Sheet.png` | `256×192` | 有 (`_NormalMap`) |
| `ENM_E4_LineInfantry_Hurt_12f_Sheet.png` | `256×192` | 有 (`_NormalMap`) |
| `ENM_E4_LineInfantry_Idle_12f_Sheet.png` | `256×192` | 有 (`_NormalMap`) |
| `ENM_E4_LineInfantry_Walk_12f_Sheet.png` | `256×192` | 有 (`_NormalMap`) |

### `Assets/Art/Era4/Hero/HiRes32`（6 项）
| 文件名 | 尺寸 (px) | 配套法线图 |
| :--- | :---: | :---: |
| `CHAR_Hero_E4_Bayonet_Thrust_12f_Sheet.png` | `800×360` | 有 (`_NormalMap`) |
| `CHAR_Hero_E4_Death_12f_Sheet.png` | `800×360` | 有 (`_NormalMap`) |
| `CHAR_Hero_E4_Flintlock_Shot_12f_Sheet.png` | `800×360` | 有 (`_NormalMap`) |
| `CHAR_Hero_E4_Saber_Attack_12f_Sheet.png` | `800×360` | 有 (`_NormalMap`) |
| `CHAR_Hero_E4_Saber_Idle_12f_Sheet.png` | `800×360` | 有 (`_NormalMap`) |
| `CHAR_Hero_E4_Saber_Run_12f_Sheet.png` | `800×360` | 有 (`_NormalMap`) |

### `Assets/Art/Era4/StageIronBridge`（26 项）
| 文件名 | 尺寸 (px) | 配套法线图 |
| :--- | :---: | :---: |
| `BG2_IronBridge_DistantTruss.png` | `640×160` | 无（天空/UI） |
| `BG3_IronBridge_MistyValley.png` | `640×220` | 无（天空/UI） |
| `BG_Sky_IronBridgeStorm.png` | `640×304` | 无（天空/UI） |
| `PROP_IronBridge_BlastBarrier.png` | `48×44` | 有 (`_NormalMap`) |
| `PROP_IronBridge_BrakePin_Locked.png` | `32×32` | 有 (`_NormalMap`) |
| `PROP_IronBridge_BrakePin_Released.png` | `32×32` | 有 (`_NormalMap`) |
| `PROP_IronBridge_Drawbridge_Falling_12f_Sheet.png` | `448×336` | 有 (`_NormalMap`) |
| `PROP_IronBridge_Drawbridge_Flat.png` | `96×24` | 有 (`_NormalMap`) |
| `PROP_IronBridge_Drawbridge_Raised.png` | `32×96` | 有 (`_NormalMap`) |
| `PROP_IronBridge_ExitBeacon_Lit_8f_Sheet.png` | `192×128` | 有 (`_NormalMap`) |
| `PROP_IronBridge_ExitBeacon_Off.png` | `48×64` | 有 (`_NormalMap`) |
| `PROP_IronBridge_FlagStand_Down.png` | `80×32` | 有 (`_NormalMap`) |
| `PROP_IronBridge_FlagStand_Up.png` | `48×80` | 有 (`_NormalMap`) |
| `PROP_IronBridge_Minecart_12f_Sheet.png` | `256×144` | 有 (`_NormalMap`) |
| `PROP_IronBridge_PierCap.png` | `48×96` | 有 (`_NormalMap`) |
| `PROP_IronBridge_ShortLadder.png` | `24×64` | 有 (`_NormalMap`) |
| `PROP_IronBridge_SideCatwalk.png` | `96×24` | 有 (`_NormalMap`) |
| `PROP_IronBridge_Sling_Cut.png` | `24×72` | 有 (`_NormalMap`) |
| `PROP_IronBridge_Sling_Intact.png` | `24×72` | 有 (`_NormalMap`) |
| `PROP_IronBridge_SteelPlate.png` | `32×40` | 有 (`_NormalMap`) |
| `PROP_IronBridge_Winch_Locked.png` | `48×48` | 有 (`_NormalMap`) |
| `PROP_IronBridge_Winch_Ready.png` | `48×48` | 有 (`_NormalMap`) |
| `PROP_IronBridge_Winch_Turn_12f_Sheet.png` | `192×144` | 有 (`_NormalMap`) |
| `TILE_IronBridge_BrokenEdge.png` | `48×48` | 有 (`_NormalMap`) |
| `TILE_IronBridge_Deck.png` | `160×40` | 有 (`_NormalMap`) |
| `TILE_IronBridge_MudTrench.png` | `160×48` | 有 (`_NormalMap`) |

### `Assets/Art/Era4/StageLaHayeSainte`（20 项）
| 文件名 | 尺寸 (px) | 配套法线图 |
| :--- | :---: | :---: |
| `BG2_Farm_OrchardWalls.png` | `640×160` | 无（天空/UI） |
| `BG3_Farm_WaterlooRidge.png` | `640×220` | 无（天空/UI） |
| `BG_Sky_FarmOvercast.png` | `640×304` | 无（天空/UI） |
| `PROP_Farm_BackDoor_Locked.png` | `40×64` | 有 (`_NormalMap`) |
| `PROP_Farm_BackDoor_Open.png` | `40×64` | 有 (`_NormalMap`) |
| `PROP_Farm_BarnExitGate_Closed.png` | `64×80` | 有 (`_NormalMap`) |
| `PROP_Farm_BarnExitGate_Open.png` | `64×80` | 有 (`_NormalMap`) |
| `PROP_Farm_CourtyardFlag_Lower_12f_Sheet.png` | `192×288` | 有 (`_NormalMap`) |
| `PROP_Farm_CourtyardFlag_Up.png` | `48×96` | 有 (`_NormalMap`) |
| `PROP_Farm_EastFence_Closed.png` | `48×56` | 有 (`_NormalMap`) |
| `PROP_Farm_EastFence_Lowered.png` | `48×24` | 有 (`_NormalMap`) |
| `PROP_Farm_FlagDais.png` | `96×40` | 有 (`_NormalMap`) |
| `PROP_Farm_LowWall.png` | `48×32` | 有 (`_NormalMap`) |
| `PROP_Farm_StoneWall.png` | `48×48` | 有 (`_NormalMap`) |
| `PROP_Farm_WoodenCart_Cracked.png` | `72×44` | 有 (`_NormalMap`) |
| `PROP_Farm_WoodenCart_Destroyed.png` | `72×32` | 有 (`_NormalMap`) |
| `PROP_Farm_WoodenCart_Intact.png` | `72×44` | 有 (`_NormalMap`) |
| `TILE_Farm_BarnRoof.png` | `128×32` | 有 (`_NormalMap`) |
| `TILE_Farm_CobbleGround.png` | `160×48` | 有 (`_NormalMap`) |
| `TILE_Farm_GranaryFloor.png` | `96×24` | 有 (`_NormalMap`) |

### `Assets/Art/Era4/StageWaterloo`（9 项）
| 文件名 | 尺寸 (px) | 配套法线图 |
| :--- | :---: | :---: |
| `BG2_Waterloo_ReverseSlope.png` | `640×160` | 无（天空/UI） |
| `BG3_Waterloo_SmokeRidge.png` | `640×220` | 无（天空/UI） |
| `BG_Sky_WaterlooStorm.png` | `640×304` | 无（天空/UI） |
| `PROP_Waterloo_BgInfantryLine_12f_Sheet.png` | `512×144` | 有 (`_NormalMap`) |
| `PROP_Waterloo_Earthwork.png` | `80×44` | 有 (`_NormalMap`) |
| `PROP_Waterloo_FlagPole_Cut.png` | `48×40` | 有 (`_NormalMap`) |
| `PROP_Waterloo_FlagPole_Double.png` | `64×112` | 有 (`_NormalMap`) |
| `PROP_Waterloo_FlagPole_Single.png` | `48×112` | 有 (`_NormalMap`) |
| `TILE_Waterloo_MudSlope.png` | `160×48` | 有 (`_NormalMap`) |

### `Assets/Art/Era4/VFX`（9 项）
| 文件名 | 尺寸 (px) | 配套法线图 |
| :--- | :---: | :---: |
| `VFX_E4_ArtilleryRing_12f_Sheet.png` | `384×144` | 有 (`_NormalMap`) |
| `VFX_E4_DebrisStone_8f_Sheet.png` | `256×128` | 有 (`_NormalMap`) |
| `VFX_E4_DebrisWood_8f_Sheet.png` | `256×128` | 有 (`_NormalMap`) |
| `VFX_E4_FlagTelegraph_Double_12f_Sheet.png` | `256×192` | 有 (`_NormalMap`) |
| `VFX_E4_FlagTelegraph_Single_12f_Sheet.png` | `256×192` | 有 (`_NormalMap`) |
| `VFX_E4_GroundSightline_8f_Sheet.png` | `512×64` | 有 (`_NormalMap`) |
| `VFX_E4_MudCrater.png` | `64×24` | 有 (`_NormalMap`) |
| `VFX_E4_MusketTracer.png` | `48×12` | 有 (`_NormalMap`) |
| `VFX_E4_MuzzleFlash_8f_Sheet.png` | `192×96` | 有 (`_NormalMap`) |

### `Assets/Art/UI`（5 项）
| 文件名 | 尺寸 (px) | 配套法线图 |
| :--- | :---: | :---: |
| `UI_HUD_Icon_BayonetMusket.png` | `48×48` | 无（天空/UI） |
| `UI_HUD_Icon_Blunderbuss.png` | `48×48` | 无（天空/UI） |
| `UI_HUD_Icon_CavalrySaber.png` | `48×48` | 无（天空/UI） |
| `UI_HUD_Icon_FlintlockPistol.png` | `48×48` | 无（天空/UI） |
| `UI_HUD_Icon_Handcannon.png` | `48×48` | 无（天空/UI） |

### `Assets/Art/UI/WorldMap`（3 项）
| 文件名 | 尺寸 (px) | 配套法线图 |
| :--- | :---: | :---: |
| `UI_Map_BossWaxSeal_Era4.png` | `64×64` | 无（天空/UI） |
| `UI_Map_HeroPawn_Era4.png` | `64×64` | 无（天空/UI） |
| `UI_Map_NapoleonStandard.png` | `32×48` | 无（天空/UI） |
