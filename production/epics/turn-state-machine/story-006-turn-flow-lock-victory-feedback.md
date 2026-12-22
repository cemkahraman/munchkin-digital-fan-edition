# Story 006: 5 Fazlı Tur Akışı, Takas Kilidi & Zafer Kutlaması Görsel Doğrulaması

> **Epic**: [Turn State Machine & Win Rules](EPIC.md)
> **Layer**: Core
> **Type**: Visual/Feel
> **Status**: Ready
> **Estimate**: S
> **GDD**: design/gdd/turn-state-machine.md
> **Requirement**: TR-turn-001, TR-turn-003
> **ADR Governing Implementation**: ADR-0001
> **ADR Version**: 2026-12-17
> **Manifest Version**: 2026-12-17
> **Engine**: Unity 6000.6.11f1
> **Risk**: MEDIUM
> **Dependencies**: production/epics/turn-state-machine/story-001-turn-phase-machine-seat-order.md, production/epics/turn-state-machine/story-002-level-clamp-win-condition-evaluator.md, production/epics/turn-state-machine/story-003-trade-delivery-gate-charity-phase.md

## Context

`Turn State Machine & Win Rules` sisteminin 5 fazlı tur çubuğu, aktif koltuk vurgusu (`<= 150 ms`), takas teslim kilidi uyarısı ve `SoloVictory`/`SharedVictory` zafer banner'ı `3–6` oyunculu canlı ağ maçında tüm istemci ekranlarında eşzamanlı ve net biçimde doğrulanmalıdır. *(UI Toolkit bileşenleri `#8 tabletop-presentation-vfx` altında inşa edilecek ve `Contracts` olaylarını tüketecektir; bu story `#3` epic'inin GDD AC #10 doğrulama kapısıdır.)*

## ADR Decision Summary

- **ADR-0001 (`IDomainEventBus` & Salt Okur Sunum Sınırı):** Sunum katmanı tur durumunu değiştiremez; yalnızca `Contracts` olaylarını dinler ve salt okur `ClientViewState` okur.

## Control Manifest Rules

- **Pure C# Core & Read-Only Presentation Boundary:** `Munchkin.Core.Turn` içinde görsel/UI kodu yer almaz; sunum yalnızca olay ve salt okur projeksiyon tüketir.

## Engine Notes

- `Visual/Feel` doğrulama kanıtı (ekran görüntüsü + imzalı rapor) `production/qa/evidence/turn-state-machine-flow-victory-evidence.md` altında saklanır.

## Acceptance Criteria

1. **`[GDD AC #10 — Playtest / Görsel — 5 Fazlı Tur Akışı, Kilit Uyarısı & Zafer Kutlaması]`:**
   - **GIVEN** `3–6` oyunculu canlı ağ maçında tam bir tur akışı ve Seviye `10` zafer anı oynandığında, **WHEN** aktif fazlar ilerlediğinde (`<= 150 ms` vurgu), takas teslim kilidi tetiklendiğinde veya `SoloVictory` / `SharedVictory` oluştuğunda, **THEN** tüm oyuncuların ekranında aktif koltuk vurgusu, mevcut tur fazı, takas teslim kilidi uyarısı ve zafer banner'ı eşzamanlı ve net biçimde görünür.

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

## Test Evidence

- `production/qa/evidence/turn-state-machine-flow-victory-evidence.md` (retained screenshot + lead sign-off; Solo modda kullanıcı/geliştirici doğrulama imzası)

## Files

- **Evidence:**
  - `production/qa/evidence/turn-state-machine-flow-victory-evidence.md`
