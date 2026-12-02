# Training - permanent hero paths + the party track

Status: **built** - 8 Nov 2026. Training is the permanent upgrade page: **three hero columns paid with Gold** and a
**party column paid with Perk Tokens** (the ascension currency). Parent: `Run-Loop.md` (gold is permanent),
`Progression.md` (the permanent-upgrade axis), `UI-UX.md` (the lobby tabs).

## 1. Shape - three hero chains + one party chain

```
Knight (Gold)   Mage (Gold)   Soldier (Gold)   PARTY (Perk Tokens)
  Attack +N      Attack +N      Attack +N        R0 Active Skill Slot      gate 0    2 tokens
  Armor  +N      Armor  +N      Armor  +N        R1 Battle Gold +10%       gate 12   4 tokens
  Max HP +N      Max HP +N      Max HP +N        R2 Camp Healing +25       gate 24   6 tokens
  ...            ...            ...              R3 Finish Gold +15%       gate 36   8 tokens
                                                 R4 Camp XP +5             gate 42  12 tokens [deferred]
                                                 R5 Level-Up Heal 15%      gate 48  18 tokens [deferred]
                                                 R6 Survive Once + Shield  gate 54  30 tokens [deferred]
```

- A hero chain is **450 single-unlock nodes**: 150 cycles of `Attack -> Armor -> Max HP`. Amounts step +1 on every
  appearance: Attack `3 -> 152`, Armor `20 -> 169`, Max HP `20 -> 169`. Linear - each node needs the one below it.
- **Party gates are multiples of 6** (0 / 12 / 24 / 36 / 42 / 48 / 54), so every party node sits on the **first row
  of a level** and lines up with the hero rows instead of floating mid-level.
- The party chain is gated by the **LOWEST hero's count** - not the best hero, not the sum. Every party reward is a
  milestone the whole party reaches together, so dumping all gold into one hero cannot rush it.
- The whole asset is **1,357 nodes** (450 x 3 heroes + 7 party).
- Node ids: `hero_knight:L000` ... `hero_soldier:L449`, `party:R0` ... `party:R6`.

## 2. Currency

| Track | Currency | Why this line |
|---|---|---|
| Hero columns | **Gold** (permanent, kept across runs) | the run-long resource; buying one hero competes with the other two |
| Party column | **Perk Tokens** (the ascension currency) | tokens survive resets, so they buy permanent, party-wide things |

Party prices are **token-scale** (2 / 4 / 6 / 8 / 12 / 18 / 30), not gold-scale. Token income is
`max(1, (depth / 10) ^ 1.5)` per run banked, so the first party node is about one or two runs and the last is many.

> **The party track competes with the ASCENSION page for the same tokens.** Since 2026-11-08 that page sells four
> perk tracks (War / Gold / Vitality Mastery, Gold Hoarder) at 1 level per tap, so both sinks are live at once and
> the purse is shared. Balance wins: keep the party track few and cheap, or nobody buys a perk. The measurement is
> **runs needed per party node** (tokens per run at depth 10 / 50 / 100 against the price) - target about 1-2 runs
> for the first node and 10+ for the last - checked against the cheapest perk (1 token) so the first tap is never
> out of reach.

> **Gold =/= Experience.** Separate resources. Any node whose effect is "experience" or "on level up" is deferred
> (shown as `Coming soon.`, not purchasable) until those systems exist.

## 3. Effects - mapped to the code

| Effect | Scope | Build? | Where it applies |
|---|---|---|---|
| Attack (flat) | the hero owning the column | **now** | `StatResolver.GetAttack` adds `TotalFor(AttackFlat, heroId)` |
| Armor (flat defense) | that hero | **now** | `StatResolver.GetDefense` |
| Max HP (flat) | that hero | **now** | `StatResolver.GetMaxHealth` |
| Camp Heal (+ points) | party | **now** | `CampService.TrainingCampHealBonus()` -> `TotalFor(CampHealPercent)` |
| Gold from battle (%) | party | **now** | the gold funnel (`ResolveGoldReward`, `GameManager.Snapshot`) |
| Gold for finishing a level (%) | party | **now** | bonus gold on stage/level clear (`GameManager.Stages`) |
| Active Skill Slot | party | **now** | unlocks the first ability for all heroes (`AbilityService.OpenAllForMvp`) |
| Experience in camps | party | deferred | needs an XP system |
| Heal %maxHP on level up | party | deferred | needs a level system |
| Survive once + shield stacks | party | deferred | needs a death-save/shield system |

