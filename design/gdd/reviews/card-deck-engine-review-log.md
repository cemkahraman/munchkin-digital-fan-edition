# Design Review Log — Card & Deck Data Engine

## Review — 2026-12-15 — Verdict: NEEDS REVISION
Review mode: lean · Workflow: standard
Scope signal: XL
Specialists: none (lean mode — Phase 3b skipped)
Blocking items: 4 (all 4 resolved in-session; awaiting re-review) | Recommended: 5 (all 5 applied) | Nice-to-Have: 2 (deferred)
Summary: Core card schema, MatchServer neutral host-equal privacy filter, deterministic PRNG shuffle, 4-formula math (0 registry conflicts against entities.yaml), and 6/6 required sections are present. Four blocking spec gaps (InCombat state transitions in Table 1, is_dead_awaiting_respawn validation + immediate_on_draw in Table 2, 150ms post-8.0s grace tail before VictoryResolution commit, and L56 Wishing Ring contradiction + B1/B2/dead-player AC coverage) plus five recommendations (Tuning Knobs table, Overview/schema completeness, LIFO InDiscard + AC #15 measurability, stale notes cleanup) were resolved in-session; status set to In Review (UX Flag) awaiting formal re-review.
Prior verdict resolved: First review
Findings:
- [BLOCKING] Detailed Design / States: `InHand` and `Resolving` in Table 1 omitted transitions to `InCombat` for Look For Trouble / Wandering Monster / monster enhancers, and `RevealedOnTable` omitted immediate `Equipped` path (resolved in-session).
- [BLOCKING] Detailed Design / States: `MatchServer` 4-step play validation omitted `not is_dead_awaiting_respawn`, and Table 2 lacked handling for `immediate_on_draw` (`KickOpenTheDoor` auto-resolve, non-playable from hand) (resolved in-session).
- [BLOCKING] Detailed Design / Formulas: Table 2 closed `PostCombatWindow8s` at `0s` while Formula 4 allowed in-flight remote packets up to `8150ms` (`+contention_window_ms`); synchronized so `MatchServer` waits the `150ms` tail when `accepted_card_count == 0` before committing `VictoryResolution` (resolved in-session).
- [BLOCKING] Detailed Design / Acceptance Criteria: L56 contradicted L50/L80 Wishing Ring Curse exception in `PostCombatLockedSingle` and `Acceptance Criteria` lacked B1 (`anytime`), B2 (`any_combat`/`anytime` rejection + anti-self-lockout + Curse/Wishing Ring exception), and `is_dead_awaiting_respawn` coverage (resolved in-session; AC #1–#15).
- [RECOMMENDED] Tuning Knobs: Added `## Tuning Knobs` table documenting `post_combat_window_sec`, `contention_window_ms`, `initial_hand_per_deck`, `total_treasure_cards`, and `total_door_cards` safe ranges (resolved in-session).
- [RECOMMENDED] Overview: Added `anytime` and `immediate_on_draw` to timing-window summary list (resolved in-session).
- [RECOMMENDED] Detailed Design: Added `bonus_combine_mode` (`sum | max`) to Treasure/Item schema and noted `timing_window` as single `enum` (resolved in-session).
- [RECOMMENDED] Detailed Design / Acceptance Criteria: Clarified chronological LIFO stack order for `InDiscard` and tightened playtest AC (#15) with identical `instance_id` and unchanged rejected `InHand` count (resolved in-session).
- [RECOMMENDED] Detailed Design / Open Questions: Updated stale review-note banners and removed already-resolved Open Question #2 (resolved in-session).
Receipt (SHA-256):
- `design/gdd/card-deck-engine.md`: `390457706eedf0994cdf6fae880ba1b3d33f285f2b7bbd6bf0897b7f2ff82089`
- `design/registry/entities.yaml`: `e63d10668a7d860fd08a8de379190ea8720e59c48802d695001175f3e57d78c1`
- `design/gdd/multiplayer-lobby-sync.md`: `bb1c64b498d855762d07bf33e40c407c7f2cac4dbb3e1a1889249aecfd7e4b1a`
- `design/gdd/turn-state-machine.md`: `11324608fd22bcacc38add44f5ac9383d64a7ee69eade347be4ba43a120535fe`
- `design/gdd/character-equipment.md`: `12ed7b8f3c3e94e957bedbce66a67fffd164ba511c584e4cda76cb224646f1a6`
- `design/gdd/combat-bribery.md`: `5e085cb85181dce1352646b1ec1455f677c054cbc7e528fad5f3e6c4e7ee22a3`
- `design/game-brief.md`: `afb3406bfe0992076b7ca0ba0391e4425c52ec8e4dd2c7a0374f893461394060`
