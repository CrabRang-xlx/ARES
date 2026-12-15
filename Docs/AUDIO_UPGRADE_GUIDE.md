# 战神征途（Epoch of War / ARES）—— 音效与配乐升级需求清单（v1.0）

> 文档用途：汇总当前工程的音频现状、需要替换的占位/合成音、缺失的环境音与 BGM，以及统一的文件命名与格式规范，供负责音频的成员按表收集、制作和替换。
> 当前音频根目录：`Assets/Resources/Audio/`（目前仅有 `SFX/` 下 20 个 Era 1 基础 CC0 音效，无 BGM、无环境循环音、无 AudioMixer）
> 代码仓库：`https://github.com/MIJIHa0/ARES`

---

## 1. 音频格式、目录与版权规范

在找素材或自制音频前，先按以下规格统一，入库后程序可直接无缝对接：

| 类别 | 存放目录 | 推荐格式 | 声道 / 采样率 | 循环方式 | 音量参考（峰值 / 响度） |
| :--- | :--- | :--- | :--- | :--- | :--- |
| 背景音乐（BGM） | `Assets/Resources/Audio/BGM/` | `.ogg`（Vorbis 160–192 kbps） | 立体声 Stereo / 44.1 kHz | 无缝循环（Loop） | 响度约 `-16 LUFS`，避免盖过打击音效 |
| 环境底噪（Ambient） | `Assets/Resources/Audio/Ambient/` | `.ogg` | 立体声 Stereo / 44.1 kHz | 无缝循环（Loop） | 响度约 `-22 LUFS`，柔和铺底不刺耳 |
| 战斗与 UI 音效（SFX） | `Assets/Resources/Audio/SFX/` | `.wav`（短瞬态）或 `.ogg`（中长音效） | 单声道 Mono / 44.1 kHz | 单次播放（One-Shot） | 峰值控制在 `-1 dB` 以内，首尾切干净不留静音 |

- **版权要求**：免费外部素材仅采用 **CC0 / Royalty-Free 可商用** 来源（如 Freesound CC0、Sonniss GDC、Kenney、OpenGameArt CC0），新增素材同步在 `Assets/Resources/Audio/SFX/ATTRIBUTION_CC0.txt` 登记来源。
- **混音架构（需程序配合）**：在 Unity 中新建 `Assets/Audio/MainAudioMixer.mixer`，分设 `Master / BGM / SFX / Ambient` 4 条总线，用于接入设置界面音量滑块与 Boss 开场演出自动压低 BGM。

---

## 2. 最高优先（P0）：补齐 BGM 与环境底噪

目前世界地图和所有战斗关均无背景音乐和环境循环音，优先补齐以下 9 条音频即可立刻拉起整部作品的氛围。

### 2.1 背景音乐（`Assets/Resources/Audio/BGM/`）

| 建议文件名 | 适用场景 | 风格与听感方向 | 时长参考 | 状态 |
| :--- | :--- | :--- | :--- | :--- |
| `bgm_worldmap_campaign.ogg` | 世界地图（`WorldMap_Main`） | 厚重古典/中世纪战棋战略风：低音大提琴、定音鼓、轻微铜管与羊皮纸氛围 | 90–150s 无缝循环 | 缺失 |
| `bgm_era1_classical_battle.ogg` | Era 1 通用关（温泉关 / 阿莱西亚） | 紧凑激昂的罗马军团行军与厮杀感：战鼓、号角、短促弦乐 | 90–120s 无缝循环 | 缺失 |
| `bgm_era1_boss_cannae.ogg` | Era 1 Boss 战（坎尼会战 · 汉尼拔） | 史诗压迫感：重低音铜管、非洲战鼓节奏、紧张弦乐爬升 | 90–150s 无缝循环 | 缺失 |
| `bgm_era2_medieval_battle.ogg` | Era 2 通用关（奥尔良 / 阿卡要塞） | 阴沉凌厉的中世纪攻城战：重击铁鼓、低沉弦乐、冷冽金属节奏 | 90–120s 无缝循环 | 缺失 |
| `bgm_era2_boss_agincourt.ogg` | Era 2 Boss 战（阿金库尔铁甲统帅） | 暴雨决战压迫感：急促马蹄节奏感、低音合唱或号角、沉重打击乐 | 90–150s 无缝循环 | 缺失 |

