# Story 004: Klasik Ölüm Yağması (DeathLooting), no_corpse_looting, 4+4 Canlanma & YOK OL! Kesintileri

> **Epic**: [Turn State Machine & Win Rules](EPIC.md)
> **Layer**: Core
> **Type**: Logic
> **Status**: Complete
> **Estimate**: M
> **GDD**: design/gdd/turn-state-machine.md
> **Requirement**: TR-turn-004
> **ADR Governing Implementation**: ADR-0001
> **ADR Version**: 2026-12-17
> **Manifest Version**: 2026-12-17
> **Engine**: Unity 6000.6.11f1
> **Risk**: MEDIUM
> **Dependencies**: production/epics/turn-state-machine/story-001-turn-phase-machine-seat-order.md, production/epics/card-deck-engine/story-006-post-combat-8s-lock-exile-cancel.md

## Context

Savaşta *Kötü Şeyler (Bad Stuff)* ile ölen oyuncunun (`is_dead_awaiting_respawn = true`) Seviyesi, Irk(lar)ı (*Yarım Kan* dahil) ve Sınıf(lar)ı (*Süper Munchkin* dahil) korunur; kartları klasik `DeathLooting` havuzunda en yüksek seviyeli hayattaki oyunculardan başlanarak yağmalanır (*Hile* `InDiscard` olur, *Bekçi Murtaza* gibi `no_corpse_looting = true` ölümlerinde yağma atlanır ve tüm eşya/el kartları doğrudan `InDiscard`'a gider). Aktif oyuncu öldüyse tur `Charity` atlanarak `TurnEndAutosave` ile biter ve kendi bir sonraki `StartOfTurnPrep` başında `4` Kapı + `4` Hazine çekerek (boş destede `0` kartla kilitlenmeden) canlanır. Ayrıca *YOK OL!* (`anytime_exile_cancel`) ile *İlahi Müdahale* veya aktif savaş canavarı iptal edildiğinde faz geçişi doğru yönlendirilir.

## ADR Decision Summary

- **ADR-0001 (`Munchkin.Core.Turn` & `PlayerDiedEvent`):** `DeathLootingResolver` ve `PlayerRespawnService` saf C# olarak uygulanır; ölüm gerçekleştiğinde `IDomainEventBus` üzerinden `PlayerDiedEvent` yayınlanır (böylece `ADR-0007` alacaklı ölümü takas iptali tetiklenebilir).

## Control Manifest Rules

- **Pure C# Core Assemblies:** `"noEngineReferences": true`, `"useGUIDs": false`; Core → Feature bağımlılığı yasak.
- **Event Bus Contract:** Ölüm olayı `readonly struct PlayerDiedEvent` ile `IDomainEventBus` üzerinden yayınlanır.
- **Performans doğrulaması:** Ölüm ve sonraki tur başındaki canlanma, ilgili fazda yalnızca bir kez uygulanır. Aynı faz yeniden değerlendirildiğinde ikinci ölüm olayı, yağma veya 4+4 çekim olmadığını EditMode’da doğrula.
- **Entegrasyon kanıtı:** Hamal ve Hile içeren ölüm yağmasını Sprint 2 story `4-3` ile birlikte test et. Tur ve karakter davranışları kabul edilmiş derleme sınırları içinde bağlanır.

## Engine Notes

- Saf C# (`noEngineReferences: true`), `.NET Standard 2.1` uyumlu; `EditMode` testlerinde doğrudan doğrulanır.

## Acceptance Criteria

1. **`[GDD AC #7 — Klasik Ölüm Yağması, Tur Sonu & Sonraki Turda Yeniden Doğuş]`:**
   - **GIVEN** aktif oyuncu A savaşta *Bad Stuff* ile öldüğünde (`is_dead_awaiting_respawn = true`, seviye `6`, *Yarım Kan* + `Elf`, `Savaşçı`) ve elinde/masasında toplam `5` kart (`CheatEquipped` + `Hamal` dahil) + `1` bekleyen takas borcu varken, **WHEN** `DeathLooting` çalıştırıldığında ve sıra bir tur dönüp tekrar A'ya geldiğinde, **THEN** A'nın seviyesi (`6`), ırk(lar)ı (*Yarım Kan* dahil) ve sınıf(lar)ı (*Süper Munchkin* dahil) korunur, hayattaki oyuncular en yüksek seviyeden başlayarak `1`'er kart yağmalar (`CheatEquipped` yeni sahibe *Hile*siz geçer ve *Hile* `InDiscard` olur; *Hamal* + eşyası yağma havuzundadır; kalanlar `InDiscard` olur), `PlayerDiedEvent` yayınlanır, A'nın turu `Charity` atlanarak `TurnEndAutosave` ile biter ve A kendi bir sonraki `StartOfTurnPrep` fazı başında `4` Kapı + `4` Hazine çekerek (`is_dead_awaiting_respawn = false`) canlanır *(sınır: deste + ıskarta boşsa `0` kartla da kilitlenmeden canlanır; yalnızca yardımcı öldüyse aktif tur `PostActionAndTradeGate`'ten sürer)*.
2. **`[GDD AC #9(b, e) — Bekçi Murtaza (no_corpse_looting) & YOK OL! Faz Yönlendirmesi]`:**
   - **GIVEN** (b) aktif oyuncu *Bekçi Murtaza* (`no_corpse_looting = true`) Kötü Şeyiyle öldüğünde ve (e) `9.` seviye Keşişin açtığı *İlahi Müdahale*'ye veya aktif savaş canavarına `YOK OL!` (`anytime_exile_cancel`) oynandığında, **WHEN** olaylar çözüldüğünde, **THEN** (b) `DeathLooting` atlanıp oyuncunun tüm eşya/el kartları doğrudan `InDiscard`'a gider ve Seviye/Irk/Sınıf korunur; (e) *YOK OL!* hedeflenen *İlahi Müdahale*'yi veya canavarı `ExiledFromMatch`'e alıp etkisini iptal eder ve canavar eksilen savaş yapılmış sayılarak tur `PostActionAndTradeGate`'e geçer.

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

## Test Evidence

- `unity-game/Assets/Tests/EditMode/Core/DeathLootingAndRespawnTests.cs`

## Files

- **Code:**
  - `unity-game/Assets/Scripts/Core/Turn/DeathLootingResolver.cs`
  - `unity-game/Assets/Scripts/Core/Turn/PlayerRespawnService.cs`
- **Tests:**
  - `unity-game/Assets/Tests/EditMode/Core/DeathLootingAndRespawnTests.cs`

## Completion Notes

- Kapanış tarihi 2026-12-18.
- Story 3-4 için toplu kapanış kullanıcı tarafından onaylandı.
- Kabul ölçütleri aşağıdaki test kanıtlarıyla eşleştirildi.

- AC 1 kapsamında yüksek seviyeden başlayan tek seçimli yağma, eşzamanlı ölümlerde aktif oyuncunun önceliği, tek ölüm olayı, Charity atlama ve sonraki kendi turunda tek 4+4 canlanma doğrulandı. Boş destelerle canlanma da sınandı.
- AC 2 kapsamında Bekçi Murtaza ile yağmanın atlanması ve kimliğin korunması, yardımcı ölümü sonrası tur yönlendirmesi ve MatchServer üzerinden YOK OL! ile İlahi Müdahale/canavar iptalinin doğru faza geçmesi doğrulandı.
- 4-3 ortak entegrasyonunda Hamal ve taşıdığı eşya yağmalanabildi. Hile ıskartaya gitti ve bağlı eşya yeni sahibine Hile’siz geçti. Kanıt `DeathLootingAndRespawnTests.CharacterGear_HirelingAndCarriedItemCanBeLootedAndCheatIsDiscarded` testinde kayıtlıdır.

- Story testleri `unity-game/Assets/Tests/EditMode/Core/DeathLootingAndRespawnTests.cs` içinde 8/8 başarılı.
- Unity 6000.6.11f1 EditMode koşumu 2026-12-18 01.16.48–01.16.49 TRT tarihinde 168/168 başarılı tamamlandı. Sprint 1 regresyonu 95/95, Sprint 2 kapsamı 73/73 başarılı. Başarısız, atlanan veya belirsiz test yok. Unity çıkış kodu 0.
- NUnit kanıtı `C:/Users/user/AppData/Local/Temp/MunchkinPC-Sprint002-20261218-011635-630/EditMode.xml`, koşum logu aynı klasörde `Unity.log` dosyasıdır.
- Kapanış öncesi kaynak, paket ve proje ayarlarının koşumdan sonra değişmediği doğrulandı ve mevcut koşum kanıtı kullanıldı.
