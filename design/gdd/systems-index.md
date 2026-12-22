# Munchkin PC — Systems Index

> **Gates Status:**
> - `TD-SYSTEM-BOUNDARY skipped — Solo/Lean mode`
> - `PR-SCOPE skipped — Solo/Lean mode`

## Overview

Munchkin PC is a 3–6 player 2.5D tabletop PC adaptation built in **Unity 6 (`6000.6.11f1`) / C#**, using a **Host-Client (Listen Server)** architecture with **Unity Relay Join Code** (plus Direct IP fallback) and **AI Bot** seat filling. Visual presentation pairs 2D card rules and live negotiation UI with a 3D tabletop camera, **Sculta** 3D assets (dice/props), and **EffekseerForUnity** VFX.

The rules follow classic Munchkin (Quick Game variant disabled), incorporating PC-specific and modular expansion rules from [game-brief.md](../game-brief.md) and [game-pillars.md](game-pillars.md): modular deck selection (`base_game`: 73 Treasure + 95 Door = 168 cards; optional `unnatural_axe` / *Deli Balta*: 44 Treasure + 64 Door = 108 cards = 276 total audited cards, extensible for future expansions), lobby gender selection, lobby-configurable Helper Bailout Escape (`allow_helper_bailout_escape`, default `false`; surviving bailout re-opens `OpenForBids` for a replacement helper), voluntary escape allowed only when losing (`not is_player_side_winning`) unless card-triggered, direct-to-discard Race/Class replacement/abandonment, open table bribery offers, *Cezbedici Dizlikler* forced-helper `0`-treasure lock + forced Lv-9 Elf `SoloVictory` allowance, `anytime_exile_cancel` (*YOK OL!* at any live timing window), *Lanetli Zamazingo* theft-cleanse (social table etiquette, no mechanical return-lock — `ADR-0007`), unlimited passive `90° InBackpack` Big items for non-Dwarves, an 8.0 second post-victory single-card intervention window (restarts from 8.0s on disconnect), `120`s mid-combat mandatory-choice AFK vote, delayed turn-order trades with mid-turn theft/curse voiding, shared-lowest-level charity discretion, Elf level-10 help entry restriction, and shared victory via multiple Clerics + Divine Intervention or a legally joined Level-8 Elf helper with mid-combat added monsters.

- **Card & Deck Data Engine:** Data-driven modular card registry (168 Base Game + 108 Deli Balta = 276 audited cards, `ExiledFromMatch` exile zone, `item_enhancer` subtype, `Munchkin_AllAssets` art keys), deck/discard shuffling, and timing-window effect resolution.
- **Multiplayer & Lobby Sync:** Host-Client authoritative game state, hidden hand privacy, lobby gender selection, modular expansion & `allow_helper_bailout_escape` toggles, Unity Relay Join Code, and reconnect handling.
- **Turn State Machine & Win Rules:** Classic 5-phase turn loop, monster-only Level 10 win condition, Elf level-10 help entry block, and Shared Victory (multi-Cleric Divine Intervention or legally joined Level-8 Elf + mid-combat added monster).
- **Character, Equipment & Restrictions:** Player gender, Race/Class (Half-Breed, Super Munchkin), equipment slots, Big item carry limits, and Hireling (`Hamal`) capacity/sacrifice rules.
- **Combat, Open Bribery & Reaction Window:** Combat power calculation, open treasure-split bidding, post-acceptance external interference, 8.0s single-card post-victory reaction timer (resets on disconnect) & 10.0s escape-roll reaction window, and escape dice/Bad Stuff.
- **Delayed Trade & Contract Risk:** Turn-order-dependent trade contracts, private hand-card previews, end-of-turn delivery lock, and event-driven contract voiding on mid-turn theft or curse.
- **Gold Selling & Charity:** 1000 Gold per level (blocked at 9→10) and end-of-turn hand limit enforcement with shared-lowest-level discard/give discretion.
- **2.5D Tabletop, 3D Dice & VFX:** 3D tabletop camera, Sculta dice/table models, EffekseerForUnity particle triggers, card drag/drop, and bidding UI.
- **AI Bot Decision Engine:** Heuristic AI evaluating combat odds, one-shot/bribe timing, delayed trades, and charity choices for empty seats.
- **Tabletop Audio & SFX:** Audio feedback for card draws/plays, dice rolls, combat resolution, curses, and UI interactions.

## Systems Enumeration

> *Note: MVP systems `#1–#5` reached `Approved` following the 2026-12-16 `/review-all-gdds` cross-review & resolution (`0` blocking issues; report: [gdd-cross-review-2026-12-16.md](gdd-cross-review-2026-12-16.md)). Detailed HUD layouts, `<= 4–6` token table caps, and presentation VFX/UX specs for `#1, #3, #4, #5` will be authored under `#8` (`2.5D Tabletop, 3D Dice & VFX`) using `/ux-design` and `/ux-review`.*

