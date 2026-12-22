# Story 008: 8 sn Sayaç & Tek-Kart Kilidi Görsel/Geri Bildirim Doğrulaması

> **Epic**: [Card & Deck Data Engine](EPIC.md)
> **Layer**: Foundation
> **Type**: Visual/Feel
> **Status**: Ready
> **Estimate**: S
> **GDD**: design/gdd/card-deck-engine.md
> **Requirement**: TR-card-003
> **ADR Governing Implementation**: ADR-0001, ADR-0005
> **ADR Version**: 2026-12-17
> **Manifest Version**: 2026-12-17
> **Engine**: Unity 6000.6.11f1
> **Risk**: HIGH
> **Dependencies**: production/epics/card-deck-engine/story-006-post-combat-8s-lock-exile-cancel.md

## Context

`PostCombatWindow8s` penceresinde bir oyuncu ilk yasal kartı oynadığında, yalnızca sunucu mantığının kilidi kapatması yetmez; `3+` oyunculu canlı ağ maçında tüm istemci ekranlarının `<= 250 ms` içinde kilitli duruma geçtiği, kabul edilen aynı `instance_id` kartının merkezde vurgulandığı, reddedilen oyuncuların `InHand` sayısının değişmediği ve aksiyon logunda reddetme gerekçesinin göründüğü görsel olarak kanıtlanmalıdır. *(Not: UI Toolkit sunum bileşenleri `#8 tabletop-presentation-vfx` altında inşa edilecek ve `Contracts` olaylarını tüketecektir; bu story `#1` epic'inin GDD AC #16 doğrulama kapısıdır.)*

## ADR Decision Summary

- **ADR-0001 (`IDomainEventBus` & Salt Okur Sunum Sınırı):** Sunum katmanı yalnızca `Contracts` olaylarını dinler ve salt okur `ClientViewState` okur; kart durumunu doğrudan değiştirmez.
- **ADR-0005 (UI Toolkit-Only 2D Stack & Sıfır-Tahsisli Sayaçlar):** Tüm 2D sayaç ve kilit bildirimleri UI Toolkit (`UIDocument`, `style.scale`, önceden tahsisli sayaç dizgileri) ve `ILocalizationService` (`ui_tr.json`) üzerinden gösterilir; `uGUI` veya sabit kodlanmış kullanıcı metni yasaktır.

## Control Manifest Rules

- **UI Toolkit-Only & Zero-Alloc Timers:** Sayaç çubukları `style.scale` ile canlandırılır (`style.width` yasak), sayaç metinleri statik önceden tahsisli tablodan okunur ve tüm kullanıcı metinleri `ui_tr.json` üzerinden gelir.
- **Read-Only Presentation Boundary:** UI katmanı `Core`/`Cards` durumunu doğrudan değiştiremez.

## Engine Notes

- Unity `6000.6.11f1` UI Toolkit (`UIDocument`, `PanelSettings`, `BindingMode.ToTarget` + `BindingUpdateTrigger.OnSourceChanged`) ve `CaslonAntique-Bold` SDF + `LiberationSans` Türkçe yedek fontu kullanılır.
- `Visual/Feel` doğrulama kanıtı (ekran görüntüsü + imzalı rapor) `production/qa/evidence/card-deck-engine-8s-lock-evidence.md` altında saklanır.

## Acceptance Criteria

1. **`[GDD AC #16 — Playtest / Görsel — 8 sn Sayaç & Kilit Geri Bildirimi]`:**
   - **GIVEN** `3+` oyunculu canlı ağ maçında tüm oyuncular pas dediğinde, **WHEN** bir oyuncu `8` sn penceresinde ilk yasal kartı oynadığında, **THEN** tüm ekranlarda sayaç `<= 250 ms` içinde kilitli duruma geçer, kabul edilen aynı `instance_id` tüm istemcilerin merkezinde vurgulanır, reddedilen oyuncuların `InHand` sayısı değişmez ve aksiyon logunda reddetme gerekçesi görünür.

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

## Test Evidence

- `production/qa/evidence/card-deck-engine-8s-lock-evidence.md` (retained screenshot + lead sign-off; Solo modda kullanıcı/geliştirici doğrulama imzası)

## Files

- **Evidence:**
  - `production/qa/evidence/card-deck-engine-8s-lock-evidence.md`
