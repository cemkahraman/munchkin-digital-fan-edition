# Story 005: Kart Oynama Yasallığı, 9 Zamanlama Penceresi, Ölü Oyuncu & Seviye 9→10 Koruması

> **Epic**: [Card & Deck Data Engine](EPIC.md)
> **Layer**: Foundation
> **Type**: Logic
> **Status**: Complete
> **Last Updated**: 2026-12-18
> **Estimate**: M
> **GDD**: design/gdd/card-deck-engine.md
> **Requirement**: TR-card-003
> **ADR Governing Implementation**: ADR-0001, ADR-0003
> **ADR Version**: 2026-12-17
> **Manifest Version**: 2026-12-17
> **Engine**: Unity 6000.6.11f1
> **Risk**: MEDIUM
> **Dependencies**: production/epics/card-deck-engine/story-001-contracts-asmdef-event-bus.md, production/epics/card-deck-engine/story-003-seeded-rng-deck-zone-machine.md

## Context

Tarafsız `MatchServer`, gelen her kart oynama isteğini `5` adımlı yasallık kapısından geçirir: canlılık (`not is_dead_awaiting_respawn`), oynanabilir bölge (`InHand` veya masada etkinleştirilebilir eşya), aktif faz/pencere ile `9` `timing_window` uyumu, hedef/kural kısıtları (Seviye 9→10 `go_up_level` engeli vs *İlahi Müdahale*) ve kilit kontrolü. Onaylanan kartlar `NormalTurnFIFO` ve `ActiveCombatFIFO` kuyruklarında geliş sırasıyla çözülür.

## ADR Decision Summary

- **ADR-0001 (`Munchkin.Foundation.Cards`):** Saf C# `CardPlayLegalityValidator` ve `CardResolutionQueue` sınıfları `.asmdef` sınırları içinde uygulanır; `IDomainEventBus` üzerinden çözümleme olayları yayınlar.
- **ADR-0003 (`9` `timing_window` `Ordinal` Eşleme):** `own_turn`, `any_combat`, `post_combat_window`, `after_escape_roll`, `anytime`, `anytime_curse_cancel`, `anytime_exile_cancel`, `immediate_on_draw` ve `immediate_on_draw_or_own_turn` değerleri açık `Ordinal` tablo ile yönetilir.

## Control Manifest Rules

- **Pure C# `.asmdef` Isolation:** `Munchkin.Foundation.Cards` içinde `"noEngineReferences": true`, sıfır `static` durum.
- **Ordinal Safety:** Tüm `timing_window` ve `special_handler_id` eşleşmeleri `StringComparer.Ordinal` ile yapılır.

- **Performans doğrulaması:** Yasallık denetimi kart oynama isteği geldiğinde çalışır. EditMode testlerinde reddedilen isteğin çözümleme kuyruğuna girmediğini ve çözümleme olayı üretmediğini doğrula.

## Engine Notes

- Saf C# (`noEngineReferences: true`), `.NET Standard 2.1` uyumlu; `EditMode` testlerinde doğrudan doğrulanır.

## Acceptance Criteria

1. **`[GDD AC #7 — Aktif Savaş FIFO & Dilek Yüzüğü İptali]`:**
   - **GIVEN** `ActiveCombatFIFO` penceresinde A canavara `+5` iksiri, B oyuncusu A'ya bir lanet ve C oyuncusu o lanete *Dilek Yüzüğü* (`anytime_curse_cancel`) oynadığında, **WHEN** `MatchServer` kuyruğu çözdüğünde, **THEN** `+5` iksiri uygulanır, hedeflenen lanet ve *Dilek Yüzüğü* etkisiz olarak `InDiscard` bölgesine gönderilir ve lanetin hiçbir yan etkisi uygulanmaz.
2. **`[GDD AC #10 — B1: anytime Lanet & immediate_on_draw Kilidi]`:**
   - **GIVEN** `NormalTurnFIFO` fazında (rakibin savaş dışı turu) canlı bir oyuncunun elinde `anytime` bir Lanet, `immediate_on_draw` etiketli bir kart ve `immediate_on_draw_or_own_turn` (*Bit Pazarı*) kartı varken, **WHEN** oyuncu `anytime` laneti oynayıp ardından elden `immediate_on_draw` kartını manuel oynamaya çalıştığında, **THEN** `anytime` lanet kabul edilip FIFO sırayla çözülür; elden manuel `immediate_on_draw` isteği reddedilir (`immediate_on_draw_or_own_turn` ise kendi turunda savaş dışında kabul edilir).
3. **`[GDD AC #12 — Ölü Oyuncu Kart Oynama Yasağı & InHand/Resolving → InCombat Geçişi]`:**
   - **GIVEN** `is_dead_awaiting_respawn == true` olan ölü Oyuncu D ve canlı aktif Oyuncu A varken, **WHEN** Oyuncu D sırasıyla `anytime`, `any_combat`, `post_combat_window`, `anytime_curse_cancel`, `anytime_exile_cancel` ve `after_escape_roll` kartı oynamayı dener, Oyuncu A ise *Belaya Bulaş* ile elden canavar ve `ActiveCombatFIFO` içinde canavar güçlendiricisi oynadığında, **THEN** Oyuncu D'nin tüm `6` kart isteği reddedilir (kartlar elinde kalır); Oyuncu A'nın canavarı ve güçlendiricisi `InCombat` bölgesine taşınır.
4. **`[GDD AC #13 — Seviye 9→10 Yasağı & İlahi Müdahale İstisnası]`:**
   - **GIVEN** 9. seviyedeki bir oyuncu, **WHEN** `go_up_level` kartı oynamaya çalıştığında, **THEN** istek reddedilir, kart `InHand` içinde kalır ve seviye `9` kalır; buna karşılık iki 9. seviye Keşiş oyundayken Kapıdan `special_handler_id = divine_intervention` açıldığında iki Keşişin de seviye artış olayı tetiklenir.

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

## Test Evidence

- `unity-game/Assets/Tests/EditMode/Cards/CardTimingAndWindowTests.cs`

## Files

- **Code:**
  - `unity-game/Assets/Scripts/Foundation/Contracts/CardResolutionEvents.cs`
  - `unity-game/Assets/Scripts/Foundation/Cards/CardPlayLegalityValidator.cs`
  - `unity-game/Assets/Scripts/Foundation/Cards/CardResolutionQueue.cs`
- **Tests:**
  - `unity-game/Assets/Tests/EditMode/Cards/CardTimingAndWindowTests.cs`

## Completion Notes

- **Completed**: 2026-12-18
- **Verification**: Zamanlama ve yasallık kuralları, çözüm sırası, iptal ve seviye istisnası doğrulandı.
- **Test Evidence**: Unity `6000.6.11f1` EditMode, bu story için 19/19, Sprint 1 toplamında 95/95 başarılı. NUnit XML ve Unity logu `%TEMP%/MunchkinPC-Sprint001-20261218-004345-778/` dizininde kaydedildi.
- **Closure**: Sprint 1 paketinin toplu kapanışı kullanıcı tarafından onaylandı.
