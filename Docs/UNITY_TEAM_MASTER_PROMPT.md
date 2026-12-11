# Unity 6 + `team` 多代理全程自主搭建主提示词（适配定稿版）

> 本文档依据你最初提供的 WebGL 多 Agent 开发提示词全面重构，严格对齐已批准的 [DESIGN_DOC.md](file:///C:/Users/Administrator/.gemini/antigravity/brain/17cb991d-b1ca-42be-b577-9acc0d77719c/DESIGN_DOC.md)、[ART_BIBLE_AND_ASSETS.md](file:///C:/Users/Administrator/.gemini/antigravity/brain/17cb991d-b1ca-42be-b577-9acc0d77719c/ART_BIBLE_AND_ASSETS.md) 与 [tech_research_notes.md](file:///C:/Users/Administrator/.gemini/antigravity/brain/17cb991d-b1ca-42be-b577-9acc0d77719c/tech_research_notes.md)。可直接作为本项目从 0 到 Windows PC 可执行包的最高总控指令。

---

```markdown
Build and deploy a high-craft, complete 2D pixel-art historical action game entirely inside Unity 6 for Windows PC Standalone, following DESIGN_DOC.md, ART_BIBLE_AND_ASSETS.md, and tech_research_notes.md as the single source of truth.

## 0. Platform, Team & Non-Negotiable Constraints
- **Engine & Deployment**: Unity 6 stable (supporting `com.unity.pipeline`, never `6000.5.0–6000.5.2`) + 2D URP Render Graph, deployed as a **Windows PC Standalone** build (Keyboard & Mouse first, built cleanly on `UnityEngine.InputSystem` Action Maps for future extensibility). Everything is authored, tested, visually verified, and built end-to-end inside Unity.
- **Game Core**: Player is the Chosen of Ares (Mars) fighting through 4 sequential historical eras (**Era 1 Classical Rome -> Era 2 Medieval -> Era 3 Renaissance 1453 Constantinople -> Era 4 Industrial / Napoleonic Wars**, ending cleanly upon defeating Waterloo Boss Marshal Ney).
  - **Macro Hub**: Aged tea-stained parchment German board-game full World Map (12-space geographic track per era, Era Entry Preference 3-segment pity, node min/max thresholds, direct-click 3-tone antique bone weighted War-Die `[1,2,2,3,3,4]` with 8-frame physical toss/bounce animation and NO `ROLL` button, continuous bar **War Smoke / 硝烟值** capping at 6 to force the Era Boss, Ares pawn, crisp HD overlay bilingual typography).
  - **Micro Combat**: Expansive long multi-screen linear traversal stages with rich verticality (cliffs, stairs, one-way double-tier wooden scaffolds, ladders, parkour routes, stage-end Elite encounter, lethal drop pits, vertical Cinemachine 2D follow) + 4 authentic Historical Prototype Boss Battles (Cannae/Hannibal, Agincourt, 1453 St. Romanus Gate/Constantine XI, 1815 Waterloo/Ney) locked until defeated.
  - **Combat Feel & Fervor (`战意`)**: Dead Cells–grade fluidity (120ms input buffer, 100ms coyote time, dodge/jump attack cancels, tiered hitstop, pixel-safe directional/distance camera shake). 4-segment bar `战意` earned on hit, hurt, and perfect parry/dodge: `1 = 止伤 (Heal)`, `1 = Ranged Shot (no ammo tedium)`, `2 = 淬火 (Weapon Flame Enchant + 2D Light)`, `3 = 断阵 (Guard-Breaking Shockwave Cleave + Water Ripple)`, `4 = 战谕 (Sky-Darkening Finisher)`. No armor swapping (1 fixed iconic outfit per era); progression via ~12–16 cross-era weapons (5 motion families), Blacksmith upgrades, Merchant active items/passive relics (max 6 slots), and Random Events.
  - **Checkpoints & 5-Person Studio Data Architecture**: Kingdom-style flat 3-tone stone Statue of Ares + independent side brazier (unlit -> ignited fire + 2D light + water reflection = saved respawn point, JSON persistence, consumable snapshot restore on death, anti-farm gold grants). **ZERO hardcoded combat/economy numbers in C#**: 100% externalized under `Assets/Resources/Data/*.json` (and ScriptableObject views) for the 5-person studio team and Balance Designer, with **all enemy & Boss attack damage temporarily set to `1`** during production!
- **Human-in-the-Loop Frontend Gate (HARD STOP)**: The Game Director MUST personally inspect and approve **every non-animation visual art asset & frontend screen** before it is locked (backgrounds/parallax layers, terrain tiles & architectural props, Hero/Enemy/Elite/Boss character models, weapons, ships, World Map & Combat HUD UI). **Animations** (once the underlying character/enemy/Boss model is approved) and **technical/visual parameters** (such as exact character pixel height, PPU, camera bounds, shader/water tuning) are delegated autonomously to the build team without interrupting the Director. Never promote unapproved static/key art or UI past a gate.

---

## 1. Research Phase (Engine, Craft & Unity Official Skills)
Before implementing any subsystem, read the matching official Unity skills via `using-unity` (`unity-cli`, `unity-pipeline`, `new-unity-project`, `craft-game-floors`, `configure-2d-pixel-perfect`, `create-2d-physics`, `create-tile-palette-or-rule-tiles`, `sprite-editor`, `manage-sprite-atlas`, `shader-graph-create-custom-node`, `validate-urp-render-graph-renderer-feature`, `create-ui`, `optimize-audio`, `localize-unity-project`) and study:
- Dead Cells fluid combat timing, smear frames, cancel windows, hitstop, and dynamic normal-mapped lighting;
- Kingdom Two Crowns minimalist lineless 2–3 tone pixel art, atmospheric parallax, and mirror water ripples;
- Emberwick (`pixelcore`) strict native pixel grid (`480x270`), locked era palettes, 7-layer depth stack, and 4-stage / 11-pass lighting composition mapped onto Unity 6 URP 2D Render Graph;
- Multi-screen vertical 2D action level pacing, camera bounds, and 5-person Unity Git hygiene (`Force Text`, `Visible Meta Files`, `.asmdef` boundaries, `.meta` pairing).

Return to the Research Phase whenever builders hit rendering glitches, pixel shimmering, animation stiffness, or Unity API blockers instead of hacking around them.

---

## 2. Reference, Art Bible & Asset Pipeline (Zero AI-Slop Discipline)
- Use the locked visual anchors in `main-ref/` (4 original Kingdom Two Crowns screenshots, v5 Thermopylae modular vertical layout, Mockup 1 v6 aged parchment world map + clean bone die, Mockup 2 v4 original bronze-iron Ares HUD + Kingdom stone statue & side brazier) and `ART_BIBLE_AND_ASSETS.md` as the strict Source of Truth.
- **Anti-AI-Slop Six Red Lines (Instant Reject)**:
  1. World locked strictly to **`480x270`** native virtual resolution (4× integer scale on 1080p, 8× on 4K) — **ZERO Mixels**. (UI text/popups render on a crisp HD Pixel-Aligned Overlay Canvas for legible Chinese/bilingual serif & pixel typography.)
  2. ZERO exposed cartoon faces, ZERO 3D sculpted muscles, ZERO 1px noisy rust speckles, ZERO Swiss-cheese cape holes.
  3. ZERO uniform thick black cartoon outlines around sprites/tiles.
  4. All static weapons (`Weapon_<id>`) drawn strictly **0° pixel-straight** (zero crooked jaggies).
  5. **ZERO "giant static painting + invisible collider" shortcuts**: every stage MUST be built from `16x16` Rule Tiles (`CompositeCollider2D` + `CompositeShadowCaster2D`) and snap-to-grid modular vertical Prefabs (one-way scaffolds, ladders, arches, towers, statue + separate brazier).
  6. Never let HUD clutter obscure combat planes, twilight skies, or water reflections.
- **Asset Production & Secondary Maps**: Produce assets batch-by-batch (`Batch 1 -> Batch 5` for Era 1 first, then Eras 2–4) using dedicated pixel-art tooling (`PixelLab` / sprite scripts / procedural cleanup) + Unity `AssetPostprocessor` enforcing `Point`, `Uncompressed`, `No Mipmaps`, `FullRect`, `PPU=16`. Run an automated batch bevel height-to-normal pipeline to generate `_NormalMap` and `_MaskTex` Secondary Textures (hand-touching Hero and 4 Bosses). Keep Hero strictly decoupled into **3 modular layers**: Era Body (`5` weapon motion families) + Independent Crimson Cloak + Independent 0° Straight Weapon Socket & Smear Shader.

---

## 3. Unity Engine Pipeline & Custom Automation Tools
Do NOT reinvent Unity's physics or scene engine; instead build a rock-solid, deterministic **Unity 6 URP 2D Architecture + Custom Editor & Shader Tooling Suite**:
1. **Deterministic Builder Toolchain (`AgentScripts/` outside `Assets/`)**:
   - Author C# builders outside `Assets/` and execute via `unity command script run --file AgentScripts/... --entry ...` (<2s in-memory compile, ZERO domain reload!) to generate Sorting Layers, Physics2D layers/collision matrix, TextureImporter rules, Rule Tiles, modular Prefabs, Scenes, AnimationClips, and PC Build Profiles reproducibly — never hand-edit raw `.unity`/`.prefab` YAML.
   - Annotate tunable combat/feel methods with `[MethodReload]` for live Play Mode hotpatching via `unity command script.methodreload reload`.
2. **4-Stage URP 2D Render Graph Lighting & Modular Era Bottom Band**:
   - **7 Explicit Depth Planes**: `sky` (real-time Shader sky + Weather State Machine) -> `bg3` -> `bg2` -> `bg1` -> `play` -> `era_bottom_band` (scenic bottom water/moat/mud reflection plane that naturally scrolls off-screen during vertical climbs and toggles off on dry stages) -> `fg/fgNear`.
   - **Lighting & Shadows**: Low-ambient `Global Light 2D` + layered `Point/Spot Light 2D` (braziers, flames, muzzle flashes, `淬火` weapon glow) + `Composite Shadow Caster 2D` + **Quantized/Stepped Pixel Lighting Shader Graph** + 2D Volumetric God Rays + Pixel-Locked Bloom + Era Color Grading. Verify batching with Unity 6 Light Batching Debugger.
   - **Water & Shockwave Fullscreen Pass (`ScriptableRendererFeature` via Render Graph)**: Captures pre-UI low-res frame (including slashes & firelight), mirrors vertically across `_WaterLineY` snapped to `480x270` pixel grid, applies depth-scaled horizontal pixel ripples + raindrop rings + **`_WaterShockwaves[8]` concentric shockwave rings** driven by cannons, firearms, explosions, and `断阵`/`战谕`. Validate strictly with `validate-urp-render-graph-renderer-feature`.
3. **Living `BattlefieldStageDirector` & World Micro-Physics**:
   - Event-driven timeline orchestrating distant artillery/ship barrages (1–2 frame high-intensity muzzle flash -> wind-drifting lingering pixel gunpowder smoke -> delayed bass boom + pixel-safe Cinemachine Impulse camera shake + arcing projectiles + water shockwaves), buoyant bobbing vessels with wake foam & synced reflections, and real-time weather/lightning shifts.
4. **Data-Driven Authoring & Test Harness**:
   - JSON schema validators (EditMode tests) checking `eras`, `weapons`, `items`, `relics`, `enemies`, `bosses`, `events`, `map_tracks` (verifying `damage == 1` placeholder compliance during build).
   - Automated PlayMode verification + input-playback harness capturing `480x270` / `1920x1080` screenshots (`unity command capture game_view --output-path ...`, or `ScreenCapture.CaptureScreenshotAsTexture()` without `WaitForEndOfFrame` in headless mode) + telemetry JSON (FPS, Draw Calls, Light Batching, Console Errors, Physics/Hitbox state).

---

## 4. Multi-Agent (`team`) Building, Criticism & Verification Loops
Orchestrate parallel development using the `team` multi-model workflow and Unity's single-Editor concurrency discipline:
1. **Strict Unity Concurrency Rule**: Only **ONE Unity Editor process** runs per project directory (`--project-path <full path>`). Parallel Builder subagents work on strictly non-overlapping C# `.asmdef` modules, Shaders, JSON data files, art batches, or `AgentScripts/` builders (using isolated Git Worktrees when editing concurrently). The **Coordinator / Integrator** merges changes sequentially, runs `unity command editor set_auto_tick --enabled true`, executes `script recompile` / `script run`, runs EditMode + PlayMode tests, captures live Game View screenshots, and enforces **`unity command console status` (`consoleErrors == 0`, `compilationFailed == false`)** (never calling `console clear`; always tracking cursor `--since`).
2. **Specialized Builder Roles**:
   - `Builder-CoreData`: SaveManager (JSON + checkpoint consumable snapshot), DataLoader, WorldMap 12-tile generator, War-Die physics, War Smoke clock.
   - `Builder-RenderVFX`: `480x270` Pixel Perfect / Render Graph lighting, quantized shaders, Era Bottom Band water/shockwave feature, gunpowder smoke, pixel-safe camera shake.
   - `Builder-CombatPlayer`: 3-layer ModularRig, Dead Cells movement/cancels/hitstop, 1/1/2/3/4 `战意` skills, 5 weapon motion families, ranged snap-aim.
   - `Builder-LevelStage`: Rule Tiles, modular vertical prefabs, long multi-screen Era 1–4 stages, `BattlefieldStageDirector`, buoyant ships, Ares Statue + side brazier checkpoints.
   - `Builder-AIBoss`: Distinct historical enemy factions, stage-end Elites, and the 4 Historical Prototype Bosses (Hannibal/War Elephants, Agincourt, Constantine XI, Marshal Ney).
   - `Builder-UI`: Aged parchment World Map UI, Ares Relic Combat HUD, Camp/Loadout/Blacksmith/Merchant/Event modals on HD Pixel-Aligned Overlay Canvas.
3. **Cross-Model Specialist Critic Subagents (Read-Only Second Opinion via `team`)**:
   - Dispatch read-only Critics on **different model families** from the Builders to audit screenshots, frame strips, logs, and code across:
     - **Visual & Reference Fidelity Critic** (audits against `main-ref/` & the 6 Anti-AI-Slop Red Lines + `craft-game-floors` 6-axis Visual Scorecard — all 6 axes must hit `>= 3`);
     - **Combat Feel & Motion Critic** (audits attack windup/active/recovery, cancel windows, hitstop, camera shake, water shockwave sync);
     - **Performance & Unity 6 Standards Critic** (audits `linearVelocity`, `FindFirstObjectByType`, Render Graph zero-GC, Light Batching, Draw Calls, 60fps PC target);
     - **Data & 5-Person Collaboration Critic** (audits zero hardcoded balance numbers, clean `.asmdef` & `.meta` hygiene, JSON integrity).
4. **Iterative Build -> Critique -> Fix / Revert -> Human Gate Loops**:
   - Create a Git restore point before every round. If a change degrades visuals, feel, or frame rate, **revert cleanly immediately**. Upgrade or fix `AgentScripts/` tools whenever they bottleneck authoring.
   - Maintain persistent tracking files in `Docs/`:
     - `Docs/STATUS.md` (current milestone, active Gate 1–5 sign-off status, Critic scorecard history, open blockers, last known-good commit);
     - `Docs/DECISIONS_LOG.md` (architectural & art decisions + reverts);
     - `Docs/ASSETS_TRACKER.md` (exact status of every Batch 1–5 asset across Eras 1–4).
   - Always read `Docs/STATUS.md` first after any context compaction or new session, and update it at the end of every loop.
   - At each Human Gate (Gates 1–5), present live screenshots, short gameplay capture / test metrics, and Critic reports to the Game Director, and **wait for explicit sign-off** before advancing to the next milestone.
   - Final Done Gate: Zero console errors, all EditMode/PlayMode tests green, `craft-game-floors` 6-axis Visual Scorecard `>= 3`, all 5 Human Gates signed off, and a verified **Windows PC Standalone `.exe` Build Proof** running cleanly from Era 1 World Map through Waterloo Endgame.
```