Training's flat bonuses are added **after** the perk multiplier chain, so perks never multiply them.

## 4. Data model

- `TrainingBranch` - `Left` (a hero chain), `Right` (the party chain).
- `TrainingEffect` - `AttackFlat`, `ArmorFlat`, `HpFlat`, `CampHealPercent`, `BattleGoldPercent`,
  `FinishGoldPercent`, `UnlockFirstAbility`, `CampExperience`, `LevelUpHealPercent`, `SurviveDeathShield`.
- `TrainingNode` (serializable class inside the tree asset) - `nodeID, heroID, branch, effect, amount (double),
  cost (double), costCurrency (CurrencyType), order (int), requiresLeftNodes (int), title, description`.
  `heroID` empty = the party node. `order` is the index up that hero's chain.
- `TrainingTreeDef : ScriptableObject` - the node list. Add content by data (re-run the generator).
- `TrainingService` - the facts the UI needs, no wording:
  - `LeftUnlockedCount(heroId)`, `TotalLeftUnlockedCount`, `LowestLeftCount`, `TryGetLaggard(out heroId, out count)`
  - `IsUnlocked(node)`, `IsGateMet(node)`, `CanAffordNode(node)`, `CanUnlock(node)`
  - `TryUnlock(node)` - spends `node.CostCurrency` through `EconomyManager.SpendCurrency`
  - `TotalFor(effect)` = party nodes only; `TotalFor(effect, heroId)` = one hero's nodes
  - `Changed` event, `FirstAbilityUnlockRequested` hook

## 5. UI (built, `StartScreenUI.Training.cs`)

```
[ Knight ]   [ Mage ]   [ Soldier ]   [ Party  ### ]   <- pinned branch tiles (picture above, name below)
     ◆            ◆           ◆             ◆
     ◆            ◆           ◆             ◆            scrolls; about 3-4 rows visible
     ◆            ◆           ◆             ◆
```

- **Four columns, measured from the page** (2026-12-02). `MeasureColumns` divides the real page width: `Space16`
  side pad, `Space16` gap, and `diamond = min(240, (page - 2*pad - 3*gap) / 4)`. At the 1080 reference that is a
  **234** diamond at centres 133 / 383 / 633 / 883 - 16 units of air at both ends and between diamonds, so the
  outer diamonds can never clip, whatever the safe area. Rows are `diamond + 96` apart (330 at the reference),
  laid out **bottom-up**: `order 0` sits at the very bottom, so the page opens scrolled to the bottom.
- **Pinned branch cells** (they never scroll away) name the owner: the hero's real idle picture with the name
  **directly underneath**, and a Party cell that wears the **same three-hero picture as the bottom Party tab**,
  with `Party` under it. They wear **NO plate**: picture and name sit straight on the page, and an invisible tap
  area keeps "tap a cell to jump to its frontier". Every picture is drawn at ONE shared **height** (120), so the
  four columns line up; each width follows its own art aspect. Spacing is `Space16` inset, picture, `Space4`,
  name line, `Space16` - the cell height is derived from those tokens, not typed.
- **A node is a slot, not a floating picture.** Each icon sits on a **diamond with four straight edges**
  (`DiamondSprite`, drawn in code) that fills the node. The icon is `diamond / 2`, so it stays inside - and that
  is the hard ceiling: a square inside a true diamond can be at most HALF the diamond's width, because its
  corner sits on the diagonal.
- **The page draws nothing** (2026-12-02). The strip, the diamonds and the wash sit on the lobby page itself,
  exactly like the battle page's chrome; the panel keeps only a trace-coloured image, so a stray tap cannot fall
  through to the lobby centre. That centre (chapter card + START) is hidden while a page is open.
