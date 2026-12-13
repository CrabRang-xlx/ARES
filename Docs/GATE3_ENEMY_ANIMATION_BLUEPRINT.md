# EpochOfWar — Gate 1 Batch 3 Co-Review & Animation Blueprint

**GPT-6.3 review for Gemini · Era 1 · Unity 6 · 640×360 · PPU=16**

## 1. Art direction verdict

| Batch | Verdict | Required action |
|---|---|---|
| 3A — Thermopylae regulars | 🟢 Pass | Native-resolution cleanup and contrast adjustments |
| 3A — Immortal Centurion | 🟡 Conditional pass | Replace helmet before animation production |
| 3B — Alesia regulars | 🟢 Pass | Strengthen faction readability against dark scenery |
| 3B — Tribal War-Chieftain | 🟢 Pass | Preserve antlers and cloak through animation |
| Gate 3 animation production | 🟡 Proceed with specifications below | Establish combat timing and animation hooks |

**Director's observation is correct.** The Immortal's current helmet immediately competes with the Roman protagonist's visual identity. This is the most important correction across the ten designs.

The remaining nine characters have sufficiently distinct silhouettes to proceed.

---

# 2. Per-character visual audit

## 2.1 Thermopylae — Seleucid faction

The strongest feature of Image 1 is its restrained combination of aged bronze, dark teal, indigo and burnt leather. Preserve that restraint when translating the concepts into native pixel art.

| Character | Target height | Verdict | Required refinement |
|---|---:|---|---|
| **Tower-Shield Infantry** 塔盾步兵 | 44px | Pass | Preserve the uninterrupted rectangular shield silhouette. Reduce wood grain to three broad value groups. Add a broken 1px bronze highlight along the upper edge and leading corner. Keep both feet readable beneath it. |
| **Phalanx Spearman** 方阵长矛兵 | 43px | Pass | Excellent teal faction identifier. Consolidate scale armor into 3–4 readable bands. Preserve a continuous 1–2px shaft and distinct silver tip against the dark mountains. |
| **Cliff Fire-Archer** 悬崖火箭手 | 41px | Pass | Separate hood, face opening and shoulder. Keep a small amber facial slit. Limit the resting flame to approximately 3×4px so it remains subordinate to the environmental braziers. |
| **Scaffold Twin-Blade** 木架双刃突袭兵 | 40px | Pass with cleanup | Highest risk of disappearing against Image 3's foliage. Add muted blue-violet shoulder highlights. Maintain two separated silver crescents and a pronounced crouched posture. |
| **Immortal Centurion** 不死军百夫长 | 55px | Redesign head | Preserve the gold shield, dark lamellar armor, imperial purple cloak and imposing proportions. Replace the entire plumed head silhouette. |

### Immortal Centurion — mandatory V2 correction

**Recommended identity: Persian-inspired imperial guard.**

