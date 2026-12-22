# Story 003: Hamal (Hireling), Hile (Cheat!) Yaşam Döngüsü & total_gear_bonus Hesabı

> **Epic**: [Character, Equipment & Restrictions](EPIC.md)
> **Layer**: Core
> **Type**: Logic
> **Status**: Complete
> **Estimate**: M
> **GDD**: design/gdd/character-equipment.md
> **Requirement**: TR-char-004, TR-char-001
> **ADR Governing Implementation**: ADR-0001
> **ADR Version**: 2026-12-17
> **Manifest Version**: 2026-12-17
> **Engine**: Unity 6000.6.11f1
> **Risk**: MEDIUM
> **Dependencies**: production/epics/character-equipment/story-002-equipment-slots-big-limit-backpack.md, production/epics/card-deck-engine/story-004-effective-bonus-enhancer-curse-origin.md

## Context

Hamal (`HirelingState`: `None` / `ActiveEmpty` / `ActiveCarryingLocked`) oyuncuya `+1` taban bonus ve kısıtsız `1` eşya taşıma kapasitesi verirken, *Hile (`Cheat!`)* tek bir eşyanın yuva, *Büyük* ve kısıt engellerini kaldırır (`CheatEquipped`). Her iki mekanizma da `ignore_restrictions = true` sağlar ancak `conditional_bonuses` yine oyuncunun gerçek kimliğine göre hesaplanır; Hamal + Hile birleştirilemez. `TotalGearBonusCalculator` ise `Equipped ∪ CarriedByHireling ∪ CheatEquipped` üzerinden yapay tavan olmadan `total_gear_bonus` hesaplar ve cinsiyet lanetinin `-5` cezasını (`pending_next_combat_penalty`) savaş içi/dışı doğru zamanlamayla uygular.

## ADR Decision Summary