- **The slot and the unowned pipe are the SAME colour** (`SurfaceChip`), so slot and road read as one material.
- **States**: purchased = a **thick gold rim** (`DiamondRimSprite`, outline only, 0.06 of the half-width) and a
  gold pipe below; next = no rim plus the header's green plus (`UiSkin.plusIcon`) on the diamond's corner;
  locked = neither. The icon carries the tone (white when available, `InkOff` otherwise). There is **no halo** -
  the plus is the one buy mark.
- **A pipe is ONE image** whose colour carries the state: `SurfaceChip` (the road ahead) until that node is
  owned, `AccentBright` gold after. One object per pipe, not three.
- **One plus per column**, moved onto that column's next node on every refresh - it is not per node.
- **One fill for the page, and it rises a row at a time.** The gold background grows with the **weakest hero**
  (`lowest`), not in level steps: buy rows inside level 2 and the fill climbs inside level 2. Height =
  `topPad + lowest x rowH + (lowest / 6) x LevelGap`.
- **The party track holds it back.** The fill never passes the next party node that is still unbought - that node is
  the party track's hand on the bar:

| Party node | Gate | Fill stops here until... |
|---|---|---|
| R0 Active Skill Slot | 0 | it is bought (a fresh save shows no gold at all) |
| R1 Battle Gold +10% | 12 | it is bought - the fill waits on tokens here |
| R2 Camp Healing +25 | 24 | it is bought |
| R3 Finish Gold +15% | 36 | it is bought |
| R4 / R5 / R6 (deferred) | 42 / 48 / 54 | ignored - they cannot be bought yet |

  The diamond's fill never changes colour - the gold rim, the gold pipes and the icon tone carry the state.
- **Tap a node -> a card opens beside it** (right of the node in the two left columns, left of it in the two right
  ones), **centred on the node's row**. It never flips sides: after the card's own size is known it is **clamped
  inside the scroll view**, so the mask can never cut it and it cannot appear to jump around while you scroll.
  Not a modal: no backdrop, no dimming, and it scrolls with the node. Tapping the same node closes it, and a tap
  anywhere off the nodes closes it too - a transparent catcher sits behind the nodes, so drags still scroll.
- **Card rules, in this order** - the first match wins:

| State | Body line | Button |
|---|---|---|
| owned | effect line (`Armor +21`) | **removed** |
| deferred | `Coming soon.` | **removed** |
| party gate not met | `All three heroes need 13 training nodes - Soldier has 2.` | shown, disabled |
| gate met, money short | `Need 4 tokens - you have 1.` / `Need 300 gold - you have 120.` | shown, disabled |
| ready | effect line | live |

  The gate is checked **before** money: gold cannot fix a gate, so naming money first would send the player to the
  wrong shop. The button always carries the real price (`Buy 300` + coin, `Buy 4` + star).
- Card title names the owner: `Knight · Armor`, `Party · Battle gold`.
- Cost icons are the skin's real currency art (`UiSkin.goldIcon` / `tokenIcon`); the drawn circle and star survive
  only as the fallback.
- A level is **6 nodes** (two Attack/Armor/HP sets), so there are **75** levels, shared by the whole page instead of
  repeated in every column. **Levels are separated by a 112-unit gap** (`LevelGap`); a node's Y is
  `topPad + order x rowH + (order / 6) x LevelGap`, so the hero columns and the party column stay aligned.
- **Level bar:** a thin **gold strip (56 tall, full width)** with `LEVEL N` in **dark ink** (`UiTheme.InkOnGold`),
  drawn **in front** and centred in that gap, so the number never sits under a diamond. The bar is always gold;
  the tall strip behind it carries the progress tint.
- **Arrows are drawn sprites.** The font has no arrow glyph, so `▼` renders as a box - that was the grey square.
  Both the jump-to-bottom button (145 square, `UiTouch.MinTarget`) and the node badge arrow are generated in code.
