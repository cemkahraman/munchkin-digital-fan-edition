# Story 002: Ekipman Yuvaları, Atomik SwapEquippedItem, Üst-Yuvalar & Sınırsız 90° InBackpack

> **Epic**: [Character, Equipment & Restrictions](EPIC.md)
> **Layer**: Core
> **Type**: Logic
> **Status**: Complete
> **Estimate**: L
> **GDD**: design/gdd/character-equipment.md
> **Requirement**: TR-char-003
> **ADR Governing Implementation**: ADR-0001
> **ADR Version**: 2026-12-17
> **Manifest Version**: 2026-12-17
> **Engine**: Unity 6000.6.11f1
> **Risk**: MEDIUM
> **Dependencies**: production/epics/character-equipment/story-001-character-identity-race-class.md, production/epics/card-deck-engine/story-003-seeded-rng-deck-zone-machine.md

## Context

`CharacterEquipmentService`, karakterin `1` Başlık (`+ over_head`), `1` Zırh (`+ over_armor`), `1` Ayakkabı, dinamik `2 + extra_hand_slots_bonus` El (`+ hand_0` *Elsiz(!)*) ve sınırsız Yuvasız ekipman yuvalarını, atomik `SwapEquippedItem` değişimini, aktif `base_big_item_limit = 1` sınırını (Cüce sınırsız, *İnek Atar 3000* muaf), savaş ortası Cüce kaybında `90° InBackpack` indirmesini ve `can_pickup_backpack_item` (`GetHandLimit`: `5`/Cüce `6`) kurallarını yönetir.

## ADR Decision Summary