### 2.2 环境循环底噪（`Assets/Resources/Audio/Ambient/`）

| 建议文件名 | 适用场景 | 声音元素 | 时长参考 | 状态 |
| :--- | :--- | :--- | :--- | :--- |
| `amb_aegean_shore.ogg` | 温泉关（Era 1） | 爱琴海浪拍岸 + 轻微海风 + 极远处沉闷火焰感 | 30–60s 无缝循环 | 缺失 |
| `amb_siege_wind_fire.ogg` | 阿莱西亚（Era 1） | 荒野冷风 + 远处木寨火堆噼啪 | 30–60s 无缝循环 | 缺失 |
| `amb_storm_rain.ogg` | 奥尔良 V2 / 阿金库尔 V2（Era 2） | 持续中到大雨雨声 + 间歇远方闷雷与风声 | 30–60s 无缝循环 | 缺失 |
| `amb_burning_harbor.ogg` | 阿卡要塞 V2（Era 2） | 烈火呼啸噼啪 + 港湾海浪拍打石堤 | 30–60s 无缝循环 | 缺失 |

---

## 3. 最高优先（P0）：替换世界地图代码合成音 & 补齐 UI 音效

当前 `WorldMapController.cs`（第 2013–2052 行）里的 4 个桌游音效全部由代码用正弦波和白噪生成，听感偏电子蜂鸣；同时缺少界面交互音效。

| 建议文件名（置于 `SFX/`） | 用途 | 现状 | 听感要求 |
| :--- | :--- | :--- | :--- |
| `sfx_map_dice_roll.wav` | 点击古骨骰子抛掷 | 代码合成（`DiceClack`） | 真实骨骰/木骰在硬木桌盘上清脆翻滚弹跳声 |
| `sfx_map_pawn_hop.wav` | 铸铁棋子逐格跳动 | 代码合成（`PawnHop`） | 厚重金属/木棋子轻敲地图的沉实“笃”声 |
| `sfx_map_forge_clang.wav` | 铁匠铺强化兵器 | 代码合成（`ForgeClang`） | 铁锤重敲铁砧的清亮回响 + 轻微淬火嘶声 |
| `sfx_map_coin_chime.wav` | 行商买卖 / 缴获金币 | 代码合成（`CoinChime`） | 数枚金属硬币清脆碰撞落袋声 |
| `sfx_ui_click.wav` | 按钮点击 | 缺失 | 克制的木/铜质感短促轻击声（不刺耳） |
| `sfx_ui_parchment_open.wav` | 打开弹窗 / 切换界面 | 缺失 | 羊皮纸翻页或展开的沙沙声 |
| `sfx_map_smoke_full.ogg` | 硝烟值满 6/6 触发 Boss 警报 | 缺失 | 低沉战鼓 + 沉重战争号角短鸣 |
| `sfx_victory_fanfare.ogg` | 关卡大捷 / 跨时代通关结算 | 缺失 | 简短有力的古典/中世纪凯旋铜管短乐句（2–3 秒） |

---

## 4. 高优先（P1）：主角动作、受击与通用战斗手感升级

### 4.1 现有音效需要替换或增加随机变体
当前以下核心战斗音每类仅 1 条，连击时重复感强；另外 `sfx_hero_hurt` 此前实机反馈听感偏怪，需重点替换：

