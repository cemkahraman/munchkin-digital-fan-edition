# Design Review Log — Combat, Open Bribery & Reaction Window

## Review — 2026-12-15 — Verdict: NEEDS REVISION
Review mode: lean · Workflow: standard
Scope signal: XL
Specialists: none (lean mode — Phase 3b skipped)
Blocking items: 6 (all 6 resolved in-session; awaiting re-review) | Recommended: 5 (all 5 applied) | Nice-to-Have: 2 (both applied)
Summary: Core combat power rules, locked open bribery with tie-revision, 150ms RTT-compensated 8.0s single-card window, HelperBailoutEscape, Level-8 Elf + added-monster SharedVictory, and 5+ escape dice align cleanly with entities.yaml (0 cross-doc constant conflicts) and 6/6 required sections are present. Six blocking spec gaps (increasing treasure split in Formula 4, monster_combat_power floor & secondary-effect targeting in Formula 2/3, PostCombatWindow8s card set & Curse/Wishing Ring exception synced with card-deck-engine.md, CombatCleanup MatchWon > DeathLooting priority & Pollymorph treasure bucket, 10.0s FIFO after_escape_roll / Hamal / multi-monster order, and stale-bid revalidation / TiedRevisionOpen / RenegotiationOpen) plus five recommendations and two nice-to-have cleanups were resolved in-session; status set to In Review (UX Flag) awaiting formal re-review.
Prior verdict resolved: First review
Findings:
- [BLOCKING] Formulas: `resolved_treasure_split` omitted `total_monster_treasures >= base_agreed_total` for enhancer-added treasures and `base_helper_share > 0` guard on 1-treasure prompt (resolved in-session in `combat-bribery.md` and `entities.yaml`).
- [BLOCKING] Formulas: `monster_combat_power` lacked outer `max(min_monster_combat_power, ...)` guard against `shared_monster_side_modifiers`, Formula 3 listed `1–120` instead of `1–140`, and secondary-effect debuff targeting on `1`-power monsters was unspecified (resolved in-session).
- [BLOCKING] Detailed Design / Cross-System: `PostCombatWindow8s` legal card set (`post_combat_window` + `any_combat`) and `PostCombatLockedSingle` `anytime_curse_cancel` (Wishing Ring) Curse exception conflicted with `card-deck-engine.md` Table 2 (resolved and synchronized in-session).
- [BLOCKING] Detailed Design / States: `CombatCleanup` listed `DeathLooting` before `MatchWon`, and non-kill treasure-dropping removals (*Pollymorph Potion* / *Charm*) were routed to rewardless `CombatCleanup` without partial-removal handling (resolved in-session: `MatchWon > DeathLooting > PostActionAndTradeGate`, 3 monster outcome buckets).
- [BLOCKING] Detailed Design / States: `after_escape_roll` (`10.0s`) FIFO multi-card reset, `is_auto_escape` immunity to *Bir Tutam Tutkal*, player-chosen multi-monster escape order, and mid-escape death stopping remaining rolls were underspecified (resolved in-session across `combat-bribery.md`, `card-deck-engine.md`, and `entities.yaml`).
- [BLOCKING] Detailed Design / States: `BriberyOfferState` lacked stale Elf/over-cap bid revalidation, `TiedRevisionOpen` 1-revision limit + `ClosedNoHelper`, and non-blocking `RenegotiationOpen` sub-flow (resolved in-session).
- [RECOMMENDED] Detailed Design: Added `is_dead_awaiting_respawn == true` card-play ban and exclusion from pass consensus across `ActiveCombatFIFO`, `PostCombatWindow8s`, and `EscapeRollWindow` (resolved in-session).
- [RECOMMENDED] Detailed Design: Added `after_escape_roll` (`10.0s`) disconnect reset and `150ms` `contention_window_ms` buffer abort before `CombatPaused` (resolved in-session).
- [RECOMMENDED] Acceptance Criteria: Cleaned up AC #1 GIVEN numbers and rewrote AC #10 with measurable `<= 150ms` timer drift and owner-only 1-treasure prompt assertions (resolved in-session).
- [RECOMMENDED] Formulas: Restricted 1-treasure owner modal to `base_helper_share > 0` (resolved in-session).
- [RECOMMENDED] Detailed Design: Documented atomic `MatchServer` cost deduction and `removed_with_treasure_monsters` routing for `CombatAbilityHook` (resolved in-session).
- [NICE-TO-HAVE] Detailed Design / Cross-References: Applied `pending_next_combat_penalty` reset across all `CombatCleanup` exits and cleared `[Provisional]` tags on `combat-bribery.md` in upstream GDDs (resolved in-session).
Receipt (SHA-256):
- `design/gdd/combat-bribery.md`: `238458b9f36bc250c870f521d7f701e012cb6cc56c81ad021474600cc8540496`
- `design/registry/entities.yaml`: `93c1ece7ae5a383fed83de0d5458215ef4b41a6387ce304b6faf37ddd8d8e88d`
- `design/gdd/card-deck-engine.md`: `adb794115adbec5b885f61f15c919881df317f99fe4c8206190f0ad400bf1879`
- `design/gdd/multiplayer-lobby-sync.md`: `23b55e3f770a75f3c9bfaf2e637ccf90f5adf92a0c79d9ddb654497eeebdbf5f`
- `design/gdd/turn-state-machine.md`: `64577c1ff08d9370f95ed6a9d1eb14277a115f5dd4f786ea2c210add9ba0e56f`
- `design/gdd/character-equipment.md`: `02275b4708db6f49ea036684b149ab94992fcb0e076ea677b73768b00855170a`
- `design/game-brief.md`: `afb3406bfe0992076b7ca0ba0391e4425c52ec8e4dd2c7a0374f893461394060`