| # | Name | Category | Priority | Status | Design Doc | Depends On |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| 1 | Card & Deck Data Engine | Gameplay | MVP | Approved (UX Deferred to #8) | `design/gdd/card-deck-engine.md` | — |
| 2 | Multiplayer & Lobby Sync | Core | MVP | Approved | `design/gdd/multiplayer-lobby-sync.md` | — |
| 3 | Turn State Machine & Win Rules | Core | MVP | Approved (UX Deferred to #8) | `design/gdd/turn-state-machine.md` | 1, 2 |
| 4 | Character, Equipment & Restrictions | Gameplay | MVP | Approved (UX Deferred to #8) | `design/gdd/character-equipment.md` | 1, 2, 3 |
| 5 | Combat, Open Bribery & Reaction Window | Gameplay | MVP | Approved (UX Deferred to #8) | `design/gdd/combat-bribery.md` | 1, 2, 3, 4 |
| 6 | Delayed Trade & Contract Risk | Economy | Vertical Slice | Not Started | `design/gdd/delayed-trade.md` | 1, 2, 3, 4 |
| 7 | Gold Selling & Charity | Economy | Vertical Slice | Not Started | `design/gdd/gold-selling-charity.md` | 1, 3, 4 |
| 8 | 2.5D Tabletop, 3D Dice & VFX | UI | Vertical Slice | Not Started | `design/gdd/tabletop-presentation-vfx.md` | 1, 2, 3, 4, 5, 6 |
| 9 | AI Bot Decision Engine | Core | Alpha | Not Started | `design/gdd/ai-bot-engine.md` | 2, 3, 5, 6, 7 |
| 10 | Tabletop Audio & SFX | Audio | Alpha | Not Started | `design/gdd/tabletop-audio-sfx.md` | 1, 2, 3, 4, 5, 9 |

## Dependency Map

- **Foundation Layer (Zero Dependencies):**
  - `1. Card & Deck Data Engine`
  - `2. Multiplayer & Lobby Sync`
- **Core Layer (Depends on Foundation):**
  - `3. Turn State Machine & Win Rules` → `1, 2`
  - `4. Character, Equipment & Restrictions` → `1, 2, 3`
- **Feature Layer (Depends on Core):**
  - `5. Combat, Open Bribery & Reaction Window` → `1, 2, 3, 4`
  - `6. Delayed Trade & Contract Risk` → `1, 2, 3, 4`
  - `7. Gold Selling & Charity` → `1, 3, 4`
  - `9. AI Bot Decision Engine` → `2, 3, 5, 6, 7`
- **Presentation Layer (Wraps Gameplay):**
  - `8. 2.5D Tabletop, 3D Dice & VFX` → `1, 2, 3, 4, 5, 6`
  - `10. Tabletop Audio & SFX` → `1, 2, 3, 4, 5, 9`

*Circular Dependency Check:* None. Potential coupling between mid-turn theft/curse actions and pending `Delayed Trade` obligations is decoupled via card-ownership/discard events (`TradeContract` listens for target card loss and voids the contract automatically).

## Recommended Design Order

| Order | System | Priority | Layer | Agent(s) | Est. Effort |
| :--- | :--- | :--- | :--- | :--- | :--- |
| 1 | Card & Deck Data Engine | MVP | Foundation | systems-designer, lead-programmer | High |
| 2 | Multiplayer & Lobby Sync | MVP | Foundation | network-programmer, technical-director | High |
| 3 | Turn State Machine & Win Rules | MVP | Core | game-designer, gameplay-programmer | Medium |
| 4 | Character, Equipment & Restrictions | MVP | Core | systems-designer, gameplay-programmer | Medium |
| 5 | Combat, Open Bribery & Reaction Window | MVP | Feature | game-designer, network-programmer | High |
| 6 | Delayed Trade & Contract Risk | Vertical Slice | Feature | economy-designer, gameplay-programmer | Medium |
| 7 | Gold Selling & Charity | Vertical Slice | Feature | economy-designer, gameplay-programmer | Low |
| 8 | 2.5D Tabletop, 3D Dice & VFX | Vertical Slice | Presentation | ui-programmer, technical-artist | High |
| 9 | AI Bot Decision Engine | Alpha | Feature | ai-programmer, game-designer | High |
| 10 | Tabletop Audio & SFX | Alpha | Presentation | sound-designer, audio-director | Low |

## High-Risk Systems

- **Card & Deck Data Engine (Bottleneck):** Every gameplay and UI system reads from it. Must cleanly model all 168 Base Game + 108 Deli Balta (276 audited cards) and future expansion packs, timing windows (`own_turn`, `any_combat`, `post_combat_window`, `after_escape_roll`, `anytime`, `anytime_curse_cancel`, `anytime_exile_cancel`, `immediate_on_draw_or_own_turn`), `ExiledFromMatch`, and conditional modifiers without hardcoding per-card hacks.
- **Multiplayer & Lobby Sync (Bottleneck & Privacy):** Host-Client architecture must enforce hidden hand privacy (never replicate other players' private cards except during targeted trade previews) while keeping Unity Relay Join Code and reconnect state deterministic.
- **Combat, Open Bribery & Reaction Window (Concurrency & Timing):** Synchronizing open multi-player treasure-split bids, post-acceptance card plays, and a networked 8.0-second single-card post-victory countdown (resetting on disconnect) and 10.0-second escape-roll window without race conditions.

## Progress Tracker

- **Designed:** 5 / 10
- **MVP Progress:** 5 / 5
- **Vertical Slice Progress:** 0 / 3
- **Alpha Progress:** 0 / 2
