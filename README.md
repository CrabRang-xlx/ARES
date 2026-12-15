# Epoch of War（战神征途 / ARES）

> 一款基于 **Unity 6 (6000.6.7f1, URP 2D)** 开发的横版像素动作 × 历史战棋世界地图游戏。当前版本完整串联 **第一时代（古典时代）** 与 **第二时代（中世纪）** 全流程，支持实时 **中 / 英双语切换**。

---

## 当前包含内容（Era I + Era II 完整闭环）

- **世界地图战棋循环 (`Assets/Scenes/WorldMap_Main.unity`)**
  - 古羊皮纸桌游式 13 节点地中海/欧洲战役轨道、直接点击掷骨骰、战意硝烟值、铁匠铺兵器锻造（跨时代继承升级）、行商主动战具与被动遗物、历史随机事件、战后营地二选一。
- **第一时代 · 古典时代（Classical Era）**
  - `Gate2_Thermopylae_Sandbox.unity` — 温泉关隘口（Thermopylae）
  - `Era1_Alesia.unity` — 阿莱西亚围城（Siege of Alesia）
  - `Era1_Boss_Cannae.unity` — 坎尼会战 · 汉尼拔与战象（Era I Boss）
- **第二时代 · 中世纪（Medieval Era）**
  - `Era2_RainSiegeBridge.unity` — 奥尔良雨夜攻桥（Orléans 1429）
  - `Era2_BurningKeep.unity` — 阿卡炽焰要塞（Acre 1191）
  - `Era2_Boss_Agincourt.unity` — 阿金库尔泥雨阵地与铁甲统帅（Era II Boss）

---

## 如何运行与试玩（Quick Start）

### 方式一：使用 Unity 6 打开工程
1. 安装 **Unity `6000.6.7f1`**（含 Windows Build Support）。
2. 克隆本仓库并用 Unity Hub 打开项目根目录：
   ```bash
   git clone https://github.com/Frank233-23-2/ARES.git
   ```
3. 打开入口场景 `Assets/Scenes/WorldMap_Main.unity`，点击 **Play** 即可从第一时代世界地图一路玩到第二时代通关。
4. 如需一键打包 Windows x64 独立可执行版，在 Unity 顶部菜单点击：
   `Tools -> EpochOfWar -> Build Windows x64 Standalone (Era 1 + Era 2)`

### 操作按键（Controls）

| 按键 | 功能（中文） | Action (EN) |
| :--- | :--- | :--- |
| `A` / `D` | 左右移动 | Move Left / Right |
| `Space` | 跳跃 / 掷骰（世界地图） | Jump / Roll Die (World Map) |
| `S` + `Space` | 快速下穿单向平台 | Drop Through One-Way Platform |
| `J` / 鼠标左键 | 近战连击 | Melee Combo |
| `Shift` | 冲刺 / 冲刺攻击 | Dash / Dash Attack |
| `Tab` | 切换近战武器 | Switch Melee Weapon |
| `U` / 鼠标右键 | 瞄准射击（弓箭 / 十字弩） | Aim & Shoot (Bow / Arbalest) |
| `E` | 消耗战意召唤远程齐射（3 波） | Call Ranged Volley (3 Waves) |
| `Q` / `R` / `C` / `V` | 战意技（治疗 / 附魔 / 破阵 / 敕令） | Fervor Skills (Heal / Enchant / Linebreaker / Edict) |
| `1` / `2` | 使用主动道具 | Use Active Item |
| `F` | 点亮阿瑞斯雕像存档点 | Interact with Ares Shrine |
| `F8` | 实时切换中 / 英文 | Toggle ZH / EN Language |

---

## 目录结构（Project Structure）

- `Assets/Scenes/` — 世界地图与 Era I / Era II 全部关卡场景
- `Assets/Scripts/Core/` — 局内/局外存档、数据加载、事件总线、本地化服务
- `Assets/Scripts/Player/` — 主角移动、战斗连击、动画驱动、战意系统
- `Assets/Scripts/Combat/` — 敌人模块化 AI（`OrleansV2` / `AcreV2` / `AgincourtV2`）、Boss 控制器、HUD、机关交互
- `Assets/Scripts/WorldMap/` — 世界地图控制器与铁匠/行商/事件界面
- `Assets/Scripts/Rendering/` — URP 2D 像素相机、水面倒影与动态天气背景
- `Assets/Scripts/Editor/` — 关卡自动构建器与 Windows 打包脚本
- `Assets/Resources/Data/` — 关卡、敌人、武器、中英双语 JSON 配置
- `Assets/Tests/EditMode/` — 209 项 EditMode 自动化回归测试

---

## 参与游戏设计与协作（Contributing）

欢迎下载试玩并参与关卡设计、战斗手感、Boss 机制与美术建议！
- **提建议 / 反馈 Bug**：直接在仓库的 **Issues** 页面新建 Issue，附上截图与想法即可。
- **参与修改**：建议新建功能分支（Feature Branch）提交改动并发起 **Pull Request**；提交前请运行 Unity EditMode Test Runner 确认全量测试通过。