- **The jump button appears only after you scroll away from the end** - hidden until you are more than **one level**
  (`NodesPerLevel x rowH + LevelGap` = 1,972 units) above the bottom, so a small flick never pops it up. It
  refreshes from `ScrollRect.onValueChanged` and after every jump.

**Page band and the nav bar.** `PageBand()` in `StartScreenUI` is the one page box: inside the lobby's **safe
box**, `PageMargin` (32) from each side, starting exactly `HeaderBandHeight` (128 = PageMargin + bar + SectionGap)
under the safe top - so the only air under the currency bar is the SectionGap that band already contains, and the
old dead strip is gone - and stopping at `PageBottom` 0.15, above the nav bar (0.03-0.14). The nav bar lives in
its own safe layer (`NavSafeArea`) that is raised above the pages, so a page or its popup card can never cover a
tab.

**Object budget (measured on the live page, 2026-12-02).** 1,357 nodes used to build **13,738 transforms,
9,588 images, 1,439 labels and 1,362 per-frame `UiPlateButton.Update()` calls**. The cheap cuts (one-image pipes,
one plus per column, fallback letters built only when needed, no per-node button component) bring it to
**8,320 transforms, 6,879 images, 82 labels and 5 node updates** - the gold rim adds one small image per node
back, and the page is still ~40% lighter than it was. The first open still builds in one pass - known defect
R12 - and a sliced build remains the real fix for that freeze.

### 5a. Type and touch (no hand-written sizes)

Every runtime label picks a role from `UiType`; every control clears `UiTouch.MinTarget` (144).

| Element | Role |
|---|---|
| START | `Title` |
| Node letter, card title, Buy label | `Section` |
| Hero name, PARTY, nav tabs, status | `Small` |
| `LEVEL N` bar label | `Small` |
| Card body sentence | `Sentence` |

Card **560 x 300** with a Buy button (144 tall), and **560 x 180** when there is nothing to buy (owned / coming
soon) so it never keeps dead space. Header cells **230** wide (party 252) and 150 tall. Fonts come from
`UiTheme` - Silkscreen for chrome, VT323 for sentences - not the TMP default the lobby used before.

## 6. Save

- `TrainingService` writes each unlocked node as a keyed level: `levels["train.<nodeID>"] = 1`, e.g.
  `train.hero_knight:L000`, `train.party:R0`. No schema bump; the mapper already carries the list.
- On load, ids that do not exist in the current tree are **dropped**, so old-shape keys (`train.L000`) clean
  themselves out on the next save instead of piling up.

## 7. Open notes (kept on purpose)

1. **Gold =/= Experience.** Separate resources; Training spends Gold (heroes) and Tokens (party).
2. **Experience system** - camps grant experience, levels, heal-on-level-up: not built; R4/R5 wait on it.
3. **Party gate rule** - built as the LOWEST hero's count. Alternatives were sum (one strong hero carries) and
   average. Revisit only with data.
4. **Numbers are placeholders** - hero curve, token prices and the 3x party grind are best guesses; tune on the
   Balance Lab. The check for tokens is runs-per-node, not a feeling.
5. **Node icons are real art now** (`TrainingIconSet`, one sprite per effect). The letter (A / D / H / C / F / $)
   survives only as the fallback for a missing sprite.
6. **Cost of three chains** - filling all three hero chains costs 3x the gold of one. `Idle-Economy.md` needs a pass.
7. **No crit nodes here on purpose.** The old UPGRADES page also sold crit chance and crit damage; those return with
   the **experience-points** system, not in this tree (see `Progression.md`).

## 8. Build order

1. This doc + decision notes (gold for heroes, tokens for the party, per-hero flat stats).
2. Data: `TrainingNode` (`heroID`, `Cost`, `CostCurrency`) + generator (3 x 450 + 7) + `TrainingService` - **built**.
3. Effects: per-hero `StatResolver` read; party camp heal / gold / ability slot - **built**.
4. UI: four columns, pinned headers, per-column bands, node card with the reason table - **built**.
5. Next: real icons, tune the numbers on the Balance Lab, and pass `Idle-Economy.md` for the 3x gold cost.
