# Story 004: item_enhancer Transferi, Lanetli Zamazingo Kilidi/Temizliği, Bumerançer & Ölüm Yağması / 120s AFK Entegrasyonu

> **Epic**: [Character, Equipment & Restrictions](EPIC.md)
> **Layer**: Core
> **Type**: Integration
> **Status**: Complete
> **Estimate**: M
> **GDD**: design/gdd/character-equipment.md
> **Requirement**: TR-char-005
> **ADR Governing Implementation**: ADR-0001, ADR-0004, ADR-0007
> **ADR Version**: 2026-12-17
> **Manifest Version**: 2026-12-17
> **Engine**: Unity 6000.6.11f1
> **Risk**: MEDIUM
> **Dependencies**: production/epics/character-equipment/story-003-hireling-cheat-total-gear-bonus.md, production/epics/turn-state-machine/story-004-death-looting-respawn-exile-hooks.md

## Context

`Munchkin.Core.Character` içindeki özel eşya durumları (`item_enhancer` *Kıyametin...*, *Lanetli Zamazingo*, *Bumerançer* kayıp-sebebine göre dönüşü), `DeathLooting` sırasında kimlik korunumu + eşya/Hamal yağması, `120` sn zorunlu seçim AFK oylaması tetikleyicisi ve `ADR-0004` / `ADR-0007` anlık görüntü alanları (`pending_next_combat_penalty`, `pending_boomerang_returns[]`, `has_cursed_thingy`) birbirleriyle tutarlı çalışmalıdır.

## ADR Decision Summary

- **ADR-0001 (`IDomainEventBus` & Döngüsüz Katmanlama):** *Lanetli Zamazingo* bağlandığında/temizlendiğinde `CardCurseStateChangedEvent` yayınlanır (`Feature.Trade` buna abone olup sözleşmeyi düşürür). **`ITradeObligationQuery` veya `Munchkin.Feature.Trade` kesinlikle `CharacterEquipmentService` kurucusuna enjekte edilmez.**
- **ADR-0004 (`MatchSnapshot` Uyumu):** `pending_next_combat_penalty`, `pending_boomerang_returns[]`, Hamal/Hile/`item_enhancer` ve *Lanetli Zamazingo* alanları tur sonu snapshot'ında eksiksiz korunur.
- **ADR-0007 (Mekanik `cleansed_from_owner_id` Yasağı):** *Lanetli Zamazingo* çalınma veya ölümle temizlendiğinde eşya yeni sahibine tertemiz geçer; eski sahibine geri takas veya bağışını engelleyen mekanik bir `cleansed_from_owner_id` kilidi **asla** uygulanmaz (kullanıcı kararı `2026-12-17`).

## Control Manifest Rules

- **Identity & *Lanetli Zamazingo* Rules:** *Lanetli Zamazingo* bağlı eşyayı `0` bonusa kilitler; çıkarma/ele alma/backpack/ıskarta/takas engellenir, çalınma/ölümde temizlenir.
- **Forbidden Approaches:** **Asla** `ITradeObligationQuery`'yi `CharacterEquipmentService` kurucusuna enjekte etmeyin; **asla** *Lanetli Zamazingo* çalınma temizliğinden sonra mekanik `cleansed_from_owner_id` geri-takas/bağış engeli uygulamayın.

## Engine Notes

- Saf C# (`noEngineReferences: true`), `.NET Standard 2.1` uyumlu; `EditMode` entegrasyon testlerinde doğrulanır.

## Acceptance Criteria

1. **`[GDD AC #8(b) — Çapraz Sistem: Ölüm Yağması (DeathLooting)]`:**
   - **GIVEN** *Süper Munchkin* + `Savaşçı` + `Keşiş`, `Equipped` eşyalar, `CheatEquipped` silah ve `ActiveCarryingLocked` Hamal sahibi oyuncu savaşta *Bad Stuff* ile öldüğünde, **WHEN** olaylar çözüldüğünde, **THEN** oyuncunun Seviyesi, Irkı ve Sınıf kartları (*Süper Munchkin* dahil) korunur, `CheatEquipped` silah yağmalanırsa yeni sahibe *Hile*siz geçer ve *Hile* `InDiscard` olur, tüm ekipman + Hamal `DeathLooting` havuzuna açılır ve `is_dead_awaiting_respawn = true` iken ekipman/kimlik değişiklikleri kilitlenir.