| 现有文件名 | 建议扩充 / 替换方案 | 听感方向 |
| :--- | :--- | :--- |
| `sfx_hero_hurt.ogg` | **直接替换**（建议 2 个变体 `_01/_02`） | 贴近盔甲受击闷响 + 短促克制的战士吃痛声，去掉当前怪异人声感 |
| `sfx_swing_light.wav` | 扩充至 3 个变体（`_01`~`_03`） | 利刃快速破风“唰”声，区分单手剑/长矛轻击 |
| `sfx_swing_heavy.wav` | 扩充至 2–3 个变体（`_01`~`_03`） | 重斧/战锤沉重呼啸声，低频更扎实 |
| `sfx_hit_flesh.ogg` | 扩充至 3 个变体（`_01`~`_03`） | 刀刃切入护甲与皮肉的脆利命中感，提升打击反馈 |
| `sfx_hit_heavy.ogg` | 扩充至 2–3 个变体（`_01`~`_03`） | 重击砸甲 + 低频冲击，配合顿帧和震屏 |

### 4.2 完全缺失的主角与敌人基础动作音

| 建议文件名（置于 `SFX/`） | 触发时机 | 听感方向 |
| :--- | :--- | :--- |
| `sfx_footstep_stone_01..03.wav` | 石桥 / 城墙跑步脚步 | 铁靴踩在石板上的短促轻脆脚步（音量低、不吵） |
| `sfx_footstep_wood_01..03.wav` | 木架 / 吊桥 / 焦木板脚步 | 踩在空心木板上的沉闷木质脚步 |
| `sfx_footstep_mud_01..03.wav` | 阿金库尔泥沼与泥壕脚步 | 湿重踩泥拔脚声，直接强化泥地减速体感 |
| `sfx_hero_jump.wav` | 起跳 | 盔甲轻响 + 蹬地破风 |
| `sfx_hero_land.wav` | 落地 | 铁靴厚重着地顿感 |
| `sfx_hero_dash.wav` | `Shift` 冲刺穿身 | 利落高速气流破风 + 披风甩动声 |
| `sfx_weapon_swap.wav` | `Tab` 切换近战武器 | 清脆短促的金属拔刃 / 换械声 |
| `sfx_guard_break.ogg` | 重击/断阵破除敌人盾防 | 厚重盾牌被震开或木盾碎裂的强反馈音 |
| `sfx_enemy_telegraph.wav` | 精英/重兵攻击前摇预警 | 简短清晰的金属出鞘或低鸣提示音，帮助玩家看帧躲避 |
| `sfx_enemy_death_01..03.wav` | 敌人倒地阵亡 | 盔甲散落砸地 + 低沉倒地声（区分小兵与重甲） |
| `sfx_water_splash_heavy.ogg` | 敌人/重物坠入护城河或港湾（`splashdown`） | 厚重落水大水花声 |

---

## 5. 高优先（P1）：Era 2 三关专属拟音（替换借用 Era 1 变速拼凑）

目前 `OrleansV2EffectDirector`、`AcreV2EffectDirector`、`AgincourtV2EffectDirector` 和 `OrleansDrownedBellTheater` 大量借用 `sfx_boulder_impact`、`sfx_brazier_ignite`、`sfx_shield_clang` 变速拼凑，需逐步换为专属真实音效：