- **ADR-0001 (`Munchkin.Core.Character` Saf C#):** `CharacterEquipmentService`, `EquipmentSlotValidator` ve `BackpackPickupPolicy` saf C# olarak `Contracts`, `Cards` ve `Turn` üzerinde çalışır.

## Control Manifest Rules

- **Pure C# Core Assemblies:** `"noEngineReferences": true`, `"useGUIDs": false`; Core → Feature bağımlılığı yasak.
- **Forbidden Approaches:** `ITradeObligationQuery` enjeksiyonu veya `UnityEngine` referansı yasak.
- **Performans doğrulaması:** Yuva denetimi ekipman isteğinde çalışır. Başarısız atomik değişimde eski ve yeni kartların bölgelerinin, kullanılan yuvaların ve ekipman durumunun aynı kaldığını EditMode’da doğrula.

## Engine Notes

- Saf C# (`noEngineReferences: true`), `.NET Standard 2.1` uyumlu; `EditMode` testlerinde doğrudan doğrulanır.

## Acceptance Criteria

1. **`[GDD AC #2 — Formül 2: Ekipman Yuvaları, Atomik SwapEquippedItem, Savaş & Ölüm Kilidi]`:**
   - **GIVEN** oyuncuda `1` `head`, `1` `armor`, `1` `footwear` ve `1` adet `hand_2` silah (`used_hand_slots = 2`) `Equipped` durumundayken, **WHEN** (a) savaş dışında doğrudan `1` adet `hand_1` hançer kuşanmaya çalıştığında, (b) savaş dışında `SwapEquippedItem` ile `hand_2` silahını `InBackpack`'teki `hand_1` hançerle değiştirdiğinde, (c) `CombatSubflow` sırasında ve (d) ayrı bir testte `is_dead_awaiting_respawn == true` iken ekipman veya kimlik değiştirmeye çalıştığında, **THEN** (a) `used_hand_slots = 3 > 2` olduğu için doğrudan kuşanma reddedilir; (b) `SwapEquippedItem` atomik olarak `hand_2` silahı `90° InBackpack`'e indirir ve hançeri `Equipped` yapar (`used_hand_slots = 1`); (c) savaş kilidi ve (d) ölüm kilidi nedeniyle her iki istek de reddedilir. *(Sınır: `0` silah → `0 <= 2`; `2` adet `hand_1` → `2 <= 2` kabul edilir.)*
2. **`[GDD AC #3 — Formül 3: Sınırsız 90° InBackpack Kalıcı Eşya, One-Shot/Charity Reddi & Savaş İçi Cüce Kaybı]`:**
   - **GIVEN** (a) Cüce olmayan oyuncunun `1` aktif *Büyük* zırhı (`active_big_items_used = 1`) varken elinde `2` adet kalıcı *Büyük* eşya + `1` adet `one_shot` iksir bulunduğunda ve (b) `3` adet *Büyük* eşya kuşanmış bir **Cüce** (`active_big_items_used = 3`) savaş sırasında (`ActiveCombatFIFO`) rakip lanetiyle Cüce ırkını kaybettiğinde, **WHEN** (a) kendi turunda `StartOfTurnPrep`/`PostActionAndTradeGate`'te `2` *Büyük* `equipment` kartını `90° InBackpack` indirdiğinde vs `one_shot` kartı indirmeye veya `Charity` fazında indirmeye çalıştığında ve (b) savaş ortasındaki Cüce kaybında oyuncu aktif tutacağı `1` *Büyük* eşyayı seçip ileride tekrar **Cüce** olduğunda, **THEN** (a) `2` kalıcı *Büyük* eşya sınırsızca `90° InBackpack` (`bonus = 0`, el limiti dışı) kabul edilirken `one_shot` kart ve `Charity` içi indirme reddedilir; (b) `MatchServer` savaş kilidine istisna tanıyıp aktif savaş sayacını duraklatır, oyuncu istediği `1` *Büyük* eşyayı seçer, diğer `2` *Büyük* eşya ıskartaya atılmadan `90° InBackpack` olur (`active_big_items_used = 1`) ve sayaç devam eder; oyuncu yeniden Cüce olduğunda savaş dışında tekrar dik çevirebilir.
3. **`[GDD AC #7 — Formül 4: 90° InBackpack Eşyasını Ele Alma, Tur/Faz & Ölüm Koruması]`:**
   - **GIVEN** masasında `90° InBackpack` pasif miğfer bulunan oyuncunun, **WHEN** (a) kendi turunda `StartOfTurnPrep` fazında `hand_count = 4` (`< 5`), (b) aynı fazda `hand_count = 5` (`== 5`), (c) Cüce oyuncu `hand_count = 5` (`< 6`), (d) `CombatSubflow` aktifken (`in_combat = true`), (e) **rakibin turunda** (`is_own_turn = false`), (f) kendi turunun **`Charity` fazında** ve (g) **`is_dead_awaiting_respawn = true`** iken miğferi eline almaya çalıştığında, **THEN** `can_pickup_backpack_item` sırasıyla (a) `true`, (b) `false`, (c) `true`, (d) `false`, (e) `false`, (f) `false` ve (g) `false` döner; reddedilen durumlarda miğfer masada `90°` yatay kalır.
4. **`[GDD AC #9(a, b — İnek Atar 3000)]`:**
   - **GIVEN** (a) `over_head` (*Şövalye Feneri*) takılı Başlık ve *Kolluk Kuvvetleri* (`+2` el → `4` el) ile `3` elli silah kullanan oyuncu, (b) `1` Büyük zırh + *İnek Atar 3000* (`counts_toward_big_limit = false`) taşıyan oyuncu varken, **WHEN** (a) taban Başlık lanetle yok edilip *Kolluk Kuvvetleri* kaybedildiğinde ve (b) *İnek Atar 3000* kuşanıldığında, **THEN** (a) *Şövalye Feneri* taban Başlıkla birlikte `InDiscard` olur ve fazla el silahı `90° InBackpack`'e döner; (b) *İnek Atar 3000* Büyük limitine takılmaz.

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

## Test Evidence

- `unity-game/Assets/Tests/EditMode/Core/EquipmentSlotsAndBackpackTests.cs`

## Files

- **Code:**
  - `unity-game/Assets/Scripts/Core/Character/CharacterEquipmentService.cs`
  - `unity-game/Assets/Scripts/Core/Character/EquipmentSlotValidator.cs`
  - `unity-game/Assets/Scripts/Core/Character/BackpackPickupPolicy.cs`
- **Tests:**
  - `unity-game/Assets/Tests/EditMode/Core/EquipmentSlotsAndBackpackTests.cs`

## Completion Notes

- Kapanış tarihi 2026-12-18.
- Story 4-2 için toplu kapanış kullanıcı tarafından onaylandı.
- Kabul ölçütleri aşağıdaki test kanıtlarıyla eşleştirildi.

- AC 1 kapsamında yuva çakışmaları ve atomik ekipman değişimi doğrulandı. Başarısız değişim bölgeleri/yuvaları korudu ve başarılı değişimin olayları tamamlanmış ekipman durumunu gördü.
- AC 2 kapsamında sınırsız pasif Büyük eşya, one-shot/Charity indirme reddi ve savaşta Cüce kaybından sonra zorunlu Büyük eşya seçimi doğrulandı.
- AC 3 kapsamında InBackpack’ten ele almada normal/Cüce el limiti, kendi turu, savaş, Charity ve ölüm korumaları doğrulandı.
- AC 4 kapsamında taban eşya kaybında üst-yuvanın ıskartaya gitmesi, ek el kapasitesi kaybında zorunlu pasifleştirme ve Büyük limitinden muaf eşya doğrulandı.
- Ek `CombatEquipmentChoiceIntegrationTests.ForcedDwarfLoss_FreezesCombatTimeUntilOneBigItemIsChosen` testi 1/1 geçti. MatchServer’da savaş süresi 300 ms’de durdu, zorunlu seçim boyunca zafer çözümlemesi engellendi ve seçimden sonra 325 ms’ye devam etti.

- Story testleri `unity-game/Assets/Tests/EditMode/Core/EquipmentSlotsAndBackpackTests.cs` içinde 10/10 başarılı.
- Unity 6000.6.11f1 EditMode koşumu 2026-12-18 01.16.48–01.16.49 TRT tarihinde 168/168 başarılı tamamlandı. Sprint 1 regresyonu 95/95, Sprint 2 kapsamı 73/73 başarılı. Başarısız, atlanan veya belirsiz test yok. Unity çıkış kodu 0.
- NUnit kanıtı `C:/Users/user/AppData/Local/Temp/MunchkinPC-Sprint002-20261218-011635-630/EditMode.xml`, koşum logu aynı klasörde `Unity.log` dosyasıdır.
- Kapanış öncesi kaynak, paket ve proje ayarlarının koşumdan sonra değişmediği doğrulandı ve mevcut koşum kanıtı kullanıldı.