- **ADR-0001 (`Munchkin.Core.Character` Saf C#):** `HirelingController`, `CheatAttachmentService` ve `TotalGearBonusCalculator` saf C# olarak `Munchkin.Core.Character` içinde uygulanır.

## Control Manifest Rules

- **Pure C# Core Assemblies:** `"noEngineReferences": true`, `"useGUIDs": false`; Core → Feature bağımlılığı yasak.
- **Performans doğrulaması:** Bonus hesabında yalnızca aktif ekipman ve buna bağlı etkiler katkı verir. Pasif eşyanın eklenmesi veya kaldırılmasının toplamı değiştirmediğini EditMode’da doğrula.

## Engine Notes

- Saf C# (`noEngineReferences: true`), `.NET Standard 2.1` uyumlu; `EditMode` testlerinde doğrudan doğrulanır.

## Acceptance Criteria

1. **`[GDD AC #4 — Hamal (Hireling): Kurban, Bırakma, Çalınma, Lanet & Savaş/Çift Hamal Kilidi]`:**
   - **GIVEN** `ActiveCarryingLocked` durumundaki Hamal (`+1` taban + kısıtsız `+3` Büyük zırh; ayrıca İnsan oyuncuda *Viking Kaskı* `+1` taban / `+2` Elf eki ile yalnızca `+1` taban doğrulaması), **WHEN** (a) *Hamalı Öldür* / kaçış kurbanı tetiklendiğinde, (b) oyuncu kendi turunda savaş dışında Hamal'ın zırhını bırakmayı seçtiğinde, (c) Hamal'ın taşıdığı zırh tek başına çalındığında, (d) yalnızca eşyayı yok eden bir lanet isabet ettiğinde ve (e) savaş sırasında Hamal oynama/eşya bağlama/gönüllü bırakma veya aktif Hamal varken `2.` Hamal oynama istendiğinde, **THEN** (a) **hem Hamal hem zırh birlikte `InDiscard`** olur (`HirelingState → None`); (b) **Hamal `InDiscard`**, zırh **`90° InBackpack`** olur; (c) **zırh hırsıza (`InHand`), Hamal `InDiscard`** olur (`None`); (d) **zırh `InDiscard`, Hamal `ActiveEmpty` olarak hayatta kalır**; (e) savaş içi Hamal aksiyonları ve `2.` Hamal reddedilir.
2. **`[GDD AC #5 — Hile (Cheat!): Kısıt Kaldırma, Koşullu Bonus Sınırı, Hamal Yasağı & Kayıp Akışları]`:**
   - **GIVEN** elinde `hand_2` silahı olan İnsan Savaşçı oyuncu, yalnızca Elf'e izinli ve Elf'e `+3` koşullu bonus veren (`base_bonus = +2`) *Büyük* bir eşyaya *Hile (`Cheat!`)* takarak `CheatEquipped` yaptığında, **WHEN** (a) `total_gear_bonus` ile yuva denetimi çalıştırıldığında, (b) `CheatEquipped` eşyayı Hamal'a vermeye veya Hamal eşyasına *Hile* takmaya çalıştığında ve (c) bu eşya hırsızlık/takasla el değiştirdiğinde vs lanetle yok edildiğinde, **THEN** (a) yuva ve *Büyük* limitine takılmaz ancak İnsan kimliği için yalnızca `base_bonus = +2` alır (koşullu Elf `+3` tetiklenmez); (b) *Hile* + Hamal birleştirmesi reddedilir; (c) hırsızlık/takasta eşya yeni sahibe *Hile*siz geçerken *Hile* `InDiscard` olur, lanetle yok olmada ikisi birden `InDiscard` olur.
3. **`[GDD AC #6 — Formül 1: total_gear_bonus Hesabı, Unclamped Toplam & 90° InBackpack Hariçliği]`:**
   - **GIVEN** Elf oyuncuda *Viking Kaskı* (`+3`), `+4` `Equipped` kılıç, `90° InBackpack`'te `+5` Büyük balta ve `+3` zırh taşıyan aktif bir Hamal (`+1` taban + `+3` eşya) varken, **WHEN** (a) `total_gear_bonus` hesaplandığında ve (b) savaş dışında vs savaş ortasında cinsiyet değiştiren bir lanetle `required_gender` şartı bozulan `+4` kılıç `90° InBackpack`'e dönüp `gender_curse_combat_penalty = -5` (`pending_next_combat_penalty = -5`) kaydedildiğinde, **THEN** (a) `InBackpack` balta `0` sayılır ve `total_gear_bonus = 3 + 4 + 3 + 1 = +11` çıkar; (b) lanet sonrası kılıç pasifleşir, `total_gear_bonus = +7` olarak güncellenir ve `pending_next_combat_penalty = -5` savaş ortasındaysa **hemen mevcut savaşta etki edip `CombatCleanup`'ta `0`'a sıfırlanır**, savaş dışındaysa sonraki savaşın `CombatCleanup`'ına kadar saklanır. *(Sınır: `0` eşya + Hamal yokken `total_gear_bonus = 0`; yüksek bonuslarda yapay `+45` tavanı uygulanmaz.)*

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

## Test Evidence

- `unity-game/Assets/Tests/EditMode/Core/HirelingCheatAndGearBonusTests.cs`

## Files

- **Code:**
  - `unity-game/Assets/Scripts/Core/Character/HirelingController.cs`
  - `unity-game/Assets/Scripts/Core/Character/CheatAttachmentService.cs`
  - `unity-game/Assets/Scripts/Core/Character/TotalGearBonusCalculator.cs`
- **Tests:**
  - `unity-game/Assets/Tests/EditMode/Core/HirelingCheatAndGearBonusTests.cs`

## Completion Notes

- Kapanış tarihi 2026-12-18.
- Story 4-3 için toplu kapanış kullanıcı tarafından onaylandı.
- Kabul ölçütleri aşağıdaki test kanıtlarıyla eşleştirildi.

- AC 1 kapsamında tek Hamal, savaş/aksiyon kilitleri, kaçış kurbanında atomik ıskarta ve bırakma/hırsızlık/lanet/ölüm için Hamal-eşya sonuçları doğrulandı.
- AC 2 kapsamında Hile’nin yuva/Büyük/kısıt muafiyeti, koşullu bonusun gerçek kimliğe bağlı kalması, Hamal ile karşılıklı birleşme yasağı ve eşya kaybında Hile’nin ıskartaya gitmesi doğrulandı.
- AC 3 kapsamında yalnızca aktif ekipman ve bağlı etkilerin toplamı, pasif eşyanın toplamı değiştirmemesi, yapay bonus tavanının bulunmaması ve cinsiyet lanetinin mevcut/sonraki savaşta -5 cezası ile CombatCleanup temizliği doğrulandı.
- 3-4 ortak ölüm yağması senaryosu `DeathLootingAndRespawnTests.CharacterGear_HirelingAndCarriedItemCanBeLootedAndCheatIsDiscarded` ile doğrulandı.

- Story testleri `unity-game/Assets/Tests/EditMode/Core/HirelingCheatAndGearBonusTests.cs` içinde 18/18 başarılı.
- Unity 6000.6.11f1 EditMode koşumu 2026-12-18 01.16.48–01.16.49 TRT tarihinde 168/168 başarılı tamamlandı. Sprint 1 regresyonu 95/95, Sprint 2 kapsamı 73/73 başarılı. Başarısız, atlanan veya belirsiz test yok. Unity çıkış kodu 0.
- NUnit kanıtı `C:/Users/user/AppData/Local/Temp/MunchkinPC-Sprint002-20261218-011635-630/EditMode.xml`, koşum logu aynı klasörde `Unity.log` dosyasıdır.
- Kapanış öncesi kaynak, paket ve proje ayarlarının koşumdan sonra değişmediği doğrulandı ve mevcut koşum kanıtı kullanıldı.
