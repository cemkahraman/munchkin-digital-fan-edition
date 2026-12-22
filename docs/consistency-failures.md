# Consistency Failure Log

<!-- Auto-maintained by /consistency-check. Do not edit manually. -->
<!-- One entry per detected conflict, in chronological order. -->

| Date | GDD A | GDD B | Conflict Type | Status |
|------|-------|-------|---------------|--------|
| 2026-12-15 | `design/gdd/combat-bribery.md` | `design/gdd/turn-state-machine.md` | `win_outcome` (`SharedVictory`) rule drift | Resolved |
| 2026-12-15 | `design/gdd/combat-bribery.md` | `design/gdd/multiplayer-lobby-sync.md` | `post_combat_window_sec` reconnect timer assertion drift | Resolved |
| 2026-12-17 | `docs/architecture/adr-0005-ui-toolkit-input-system-localization.md` | `docs/architecture/adr-0003-card-catalog-json-newtonsoft-dto-loader.md` / `adr-0008` | `ICatalogFileProvider` root-path integration contract conflict | Resolved |
| 2026-12-17 | `docs/architecture/adr-0003-card-catalog-json-newtonsoft-dto-loader.md` | `docs/architecture/adr-0004` / `adr-0007` / `adr-0008` (`.NET Standard 2.1`) | `IReadOnlySet<T>` unavailable in `.NET Standard 2.1` (`apiCompatibilityLevel: 6`) | Resolved |

### 2026-12-15 — /consistency-check — 🔴 CONFLICT
**Domain**: Core / Gameplay (`Turn State Machine` & `Combat`)
**Documents involved**: `design/gdd/combat-bribery.md` / `design/registry/entities.yaml` vs `design/gdd/turn-state-machine.md`
**What happened**: After expanding `SharedVictory` in `entities.yaml`, `combat-bribery.md` (L65), and `turn-state-machine.md` `Core Rules`/`Formulas` (L45, L167) to include a legally joined Level-8 Elf helper reaching Level 10 simultaneously with the owner via mid-combat added monsters (`trigger == monster_kill`), `turn-state-machine.md` `Overview` (L17) and `Tablo 2` (`WinConditionOutcome`, L88) still stated `SharedVictory` happens exclusively via multiple Clerics + `divine_intervention`.
**Resolution**: Updated `turn-state-machine.md` `Summary`, `Overview`, `Tablo 2`, `Dependencies`, and `UI Requirements` to reflect both legal `SharedVictory` triggers (`divine_intervention` and Level-8 Elf + added-monster `monster_kill`).
**Pattern**: When updating a cross-system rule in an earlier GDD, grep the entire target file (`Summary`, `Overview`, state tables, `UI Requirements`, `Acceptance Criteria`) rather than only `Core Rules` and `Formulas`.

### 2026-12-15 — /consistency-check — 🔴 CONFLICT
**Domain**: Core / Gameplay (`Multiplayer` & `Combat`)
**Documents involved**: `design/gdd/combat-bribery.md` / `design/gdd/multiplayer-lobby-sync.md` (`Edge Cases`) vs `design/gdd/multiplayer-lobby-sync.md` (`Acceptance Criteria #6`)
**What happened**: Following the rule revision that disconnecting during `PostCombatWindow8s` (`post_combat_window_sec = 8.0` s) freezes the countdown and restarts it from zero (`8.0` s) on reconnect/bot takeover, `multiplayer-lobby-sync.md` Edge Case (L162) was updated, but `Acceptance Criteria #6` (L234) still asserted resuming from `4.2` s.
**Resolution**: Updated `multiplayer-lobby-sync.md` `Acceptance Criteria #6` (L234) so `THEN` verifies resetting the `PostCombatWindow8s` countdown from `8.0` s upon reconnect/bot takeover.
**Pattern**: Every cross-GDD rule revision must also inspect and update `Acceptance Criteria` assertions in dependent GDDs before closing.

### 2026-12-17 — /architecture-review — 🔴 CONFLICT
**Domain**: Architecture / Integration (`Contracts & Data File Providers`)
**Documents involved**: `docs/architecture/adr-0005-ui-toolkit-input-system-localization.md` (L114) vs `docs/architecture/adr-0003-card-catalog-json-newtonsoft-dto-loader.md` (L70–71) & `docs/architecture/adr-0008-ai-bot-utility-2ms-budget.md` (L72)
**What happened**: `ADR-0003` pins `ICatalogFileProvider` strictly to `StreamingAssets/Data/Cards` and rejects absolute paths or `..` traversal; `ADR-0008` explicitly forbids reusing `ICatalogFileProvider` for other folders and introduces `IAiProfileFileProvider` (`Data/AI`). However, `ADR-0005` §6 (L114) reuses `ADR-0003`'s `ICatalogFileProvider` to read `StreamingAssets/Data/Localization/ui_tr.json`.
**Resolution**: (Resolved 2026-12-17) Added dedicated `ILocalizationFileProvider` (`StreamingAssets/Data/Localization` pinned) to `Munchkin.Foundation.Contracts` in `ADR-0005` (§6, `Key Interfaces`, `Implementation Guidelines` #8) and `docs/registry/architecture.yaml` (`ILocalizationService_and_UiContracts` & `no_legacy_uxml_or_hardcoded_ui_strings`), keeping `ADR-0003` `ICatalogFileProvider` strictly pinned to `Data/Cards`.
**Pattern**: When a file-provider interface enforces a strict root-directory sandbox, every new `StreamingAssets/Data/*` subfolder must define its own scoped interface rather than reusing a sibling provider.

### 2026-12-17 — /architecture-review — 🔴 CONFLICT
**Domain**: Architecture / Engine Compatibility (`.NET Standard 2.1` API Surface)
**Documents involved**: `docs/architecture/adr-0003-card-catalog-json-newtonsoft-dto-loader.md` (L74) vs `docs/architecture/adr-0004-encrypted-turn-end-autosave-recovery.md` (L50), `docs/architecture/adr-0007-delayed-trade-gold-charity.md` (L60), `docs/architecture/adr-0008-ai-bot-utility-2ms-budget.md` (L56), and `unity-game/ProjectSettings/ProjectSettings.asset` (L683)
**What happened**: `ADR-0003` §2 (L74) specifies freezing domain models using `IReadOnlySet<T>`, which is a `.NET 5+` interface. `ProjectSettings.asset:683` sets `apiCompatibilityLevel: 6` (`.NET Standard 2.1`), and `ADR-0004`, `ADR-0007`, and `ADR-0008` explicitly prohibit `.NET 5+` APIs including `IReadOnlySet<T>`.
**Resolution**: (Resolved 2026-12-17) Replaced `IReadOnlySet<T>` in `ADR-0003` §2 (L74) with `.NET Standard 2.1`-compatible `OrdinalStringSet` (`IReadOnlyCollection<string>` + `Contains(string)` wrapping `HashSet<string>(StringComparer.Ordinal)`), added `ADR-0004` crypto types to `Foundation/Data/link.xml` note (§5), and synced `docs/architecture/architecture.md` v2.1.
**Pattern**: Cross-check all collection interfaces introduced in pure-C# `.asmdef` ADRs against the pinned `ProjectSettings.asset` `apiCompatibilityLevel` (`.NET Standard 2.1` / `C# 9.0`).