| 关卡 / 模块 | 建议文件名（置于 `SFX/`） | 当前临时替代方案 | 期望真实听感 |
| :--- | :--- | :--- | :--- |
| Era 2 武器 | `sfx_crossbow_release.wav` | 借用 `sfx_bow_release` | 绞盘重钢弩机械扳机“咔哒”+ 强力弦震发射声 |
| Era 2 武器 | `sfx_hammer_smash.wav` | 借用 `sfx_hit_heavy` | 战锤砸中板甲的沉闷金属轰鸣 |
| 奥尔良 V2 | `sfx_powder_blast.ogg` | 借用 `boulder_impact + brazier_ignite` | 黑火药桶沉重闷爆 + 碎屑飞溅 |
| 奥尔良 V2 | `sfx_boiling_oil_pour.ogg` | 无专属音 | 滚油倾倒哗啦声 + 接触地面/火焰的滋滋沸腾声 |
| 奥尔良 V2 | `sfx_steam_vent.ogg` | 借用 `brazier_ignite` | 锅炉油阀泄压的刺耳高压蒸汽喷射声 |
| 奥尔良 V2 | `sfx_drowned_bell_toll.ogg` | 借用 `sfx_shield_clang` 降调 | 河滩深沉悠长的青铜大钟撞鸣（带水雾余韵） |
| 奥尔良 V2 | `sfx_battering_ram_hit.ogg` | 借用 `sfx_drawbridge_drop` | 重木攻城槌撞击城门的巨响与木门震颤 |
| 阿卡 V2 | `sfx_greek_fire_burst.ogg` | 借用 `boulder_impact + brazier_ignite` | 希腊火桶轰然燃爆 + 猛烈火舌蹿升 |
| 阿卡 V2 | `sfx_plank_crack.wav` | 借用 `sfx_rope_snap` | 焦木板受重压时的咔嚓断裂与碎木坠落 |
| 阿卡 V2 | `sfx_chain_cage_swing.wav` | 借用 `sfx_shield_clang` | 沉重铁链拉扯晃动与铁笼撞击声 |
| 阿卡 V2 | `sfx_flamethrower_spray.ogg` | 借用 `sfx_brazier_ignite` | 手压喷火器加压喷出持续火焰流声 |
| 阿金库尔 V2 | `sfx_thunder_crack.ogg` | 借用 `sfx_skill_ares_edict` | 近距离撕裂空气的干脆炸雷 + 滚动雷鸣 |
| 阿金库尔 V2 | `sfx_warhound_bark_bite.wav` | 无专属音 | 战犬低吼、扑咬撕扯声 |
| 阿金库尔 V2 | `sfx_medieval_horn.ogg` | 借用 `sfx_naval_horn` | 中世纪英军指挥官短促尖锐的战场铜号 |

---

## 6. 中优先（P2）：Era 3 君士坦丁堡提前预留清单

如负责音频的成员在统一搜集素材，可顺带一并备好 Era 3 核心音色，避免后续二次找库：

| 建议文件名 | 用途 | 听感方向 |
| :--- | :--- | :--- |
| `sfx_arquebus_shot.ogg` | 火绳枪 / 手铳击发 | 清脆爆裂的黑火药枪响 + 轻微回声 |
| `sfx_urban_cannon_distant.ogg` | 狄奥多西城墙远处乌尔班巨炮轰鸣 | 极低频震撼炮击 + 城墙碎石滚落感 |
| `sfx_harbor_chain_winch.ogg` | 金角湾铁链绞盘拉紧 | 巨型铁链绷紧摩擦 + 棘轮卡扣声 |
| `bgm_era3_constantinople.ogg` | Era 3 战斗背景音乐 | 拜占庭与奥斯曼风格融合的宏大围城配乐 |
| `bgm_era3_boss_constantine.ogg` | 圣罗曼努斯门终战 Boss 配乐 | 悲壮决绝的终战交响与密集战鼓 |

---

## 7. 交付与验收建议

1. **分批替换、边换边听**：优先交付 **第 2 节（BGM + 环境音）** 与 **第 3 节（世界地图 4 合成音替换）**，这两块对实机观感提升最立竿见影；随后推进 **第 4 节（主角动作与打击变体）** 和 **第 5 节（Era 2 机关/兵种专属音）**。
2. **命名对齐即插即用**：替换现有 20 个基础 SFX 时，保持原文件名不变直接覆盖 `Assets/Resources/Audio/SFX/` 下的对应文件，程序无需改代码即可生效；新增文件名按上表命名入库后通知程序挂载到对应事件即可。
