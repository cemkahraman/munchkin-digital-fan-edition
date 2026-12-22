# Munchkin PC — Game Pillars & Design Boundaries

> **Status**: Approved
> **Author**: User + Antigravity
> **Last Updated**: 2026-12-17
> **Scope**: Cross-system design north star for `#1–#10` GDDs and Unity 6 architecture

## 1. Core Design Pillars

1. **Classic Tabletop Munchkin Fidelity (`Klasik Masaüstü Munchkin Sadakati`)**
   - Faithful 5-phase turn structure (*Quick Game* disabled), Level 10 monster-kill victory gate, modular physical card fidelity (`base_game` `168` cards + `unnatural_axe` / *Deli Balta* `108` cards = `276` audited cards), and data-driven card rules (`CardDefinition` JSON).
2. **Fair Peer-Equal Online Tabletop (`Tarafsız Eş-Seviyeli Çevrimiçi Masa`)**
   - Authoritative neutral `MatchServer` with zero Host gameplay or visibility advantage, per-player hidden-hand privacy filtering, deterministic seeded shuffles/rolls (`match_seed`), `150 ms` RTT-compensated contention fairness (`compensated_reaction_ms`), and server-clock enforcement for date-based rules.
3. **Live Social Politics & Tension (`Canlı Masa İçi Pazarlık & Gerilim`)**
   - Open table bribery, dynamic treasure splits, `8.0` sn post-combat single-card intervention countdown (`PostCombatWindow8s`), `10.0` sn escape-roll reaction window (`after_escape_roll`), and Sculta 3D die suspense without bogging down tabletop tempo.
4. **Frictionless Friend-Group Play (`Kesintisiz Arkadaş Grubu Deneyimi`)**
   - Fast Lobby setup via Unity Relay Join Code + Direct IP fallback, AI bot seat filling, explicit lobby toggles (*Deli Balta*, `allow_helper_bailout_escape`), strict-majority disconnect & AFK recovery votes, and encrypted turn-end autosave recovery on host drop.

## 2. Anti-Pillars (Ne Yapmayacağız)

1. **No Host Privilege or Client-Trustable State:** The Listen Server's local player must never inspect `InDeck`, other players' `InHand`, or gain `0 ms` reaction priority; all clocks, randomness, and card legality live exclusively on `MatchServer`.
2. **No Opaque or Hidden Combat Math:** Total player power, monster-by-monster power floors, Warrior tie breaks, active curses, and valid play windows are always legible on table HUD.
3. **No Pay-to-Win or Meta-Progression Power:** No out-of-match stat boosts, deck crafting advantages, or microtransaction power modifiers; every player starts Level `1` with `4+4` cards on equal footing.
4. **No Infinite Stalling:** Mid-combat mandatory choices include a `120` sn majority AFK safeguard (`mandatory_choice_afk_sec`), and voluntary escape is restricted to losing fights unless triggered by a card (post-theft *Lanetli Zamazingo* return etiquette is left to the friend group without a mechanical code block — `ADR-0007`).

## 3. Documented Intentional Table & PC Rules

- **Unlimited `90° InBackpack` Passive Big Items (Intentional Table Rule):** Non-Dwarves remain capped at `base_big_item_limit = 1` **active (`Equipped`)** Big item, while unlimited permanent `equipment` cards (including Big items) may be rotated `90°` face-up (`InBackpack`, `0` bonus, excluded from Charity hand limit) during own non-combat phases (`StartOfTurnPrep`, `PostActionAndTradeGate`; blocked in `Charity`). *One-shot*, `class`, and `race` cards cannot enter `InBackpack`.
- **Direct-to-Discard Race/Class Replacement & Abandonment:** Replaced or voluntarily abandoned Race/Class/*Half-Breed*/*Super Munchkin* cards never return to `InHand` or `InBackpack`; they go directly to `InDiscard`.
- **`PostCombatWindow8s` Strict Card Scope:** Only `timing_window == post_combat_window` cards (e.g. *Truva Atı*, *Beklenmedik Duvar*, *Arkadaşlık İksiri*, *Papağana Dönüştür*) can trigger during the `8.0` sn countdown; winning-side self-locking is blocked, and only `anytime_curse_cancel` (if Curse) and `anytime_exile_cancel` (*YOK OL!*) may counter inside `PostCombatLockedSingle`.
- **Lobby-Configurable Helper Bailout (`allow_helper_bailout_escape`):** Defaults to `false` (classic Munchkin — helper cannot bail out solo). When toggled `true` in Lobby, voluntary `HelperBailoutEscape` re-opens `OpenForBids` for a replacement helper (still max `1` simultaneous helper; no replacement on helper death or card removal).
- **Theft-Cleansed *Lanetli Zamazingo* (Social Table Etiquette, No Mechanical Return-Block):** While cursed, an item (plus attached `item_enhancer`) gives `0` bonus and cannot be unequipped, picked up to `InHand`, discarded, or traded. Stealing or dying cleanses the curse cleanly onto the new owner; returning a stolen cleansed item via Trade/Charity is NOT mechanically blocked in code and is left to friend-group table etiquette (`2026-12-17` ruling / `ADR-0007`).
