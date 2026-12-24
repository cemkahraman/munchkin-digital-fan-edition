# Güncel oturum — P1–P7 ve fiziksel kabul devri

24 Aralık 2026. Güncel durum için [P1–P7 kayıt noktası](p1-p7-checkpoint-2026-12-24.md), [sonraki konuşma promptu](next-session-physical-test-prompt-tr.md) ve [fiziksel test listesi](../qa/physical-acceptance-next-session-tr.md) esas alınır.

Kaynak uygulaması tamamlandı; otomatik kabul 495/495 EditMode ve 33/33 PlayMode, Windows build, protokol 7. Fiziksel test kullanıcıyla yarın yapılacak. Ardından sonuçlar birlikte değerlendirilip gerekli düzeltmelerden sonra GitHub push ve indirilebilir güncel paketin yayımlanması/indirilerek doğrulanması planlandı. Şu ana kadar commit/push/release yapılmadı.

## Tarihsel kayıt — aşağıdaki içerik 15 Aralık aşamasına aittir

Aşağıdaki eski tasarım/sprint durumu, 8 saniyelik müdahale ve serbest ele geri alma gibi önceki kararlar güncel uygulama sonucu değildir; yeni kayıtlar önceliklidir.

# Session Checkpoint — Munchkin PC

- **Updated:** 2026-12-15T17:45:00+03:00
- **Project Root:** `C:\Users\user\Desktop\Developer\Munchkin PC`
- **Unity Project:** `C:\Users\user\Desktop\Developer\Munchkin PC\unity-game` (`Unity 6000.6.11f1`, C#)

## Completed Environment & Tooling
- **Unity 6 (`6000.6.11f1`):** Initialized and verified in batchmode with `org.effekseer.effekseerforunity@1.80.8` resolved in `Packages/packages-lock.json`.
- **Sculta (`sculta-3d@0.4.6`):** Verified WASM CLI and configured MCP server (`npx -y -p sculta-3d sculta-mcp`).
- **Studio Workflow Plugin:** Installed `claude-game-studios` Antigravity plugin (49 agents, 78 skills, 15 rules).

## Completed Design Documents
- `project.yaml`: Project config (`Unity 6`, `C#`, `urp`, `2.5d_tabletop`, `online_and_bots`, `3-6 players`, `standard` workflow).
- `design/game-brief.md`: Approved rules & PC adaptations:
  - 3–6 players, Host-Client (Listen Server) with Unity Relay Join Code + Direct IP fallback, private friend group (no store release), AI bot support.
  - Classic turn flow (Quick Game variant disabled), lobby gender selection.
  - Level 10 win only by killing a monster; Level-9 Elf cannot join combat to help; Shared Victory occurs only when multiple Clerics are in play and *Divine Intervention* is revealed.
  - Open table treasure-split bidding; external interference allowed after acceptance; active combat resolves cards in FIFO order; once all players pass, an 8s post-combat reaction window starts with a single-card lock (first accepted legal card resolves alone and closes the window); original owner draws agreed treasures before helper.
  - Turn-order-dependent delayed trade (A gives on own turn; C delivers on own turn before end-of-turn lock; mid-turn theft/curse voids the contract).
  - Charity (end-of-turn limit 5 / Dwarf 6): if active player shares lowest level (e.g. 4, 4, 6, 4), they freely choose between discarding excess cards or giving them to tied lowest-level players.
  - Confirmed 2.5D tabletop layout: card/readability-focused board with compact player portraits/equipment areas and central 3D dice/VFX.
  - Confirmed in-game communication: full text chat, quick emotes, and automatic in-game action log alongside Discord voice.
- `design/gdd/systems-index.md`: Approved 10-system decomposition across MVP (5), Vertical Slice (3), and Alpha (2), with dependency layers and design order.
- `design/gdd/card-deck-engine.md`: **MVP #1 (`Draft Complete`, UX Flag)** — 73 Treasure / 95 Door catalog, neutral `MatchServer` authority (100% Host-player equality), `90°` sideways `InBackpack` passive items with hand-limit pickup, active combat FIFO + 8s single-card window with 150ms RTT-compensated contention window, 4 formulas, 9 edge cases, 12 acceptance criteria.
- `design/gdd/multiplayer-lobby-sync.md`: **MVP #2 (`Draft Complete`)** — Listen Server (Unity Relay Join Code + Direct IP fallback), neutral MatchServer privacy filter, 150ms RTT-compensated 8s window, 60s reconnect wait + majority AI bot takeover vote, encrypted end-of-turn autosave recovery; authored sections: Summary, Overview, Detailed Design, Formulas, Edge Cases, Dependencies, Visual/Audio Requirements, Game Feel, UI Requirements, Cross-References, Acceptance Criteria, Open Questions.
- `design/gdd/turn-state-machine.md`: **MVP #3 (`Draft Complete`, UX Flag)** — Classic 5-phase turn loop (Quick Game disabled), neutral match_seed starting seat, Level 10 monster-only win + Level-9 Elf help block + Cleric Divine Intervention Solo/Shared Victory, Classic DeathLooting + next-turn 4+4 respawn, delayed trade delivery gate, TurnPaused disconnect freeze, end-of-turn autosave trigger; authored sections: Summary, Overview, Detailed Design, Formulas, Edge Cases, Dependencies, Visual/Audio Requirements, Game Feel, UI Requirements, Cross-References, Acceptance Criteria, Open Questions.
- `design/gdd/character-equipment.md`: **MVP #4 (`Draft Complete`, UX Flag)** — Gender/Race/Class (Half-Breed, Super Munchkin), mid-combat equipment & voluntary Race/Class lock, equipment slots (1 head/1 armor/1 footwear/2 hands/unlimited none), Big item limit (1 / Dwarf unlimited; Dwarf loss rotates excess Big items 90° sideways to passive InBackpack without discarding), Hireling (Hamal) locked item rule (kill/sacrifice discards Hireling + item; voluntary replace/drop discards Hireling and moves item to 90° InBackpack), Cheat! bypass; authored sections: Summary, Overview, Detailed Design, Formulas, Edge Cases, Dependencies, Visual/Audio Requirements, Game Feel, UI Requirements, Cross-References, Acceptance Criteria, Open Questions.
- `design/gdd/combat-bribery.md`: **MVP #5 (Final MVP GDD — `Draft Complete`, UX Flag)** — Per-monster min power `1` floor, locked open bribery bids (tie/reject-all re-bid; max `1` helper per entire combat; mid-combat hire allowed if solo), Elf level-10 entry block (`level + |active_monsters| >= 10`) with legal Level-8 Elf + added monster `SharedVictory`, `150ms` RTT-compensated `8.0s` single-card window (resets from `8.0s` on disconnect), dynamic treasure reduction (`step_reduce_higher`, `1`-treasure owner choice, `0`-treasure floor), `HelperBailoutEscape` & run-away anytime (even while winning), `5+` escape dice with `10.0s` `after_escape_roll` window and Hireling sacrifice; authored sections: Summary, Overview, Player Fantasy, Detailed Design, Formulas, Edge Cases, Dependencies, Tuning Knobs, Visual/Audio Requirements, Game Feel, UI Requirements, Cross-References, Acceptance Criteria, Open Questions.
- `design/registry/entities.yaml`: 21 formulas (4 Card & Deck + 4 Multiplayer + 4 Turn + 4 Character + 5 Combat) and 27 constants (6 Card & Deck + 7 Multiplayer + 4 Turn + 3 Character + 7 Combat).

## Reference Assets on Disk
- `munchkin_kural_kitabı.pdf` (Read — classic Turkish rulebook)
- `820782814-Munchkin-Hazine-Kart.pdf` (Read — 73 Turkish Treasure cards analyzed)
- *Pending from user later:* Door cards PDF (`95 Kapı kartı` confirmed total count; PDF not yet uploaded) and any extra card-driven rule additions.

## Current Design Task
- **Task:** **MVP #5 (`combat-bribery.md`) Complete (`5/5` MVP GDDs done!)** — ready for `/consistency-check`, fresh-session `/design-review`, or Vertical Slice #6 (`delayed-trade`)
- **Workflow Tier:** `standard` (user requested adding `Player Fantasy` and `Tuning Knobs` for vivid tabletop tension & balance tuning)
- **Current Section:** Phase 5 Complete (Summary, `entities.yaml`, `systems-index.md` updated)
- **File:** `design/gdd/combat-bribery.md`
- **Completed Sections:** MVP #1, MVP #2, MVP #3, MVP #4, MVP #5 (`5/5` MVP, `5/10` total)
- **Next:** `/consistency-check` across all 5 MVP GDDs, fresh-session `/design-review design/gdd/combat-bribery.md`, or `#6 delayed-trade`
- **Additional Confirmed Rules:** Deck counts `73` Treasure / `95` Door (`49–61` Treasure & `71–83` Door remain after deal for 3–6 players); unequipped or restriction-invalid items stay on table rotated `90°` sideways (`InBackpack`, passive, bonus `0`, excluded from hand limit) and may optionally be picked back into `InHand` only if `hand_count < hand_limit` (`5` / Dwarf `6`).
- **Key Architectural Invariant:** Host player is 100% equal to all other players (no hidden-card visibility, no 0ms latency priority); neutral `MatchServer` holds rule/deck authority and resolves simultaneous 8s window plays via 150ms RTT-compensated contention window + `match_seed` tiebreak.

<!-- CONSISTENCY-CHECK: 2026-12-14 | GDDs checked: 3 | Conflicts found: 0 | Log: docs/consistency-failures.md -->

## Design Review Checkpoint — 2026-12-15
- **`/design-review design/gdd/character-equipment.md` (`lean` · `standard`):** Verdict `NEEDS REVISION` → all 6 blocking items and 6 recommended improvements resolved in-session across `character-equipment.md`, `card-deck-engine.md`, and `entities.yaml`.
- **Tracking:** `design/gdd/systems-index.md` updated to `In Review (UX Flag)` for #4 (`Character, Equipment & Restrictions`); review log created at `design/gdd/reviews/character-equipment-review-log.md`.
<!-- CONSISTENCY-CHECK: 2026-12-15 | GDDs checked: 4 | Conflicts found: 0 | Log: docs/consistency-failures.md -->
<!-- CONSISTENCY-CHECK: 2026-12-15 | GDDs checked: 5 | Conflicts found: 2 | Log: docs/consistency-failures.md -->
<!-- CONSISTENCY-CHECK: 2026-12-15 | GDDs checked: 5 | Conflicts found: 0 | Log: docs/consistency-failures.md -->

- **`/design-review design/gdd/combat-bribery.md` (`lean` · `standard`):** Verdict `NEEDS REVISION` → all 6 blocking items, 5 recommended revisions, and 2 nice-to-have items resolved in-session across `combat-bribery.md`, `card-deck-engine.md`, `entities.yaml`, and upstream GDD cross-references (`multiplayer-lobby-sync.md`, `turn-state-machine.md`, `character-equipment.md`); `design/gdd/systems-index.md` updated to `In Review (UX Flag)` for #5 (review log `combat-bribery-review-log.md` pending user decision).

- **Review Log Created:** `design/gdd/reviews/combat-bribery-review-log.md` written with full findings summary and SHA-256 receipts (`#4 character-equipment` and `#5 combat-bribery` both `In Review (UX Flag)`).


## Session Extract — /review-all-gdds 2026-12-15
- Verdict: FAIL
- GDDs reviewed: 5 of 5 present
- Phases not run: None (note: no standalone `game-pillars.md` or `docs/engine-reference/`; pillars evaluated via `game-brief.md` + GDD headers)
- Flagged for revision: card-deck-engine.md, multiplayer-lobby-sync.md, turn-state-machine.md, character-equipment.md, combat-bribery.md
- Blocking issues: 7 — (1) 10.0s `after_escape_roll` disconnect reset & mid-combat curse pause mismatch, (2) `t = 8.000` / `150 ms` boundary & `post_combat_window_sec` range (`5.0–15.0` vs `8.0–8.0`), (3) mid-combat gender curse `pending_next_combat_penalty` timing contradiction, (4) `total_gear_bonus` unclamped vs `player_combat_power` arithmetic/bounds (`-39..110`), (5) `max_rtt_compensation_ms` missing from `entities.yaml` & `contention_window_ms` wrong owner, (6) `PostCombatWindow8s` self-buff lockout exploit, (7) Trojan Horse `HelperBailoutEscape` + `max_active_helpers = 1` exploit
- Recommended next: Resolve the 7 blocking cross-GDD issues across the 5 MVP GDDs and re-run `/review-all-gdds` before `/create-architecture`
- Report: design/gdd/gdd-cross-review-2026-12-15.md


## Session Extract — /review-all-gdds (Re-Review) 2026-12-15
- Verdict: CONCERNS (0 Blocking)
- GDDs reviewed: 5 of 5 present
- Phases not run: None (note: no standalone `game-pillars.md` or `docs/engine-reference/`)
- Flagged for revision: None (all 7 prior Blockers + B1 `anytime` + B2 `post_combat_window`-only 8s window + W1–W5 resolved across all 5 GDDs and `entities.yaml`)
- Blocking issues: None
- Recommended next: `/design-system delayed-trade` (#6) or `/design-review` on #1/#2/#3 or `/create-architecture`
- Report: design/gdd/gdd-cross-review-2026-12-15.md


## Session Checkpoint — 2026-12-15 19:44
- `#1 card-deck-engine.md`: `/design-review` (`lean` / `standard`) completed; all 4 blockers + 5 recommendations applied and verified. Status set to `In Review` (`In Review (UX Flag)` in `design/gdd/systems-index.md`); review log written to `design/gdd/reviews/card-deck-engine-review-log.md` with SHA-256 receipts.
- `#2 multiplayer-lobby-sync.md`: `/design-review` (`lean` / `standard`) Phase 4 completed (`Verdict: NEEDS REVISION` — 4 blockers B1–B4 + 5 recommendations R1–R5, 0 registry conflicts, 6/6 required sections present). All 4 blockers explained in Turkish; paused cleanly per user request before applying edits.
- Next step tonight: Confirm (or adjust) B1–B4 + R1–R5 for `design/gdd/multiplayer-lobby-sync.md` and apply + update tracking records; then run `/design-review design/gdd/turn-state-machine.md` (#3) and re-review #1/#2/#3 to `Approved`.


## Session Checkpoint — 2026-12-16 (Faz 1 Complete: Physical Cards Audit, New Rules & 5 MVP GDD Alignment)
- **Audited Source Assets on Disk:**
  - `Munchkin_Kapı_Kart/` (11 JPEGs): **95** playable Base Game Door cards + 1 blank + 1 back (detected `MELEZ` x2 vs CSV 1, 4 missing `Yaşayan Ölü` tags, Thief 4+ roll & 1x/combat limit, 32 Turkish `İ` & title fixes).
  - `Munchkin_DeliBalta_Kapı_Kart/` (8 JPEGs): **64** playable Deli Balta Door cards + 2 blank/back (detected missing `YOK OL!`, 4 missing `Yaşayan Ölü` tags, `GELMİŞ GELMİŞ` in-place transform, `ANA YÜREĞİ`, `LANETLİ ZAMAZİNGO`, `ÖLÜ KORKUSU`, `DEV KOKARCA`, `BEKÇİ MURTAZA`).
  - `Munchkin_DeliBalta_Hazine_Kart/` (5 JPEGs): **44** playable Deli Balta Treasure cards + 1 blank (caught 4 CSV stat errors incl. `HAVADA DURDURAN İKSİR` +3 vs CSV +5, and 7 missing slot/Big flags).
  - `Munchkin_AllAssets/` (568 `Card_*.png` sprites, frames, `CaslonAntique-Bold.ttf`) & `Munchkin-Digital-Kart-Bilgileri/` (6 CSVs incl. future *Keşiş Hataları* pack).
- **Confirmed User Rulings Applied (Faz 1):**
  - `allow_helper_bailout_escape`: Lobby-configurable pre-match toggle, default `false` (Kapalı — classic Munchkin).
  - Race/Class replacement or voluntary abandonment: only on own turn outside combat; old card goes directly to `InDiscard` (never `InHand` or `90° InBackpack`).
  - `Jabberwock` Bad Stuff: canonical English rule (drop to Level 1 or lose all items).
  - `Oyun Yöneticisinin Bir Yerinden Uydurduğu Yaratık`: Saturday `-2` rule evaluated from `MatchServer` system date.
- **Updated Files (8):** `design/game-brief.md`, `design/registry/entities.yaml`, `design/gdd/card-deck-engine.md`, `design/gdd/multiplayer-lobby-sync.md`, `design/gdd/turn-state-machine.md`, `design/gdd/character-equipment.md`, `design/gdd/combat-bribery.md`, `design/gdd/systems-index.md`.
- **Next Phase (Faz 2):** Generate the 276-card (`168` Base + `108` Deli Balta) Turkish `snake_case` JSON catalog with `art_asset_id` mapping from `Munchkin_AllAssets`, and copy matched card sprites/frames/fonts into `unity-game/Assets/`.

## Session Checkpoint — 2026-12-16 (Faz 2 Complete: 276-Card JSON Catalog, Review Doc & Clean Unity Assets)
- **Catalog Schema & Review Docs Created:**
  - `docs/card-catalog-schema.md`: Full `snake_case` schema & C# wire-format DTO contract.
  - `docs/csv-vs-physical-review.md`: Complete diff table of every CSV → Physical Card / Canonical override across all 4 decks for user review.
- **276-Card Turkish JSON Catalog Generated (`unity-game/Assets/StreamingAssets/Data/Cards/`):**
  - `cards_base_treasure.json` (`73` copies, `72` unique — incl. missing `Atıl Kurt İksiri` + PDF fixes on `Viking Kaskı`, `Tabana Kuvvet`, `Muskalı Takunya`, `Fare Şiş`, `Tılsımlı Tuba`).
  - `cards_base_door.json` (`95` copies, `75` unique — incl. 2nd `Melez`, 4 `Yaşayan Ölü`, Thief `4+` roll, `Amazon -3`).
  - `cards_deli_balta_treasure.json` (`44` copies, `43` unique — incl. 4 stat fixes `Havada Durduran İksir +3`, `Takım Taklavat +4E/+2K`, `Sevimli Muhabbet +4K/+2E`, `Kalın Kafa +2/+4 Ork`, and 7 slot/Big fixes).
  - `cards_deli_balta_door.json` (`64` copies, `59` unique — incl. missing `Yok Ol!`, 4 `Yaşayan Ölü`, `Gelmiş Gelmiş` transform, canonical `Jabberwock` Lv 1 drop, `MatchServer` Saturday check).
  - `catalog_manifest.json` (`276` total copies + SHA-256 checksums).
- **Clean Unity Asset Import (`unity-game/Assets/`):**
  - `Art/Cards/Illustrations/`: **276** matched transparent PNG card sprites.
  - `Art/Cards/Frames/`: **15** card back & category frames.
  - `Art/UI/Avatars/`: **75** player portrait avatars.
  - `Fonts/`: `CaslonAntique-Bold.ttf` & `LiberationSans.ttf`.
- **Minor GDD Consistency Fix:** Aligned *Viking Kaskı* example (`+1` base, `+2` Elf = `+3`) in `card-deck-engine.md` and `character-equipment.md`.
- **Next:** Review any flagged items in `docs/csv-vs-physical-review.md` if needed; then run `/consistency-check` & `/create-architecture` (or design `#6–#8` Vertical Slice GDDs).

## Session Checkpoint — 2026-12-16 (6 Card Rulings Locked & Catalog Regenerated)
- **Locked Rulings Applied Across JSON Catalog (`catalog_manifest.json` re-hashed), `docs/csv-vs-physical-review.md`, `turn-state-machine.md`, and `combat-bribery.md`:**
  1. **Cezbedici Dizlikler (*Kneepads of Allure*):** Forced helper receives `0` treasure; forced Elf gains `+1` level per slain monster and MAY win at Level 10 (e.g. Level 8 Elf + 2 monsters); owner using Kneepads cannot gain the winning Level 10 in that combat.
  2. **Zula! (*Hoard!*):** Regardless of how drawn, announces to the table and draws `3` closed (face-down) Treasure cards.
  3. **Takma Sakal (*Fake Beard*):** Grants Dwarf **weapons** only + monsters treat wearer as Dwarf; no other Dwarf traits.
  4. **Kral Tut (*King Tut*):** Canonical Bad Stuff — lose ALL hand cards AND all in-play items.
  5. **Sözlük Trollü (*Net Troll*) & Buçukluk (*Halfling*):** Tied highest-level players each take 1 item; Halfling may discard 1 hand card per failed escape roll repeatedly as long as cards remain in hand.
  6. **Confirmed CSV Titles:** `Metalci Dizliği`, `Serin Hikaye Birader`, `Büyük İsviçre Çakısı`, `Kurdeleli Yay`.

<!-- CONSISTENCY-CHECK: 2026-12-16 | GDDs checked: 5 | Conflicts found: 0 | Log: docs/consistency-failures.md -->


## Session Extract — /review-all-gdds 2026-12-16

- **Initial Review Verdict**: `FAIL` (`10` cross-system consistency blockers, `3` design-holism blockers across MVP GDDs `#1–#5` and `entities.yaml`)
- **Post-Resolution Verdict**: `CONCERNS` (`0` blocking issues remain; all 5 MVP GDDs updated to `Status: Approved`; report: `design/gdd/gdd-cross-review-2026-12-16.md`)
- **Resolved Design Decisions**:
  - Authored `design/gdd/game-pillars.md` (`4` Pillars, `4` Anti-Pillars, `5` documented intentional table/PC rules including unlimited passive `90° InBackpack` Big items for non-Dwarves) and aligned all `#1–#5` headers + `systems-index.md`.
  - Locked `anytime_exile_cancel` (*YOK OL!*) as playable in all live reaction windows (`NormalTurnFIFO`, `ActiveCombatFIFO`, `PostCombatWindow8s`, `PostCombatLockedSingle`, `EscapeRollWindow` resetting the `10.0`s timer, and door-drawn *İlahi Müdahale*) while strictly blocked for dead players (`is_dead_awaiting_respawn == true`).
  - Locked *Truva Atı* (`post_combat_window`) dual modes (monster-from-hand preserving slain levels and continuing combat with active helper & `-5` penalty, vs no-monster `0`-treasure level gain) and restricted voluntary `"Kaçışa Geç"` to losing fights (`not is_player_side_winning`).
  - Locked *Cezbedici Dizlikler* forced helper `0`-treasure lock across multi-monster escalation plus forced Lv-9 Elf `SoloVictory`, `allow_helper_bailout_escape == true` replacement helper `OpenForBids` re-opening, `item_enhancer` attachment/transfer rules, *Lanetli Zamazingo* zeroing/trade-lock + theft-cleanse (`cleansed_from_owner_id` anti-collusion lock), and `mandatory_choice_afk_sec = 120` majority AFK vote.
- **Remaining Non-Blocking Concerns**: `#6–#10` remain `Not Started` (`[Provisional]` contracts), UX layouts (`<= 4–6` token limits and HUD warnings) are deferred to `#8`, `docs/engine-reference/unity/VERSION.md` is absent (`NOT SOURCEABLE`), and `base_kneepads_of_allure` has a minor `['cleric', 'cleric']` duplicate noted for info only.
- **Next Recommended Action**: `/create-architecture` (or `/design-system delayed-trade` / `/gate-check`).
<!-- CROSS-REVIEW: 2026-12-16 | Scope: #1-#5 MVP GDDs + entities.yaml + game-pillars.md | Initial: FAIL -> Post-Resolution: CONCERNS (0 Blocking) | Report: design/gdd/gdd-cross-review-2026-12-16.md -->


## Session Extract — /setup-engine reference (Unity 6000.6.11f1) 2026-12-16

- **Engine Reference Docs Created (Turkish)**:
  - `docs/engine-reference/unity/VERSION.md` (`6000.6.11f1 (34837772f4f8)`, HIGH risk, `.11f1` patch notes marked `NOT SOURCEABLE`)
  - `docs/engine-reference/unity/breaking-changes.md`
  - `docs/engine-reference/unity/deprecated-apis.md`
  - `docs/engine-reference/unity/current-best-practices.md`
  - `docs/engine-reference/unity/modules/networking.md` (`NGO 2.x` + `com.unity.services.multiplayer`)
  - `docs/engine-reference/unity/modules/rendering-ui-input.md` (URP RenderGraph native verified via `EffekseerURPRenderPassFeature.cs:234` + `InputSystemUIInputModule` + `Rigidbody.linearVelocity`)
- **Architecture Status**: Starting `/create-architecture` (Full depth) at Phase 0b (Technical Requirements Baseline) & Phase 1 (System Layer Mapping).


## Session Extract — /create-architecture 2026-12-16

- **Artifact Written**: `docs/architecture/architecture.md` (v1, Full Architecture depth, Turkish)
- **Sign-Off Verdicts**:
  - `TD-ARCHITECTURE: 2026-12-16 — skipped — Solo/Lean mode`
  - `LP-FEASIBILITY: 2026-12-16 — skipped — Solo/Lean mode`
- **Baseline & ADRs**: `30` provisional TR-IDs (`0` covered, `30 GAP`); `8` required ADRs (`ADR-0001..ADR-0008`, Foundation/Core priority: `ADR-0001..0004`) + `1` deferrable (`ADR-0009`). `docs/architecture/tr-registry.yaml` not yet created (`/architecture-review` will formalize permanent TR IDs).
- **Open Questions**: `QQ-01` (High — UI Toolkit vs uGUI -> `ADR-0005`), `QQ-02` (High — NGO 2.x / Multiplayer Services exact package pins & Project Auditor -> `ADR-0002`), `QQ-03` (Medium — `#6–#10` Provisional GDDs & `#9 AI Bot` contracts -> `/design-system` + `/architecture-review`).
- **Next Recommended Step**: `/architecture-decision` for `ADR-0001` (followed by `ADR-0002`, `ADR-0003`, `ADR-0004`).
<!-- ARCHITECTURE: 2026-12-16 | Version: 1 | Engine: Unity 6000.6.11f1 | TD/LP: skipped (Solo/Lean) | Required ADRs: 8 -->


## Session Extract — /architecture-decision ADR-0001 2026-12-16

- **ADR Created**: `docs/architecture/adr-0001-pure-csharp-core-asmdef-event-bus.md` (`Status: Proposed`, Layer: `Foundation`, Domain: `Core`, Risk: `MEDIUM`)
- **Validation**: `unity-specialist` returned `MINOR NOTES` — all incorporated (`Munchkin.Foundation.Contracts` + `Munchkin.Application.Match` + thin `Munchkin.Infrastructure.Networking` split, non-boxing `readonly struct EventSubscription`, `DomainEventHandler<in TEvent>`, per-instance `DomainEventBus`, `UNITY_INCLUDE_TESTS`, `Awaitable` `destroyCancellationToken`). `TD-ADR skipped — Solo/Lean mode`. `GDD sync: checked 4 referenced GDD(s), no naming inconsistencies.`
- **Next Step**: Pending user approval for `docs/registry/architecture.yaml` bootstrap; remaining Foundation/Core ADRs: `ADR-0002`, `ADR-0003`, `ADR-0004` (+ `ADR-0005..0008`).


## Session Extract — /architecture-decision ADR-0002 2026-12-16

- **ADR Created**: `docs/architecture/adr-0002-ngo2-authority-privacy-relay-rtt-fifo.md` (`Status: Proposed`, Layer: `Foundation`, Domain: `Networking`, Risk: `HIGH`, Depends On: `ADR-0001`)
- **Validation**: `unity-specialist` returned `MINOR NOTES` — all incorporated (split `<= 1024 B` reliable `[Rpc]` vs `CustomMessagingManager` `ReliableFragmentedSequenced` `<= 32768 B` resync, Listen Server `Host` self-approval + `0 ms` RTT + command queue re-entrancy protection, `CreatePlayerObject = false` + `128-bit` `client_seat_token`, `Stopwatch`-backed `IMonotonicClock`, `DisconnectClient` on `10s` timeout + `DisconnectTimeoutMS` alignment, explicit `no live host migration v1 -> ADR-0004 autosave`, `FastBufferReader` bounds check + RPC token-bucket rate limit, `OnDestroy` callback cleanup). `TD-ADR skipped — Solo/Lean mode`. `GDD sync: checked 3 referenced GDD(s), no naming inconsistencies.`
- **Next Step**: Pending user approval to append `7` stances to `docs/registry/architecture.yaml`; remaining ADRs: `ADR-0003`..`ADR-0008`.


## Session Extract — /architecture-decision ADR-0003 2026-12-16

- **ADR Created**: `docs/architecture/adr-0003-card-catalog-json-newtonsoft-dto-loader.md` (`Status: Proposed`, Layer: `Foundation`, Domain: `Core (Data / Serialization)`, Risk: `MEDIUM`, Depends On: `ADR-0001`)
- **Schema Doc Synced**: Updated `docs/card-catalog-schema.md` Section 2 root JSON example with `"unique_definitions": 72` to match actual JSON files and `MissingMemberHandling.Error`.
- **Validation**: `unity-specialist` returned `MINOR NOTES` — all incorporated (`Resources.Load()` forbidden -> Addressables or build-validated `SpriteAtlas`/`CardArtRegistry`; `Required.Always` / `Required.AllowNull`, `DateParseHandling.None`, `MaxDepth = 32`; co-located `unity-game/Assets/Scripts/Foundation/Data/link.xml` + parameterless DTO ctors + concrete arrays/lists for IL2CPP; per-file manifest `sha256` check + framed `IncrementalHash` `32 B` digest; PC-only sync `StreamingAssets` + path-traversal guard; `StringComparer.Ordinal` enum maps; `JToken` converted to `EffectValue` union). `TD-ADR skipped — Solo/Lean mode`. `GDD sync: checked 2 referenced GDD(s), no naming inconsistencies; card-catalog-schema.md synced.`
- **Next Step**: Pending user approval to append `6` stances to `docs/registry/architecture.yaml`; remaining ADRs: `ADR-0004`..`ADR-0008`.


## Session Extract — /architecture-decision ADR-0004 2026-12-16

- **ADR Created**: `docs/architecture/adr-0004-encrypted-turn-end-autosave-recovery.md` (`Status: Proposed`, Layer: `Foundation`, Domain: `Core (Save/Load & Security)`, Risk: `MEDIUM`, Depends On: `ADR-0001`, `ADR-0002`, `ADR-0003`)
- **Validation**: `unity-specialist` returned `BLOCKING ISSUE` on initial draft — all `3` blockers & non-blocking notes resolved (`File.Move`/`File.Replace` `.NET Standard 2.1`-safe atomic write + Windows AV retry, `70 B` authenticated little-endian header for no-decrypt peer HMAC verification, `GZipStream` `<= 524288 B` bomb cap + `<= 65536 B` disk cap + `HMACSHA256` RFC 5869 `HKDF`, serializable `Xoshiro256**`/`PCG32` PRNG, card conservation & recovery seat binding, `ProjectSettings.asset` `runInBackground = 1` note). `TD-ADR skipped — Solo/Lean mode`. `GDD sync: checked 4 referenced GDD(s), no naming inconsistencies.`
- **Next Step**: Pending user approval to append `6` stances to `docs/registry/architecture.yaml`; then accept `ADR-0001..0004` in dependency order per user selection.


## Session Handoff — 2026-12-16 (End of Session Checkpoint)

- **Completed & Verified Artifacts**:
  - **Design & Pillars**: `design/gdd/game-pillars.md`, `design/gdd/gdd-cross-review-2026-12-16.md` (`CONCERNS`, `0` blocking), `design/gdd/systems-index.md` (`#1–#5 Approved`), `design/registry/entities.yaml` (`21` formulas + `38` constants = `59` entries), and all `5` MVP GDDs (`card-deck-engine.md`, `multiplayer-lobby-sync.md`, `turn-state-machine.md`, `character-equipment.md`, `combat-bribery.md` — all `Status: Approved`).
  - **Unity `6000.6.11f1` Engine Reference (`6` Turkish docs)**: `docs/engine-reference/unity/VERSION.md`, `breaking-changes.md`, `deprecated-apis.md`, `current-best-practices.md`, `modules/networking.md`, `modules/rendering-ui-input.md` (`EffekseerURPRenderPassFeature.cs:234` native `RecordRenderGraph` verified; `ProjectSettings.asset:683` `apiCompatibilityLevel: 6` `.NET Standard 2.1`; `.11f1` patch notes marked `NOT SOURCEABLE`).
  - **Master Architecture**: `docs/architecture/architecture.md` (v1, Full Architecture depth, Turkish, `30` provisional TR-IDs, `TD-ARCHITECTURE` & `LP-FEASIBILITY` `skipped — Solo/Lean mode`).
  - **Foundation ADRs (`4/4` Written & `unity-specialist` Validated — `Status: Proposed`)**:
    - `docs/architecture/adr-0001-pure-csharp-core-asmdef-event-bus.md`
    - `docs/architecture/adr-0002-ngo2-authority-privacy-relay-rtt-fifo.md`
    - `docs/architecture/adr-0003-card-catalog-json-newtonsoft-dto-loader.md` *(+ `docs/card-catalog-schema.md` Section 2 synced with `"unique_definitions": 72`)*
    - `docs/architecture/adr-0004-encrypted-turn-end-autosave-recovery.md`
  - **Architecture Stances Registry**: `docs/registry/architecture.yaml` (`30` validated entries: `state_ownership: 5`, `interfaces: 6`, `api_decisions: 7`, `forbidden_patterns: 12`; all `status: "proposed"`).
- **Pending / Next Session Queue (In Order)**:
  1. Run `/architecture-decision accept` in dependency order: `ADR-0001` → `ADR-0002` & `ADR-0003` → `ADR-0004` (move both ADR `## Status` to `Accepted` and `docs/registry/architecture.yaml` entries to `"active"`).
  2. Write Feature & Presentation ADRs: `ADR-0005` (`UI Toolkit` vs `uGUI` — resolves `QQ-01`), `ADR-0006` (`URP RenderGraph`, `Effekseer`, Sculta 3D Dice), `ADR-0007` (Delayed Trade & Gold/Charity), `ADR-0008` (AI Bot `<= 2 ms/frame`), then accept them. *(Optional: `/design-system` for `#6–#10` before `ADR-0007`/`0008` if preferred.)*
  3. Sync `docs/architecture/architecture.md` v1 → v2 (`Munchkin.Application.Match` + `Foundation.Contracts` + `Infrastructure.Networking` split from `ADR-0001`).
  4. Open a **fresh session** to run `/architecture-review` (generates `docs/architecture/tr-registry.yaml` & `requirements-traceability.md`), then `/create-control-manifest`, `/test-setup`, `/ux-design`, and `/gate-check pre-production` before Unity package installs (`QQ-02`, **Project Auditor**, `ProjectSettings.asset` `runInBackground = 1`) and `/dev-story`.
- **Carryover Notes**:
  - `.claude/scripts/registry.sh` and `review-scope.sh` are absent; validate YAML registries via Python `yaml.safe_load`.
  - `unity-game/Assets/Scripts/` and new `manifest.json` packages are intentionally not created yet (pending Pre-Production gate).
  - `cards_base_treasure.json` (`base_kneepads_of_allure`) contains a minor `['cleric', 'cleric']` duplicate in `forbidden_classes` (left untouched; deduplicated safely by `ADR-0003`).
<!-- SESSION-HANDOFF: 2026-12-16 | Phase: Pre-Production Architecture | Done: MVP GDDs Approved, Unity 6000.6.11f1 Ref Docs, architecture.md v1, ADR-0001..0004 Proposed, architecture.yaml (30 entries) | Next: Accept ADR-0001..0004 -> ADR-0005..0008 -->


## Session Extract — ADR-0001..0004 Accepted & ADR-0005 Proposed (2026-12-17)

- **Foundation ADRs Accepted (`4/4`):** `ADR-0001` → `ADR-0002` & `ADR-0003` → `ADR-0004` moved from `Proposed` to `Accepted` in dependency order (`## Date: 2026-12-16` preserved; `production/epics/` absent → `0` stories waiting).
- **ADR-0005 Created (`Status: Proposed`):** `docs/architecture/adr-0005-ui-toolkit-input-system-localization.md` (`Layer: Presentation`, `Domain: UI & Input`, `Risk: HIGH`, `Depends On: ADR-0001, ADR-0003`).
  - Locked **UI Toolkit-only** 2D stack (`QQ-01` resolved; `com.unity.ugui` permitted strictly as package dependency for `EventSystem`/`InputSystemUIInputModule` while keeping `UnityEngine.UI` out of `Munchkin.Presentation.Tabletop.asmdef`), **2D `InHand` bottom card fan** (`CardDragManipulator`), **`InputSystemUIInputModule`** (`activeInputHandler: 1`) with **user-approved v1 PC Keyboard+Mouse waiver**, `IPanel.Pick` + Y-flip `IPointerUiGate`, `TextField` inner-element focus suppression, `[UxmlElement]` `partial` + `[GeneratePropertyBag]` + `link.xml`, `UIDocument` `OnEnable`/`OnDisable` + `Bootstrap.Initialize` guard, `style.scale` + pre-allocated timer tables, `CardArtRegistry` + `SpriteAtlas`, and `.NET Standard 2.1`-safe `ILocalizationService` (`ui_tr.json`).
  - Validated by `unity-specialist` (`MINOR NOTES` — all 12 notes folded in). `TD-ADR skipped — Solo/Lean mode`. `GDD sync: checked 5 existing referenced GDD(s), no naming inconsistencies; tabletop-presentation-vfx.md (#8) Not Started (NOT ASSESSED).`
- **Architecture Registry Updated (`docs/registry/architecture.yaml`):** `36` total entries (`30` `ADR-0001..0004` entries moved to `"active"` + `6` `ADR-0005` entries appended as `"proposed"`), verified via Python `yaml.safe_load`.
- **Next Queue (`ADR-0006`..`ADR-0008`):** `ADR-0006` (`2.5D Tabletop, URP RenderGraph, Effekseer & Sculta 3D Dice`) → `ADR-0007` (`Delayed Trade & Gold/Charity`) → `ADR-0008` (`AI Bot Engine <= 2 ms/frame`); plus `/architecture-decision accept ADR-0005` when ready.
<!-- ARCHITECTURE-PROGRESS: 2026-12-17 | Accepted: ADR-0001..0004 (30 active stances) | Proposed: ADR-0005 (6 proposed stances) | Remaining ADRs: ADR-0006..0008 -->


- **ADR-0005 Accepted (`2026-12-17`):** `docs/architecture/adr-0005-ui-toolkit-input-system-localization.md` moved from `Proposed` to `Accepted` (`## Date: 2026-12-17` preserved; `0` waiting stories). `docs/registry/architecture.yaml` updated to `36/36` `"active"` entries (`ADR-0001..0005` all `Accepted`). Next: `ADR-0006` (`2.5D Tabletop, URP RenderGraph, Effekseer & Sculta 3D Dice`).


- **ADR-0006 Created (`Status: Proposed` — `2026-12-17`):** `docs/architecture/adr-0006-urp-rendergraph-effekseer-sculta-3d-dice.md` (`Layer: Presentation`, `Domain: Rendering & Physics`, `Risk: HIGH/MEDIUM`, `Depends On: ADR-0001, ADR-0002, ADR-0003, ADR-0005`).
  - Validated by `unity-specialist` (`BLOCKING ISSUE` initial -> all 4 blockers resolved): `EffekseerSettings` locked (`RendererType.Unity`, `enableURPRasterPass = true`, `enableDistortion = false`, `enableDepth = false`, `DoStartNetworkAutomatically = false`, `2048` pool, `Preloaded Assets`, zero embedded audio, sibling `Munchkin.Presentation.Vfx.asmdef`), GTX 1650/1660/RTX 2060 `1080p 60+ FPS` profile (URP Forward, `Linear` Color Space, HDR OFF, MSAA 2x, Opaque/Depth OFF), `SH_Tabletop_Card.shader` (`#pragma multi_compile_instancing` + `UNITY_INSTANCING_BUFFER` + `SpriteAtlas` `AllowRotation=false`/`TightPacking=false`/`Padding>=8`), and `60 Hz` pre-baked Sculta `.obj`/`.fbx` dice (`serverResultFace -> naturalTopFace` 24-cube symmetry, `36`-pair EditMode gate).
  - `docs/registry/architecture.yaml` updated to `42` entries (`36` `"active"` + `6` `"proposed"`), verified via Python `yaml.safe_load`. Next: `/architecture-decision accept ADR-0006` → `ADR-0007` → `ADR-0008`.


- **ADR-0006 Accepted (`2026-12-17`):** `docs/architecture/adr-0006-urp-rendergraph-effekseer-sculta-3d-dice.md` moved from `Proposed` to `Accepted` (`## Date: 2026-12-17` preserved; `0` waiting stories). `docs/registry/architecture.yaml` updated to `42/42` `"active"` entries (`ADR-0001..0006` all `Accepted`). Next: `ADR-0007` (`Delayed Trade & Gold/Charity`) → `ADR-0008` (`AI Bot Engine <= 2 ms/frame`).


- **ADR-0007 Created (`Status: Proposed` — `2026-12-17`) & Same-Pass Rule Sync:** `docs/architecture/adr-0007-delayed-trade-gold-charity.md` (`Layer: Feature`, `Domain: Core / Networking`, `Risk: HIGH/LOW`, `Depends On: ADR-0001, ADR-0002, ADR-0004`).
  - Validated by `unity-specialist` (`BLOCKING ISSUE` initial -> all 4 blockers resolved): acyclic `Munchkin.Feature.Trade` + `Munchkin.Feature.Economy` via `Contracts.ITradeObligationQuery`, `3` deadlock-free `IDomainEventBus` channels (`CardOwnershipOrZoneChangedEvent` incl. `no_corpse_looting`, `PlayerDiedEvent` creditor death, `CardCurseStateChangedEvent` *Lanetli Zamazingo*), pre-transfer `Active -> Fulfilled` guard, `PrivacyGate` `SendTo.SpecifiedInParams` (`RpcTargetUse.Temp` per seat, skip bots, `<= 1024 B`) & masked `FullMatchResyncDto`, Level `8 + 2000g` rejection, *Buçukluk* 2x hook, atomic `Charity`.
  - **Same-Pass User Ruling Sync (`4` files updated):** *Noel Dayı* (`db_santa`) allows Trade (`#6`) & Charity (`#7`) (`turn-state-machine.md`); mechanical `cleansed_from_owner_id` lock removed in favor of social friend-group table etiquette (`game-pillars.md`, `character-equipment.md`, `ADR-0004` `MatchSnapshot` aligned with `next_trade_contract_id`, `pending_boomerang_returns[]`, `has_santa_treasure_block`).
  - `docs/registry/architecture.yaml` updated to `48` entries (`42` `"active"` + `6` `"proposed"`), verified via Python `yaml.safe_load`. Next: `/architecture-decision accept ADR-0007` → `ADR-0008`.


- **ADR-0007 Accepted (`2026-12-17`):** `docs/architecture/adr-0007-delayed-trade-gold-charity.md` moved from `Proposed` to `Accepted` (`## Date: 2026-12-17` preserved; `0` waiting stories). `docs/registry/architecture.yaml` updated to `48/48` `"active"` entries (`ADR-0001..0007` all `Accepted`). Next: final required ADR `ADR-0008` (`AI Bot Engine <= 2 ms/frame`).


- **ADR-0008 Created (`Status: Proposed` — `2026-12-17`):** `docs/architecture/adr-0008-ai-bot-utility-2ms-budget.md` (`Layer: Feature`, `Domain: AI`, `Risk: LOW`, `Depends On: ADR-0001, ADR-0002, ADR-0003, ADR-0004, ADR-0007`).
  - Validated by `unity-specialist` (`BLOCKING ISSUE` initial -> all 3 blockers resolved): `Munchkin.Feature.AI.asmdef` referencing ONLY `Contracts`, dedicated `IAiProfileFileProvider` (`Data/AI`), reusable `PrivacyGate.PopulateBotObservation` (`BotObservationView` with masked uninvolved `InHand` trade contracts), mandatory-first `IUtilityActionScorer` pipeline with `GuaranteedLegalFallback` & anti-oscillation guards, `1.5 ms` soft / `<= 2.0 ms` hard budget (`0 B` GC, stateless `SplitMix64`), non-recursive `ITimerDriver` → `MatchServer.Tick()`, `PausedReconnectWait` timer cancellation, `BotThinkingEndedEvent`, and `#if UNITY_EDITOR || DEVELOPMENT_BUILD`-gated `BotDiagnosticEntry[256]`.
  - `docs/registry/architecture.yaml` updated to `54` entries (`48` `"active"` + `6` `"proposed"`), verified via Python `yaml.safe_load`. All `8/8` required ADRs are now drafted (`ADR-0001..0007` `Accepted`, `ADR-0008` `Proposed`). Next: `/architecture-decision accept ADR-0008` → `architecture.md` v2 sync → fresh-session `/architecture-review`.


## Session Handoff — 2026-12-17 (8/8 Required ADRs Accepted & Master Architecture v2)

- **Completed & Verified Today (`2026-12-17`):**
  - **Accepted All `8/8` Required ADRs:**
    - `ADR-0001` ([adr-0001-pure-csharp-core-asmdef-event-bus.md](docs/architecture/adr-0001-pure-csharp-core-asmdef-event-bus.md)), `ADR-0002`, `ADR-0003`, `ADR-0004` (with `MatchSnapshot` aligned to `ADR-0007`), `ADR-0005` (`UI Toolkit`-only, v1 Keyboard/Mouse, `IPanel.Pick`, `ILocalizationService`), `ADR-0006` (`Native URP RenderGraph`, `EffekseerSettings` `RendererType.Unity` + `Distortion/Depth OFF`, `GTX 1650 1080p 60+ FPS`, GPU-instanced `SH_Tabletop_Card`, `Pre-Baked` `60 Hz` Sculta `.obj`/`.fbx` dice), `ADR-0007` (`Munchkin.Feature.Trade` + `Economy`, `3` deadlock-free voiding channels, *Noel Dayı* Trade/Charity allowed, mechanical `cleansed_from_owner_id` lock removed), and `ADR-0008` (`Munchkin.Feature.AI` referencing ONLY `Contracts`, `1.5 ms` soft / `<= 2.0 ms` hard, stateless `SplitMix64`, `GuaranteedLegalFallback`).
  - **Same-Pass GDD/Pillar Sync:** Updated `design/gdd/turn-state-machine.md` (*Noel Dayı*), `design/gdd/game-pillars.md`, and `design/gdd/character-equipment.md` (removed mechanical `cleansed_from_owner_id` return-lock).
  - **Architecture Stances Registry (`docs/registry/architecture.yaml`):** `54` total entries (`state_ownership: 9`, `interfaces: 12`, `api_decisions: 13`, `forbidden_patterns: 20`), **`54/54` `"active"`** (`0` `"proposed"`), verified via Python `yaml.safe_load`.
  - **Master Architecture (`docs/architecture/architecture.md`):** Updated `v1 → v2` (`8/8 Accepted`, `29/30` provisional TRs covered, `TR-audio-001 -> ADR-0009` deferrable, `QQ-01` `Resolved`).
- **Pending / Next Session Queue (In Order):**
  1. **Fresh Session:** Run `/architecture-review` to generate permanent `docs/architecture/tr-registry.yaml` and `docs/architecture/requirements-traceability.md`. *(Never run in the same session as `/architecture-decision`.)*
  2. Run `/create-control-manifest` to extract must-do / never-do programmer rules from `ADR-0001..0008`.
  3. Install planned Unity `6000.6.11f1` packages (`URP`, `NGO 2.x`, `Multiplayer Services`, `InputSystem`, `uGUI` for EventSystem, `Newtonsoft.Json`, `Test Framework`), lock `ProjectSettings` (`Linear`, `runInBackground = 1`, `activeInputHandler = 1`, `EffekseerSettings`), run **Project Auditor** (`QQ-02`), and run `/test-setup`.
  4. Run `/gate-check pre-production` → `/create-epics` → `/create-stories` → `/dev-story` *(author `#6–#10` GDDs + `/ux-design` before their respective Vertical Slice / Alpha epics)*.
<!-- SESSION-HANDOFF: 2026-12-17 | Phase: Pre-Production Architecture Complete | Done: ADR-0001..0008 Accepted, architecture.yaml (54/54 active), architecture.md v2, Noel Dayi & Lanetli Zamazingo Sync | Next: Fresh-session /architecture-review -> /create-control-manifest -> Unity Packages & /test-setup -> /gate-check pre-production -->


## Session Extract — /architecture-review 2026-12-17
- Verdict: FAIL
- Requirements: 30 total — 29 covered, 0 partial, 1 gap (TR-audio-001 -> deferrable ADR-0009)
- Blocking conflicts: 2 — (1) ADR-0005 L114 reusing ADR-0003 Data/Cards-pinned ICatalogFileProvider for Data/Localization/ui_tr.json; (2) ADR-0003 L74 specifying .NET 5+ IReadOnlySet<T> under Unity 6000.6.11f1 .NET Standard 2.1 (ProjectSettings.asset:683)
- New TR-IDs registered: 30 (docs/architecture/tr-registry.yaml)
- GDD revision flags: turn-state-machine.md (L194 Noel Dayi), systems-index.md (L11 cleansed_from_owner_id)
- Top ADR gaps: TR-audio-001 (ADR-0009 — deferrable, LOW risk)
- Report: docs/architecture/architecture-review-2026-12-17.md


## Session Extract — Blocking ADR Conflicts & GDD Sync Resolved (2026-12-17)
- Resolved both blocking cross-ADR conflicts from `/architecture-review` (2026-12-17):
  - `ADR-0003` §2 (`L74`): Replaced `.NET 5+` `IReadOnlySet<T>` with `.NET Standard 2.1`-compatible `OrdinalStringSet`; clarified `ADR-0004` crypto types in `Foundation/Data/link.xml` (§5) and added `ADR-0005` to `Enables`.
  - `ADR-0005` §6 (`L114`, `Key Interfaces`, `Implementation Guidelines` #8) & `docs/registry/architecture.yaml`: Added dedicated `ILocalizationFileProvider` (`Data/Localization` pinned) so `ADR-0003` `ICatalogFileProvider` stays strictly `Data/Cards`-pinned.
  - `ADR-0002` `Depends On`: Added `ADR-0003` for `Enables` ↔ `Depends On` symmetry.
- Synced GDDs & Logs: Updated `design/gdd/turn-state-machine.md` (L194 *Noel Dayı* allows Trade `#6` & Charity `#7`), `design/gdd/systems-index.md` (L11 removed `cleansed_from_owner_id`), and marked both 2026-12-17 conflicts `Resolved` in `docs/consistency-failures.md`.
- Updated `docs/architecture/architecture.md` to `v2.1` (30 permanent TR-IDs, `TR-card-003` `9` timing windows, `ADR-0001..0008` `API Boundaries` & `Data Flow` event names).
- Next: Re-run `/architecture-review` in a fresh session to confirm `FAIL -> CONCERNS` (`0` blocking), then `/create-control-manifest` -> `/test-setup` -> `/ux-design`.


## Session Extract — /architecture-review (Re-Review) 2026-12-17
- Verdict: CONCERNS (0 Blocking — FAIL -> CONCERNS verified)
- Requirements: 30 total — 29 covered, 0 partial, 1 gap (TR-audio-001 -> deferrable ADR-0009)
- Blocking conflicts: None (ADR-0003 OrdinalStringSet + link.xml crypto types & ADR-0005 ILocalizationFileProvider verified; ADR-0002/0003/0005 Enables<->Depends On symmetric; architecture.md v2.1 L108/L409 typos fixed)
- New TR-IDs registered: None (TR-ui-001 revised 2026-12-17 in docs/architecture/tr-registry.yaml v2)
- GDD revision flags: None (turn-state-machine.md L194 Noel Dayi & systems-index.md L11 cleansed_from_owner_id closed)
- Top ADR gaps: TR-audio-001 (ADR-0009 — deferrable, LOW risk)
- Report: docs/architecture/architecture-review-2026-12-17.md (38/38 SHA-256 receipts verified)


## Session Extract — /create-control-manifest 2026-12-17
- Artifact Written: `docs/architecture/control-manifest.md` (`Manifest Version: 2026-12-17`, `Status: Active`)
- ADRs Covered: `8 / 8` `Accepted` (`ADR-0001..ADR-0008`; `TD-MANIFEST skipped — Solo/Lean mode`)
- Rules Recorded: Foundation (`11/10/5`), Core (`4/3/1`), Feature (`8/7/3`), Presentation (`11/10/5`), Global (`Naming`, `Performance`, `9` Approved Libraries, `9` Forbidden Unity 6 APIs, `5` Cross-Cutting Constraints)
- Verdict: COMPLETE — control manifest written
- Next Recommended Steps: `/test-setup` + `/ux-design` (Pre-Gate gereksinimleri) ve Unity paket kurulumu (`QQ-02`), ardından `/gate-check pre-production` -> `/create-epics layer: foundation` -> `/create-stories`


## Session Checkpoint — /ux-design accessibility (2026-12-17)
- **Task:** `/ux-design accessibility` (`design/accessibility-requirements.md`)
- **Locked Decisions:** Accessibility Tier `Tier 2 — Standart PC Masaüstü`, mandatory click/context-menu/keyboard (`1–9` + `Enter`) alternative to drag-and-drop, fixed `8.0s`/`10.0s` GDD reaction timers documented under `Known Intentional Limitations`.
- **Current Section:** Skeleton created (`12` sections) — awaiting approval for Batch 1 (Sections 1–5)
- **File:** `design/accessibility-requirements.md`
- **Progress:** Sections 1–5 (`Accessibility Tier Definition`, `Visual`, `Motor`, `Cognitive`, `Auditory Accessibility`) approved & written to `design/accessibility-requirements.md`. Next: Sections 6–12.
- **Completed (`/ux-design accessibility`):** All `12` sections written (`Status: Draft Complete`), `0` `[To be designed]` placeholders, Tier `Tier 2 — Standart PC Masaüstü` locked and verified; ready for `/ux-design patterns` (`design/ux/interaction-patterns.md`).


## Session Checkpoint — /ux-design patterns (2026-12-17)
- **Task:** `/ux-design patterns` (`design/ux/interaction-patterns.md`)
- **Current Section:** Skeleton created (`8`-pattern catalog locked, authoring 1-by-1)
- **File:** `design/ux/interaction-patterns.md`
- **Progress (`/ux-design patterns`):** `Overview`, `Pattern Catalog` (`8` patterns) & Pattern #1 (`Card Play & Target Selection`) written to `design/ux/interaction-patterns.md`. Next: Pattern #2 (`Anchored 3D Card Context Menu`).
- **Progress (`/ux-design patterns`):** Pattern #2 (`Anchored 3D Card Context Menu`) written to `design/ux/interaction-patterns.md`. Next: Pattern #3 (`Rich Card Preview & Lock-Reason Tooltip`).
- **Progress (`/ux-design patterns`):** Pattern #3 (`Rich Card Preview & Lock-Reason Tooltip`) written to `design/ux/interaction-patterns.md`. Next: Pattern #4 (`Timed Reaction Countdown & Single-Card Lock`).
- **Progress (`/ux-design patterns`):** Pattern #4 (`Timed Reaction Countdown & Single-Card Lock`) written to `design/ux/interaction-patterns.md`. Next: Pattern #5 (`Open Bribery & Offer Locking Panel`).
- **Progress (`/ux-design patterns`):** Pattern #5 (`Open Bribery & Offer Locking Panel`) written to `design/ux/interaction-patterns.md`. Next: Pattern #6 (`Destructive & Mandatory Confirmation Modal`).
- **Progress (`/ux-design patterns`):** Pattern #6 (`Destructive & Mandatory Confirmation Modal`) written to `design/ux/interaction-patterns.md`. Next: Pattern #7 (`Private Counterparty Trade Preview & Delivery Gate`).
- **Progress (`/ux-design patterns`):** Pattern #7 (`Private Counterparty Trade Preview & Delivery Gate`) written to `design/ux/interaction-patterns.md`. Next: Pattern #8 (`Persistent Action Log, Chat & Quick Emote Bar`).
- **Progress (`/ux-design patterns`):** Pattern #8 (`Persistent Action Log, Chat & Quick Emote Bar`) written to `design/ux/interaction-patterns.md`. Next: `Gaps & Patterns Needed` and `Open Questions`.
- **Completed (`/ux-design patterns`):** All `5` sections + `8` standardized interaction patterns written (`Status: Draft Complete`, `0` placeholders) to `design/ux/interaction-patterns.md`, aligned with `Tier 2` (`design/accessibility-requirements.md`) and `ADR-0005..0007`.
- **Pre-Gate UX Status:** Both `design/accessibility-requirements.md` and `design/ux/interaction-patterns.md` are now complete; remaining Pre-Gate technical items: Unity `6000.6.11f1` package install (`QQ-02`) + `/test-setup` -> `/gate-check pre-production`.


## Session Extract — /test-setup & QQ-02 Unity Package Pinning (2026-12-17)
- **Unity `6000.6.11f1` Packages & Settings Verified (`QQ-02`):** `URP 17.6.0` (`MunchkinURPAsset`, native RenderGraph, HDR Off, MSAA 2x, Opaque/Depth Off, SRP Batcher On, Shadow Distance 25), `NGO 2.14.0`, `Multiplayer Services 2.5.1`, `Transport 6.6.0`, `InputSystem 1.20.2` (`activeInputHandler: 1`), `uGUI 2.6.0` (EventSystem only), `Newtonsoft.Json 3.2.2`, `Test Framework 1.8.0`, `Effekseer 1.80.8` (`RendererType = Unity`, `enableURPRasterPass = 1`, `Distortion/Depth = 0`, `DoStartNetworkAutomatically = 0`, `2048/2048`, `Preloaded Assets`); `ProjectSettings.asset`: `EbenCem Studio` / `Munchkin PC`, `Linear`, `runInBackground = 1`, `.NET Standard 2.1`.
- **Engine Reference Updated:** `docs/engine-reference/unity/VERSION.md` and `docs/engine-reference/unity/modules/networking.md` updated (`2026-12-17`) with locked package versions.
- **`/test-setup` Files Created (`7`):** `unity-game/Assets/Tests/EditMode/Munchkin.Tests.EditMode.asmdef`, `unity-game/Assets/Tests/EditMode/EnvironmentSmokeTests.cs`, `unity-game/Assets/Tests/PlayMode/Munchkin.Tests.PlayMode.asmdef`, `tests/README.md`, `tests/smoke/critical-paths.md`, `production/qa/evidence/.gitkeep`, `.github/workflows/tests.yml`.
- **Pre-Production Gate Status:** All Pre-Production prerequisites (`5` MVP GDDs, `ADR-0001..0008 Accepted`, `architecture.md v2.1`, `/architecture-review CONCERNS 0 blockers`, `control-manifest.md`, `accessibility-requirements.md`, `interaction-patterns.md`, Unity packages + `/test-setup`) are now in place!
- **Next Recommended Step:** Run `EnvironmentSmokeTests` in Unity Test Runner, then `/gate-check pre-production` -> `/create-epics layer: foundation` -> `/create-stories` -> `/dev-story`.


## Session Extract — /gate-check pre-production (2026-12-17)
- **Verdict:** `CONCERNS` (`0` blockers — risks explicitly accepted by user; `Chain-of-Verification: 5 questions checked`)
- **Stage Updated:** `Pre-Production` (`project.yaml` `project.stage` + `production/stage.txt` verified in sync; `performance:` block added to `project.yaml`: `60 FPS`, `16.67 ms`, `50` draw calls, `512 MB`)
- **Report:** `production/gate-checks/pre-production-2026-12-17.md`
- **Next Recommended Steps:** `/create-epics layer: foundation` -> `/create-stories` -> `/dev-story` (or `/vertical-slice` / `/ux-design hud`)


## 2026-12-17 — `/create-epics layer: foundation`
- **Scope:** Foundation katmanı (`#1 Card & Deck Data Engine`, `#2 Multiplayer & Lobby Sync`)
- **Review Mode:** `PR-EPIC skipped — Solo mode` (`modes.team_size: solo_assisted`)
- **Written Artifacts:**
  - `production/epics/card-deck-engine/EPIC.md` (`Ready`, `5/5` TR-ID kapsamlı: `TR-card-001`..`TR-card-005`, ADRs: `ADR-0001`, `ADR-0003`, `ADR-0004`, `ADR-0005`)
  - `production/epics/multiplayer-lobby-sync/EPIC.md` (`Ready`, `6/6` TR-ID kapsamlı: `TR-net-001`..`TR-net-006`, ADRs: `ADR-0001`, `ADR-0002`, `ADR-0004`, `ADR-0008`)
  - `production/epics/index.md` (`2` epic listelendi, `Stories: 0`, `Status: Ready`)
- **Next Recommended Step:** `/create-epics layer: core` (Pre-Production → Production kapısı için Core katmanı epic'leri) veya doğrudan ilk Foundation epic'i için `/create-stories card-deck-engine`.


## 2026-12-17 — `/create-epics layer: core`
- **Scope:** Core katmanı (`#3 Turn State Machine & Win Rules`, `#4 Character, Equipment & Restrictions`)
- **Review Mode:** `PR-EPIC skipped — Solo mode` (`modes.team_size: solo_assisted`)
- **Skipped helpers:** `.claude/scripts/` yok → `gdd-structure-check.sh`, `md-section.sh`, `adr-status.sh`, `write-guard.sh` çalışmadı; girdiler doğrudan dosyalardan okundu, yazmadan önce `Test-Path` ile üzerine yazma kontrolü yapıldı.
- **Written Artifacts:**
  - `production/epics/turn-state-machine/EPIC.md` (`Ready`, `4/4` TR-ID kapsandı: `TR-turn-001`..`TR-turn-004`, ADRs: `ADR-0001`, `ADR-0004`, `ADR-0007`)
  - `production/epics/character-equipment/EPIC.md` (`Ready`, `5/5` TR-ID kapsandı: `TR-char-001`..`TR-char-005`, ADRs: `ADR-0001`, `ADR-0004`, `ADR-0007`)
  - `production/epics/index.md` güncellendi (`4` epic: `2` Foundation + `2` Core)
- **Gate note:** Foundation + Core epic'leri artık mevcut (Pre-Production → Production kapısı için gerekli olanlar).
- **Next Recommended Step:** `/create-stories card-deck-engine` → diğer Foundation/Core epic'leri → `/story-readiness` → `/sprint-plan` → `/gate-check production`


## 2026-12-17 — `/create-stories card-deck-engine`
- **Scope:** `card-deck-engine` (`Foundation`, `standard` tier, `balanced` granularity)
- **Review Mode:** `QL-STORY-READY skipped — Solo mode`
- **Written Artifacts:** `8` story (`6 Logic, 1 Integration, 1 Visual/Feel`; `8 Ready, 0 Blocked`) under `production/epics/card-deck-engine/`:
  - `story-001-contracts-asmdef-event-bus.md` (`M`, `TR-card-002`, `TR-card-003`)
  - `story-002-modular-card-catalog-loader.md` (`L`, `TR-card-001`, `TR-card-005`)
  - `story-003-seeded-rng-deck-zone-machine.md` (`M`, `TR-card-002`)
  - `story-004-effective-bonus-enhancer-curse-origin.md` (`M`, `TR-card-004`)
  - `story-005-timing-windows-dead-level10-guards.md` (`M`, `TR-card-003`)
  - `story-006-post-combat-8s-lock-exile-cancel.md` (`L`, `TR-card-003`)
  - `story-007-hidden-hand-privacy-map-peek.md` (`M`, `TR-card-002`, `TR-card-003`)
  - `story-008-8s-window-lock-feedback.md` (`S`, `TR-card-003`)
- **Updated:** `production/epics/card-deck-engine/EPIC.md` (`## Stories` tablosu) ve `production/epics/index.md` (`8 stories`).
- **Next Recommended Step:** `/story-readiness production/epics/card-deck-engine/story-001-contracts-asmdef-event-bus.md` veya `/create-stories multiplayer-lobby-sync`.


## 2026-12-17 — `/create-stories multiplayer-lobby-sync`
- **Scope:** `multiplayer-lobby-sync` (`Foundation`, `standard` tier, `balanced` granularity)
- **Review Mode:** `QL-STORY-READY skipped — Solo mode`
- **Written Artifacts:** `7` story (`2 Logic, 5 Integration`; `7 Ready, 0 Blocked`) under `production/epics/multiplayer-lobby-sync/`:
  - `story-001-matchserver-lobby-state-clock.md` (`M`, `TR-net-001`, `TR-net-004`)
  - `story-002-privacy-gate-targeted-preview.md` (`M`, `TR-net-001`)
  - `story-003-rtt-compensated-fifo-arbiter.md` (`M`, `TR-net-003`)
  - `story-004-reconnect-vote-temp-bot-handoff.md` (`L`, `TR-net-005`)
  - `story-005-encrypted-autosave-recovery-lobby.md` (`L`, `TR-net-006`)
  - `story-006-ngo2-handshake-spam-bandwidth.md` (`L`, `TR-net-002`)
  - `story-007-relay-join-code-direct-ip-playtest.md` (`M`, `TR-net-002`)
- **Updated:** `production/epics/multiplayer-lobby-sync/EPIC.md` (`## Stories` tablosu) ve `production/epics/index.md` (`7 stories`).
- **Next Recommended Step:** `/create-stories turn-state-machine` veya `/story-readiness production/epics/multiplayer-lobby-sync/story-001-matchserver-lobby-state-clock.md`.


## 2026-12-17 — `/create-stories turn-state-machine`
- **Scope:** `turn-state-machine` (`Core`, `standard` tier, `balanced` granularity)
- **Review Mode:** `QL-STORY-READY skipped — Solo mode`
- **Written Artifacts:** `6` story (`4 Logic, 1 Integration, 1 Visual/Feel`; `6 Ready, 0 Blocked`) under `production/epics/turn-state-machine/`:
  - `story-001-turn-phase-machine-seat-order.md` (`M`, `TR-turn-001`)
  - `story-002-level-clamp-win-condition-evaluator.md` (`M`, `TR-turn-002`, `TR-turn-003`)
  - `story-003-trade-delivery-gate-charity-phase.md` (`M`, `TR-turn-001`)
  - `story-004-death-looting-respawn-exile-hooks.md` (`M`, `TR-turn-004`)
  - `story-005-turn-paused-autosave-trigger.md` (`M`, `TR-turn-001`)
  - `story-006-turn-flow-lock-victory-feedback.md` (`S`, `TR-turn-001`, `TR-turn-003`)
- **Updated:** `production/epics/turn-state-machine/EPIC.md` (`## Stories` tablosu) ve `production/epics/index.md` (`6 stories`).
- **Next Recommended Step:** `/create-stories character-equipment` veya `/story-readiness production/epics/turn-state-machine/story-001-turn-phase-machine-seat-order.md`.


## 2026-12-17 — `/create-stories character-equipment`
- **Scope:** `character-equipment` (`Core`, `standard` tier, `balanced` granularity)
- **Review Mode:** `QL-STORY-READY skipped — Solo mode`
- **Written Artifacts:** `5` story (`3 Logic, 1 Integration, 1 Visual/Feel`; `5 Ready, 0 Blocked`) under `production/epics/character-equipment/`:
  - `story-001-character-identity-race-class.md` (`M`, `TR-char-001`, `TR-char-002`)
  - `story-002-equipment-slots-big-limit-backpack.md` (`L`, `TR-char-003`)
  - `story-003-hireling-cheat-total-gear-bonus.md` (`M`, `TR-char-004`, `TR-char-001`)
  - `story-004-cursed-thingy-boomerang-death-afk.md` (`M`, `TR-char-005`)
  - `story-005-equipment-orientation-badges-hud-sync.md` (`S`, `TR-char-003`, `TR-char-004`)
- **Milestone Summary:** Foundation + Core katmanının **`4/4` epic'i** artık story'lere ayrıldı (`26` toplam story: `8 + 7 + 6 + 5`; `26 Ready, 0 Blocked`).
- **Updated:** `production/epics/character-equipment/EPIC.md` (`## Stories` tablosu) ve `production/epics/index.md` (`5 stories`).
- **Next Recommended Step:** `/story-readiness`, `/sprint-plan new` ve `/gate-check production`.


## Session Handoff — 2026-12-17 (Foundation + Core Epics & 26 Stories Complete)
- **Completed This Session (`2026-12-17`):**
  - **`/create-epics layer: core`:** `production/epics/turn-state-machine/EPIC.md` (`Ready`, `TR-turn-001..004`) and `production/epics/character-equipment/EPIC.md` (`Ready`, `TR-char-001..005`) authored & refined (real Turkish ADR titles + complete Overview rule coverage).
  - **`/create-stories` (`4/4` Foundation + Core Epics Complete — `26` Ready stories, `0` Blocked; `QL-STORY-READY skipped — Solo mode`):**
    - `card-deck-engine`: `8` stories (`6 Logic, 1 Integration, 1 Visual/Feel`)
    - `multiplayer-lobby-sync`: `7` stories (`2 Logic, 5 Integration`)
    - `turn-state-machine`: `6` stories (`4 Logic, 1 Integration, 1 Visual/Feel`)
    - `character-equipment`: `5` stories (`3 Logic, 1 Integration, 1 Visual/Feel`)
  - **`production/epics/index.md`:** Updated with all `4` epics (`8 / 7 / 6 / 5` stories).
- **Paused Cleanly At:** `/sprint-plan new` (Sprint 1 draft presented with `9` stories: `6 Must Have` `1-1..1-6`, `2 Should Have` `1-7, 2-1`, `1 Nice to Have` `2-2`; `PR-SPRINT skipped — Solo mode`; awaiting Phase 5 QA Plan Gate choice `A`/`B` and write approval for `production/sprints/sprint-001.md` and `production/sprint-status.yaml`). **No files written under `production/sprints/` or `production/sprint-status.yaml` yet.**
- **Next Queue (In Order):**
  1. Complete `/sprint-plan new` (answer QA Plan Gate `A`/`B`, approve writing `production/sprints/sprint-001.md` + `production/sprint-status.yaml`).
  2. Run `/qa-plan sprint` (if `A` chosen) and `/story-readiness` for Sprint 1 Must Have stories.
  3. Run `/gate-check production` (`Pre-Production → Production`).
  4. Start implementation with `/dev-story production/epics/card-deck-engine/story-001-contracts-asmdef-event-bus.md`.
<!-- SESSION-HANDOFF: 2026-12-17 | Phase: Pre-Production (4/4 Foundation+Core Epics & 26 Stories Ready) | Paused: /sprint-plan new Phase 5 QA Gate | Next: Complete Sprint 1 Plan -> /qa-plan sprint -> /gate-check production -> /dev-story -->


## Session Extract — Attached-Card Visual Stacking & v1.1.0 Release (2026-12-24)

- **Attached-Card Visual Stacking (Item Enhancer / Cheat! / Hireling):** Added `VisibleCard.AttachedToCardId` projection from `MatchServer` (`ItemEnhancerTracker.TryGetHost`, `CheatAttachmentService.TryGetTargetItem`, `HirelingController.TryGetCarriedItemByHireling`) through `MatchWireCodec` (protocol **8**). In `TabletopView.InspectInventory`, attached cards now render grouped beside/overlapping their host inside `.attached-card-stack` with a gold border, role header (`Eşya Geliştirici`, `Hile!`, `Hamal`), readable overlap (`-10px` left, `+14px` top), and `BringToFront()` on hover. Also added `.tile-link-badge` and tooltip/caption relationship lines.
- **Verification:** EditMode **496/496 PASS** (`0` failed, `0` skipped; `TradeWireBudgetTests`: `28,770 / 32,768` bytes), PlayMode **34/34 PASS** (`0` failed, `0` skipped), Windows x64 Mono Development build **PASS** (`ExitCode: 0`, protected scene/prefab/build settings unchanged).
- **Release `v1.1.0`:** Packaged `Munchkin-Digital-Fan-Edition-Windows.zip` (`87.24 MB`, SHA-256 `D2368EB3CCA5E541E3C44E6C92463AAC33287EF7EE2AD90DE9D35CB27D3343D7`), updated `README.md` direct download link.
- **Open Manual / Out-of-Scope Items:** Physical human mouse-keyboard full-match acceptance (`U-01`–`U-27` in `production/qa/physical-acceptance-next-session-tr.md`) remains `DENENMEDİ`; earlier out-of-scope findings `A-01–A-05`, `A-09`, and `A-13` remain open.


## Session Extract — A-13 (3872 Ork) Fix & v1.1.1 Release Build (2026-12-24)

- **A-13 (`base_3_872_orcs`) Fixed:** `ApplyCatalogBadStuff` in `MatchServer.Combat.cs` now rolls a deterministic d6 via `_badStuffRollNonce` (`1–2` = death / `QueueOrResolveEscapeDeath`, `3–6` = lose `die` levels floored at `1`). Covered by `P5EscapeSessionTests.Orcs3872BadStuffRollsDieForDeathOnLowOrLevelLossOnHigh`.
- **Release Build & Watermark:** Set `bundleVersion: 1.1.1` in `ProjectSettings.asset`, switched `NetworkLobbyBuilder.Build()` to `BuildOptions.None` (added `BuildDevelopment()` helper), and added non-blocking bottom-right `v1.1.1 · EbenCem Edition` watermark label on `NetworkLobbyBootstrap`.
- **Verification:** EditMode **497/497 PASS** (`0` failed, `0` skipped), PlayMode **34/34 PASS** (`0` failed, `0` skipped), Windows x64 Release build **PASS** (`ExitCode: 0`, `boot.config` has no `player-connection-mode`).
- **Release `v1.1.1`:** Packaged `Munchkin-Digital-Fan-Edition-Windows.zip` (`56.46 MB`, SHA-256 `60EFAD5F98C08125B8F747A8B9B809B346CEE6247952ECD34ADE1DEF5EA07B8A`).


## Session Extract — v1.1.2 Human Race Fix & GoUpLevel in Preparation (2026-12-24)

- **Human Race Restriction Fix (`base_swiss_army_polearm` / Büyük İsviçre Çakısı):** `CardBonusCalculator.RestrictionsMet` and `ConditionMet` now recognize Human (no race card, or Half-Breed with 1 race) for `allowed_races` / `forbidden_races` / conditional `"human"` rules.
- **GoUpLevel in `CharacterPreparation`:** Added `MatchCommandKind.PlayGoUpLevel` to `AllowsPreparationCommand`, allowed `TurnPhase.CharacterPreparation` in `TryPlayGoUpLevel` (clearing preparation readiness on play), and exposed `AddGoUpLevelButton` inside `TabletopView.AddPreparationCardActions`.
- **Verification:** EditMode **498/498 PASS**, PlayMode **34/34 PASS**, Windows x64 Release build **PASS** (`56.46 MB`, SHA-256 `1988E791B594FCA951B1605A1C18B835788C80AB54540FB11ABDA75BDE04017C`).


## Session Extract — v1.1.3 Two-Handed Slot Label & Icon Fix (2026-12-24)

- **`CardSlot.Hand2` UI Fix (Aziz'in Tokmağı & all 2-handed weapons):** `SlotLabelTr` now maps `CardSlot.Hand2` to `"Çift El"` (instead of `"Tek El"`) and `SlotIconName` maps `CardSlot.Hand2` to `"Icon_TwoHandedItem"` (instead of `"icon_Hand"`). Covered in `Paket2CharacterUiTests.InventoryModalStacksAttachedEnhancerCheatAndHirelingWithHost`.
- **Verification:** EditMode **498/498 PASS**, PlayMode **34/34 PASS**, Windows x64 Release build **PASS** (`56.46 MB`, SHA-256 `526D253E5E68EF6CCF6E323E7A25F8F07E0DEED44B9A0214CA47427D1D244234`).


## Session Extract — v1.1.4 Undead Free-Add Rule, Cursed Sheet Fix & Hand Centering (2026-12-24)

- **Undead Free-Add Rule:** Confirmed from `munchkin_kural_kitabı.pdf` p. 3 (*Yaşayan Ölü Canavarlar*). Updated `HasUndeadCombatMonster()` to also recognize `db_undead` enhancer; added Undead monster direct-join branch in `MatchServer.Combat.cs` (`TryPlayCombatCard`) and `"Yaşayan Ölü Ekle"` actions in `TabletopView.cs` (both combat hand fan and intervention modal). Covered by `P5EscapeSessionTests.UndeadMonsterJoinsUndeadCombatWithoutWanderingMonster`.
- **Character Sheet & Curse Strip Layout:** Positioned `.seat-curses-strip` absolutely above the seat pod (`top: -22px`) so curses never push Kimlik/Kuşanılmış/Çanta downward. Expanded `.viewer-seat .tile-title` to 2 wrapped lines (`height: 28px`, `tile-art-box: 38px`) so item names are readable without hover.
- **Hand Fan Centering:** Centered the hand fan around `54%` of screen width clamped cleanly inside `[handLeft, handRight]` so normal hands sit closer to center while 20-card hands never overlap the viewer seat sheet.
- **Verification:** EditMode **499/499 PASS**, PlayMode **34/34 PASS**, Windows x64 Release build **PASS** (`56.46 MB`, SHA-256 `28EDDC16BE05515F25BBC71CAD58A29BE3F4287BAB516E6D437BC1F3A19972B0`).