A small historical qualification matters here. Achaemenid elite infantry are documented with fluted hats and felt head coverings, including cheek and neck protection. However, the precise identification of *kidaris* varies, and a gold ceremonial full-face mask is better treated as artistic interpretation. The Seleucid defense of Thermopylae occurred in 191 BCE, considerably later than the Achaemenid Immortals. [Encyclopaedia Iranica — Army](https://www.iranicaonline.org/articles/army-i/), [Persian crowns and terminology](https://www.iranicaonline.org/articles/crown-i/), [Cambridge — The Seleucid Army](https://www.cambridge.org/core/books/abs/seleucid-army/defence-of-thermopylae-191-bc/94B175BC08B49C2090E9A3DD9EA121CC).

For EpochOfWar, the proposed Persian-inspired interpretation is visually preferable.

| Element | V2 art specification |
|---|---|
| Crown | Tall, slightly outward-flared, vertically fluted ceremonial cap. Approximately 9px wide × 7px high. Flattened upper silhouette. |
| Fluting | Three readable vertical bronze-gold ridges with deep brown recesses. |
| Diadem | Continuous 1–2px gold forehead band with one restrained central ornament. |
| Face | Sculpted gold ceremonial mask, dark horizontal eye opening, simplified planar cheeks. |
| Cloth | Deep indigo wrap enclosing the neck and rear of the head, with a short descending fold. |
| Shoulders | Broad, dark and symmetrical with restrained gold accents. |
| Cloak | Imperial aubergine with antique-gold edging. Preserve its heavy, trailing motion. |
| Remove | Horsehair crest, Corinthian nose guard, Greek cheek-plate silhouette and Roman-style transverse plume. |

**Suggested native palette**

| Material | Shadow | Midtone | Highlight |
|---|---|---|---|
| Antique gold | `#503224` | `#AB7640` | `#E6BC70` |
| Ceremonial mask | `#68452C` | `#C09250` | `#F3D08A` |
| Indigo wrap | `#211D30` | `#393450` | `#66617B` |
| Imperial purple | `#291A2D` | `#522B48` | `#85506A` |
| Dark armor | `#201D28` | `#403743` | `#746354` |

Reserve the brightest gold for the crown and mask. The viewer should find the elite's face immediately.

The decisive silhouette distinction is simple.

- **Roman hero:** swept plume, narrow upright body, flowing crimson cape.
- **Immortal:** elevated cylindrical crown, broad armored shoulders, gold mask, massive shield.
- **Gaul chieftain:** branching antlers, fur mantle, irregular green cloak.

All three should remain identifiable in solid black.

---

## 2.2 Alesia — Gaul faction

Image 2 has excellent cultural and material separation from Image 1. Its primary risk is the accumulation of dark green, brown and charcoal against vegetation and wooden fortifications.

| Character | Target height | Verdict | Required refinement |
|---|---:|---|---|
| **Round-Shield Berserker** 圆盾狂战士 | 42px | Pass | Preserve exposed arm, fur shoulders and compact green shield. Give the shield boss a small cool silver highlight. Maintain an aggressive forward lean. |
| **Javelin Thrower** 标枪投掷手 | 41px | Pass with cleanup | Lift the pine-green hood one value step. Simplify the carried equipment into two or three readable diagonal clusters. Keep the raised-arm silhouette separate from the helmet line. |
| **Heavy Battleaxe Soldier** 巨斧重甲兵 | 44px | Pass | Strongest regular heavy silhouette. Reduce chainmail noise and consolidate the fur mantle. Keep a broad silver highlight on the axe shape and dark separation underneath. |
| **Carnyx War-Horn Drummer** 战号鼓手 | 40px | Pass with clearance check | Excellent support-unit identity. Preserve the tall hooked horn and cream drumhead. The horn may exceed a 64px cell, so reserve a taller sheet if necessary. |
| **Tribal War-Chieftain** 部落战酋 | 55px | Pass | Excellent elite silhouette. Preserve branching antlers with a minimum 2px main structure. Separate the pine cloak from the fur mantle using a muted moss highlight. Retain the round bronze shield. |

**Important gameplay consistency:** The Gaul Berserker and Chieftain both carry shields, but `enemies.json` currently sets `frontShielded=false` for both. Their idle poses should communicate aggression rather than permanent blocking.

Alesia has no live-stage screenshot in the supplied references. Its recommendations remain provisional until tested against the actual `dusk_siege` and `night_fire` variants.

---

## 2.3 Shared visual production rules

Image 3 remains the final authority for scale and lighting.

| Property | Production lock |
|---|---|
| Native resolution | 640×360 |
| Pixels per unit | 16 |
| Hero reference | Approximately 42px |
| Regular enemy height | 40–44px, or 2.50–2.75 Unity units |
| Elite height | 52–56px, or 3.25–3.50 Unity units |
| Regular-to-hero ratio | 95–105% |
| Elite-to-hero ratio | 124–133% |
| Material shading | 2–3 primary values per material |
| Rim lighting | Selective broken 1px clusters |
| Outline | Local dark material colors, no continuous black sticker outline |
| Texture filtering | Point |
| Compression | Uncompressed |
| Mipmaps | Disabled |
| Mesh | FullRect |
| Transform scale | `(1,1,1)` |

Measure height from the planted sole to the highest permanent headwear pixel. Exclude handheld equipment and transient effects.

**Do not directly downsample the JPEG concepts into production sprites.** Use them as design references and reconstruct the pixel clusters at native resolution. The existing fine armor texture would otherwise turn into visual noise.

---

# 3. Gate 3 — Combat code audit

I inspected both requested files, along with the related stage configuration, hero damage handling and pixel-art importer.

### Existing verified combat parameters

| Parameter | Current value |
|---|---:|
| Patrol radius | 3u / 48px |
| Aggro range | 8u / 128px |
| Attack range | 1.4u / 22.4px |
| Windup | 0.36s |
| Recovery | 0.52s |
| Stagger | 0.45s |
| Shield recoil | 0.15s |
| Hurt recoil | 0.12s |
| Hit flash | 0.08s |
| Hero invulnerability | 0.65s |
| Enemy attack damage | **1 — development lock** |

### Current implementation gaps

| Location | Finding | Required Gate 3 extension |
|---|---|---|
| `EnemyUnitController.cs:142` | Shared state machine for every enemy | Add move-specific execution timing. |
| `:217 Chase()` | Every enemy approaches melee range | Add ranged and elite positioning logic. |
| `:265 SetFacing()` | `flipX = !right` | Author all source animation sheets facing **right**. |
| `:272 EnterState()` | Windup currently changes renderer tint | Add state-driven animation playback. |
| `:286 AttackPlayer()` | Single forward overlap check | Add per-move contact events and ranged release. |
| `:306 ApplyDamage()` | Front shielding applies regardless of attack pose | Add explicit guard-phase eligibility for the elite. |
| `:349 RecoilFromShield()` | Blocking enters `Recover` | Add a dedicated visual recoil trigger. |
| `:363 Die()` | Physics and colliders disable immediately | Continue visual death playback independently. |

The present controller is a good foundation for basic melee combat. It does not yet implement role-specific attacks, enemy animation playback or elite patterns.

---

# 4. Gate 3A — Exact regular enemy animation specification

## 4.1 Sheet geometry

Retain the project's Art Bible cell dimensions wherever they provide sufficient clearance.

All frame numbers below are **one-based**.

| Enemy ID | Body height | Cell | Ground pivot, bottom-left px | Normalized pivot |
|---|---:|---:|---:|---:|
| `enm_e1_sel_tower_shield` | 44px | 64×64 | (32,4) | (0.5,0.0625) |
| `enm_e1_sel_phalanx` | 43px | 64×64 | (32,4) | (0.5,0.0625) |
| `enm_e1_sel_fire_archer` | 41px | 64×64 | (32,4) | (0.5,0.0625) |
| `enm_e1_sel_twin_blade` | 40px | 64×64 | (32,4) | (0.5,0.0625) |
| `enm_e1_sel_elite_immortal` | 55px | 72×72 | (36,4) | (0.5,0.055556) |

- Regular 12f sheet: **4×3 grid, 256×192px**.
- Elite 12f sheet: **4×3 grid, 288×216px**.
- Elite 16f sheet: **4×4 grid, 288×288px**.
- Frame order: left-to-right, top-to-bottom.
- Ground line: Y=60 on regular cells and Y=68 on elite cells, measured from the top edge.
- Transparent clearance: minimum 2px at the extreme pose boundaries.

If the Phalanx or Immortal attack extremities fail clearance, expand that character's entire sheet set to 96×64 or 96×80 respectively. Preserve PPU, body height and ground offset.

## 4.2 Exact clip manifest

| Clip | Tower Shield | Phalanx | Fire Archer | Twin Blade | Playback |
|---|---:|---:|---:|---:|---|
| Idle | 12 | 12 | 12 | 12 | Loop |
| Walk | 12 | 12 | 12 | 12 | Loop |
| Attack | 12 | 12 | 12 | 12 | Once |
| Hurt | 12 | 12 | 12 | 12 | Once, interruptible |
| Death | 12 | 12 | 12 | 12 | Once, hold final |
| ShieldBlock | 12 | — | — | — | Once, interruptible |
| **Total** | **72** | **60** | **60** | **60** | **252 frames** |

Hurt and Death are separate clips. A shared sequence would create unnecessary runtime and visual compromises.

## 4.3 Movement cadence

The JSON-authored movement rates should drive walk playback.

| Enemy | JSON speed | Walk cycle | Effective FPS | Travel per cycle |
|---|---:|---:|---:|---:|
| Tower Shield | 42px/s | 0.667s | 18 | 28px |
| Phalanx | 52px/s | 0.538s | 22.29 | 28px |
| Fire Archer | 48px/s | 0.583s | 20.57 | 28px |
| Twin Blade | 74px/s | 0.432s | 27.75 | 32px |

Use distance-driven playback for locomotion. Stop advancing the walk cycle when the controller encounters a ledge or becomes stationary.

**Shared 12f walk structure**

- F01 — First foot contact.
- F02–03 — Weight acceptance.
- F04 — Passing pose.
- F05–06 — Push and lift.
- F07 — Opposite contact.
- F08–12 — Complementary second half.

Maximum torso bob should generally remain within 1–2px. Cloth and equipment follow the body with a one- or two-frame delay.

## 4.4 Shared regular attack timing

The existing 0.36s windup and 0.52s recovery are the baseline.

| Frames | Duration | Visual function |
|---|---:|---|
| F01 | 60ms | Stop locomotion and establish intention |
| F02 | 60ms | Weight shift |
| F03 | 80ms | Strong anticipation |
| F04 | 80ms | Expand the readable silhouette |
| F05 | 80ms | Maximum anticipation hold |
| **F06** | **100ms** | **Contact or projectile release** |
| F07–09 | 80ms each | Follow-through |
| F10–12 | 60ms each | Return to ready |

**Total authored duration: 880ms**, subject to the existing fixed-update transition.

The current controller enters `Attack` first and calls `AttackPlayer()` on the following physics update. Hold F05 until that resolution tick, then display F06.

This prevents a visible impact from preceding gameplay damage.

## 4.5 Individual acting direction

### A. Tower-Shield Infantry

**Personality:** disciplined, heavy, defensive.

| Clip | Animation direction |
|---|---|
| Idle | 12f / 1.50s. Subtle breathing, 1px shield rise, slight cloth movement. |
| Walk | 12f. Short planted steps, stable shield top, restrained rear equipment sway. |
| Attack | F01–05 lower stance and compress silhouette, F06 shield-forward impact pose, F07–09 sustained weight, F10–12 reset. |
| Hurt | 12f / 0.48s. Torso recoil, shield edge tips outward, feet remain registered. |
| ShieldBlock | 12f / 0.48s. F01–03 occupy the 150ms gameplay recoil, F04–12 provide an interruptible visual settle. |
| Death | 12f / 1.00s. Knees buckle, shield loses alignment, body settles behind it. |

**Readability lock:** The shield must remain recognizable through every defensive pose. Avoid a full-character white flash that erases its rectangular identity.

### B. Phalanx Spearman

**Personality:** orderly, measured, precise.

| Clip | Animation direction |
|---|---|
| Idle | 12f / 1.33s. Steady breathing and slight teal cloth response. |
| Walk | 12f. Disciplined alternating steps. Maintain a mostly horizontal equipment silhouette. |
| Attack | F01–05 pronounced horizontal anticipation, F06 extended contact silhouette, F07–09 held extension and recoil, F10–12 ready. |
| Hurt | 12f / 0.48s. Break the horizontal line briefly and recover posture. |
| Death | 12f / 1.00s. Equipment descends first, followed by the torso and legs. |

**Readability lock:** The horizontal shape distinguishes this unit from every other regular. Validate its visual reach against the actual hit volume.

### C. Cliff Fire-Archer

**Personality:** watchful, patient, deliberately threatening.

| Clip | Animation direction |
|---|---|
| Idle | 12f / 1.50s. Hood breathing and small independent flame flicker. |
| Walk | 12f. Light steps with restrained upper-body movement. |
| Attack | F01–03 raise silhouette, F04–05 full anticipation and intensified flame, F06 release, F07–09 visible relaxation, F10–12 return to rest. |
| Hurt | 12f / 0.48s. Shoulder recoil and interruption of the targeting posture. |
| Death | 12f / 0.92s. Flame extinguishes, equipment lowers and body collapses. |

**Required implementation:** F06 must emit an enemy-owned projectile event.

The existing `FireArrowProjectile.cs` filters against the `Enemy` layer and uses player weapon data. It cannot be reused unchanged for hostile archers. Introduce a faction-aware projectile configuration or a dedicated enemy projectile.

### D. Scaffold Twin-Blade Skirmisher

**Personality:** restless, low, agile.

| Clip | Animation direction |
|---|---|
| Idle | 12f / 1.00s. Asymmetric shoulder movement and low weight shift. |
| Walk | 12f. Fast, low running cycle with distinct boot contacts. |
| Attack | F01–05 exaggerated crouch and opposing silver shapes, F06 primary crossing contact, F07–09 secondary visual flourish, F10–12 rapid reset. |
| Hurt | 12f / 0.48s. Sharp recoil with clearly separated limbs. |
| Death | 12f / 0.83s. Momentum carries the silhouette into a compact sideways collapse. |

**Readability lock:** Preserve a minimum 2px gap between the two silver shapes whenever possible. The secondary flourish remains cosmetic under the existing single-hit rules.

### Hurt versus stagger

The current 120ms hurt recoil permits approximately seven displayed frames at 60Hz. Trying to display twelve independently readable frames inside that period would produce skipped poses.

Recommended solution:

- **Hurt F01–03:** immediate 120ms response.
- **Hurt F04–12:** interruptible 360ms visual recovery.
- **Staggered:** reuse Hurt with a stronger held middle pose over the existing 450ms stagger until bespoke regular stagger clips are warranted.
- An ordinary hit flash must not silently restart an ongoing attack clock.

---

# 5. Immortal Centurion — Elite animation blueprint

## 5.1 Elite design mandate

The Director's request for additional elite animation variety should be fulfilled through **distinct combat intentions, timing and recovery poses**.

The Immortal should feel like a commanding battlefield presence. His stillness should be as recognizable as his attacks.

Verified data:

| Property | Value |
|---|---:|
| ID | `enm_e1_sel_elite_immortal` |
| HP | 180 |
| Poise | 75 |
| Movement | 58px/s |
| Front shield | Enabled |
| Attack damage | 1 |
| First-clear gold | 55 |

## 5.2 Exact nine-clip elite manifest

| Clip | Frames | Duration | Playback |
|---|---:|---:|---|
| Idle | 12 | 1.50s | Loop |
| Walk | 12 | 0.621s | Loop, 36px travel |
| Guard | 12 | 0.72s | Loop during guard |
| ShieldBash | 12 | 0.96s | Once |
| SpearTripleThrust | 16 | 1.36s | Once |
| OverheadCleave | 16 | 1.60s | Once |
| ImperialSweep | 16 | 1.28s | Once |
| Stagger | 12 | 0.45s | Once |
| Death | 16 | 1.60s | Once, hold final |
| **Total** | **124** | | **9 clips** |

### Non-attack acting

- **Idle:** Almost motionless crown and mask. Breathing travels into shoulders, cloak and shield.
- **Walk:** Broad, measured steps. Cloak lags behind the planted foot by two frames.
- **Guard:** Shield closes the forward silhouette. Crown remains visible above it. Add a subtle impact variation when a frontal hit is blocked.
- **Stagger:** Break the symmetrical pose, lower the shield and expose the mask. Hold a clearly vulnerable silhouette.
- **Death:** Loss of posture, ceremonial equipment descending, knees folding, final cloak settlement. Preserve the crown shape through the fall.

## 5.3 Four distinct elite attacks

These are proposed game-animation and encounter timings. They require new controller support.

| Move | Telegraph | Active frames | Recovery | Primary visual identifier |
|---|---|---|---|---|
| **ShieldBash** 盾击 | F01–05 / 400ms | F06 / 80ms | F07–12 / 480ms | Rectangular gold mass compresses forward |
| **SpearTripleThrust** 三连突刺 | F01–05 / 400ms | F06, F09, F12 | F13–16 / 400ms | Three rhythmic horizontal extensions |
| **OverheadCleave** 帝王重劈 | F01–08 / 800ms | F09 / 100ms | F10–16 / 700ms | Tall vertical opening above the crown |
| **ImperialSweep** 皇权横扫 | F01–07 / 560ms | F08–10 / 240ms | F11–16 / 480ms | Broad lateral silhouette and open purple cloak |

### A. ShieldBash — 12f

**Cadence:** 80ms per frame.

- F01–02 — Freeze the advancing cycle.
- F03–05 — Compress the body behind the gold shield.
- F06 — Strongest forward silhouette.
- F07–09 — Heavy follow-through.
- F10–12 — Return to command posture.

The quickest attack in the repertoire. Its tell must remain readable without tint or particles.

### B. SpearTripleThrust — 16f

**Cadence:** F01–12 at 80ms each, F13–16 at 100ms each.

- F01–05 — Distinct horizontal anticipation.
- F06 — First contact pose.
- F07–08 — Retract and reframe.
- F09 — Second contact pose.
- F10–11 — Deeper anticipation.
- F12 — Largest final extension.
- F13–16 — Clear recovery.

**Important gameplay constraint:** The hero currently receives 650ms of invulnerability after damage. These three contact events are separated by 240ms each.

Consequently, the move should initially operate as three opportunities to connect with a maximum of one successful damage application per sequence. Preserve the existing invulnerability and damage lock.

### C. OverheadCleave — 16f

**Cadence:** 100ms per frame.

- F01–04 — Slow upward expansion.
- F05–08 — Maximum vertical silhouette and prolonged anticipation.
- F09 — Decisive downward contact pose.
- F10–12 — Deep follow-through.
- F13–16 — Deliberate recovery.

This should be the elite's most obvious commitment and largest recovery opportunity.

### D. ImperialSweep — 16f

**Cadence:** 80ms per frame.

- F01–04 — Torso rotation and cloak gathering.
- F05–07 — Broad side-facing anticipation.
- F08–10 — Continuous lateral motion.
- F11–13 — Cloak overtakes the body.
- F14–16 — Re-establish posture.

Use a single successful-hit allowance across the active window. The motion should remain legible without a large opaque effect covering the character.

---

# 6. EnemyUnitController integration blueprint

## 6.1 Proposed runtime hooks

Retain the existing `EnemyAiState` structure and add a move identifier, guard phase and independent visual reactions.

| Proposed hook | Responsibility |
|---|---|
| `EnemyMoveId` | BasicAttack, RangedShot, ShieldBash, SpearTripleThrust, OverheadCleave, ImperialSweep |
| `SelectMove()` | Choose an eligible attack based on role, encounter phase and recent moves. |
| `BeginMove()` | Lock facing, assign the clip and establish the move clock. |
| `TickMove()` | Advance windup, active events and recovery using authoritative combat time. |
| `ResolveContact()` | Process each approved contact event once. |
| `ReleaseProjectile()` | Dispatch the hostile ranged event. |
| `CanBlockFront()` | Evaluate `frontShielded` together with the current guard phase. |
| `PlayReaction()` | Trigger Hurt, ShieldBlock and Stagger visuals independently. |
| `CancelMove()` | Clear outstanding contact events on stagger, interruption or death. |
| `EnemySpriteAnimator` | Resolve `spriteId`, clip, pose and frame from gameplay state. |

### Recommended elite encounter pattern

| Phase | Condition | Pattern |
|---|---|---|
| I — Command | HP > 50% | Guard → ShieldBash → recovery → SpearTripleThrust → recovery → Guard → OverheadCleave |
| II — Imperial Wrath | HP ≤ 50% | Guard → ImperialSweep → recovery → SpearTripleThrust → recovery → ShieldBash → OverheadCleave |

Use range eligibility before committing each move. Avoid immediately repeating the same attack. Preserve the full telegraph duration in both phases.

A short guard interval of 0.72s gives the elite breathing room while showing the Director that its defensive behavior has its own authored motion.

### Guard behavior

| State | Tower Shield | Immortal |
|---|---|---|
| Idle / Walk | Frontal defense | Frontal defense |
| Guard | Frontal defense | Frontal defense |
| ShieldBash | Defined by shield pose | Active during protected opening |
| Other attack commitment | Match visible shield pose | Open |
| Vulnerable recovery | Match visible shield pose | Open |
| Staggered | Open | Open |
| Dead | Disabled | Disabled |

The current `ApplyDamage()` checks `data.frontShielded` without checking the active move or stagger state. This requires adjustment before the elite's vulnerable poses can communicate truthful gameplay.

### Implementation invariants

- Preserve `attackDamage = 1`.
- Resolve combat events from authoritative timing rather than rendered frame count.
- Never restart a looping clip merely because `EnterState()` is called again with the current state.
- Lock facing during committed attack poses.
- Clear pending move events on death and stagger.
- Keep physics movement separate from decorative sprite motion.
- Preserve the existing immediate kill notification and gold attribution.
- Let the death renderer complete even when physics simulation is disabled.

## 6.2 Importer requirement

`PixelArtAssetPostprocessor.TryGetSheetSpec()` currently recognizes hero, ship crew and selected VFX sheets. It has no enemy-sheet specification.

Consequently, new enemy strips would currently import as single sprites.

Add enemy naming rules before Unity integration.

```text
ENM_E1_Sel_Shield_Idle_12f_Sheet.png
ENM_E1_Sel_Shield_ShieldBlock_12f_Sheet.png
ENM_E1_Sel_Spear_Attack_12f_Sheet.png
ENM_E1_Sel_Archer_Attack_12f_Sheet.png
ENM_E1_Sel_Skirmisher_Walk_12f_Sheet.png

ENM_E1_Sel_Elite_Immortal_Idle_12f_Sheet.png
ENM_E1_Sel_Elite_Immortal_Guard_12f_Sheet.png
ENM_E1_Sel_Elite_Immortal_ShieldBash_12f_Sheet.png
ENM_E1_Sel_Elite_Immortal_SpearTripleThrust_16f_Sheet.png
ENM_E1_Sel_Elite_Immortal_OverheadCleave_16f_Sheet.png
ENM_E1_Sel_Elite_Immortal_ImperialSweep_16f_Sheet.png
```

Use the existing `spriteId` values as the filename prefixes.

Generated sprite subassets should retain the project's `_F01` through `_F12` or `_F16` convention.

---

# 7. Gemini × GPT-6.3 co-audit checklist

Every animation submission should include the original transparent PNG sheet, a studio GIF, an in-stage GIF and a numbered contact sheet.

## A. Native pixel integrity — mandatory

- [ ] Correct frame count, cell dimensions and ordering.
- [ ] PPU=16, Point, FullRect, uncompressed, mipmaps disabled.
- [ ] No mixed pixel sizes, bilinear blur, JPEG artifacts or accidental antialiasing.
- [ ] Consistent integer ground pivot across every frame.
- [ ] No clipped cloak, helmet, equipment or decorative extremity.
- [ ] No unexpected floating pixels or edge contamination.
- [ ] Correct right-facing source orientation.
- [ ] Regular and elite heights match their approved targets.

## B. Character consistency

- [ ] Identical helmet, face covering, material colors and body proportions throughout.
- [ ] Hands and equipment remain anatomically connected.
- [ ] No changing armor patterns or spontaneously appearing equipment.
- [ ] No accidental side swapping between consecutive frames.
- [ ] Immortal V2 crown remains recognizable throughout all nine clips.
- [ ] Gaul chieftain retains readable antler branches throughout motion.

## C. Animation quality

- [ ] Idle motion is restrained and individually recognizable.
- [ ] Walk contact frames align with actual horizontal travel.
- [ ] No visible sliding of the planted foot beyond approximately 1px.
- [ ] No unexplained vertical root drift.
- [ ] Cloth exhibits delayed movement and settlement.
- [ ] Loop transition passes F12→F01 or F16→F01 without snapping.
- [ ] Distinct anticipation, contact, follow-through and recovery.
- [ ] No filler frames added purely to satisfy the twelve-frame minimum.

## D. Combat fairness and synchronization

- [ ] Attack intention is recognizable before contact with effects disabled.
- [ ] Combat resolution agrees with the designated contact pose within one physics update.
- [ ] Visual reach agrees with the gameplay volume.
- [ ] No damage is produced during idle, interrupted anticipation or completed recovery.
- [ ] Shield appearance agrees with actual blocking eligibility.
- [ ] Guard break, rear damage, stagger and death interrupt correctly.
- [ ] Triple attack respects hero invulnerability.
- [ ] Ranged projectiles are hostile to the correct layer.
- [ ] Enemy damage remains locked at 1.
- [ ] Death awards gold and raises the kill event exactly once.

## E. In-stage art direction

Test at **native 640×360 first**, then inspect enlarged integer-scale previews.

- [ ] Character reads beside the locked 42px protagonist.
- [ ] Character remains identifiable against Image 3's dark olive trees.
- [ ] Character remains identifiable against purple mountains and bright ruins.
- [ ] Archer flame remains visible near environmental braziers.
- [ ] Warm windup tint preserves faction and equipment readability.
- [ ] Multiple overlapping enemies remain distinguishable.
- [ ] Solid-black silhouette test passes.
- [ ] Grayscale contrast test passes.
- [ ] Thermopylae tests cover twilight, ash storm and coastal rain.
- [ ] Alesia tests cover dusk siege and night fire when the stage is available.

**Release rule:** Any failure involving scale, clipping, frame registration, combat contact timing or visual identity blocks integration.

---

# 8. Recommended production order

| Priority | Deliverable | Frames |
|---|---|---:|
| P0 | Immortal Centurion V2 static correction and native silhouette comparison | Static |
| P1 | Tower-Shield complete animation set | 72 |
| P2 | Phalanx complete animation set | 60 |
| P3 | Twin-Blade complete animation set | 60 |
| P4 | Fire-Archer complete animation set | 60 |
| P5 | Immortal complete elite animation set | 124 |
| **Total** | **5 characters · 30 animation sheets** | **376 frames** |

Start with Tower-Shield because it exercises locomotion, normal attacks, hurt, death and defensive reactions in one character. Establish the animation pipeline with that unit before producing the remaining sheets.

---

## Final recommendation to the Director

**静态造型十个角色中，九个可以通过。不死军百夫长保留身体、金盾、紫披风，头盔必须返修为波斯风格高冠、金色面具和深色包巾，彻底消除与罗马主角羽冠的轮廓冲突。**

**精英怪按独立战斗角色制作。配置四套差异化攻击、一套独立防御架势，以及待机、行走、失衡和死亡，共九套动画、124帧。普通敌人每套动画至少12帧。全部动画完成后，由 Gemini 与 GPT-6.3 共同进行逐帧及实机场景复审。**

This is a read-only design and implementation review. The animation timings, palette values and elite patterns are proposed production specifications. Actual animation sheets and live Alesia gameplay remain to be audited. **No project files were modified.**