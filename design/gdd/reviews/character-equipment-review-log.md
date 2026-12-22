# Design Review Log — Character, Equipment & Restrictions

## Review — 2026-12-15 — Verdict: NEEDS REVISION
Review mode: lean · Workflow: standard
Scope signal: L
Specialists: none (lean mode — Phase 3b skipped)
Blocking items: 6 (all 6 resolved in-session; awaiting re-review) | Recommended: 6 (all 6 applied)
Summary: Core character identity, equipment slots, Dwarf Big-item rotation to 90° InBackpack, Hireling rules, and Cheat! mechanics align cleanly with entities.yaml (0 conflicts) and 6/6 required sections are present. Six blocking spec gaps (pickup turn/phase/death guard, Cheat!/Hireling loss & conditional bonus boundaries, unlimited InHand→InBackpack Big item placement, mid-combat forced-choice pause, Half-Breed/Super Munchkin lifecycle & Level-9 Elf guard, and Hireling combat lock/stacking) plus six recommendations were identified and resolved in-session; status set to In Review awaiting formal re-review.
Prior verdict resolved: First review
Findings:
- [BLOCKING] Formulas / AC #7: `can_pickup_backpack_item` omitted `is_own_turn`, allowed phases (`StartOfTurnPrep`, `PostActionAndTradeGate`), and `not is_dead_awaiting_respawn` (resolved in-session).
- [BLOCKING] Detailed Design / States: `ItemEquipState` contradicted `CheatEquipped` theft/trade outcomes and left `CarriedByHireling` theft/curse & `conditional_bonuses` (`ignore_restrictions = true`) underspecified (resolved in-session).
- [BLOCKING] Detailed Design / Formula 3: `InHand → InBackpack` direct placement and Big-item limit conflicted with `card-deck-engine.md` (resolved in-session: unlimited `90° InBackpack` on own turn outside combat; limit 1 on `Equipped` only).
- [BLOCKING] Detailed Design / Edge Cases: Mid-combat curse causing forced Dwarf or Half-Breed/Super Munchkin selection lacked lock exception, timer pause, and player-choice rule (resolved in-session).
- [BLOCKING] Detailed Design: Half-Breed / Super Munchkin empty-table lifecycle, replacement flow, duplicate rejection, and explicit protection of Level-9 Elf help ban were missing (resolved in-session).
- [BLOCKING] Detailed Design: Hireling play/assign/drop combat lock, 2nd Hireling rejection, and `Cheat!` + Hireling mutual exclusion were missing (resolved in-session).
- [RECOMMENDED] Dependencies / Cross-References: Added `multiplayer-lobby-sync.md` (`MatchInit` gender) and `tabletop-audio-sfx.md` (resolved in-session).
- [RECOMMENDED] Detailed Design: Added `is_dead_awaiting_respawn == true` lock across equip/identity/Hireling/Cheat actions (resolved in-session).
- [RECOMMENDED] Formulas: Clarified `total_gear_bonus` is unclamped (`-10..+45` typical only) and `max_hand_slots`/`base_big_item_limit` load from external config JSON (resolved in-session).
- [RECOMMENDED] Detailed Design: Added outside-combat atomic `SwapEquippedItem` alongside full-slot rejection (resolved in-session).
- [RECOMMENDED] Detailed Design: Assigned gender-change `-5` next-combat penalty ownership to `Character` (`pending_next_combat_penalty`) (resolved in-session).
- [RECOMMENDED] Acceptance Criteria: Rewrote AC #9 with measurable client-sync assertions (`<= 150 ms`, `90°` transform, dimmed frame, lock/Cheat badges, exact HUD bonus match) (resolved in-session).
Receipt (SHA-256):
- `design/gdd/character-equipment.md`: `b536b78dadd76d3bff8efa9392f886dc22b1688292a57c9a0b1c9037ec670052`
- `design/registry/entities.yaml`: `8be5c63a2016bb69168307f0b9fa88f209c6e9766b5e831055bc73c6b59d72ce`
- `design/gdd/card-deck-engine.md`: `f531a74f9d275ab15daba50a405c18088847e0c0016ced53b2d8dba3fb6326d0`
- `design/gdd/turn-state-machine.md`: `6b5104ec124827135ce668bc2ec16a66e970cdec914f1d1343d996a9fc219997`
- `design/gdd/multiplayer-lobby-sync.md`: `4ca1e4062fc168b6faf30a07a38cbc5d40c60b9c8375a88c1180e5cac725776e`
- `design/game-brief.md`: `0694ac964ada04b73d4427dc37800d34e0580f3470cedc5fc500e808a3ee9664`
