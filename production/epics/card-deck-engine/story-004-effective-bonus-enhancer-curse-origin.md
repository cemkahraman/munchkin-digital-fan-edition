# Story 004: Koşullu Kart Bonusu (effective_card_bonus), item_enhancer & curse_origin Kuralları

> **Epic**: [Card & Deck Data Engine](EPIC.md)
> **Layer**: Foundation
> **Type**: Logic
> **Status**: Complete
> **Last Updated**: 2026-12-18
> **Estimate**: M
> **GDD**: design/gdd/card-deck-engine.md
> **Requirement**: TR-card-004
> **ADR Governing Implementation**: ADR-0001, ADR-0003
> **ADR Version**: 2026-12-17
> **Manifest Version**: 2026-12-17
> **Engine**: Unity 6000.6.11f1
> **Risk**: MEDIUM
> **Dependencies**: production/epics/card-deck-engine/story-001-contracts-asmdef-event-bus.md, production/epics/card-deck-engine/story-002-modular-card-catalog-loader.md, production/epics/card-deck-engine/story-003-seeded-rng-deck-zone-machine.md

## Context

Kartların savaş gücü katkısı; oyuncunun gerçek ırk/sınıf/cinsiyet kimliği, `bonus_combine_mode` (`sum` vs `max`), *Takma Sakal*, `CheatEquipped`/`CarriedByHireling` (`ignore_restrictions`), kalıcı bağlı `item_enhancer` (*Kıyametin...*) bonusları ve *Lanetli Zamazingo* (`has_cursed_thingy`) sıfırlamasına göre veri güdümlü hesaplanır. Ayrıca Deli Balta lanet kaynak korumaları (*Folyo Şapka* vs *Muskalı Takunya*) her lanetin `curse_origin` etiketine göre filtrelenir.

## ADR Decision Summary

- **ADR-0001 (`Munchkin.Foundation.Cards`):** Saf C# `CardBonusCalculator`, `ItemEnhancerTracker` ve `CurseOriginFilter` bileşenleri Unity'den bağımsız `.asmdef` içinde uygulanır.
- **ADR-0003 (`CardDefinition` & `Ordinal` Disiplini):** Kısıt ve koşul kimlikleri (`class`, `race`, `gender`, `curse_origin`) `StringComparer.Ordinal` ile eşleştirilir; kart bazlı sabit kodlama yapılmaz.

## Control Manifest Rules

- **Pure C# `.asmdef` Isolation:** `Munchkin.Foundation.Cards` içinde `"noEngineReferences": true`; tüm veriler `CardDefinition` üzerinden okunur.
- **Ordinal Safety:** Tüm string/etiket kıyaslamaları `StringComparer.Ordinal` ile yapılır (Türkçe `I/ı/İ` güvenliği).

- **Performans doğrulaması:** Bonus hesabı ve lanet filtresi ilgili kart işlemiyle tetiklenir. EditMode testlerinde Lanetli Zamazingo sonucu doğrudan sıfırladığında geliştirici bonusunun uygulanmadığını ve ilgisiz kartların durumunun değişmediğini doğrula.

## Engine Notes

- Saf C# (`noEngineReferences: true`), `.NET Standard 2.1` uyumlu; `EditMode` testlerinde doğrudan doğrulanır.

## Acceptance Criteria

1. **`[GDD AC #6 — Formül 2: Koşullu Bonus & Birleştirme Modu]`:**
   - **GIVEN** *Viking Kaskı* (`base_bonus = 1`, Elf `+2` → Elf için toplam `+3`) ve iki koşulu eşleşen özel bir eşya (`base_bonus = 1`, Elf `+2`, Cüce `+3`), **WHEN** taşıyıcı İnsan, Elf ve *Yarım Kan* (Elf+Cüce) durumlarında hesaplandığında, **THEN** Viking Kaskı İnsan için `+1`, Elf için `+3` verir; özel eşya `bonus_combine_mode = sum` iken `+6`, `max` iken `+4` verir; hiçbir koşul eşleşmediğinde sonuç tam `base_bonus` döner. `ignore_restrictions == true` iken yalnızca `restrictions` kapısı atlanır, `conditional_bonuses` yine oyuncunun gerçek kimliğine göre hesaplanır (*Takma Sakal* yalnızca Cüce silah kısıtını sağlar); `has_cursed_thingy == true` iken geliştirici dahil sonuç `0` olur (yapay üst tavan uygulanmaz).
2. **`[GDD AC #15(a) — Deli Balta: Eşya Geliştirici (item_enhancer) Yaşam Döngüsü]`:**
   - **GIVEN** oyunda `item_enhancer` (*Kıyametin...* `+2`) bağlı ve savaş bonusu veren bir kalıcı eşya varken, **WHEN** geliştirici tek başına oynanmaya veya başka eşyaya taşınmaya çalışıldığında, bağlı eşya satılınca/yok olunca vs çalınır/takas edilir/Ölüm Yağması ile el değiştirirse, **THEN** tek başına oynama veya başka eşyaya taşıma reddedilir; bağlı eşya satılınca/yok olunca/ıskartaya çıkınca geliştirici `InDiscard`'a giderken **çalınır, takas edilir veya yağmalanırsa eşyayla birlikte yeni sahibine taşınır** (*Lanetli Zamazingo* altında geliştirici de `0` verir).
3. **`[GDD AC #15(c) — Deli Balta: Lanet Kaynağı (curse_origin) Korumaları]`:**
   - **GIVEN** `curse_origin = player_played` vs `kick_open_door` vs `card_effect` lanetleri ve *Folyo Şapka* ile *Muskalı Takunya* eşyaları varken, **WHEN** lanet korumaları değerlendirildiğinde, **THEN** *Folyo Şapka* yalnızca `player_played` lanetini, *Muskalı Takunya* yalnızca `kick_open_door` lanetini otomatik engeller.

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

## Test Evidence

- `unity-game/Assets/Tests/EditMode/Cards/EffectiveCardBonusTests.cs`

## Files

- **Code:**
  - `unity-game/Assets/Scripts/Foundation/Cards/CardBonusCalculator.cs`
  - `unity-game/Assets/Scripts/Foundation/Cards/ItemEnhancerTracker.cs`
  - `unity-game/Assets/Scripts/Foundation/Cards/CurseOriginFilter.cs`
- **Tests:**
  - `unity-game/Assets/Tests/EditMode/Cards/EffectiveCardBonusTests.cs`

## Completion Notes

- **Completed**: 2026-12-18
- **Verification**: Koşullu bonus, bağlı eşya geliştiricisinin yaşam döngüsü ve lanet kaynağı filtreleri doğrulandı.
- **Test Evidence**: Unity `6000.6.11f1` EditMode, bu story için 14/14, Sprint 1 toplamında 95/95 başarılı. NUnit XML ve Unity logu `%TEMP%/MunchkinPC-Sprint001-20261218-004345-778/` dizininde kaydedildi.
- **Closure**: Sprint 1 paketinin toplu kapanışı kullanıcı tarafından onaylandı.