2. **`[GDD AC #9(c, d — Lanetli Zamazingo, e — 120 s AFK)]`:**
   - **GIVEN** (c) `Bumerançer` (`hand_0`) taşıyan Hırsız ve üzerinde *Kıyametin...* (`item_enhancer +2`) + *Lanetli Zamazingo* (`has_cursed_thingy = true`) bulunan `+4` kılıç, **WHEN** (c) *Bumerançer* çalındığında (`stolen`) vs takas edildiğinde (`traded`), (d) *Lanetli Zamazingo* bağlı eşya el/backpack/takas/ıskartaya alınmaya çalışıldığında vs Hırsız tarafından çalındığında ve (e) savaş ortası zorunlu seçimde insan oyuncu `120` sn (`mandatory_choice_afk_sec`) tepki vermediğinde, **THEN** (c) çalınan *Bumerançer* sonraki `StartOfTurnPrep`'te eski sahibine dönerken takasta yeni sahibine sadık kalır; (d) *Lanetli Zamazingo* bağlıyken eşya + `item_enhancer` toplamı `0` verir ve çıkarma/ele alma/backpack/ıskarta/takas reddedilir, fakat çalındığında veya oyuncu öldüğünde otomatik temizlenip *Kıyametin...* ile birlikte yeni sahibe geçer (eski sahibine geri takas/bağışı mekanik kodla yasaklanmaz — `ADR-0007`); (e) `120` sn sonunda diğer oyuncular için salt çoğunluk AFK bot oylaması açılır.

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

## Test Evidence

- `unity-game/Assets/Tests/EditMode/Core/CursedThingyBoomerangAndDeathTests.cs`

## Files

- **Code:**
  - `unity-game/Assets/Scripts/Core/Character/CursedThingyService.cs`
  - `unity-game/Assets/Scripts/Core/Character/BoomerangReturnTracker.cs`
  - `unity-game/Assets/Scripts/Core/Character/CharacterDeathLootingAdapter.cs`
- **Tests:**
  - `unity-game/Assets/Tests/EditMode/Core/CursedThingyBoomerangAndDeathTests.cs`

## Uygulama kaydı — 2026-12-18

Onaylı Sprint 4 paketinde kod ve otomatik testler uygulandı. Birleşik Unity EditMode sonucu 258/258 başarılı, 0 başarısız ve 0 atlanan, çıkış kodu 0. Önceki taban 212/212, ek senaryolar 46/46. Ayrıntılar ve geçici NUnit/Unity.log yolları [Sprint 4 QA kaydında](../../qa/qa-plan-sprint-004-2026-12-18.md) bulunur.

Özel eşya kapasite çakışması kullanıcı kararıyla çözüldü. Lanetli Büyük eşyalar takılı kalıp limiti doldurur, diğer aktif Büyük eşyalar pasif çantaya alınır. İlgili kimlik değişimi ve savaş saati regresyonları eklendi.

## Completion Notes

- Kapanış tarihi 2026-12-18. Kullanıcının devam onayı kapsamında uygulama ve test kayıtları birlikte doğrulandı.
- Özel eşya testleri 26/26, savaş ve zorunlu seçim entegrasyonu 3/3 başarılı. Ölüm yağması, kimlik korunumu, Hamal ve Hile davranışları mevcut regresyon testleriyle birlikte geçti.
- Lanetli eşyanın gönüllü hareket kilidi, geliştirici dahil sıfır bonusu, ölüm/hırsızlık temizliği, Bumerançer kayıp nedenleri ve snapshot restorasyonu doğrulandı. Eski sahibine geri takas veya bağış engeli eklenmedi.
- Kalp atışı gönderen oyuncular arasında 120 saniyelik zorunlu seçim AFK oylaması yalnızca seçim aktörü için açıldı. Cüce kaybında birden fazla lanetli Büyük eşyanın korunması ve savaş saatinin devamı doğrulandı.
- Birleşik kanıt 258/258 başarılı. Kaynaklar, Packages ve ProjectSettings altında koşumdan sonra değiştirilmiş dosya bulunmadı. Önceki 211 test tam adıyla korundu. Önceki tek savaş seçimi testi üç parametreli senaryoya genişletildi ve temel davranışı korundu.
- Core.Character assembly sınırı incelendi. Unity, Newtonsoft veya Feature bağımlılığı bulunmadı.
- Story otomatik kabul kapsamıyla Complete. Sprint 4 resmî QA sonucu NOT ASSESSED. Canlı ağ, sahne, HUD ve build doğrulaması ilgili açık story'lerde izleniyor.
