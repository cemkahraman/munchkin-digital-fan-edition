# Story 005: Dik Equipped vs 90° Yatay InBackpack, Hamal/Hile Rozetleri & HUD Bonus Senkronu

> **Epic**: [Character, Equipment & Restrictions](EPIC.md)
> **Layer**: Core
> **Type**: Visual/Feel
> **Status**: Ready
> **Estimate**: S
> **GDD**: design/gdd/character-equipment.md
> **Requirement**: TR-char-003, TR-char-004
> **ADR Governing Implementation**: ADR-0001
> **ADR Version**: 2026-12-17
> **Manifest Version**: 2026-12-17
> **Engine**: Unity 6000.6.11f1
> **Risk**: MEDIUM
> **Dependencies**: production/epics/character-equipment/story-002-equipment-slots-big-limit-backpack.md, production/epics/character-equipment/story-003-hireling-cheat-total-gear-bonus.md

## Context

Oyuncular masada hangi eşyanın aktif (`Equipped`) ve hangisinin pasif (`90° InBackpack`) olduğunu, Hamal kilit ikonunu, *Hile* rozetini ve `total_gear_bonus` değerini `<= 150 ms` içinde net biçimde görebilmelidir. *(UI/3D sunum bileşenleri `#8 tabletop-presentation-vfx` altında inşa edilecek ve `Contracts` olaylarını tüketecektir; bu story `#4` epic'inin GDD AC #10 doğrulama kapısıdır.)*

## ADR Decision Summary

- **ADR-0001 (`IDomainEventBus` & Salt Okur Sunum Sınırı):** Sunum katmanı karakter veya ekipman durumunu doğrudan değiştiremez; yalnızca `Contracts` olaylarını dinler ve salt okur `ClientViewState` okur.

## Control Manifest Rules

- **Pure C# Core & Read-Only Presentation Boundary:** `Munchkin.Core.Character` içinde görsel/UI kodu yer almaz; sunum yalnızca olay ve salt okur projeksiyon tüketir.

## Engine Notes

- `Visual/Feel` doğrulama kanıtı (ekran görüntüsü + imzalı rapor) `production/qa/evidence/character-equipment-visual-sync-evidence.md` altında saklanır.

## Acceptance Criteria

1. **`[GDD AC #10 — Doğrulama / Görsel — Dik Equipped vs 90° Yatay InBackpack, Hamal Kilidi & Sunucu Senkronu]`:**
   - **GIVEN** `3–6` oyunculu maçta ekipman kuşanma, Cüce kaybıyla Büyük eşyaların `90°` yatay dönmesi ve Hamal'a eşya bağlanması tetiklendiğinde, **WHEN** `MatchServer` durum deltası istemciye ulaştığında, **THEN** `<= 150 ms` içinde (a) `InBackpack` kartlarının yerel Z dönüş açısı `90°` ve çerçeve durumu soluk (`dimmed`) hâle geçer (`Equipped` dik ve net), (b) aktif Hamal üzerinde kilit ikonu ve *Hile* bağlı kartta *Hile* rozeti görünür olur ve (c) oyuncu HUD bonus metni sunucudaki `total_gear_bonus` tamsayı değeriyle birebir eşleşir.

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

## Test Evidence

- `production/qa/evidence/character-equipment-visual-sync-evidence.md` (retained screenshot + lead sign-off; Solo modda kullanıcı/geliştirici doğrulama imzası)

## Files

- **Evidence:**
  - `production/qa/evidence/character-equipment-visual-sync-evidence.md`
