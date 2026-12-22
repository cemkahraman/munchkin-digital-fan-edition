# Story 001: Karakter Kimliği (Cinsiyet, Irk/Sınıf, Yarım Kan/Süper Munchkin, Ork & Takma Sakal)

> **Epic**: [Character, Equipment & Restrictions](EPIC.md)
> **Layer**: Core
> **Type**: Logic
> **Status**: Complete
> **Estimate**: M
> **GDD**: design/gdd/character-equipment.md
> **Requirement**: TR-char-001, TR-char-002
> **ADR Governing Implementation**: ADR-0001
> **ADR Version**: 2026-12-17
> **Manifest Version**: 2026-12-17
> **Engine**: Unity 6000.6.11f1
> **Risk**: MEDIUM
> **Dependencies**: production/epics/card-deck-engine/story-001-contracts-asmdef-event-bus.md, production/epics/turn-state-machine/story-001-turn-phase-machine-seat-order.md

## Context

`Munchkin.Core.Character`, `MatchInit` anında lobide seçilen başlangıç cinsiyetini uygular, cinsiyet değişimi lanetinden doğan `-5` savaş cezasını (`pending_next_combat_penalty`) izler ve Irk (*Yarım Kan*, *Ork*, sanal *Takma Sakal*) ile Sınıf (*Süper Munchkin*) kimlik kurallarını yürütür. Değiştirilen veya gönüllü bırakılan her Irk/Sınıf/*Yarım Kan*/*Süper Munchkin* kartı **asla `InHand` veya `90° InBackpack`'e dönmeden doğrudan `InDiscard` yığınına gider**; *Yarım Kan*/*Süper Munchkin* `0` Irk/`0` Sınıf iken oynanamaz ve son kart kaybolunca otomatik `InDiscard` olur; savaş içinde gönüllü kimlik değişikliği kilitlidir.

## ADR Decision Summary

- **ADR-0001 (`Munchkin.Core.Character.asmdef` Saf C# İzolasyonu):** `Munchkin.Core.Character` `"noEngineReferences": true`, `"useGUIDs": false` ve açık `rootNamespace` taşır; yalnızca `Contracts`, `Cards` ve `Turn` modüllerine bağımlıdır (`Core → Feature` kesinlikle yasak).

## Control Manifest Rules

- **Pure C# Core Assemblies:** `"noEngineReferences": true`, `"useGUIDs": false`, açık `rootNamespace`.
- **Identity Rules:** Doğrudan `InDiscard` Irk/Sınıf değişimi veya terki; `ITradeObligationQuery` enjeksiyonu yasak.
- **Performance Guardrails:** Core EditMode test paketi PlayMode olmadan `< 1 s` içinde çalışmalıdır.

## Engine Notes

- Saf C# (`noEngineReferences: true`), `.NET Standard 2.1` uyumlu; `EditMode` testlerinde doğrudan doğrulanır.

## Acceptance Criteria

1. **`[GDD AC #1 — Kimlik, Yarım Kan / Süper Munchkin Ön-Koşulu & Savaş İçi Kilit]`:**
   - **GIVEN** lobide *Kadın* seçen (`MatchInit`) oyuncu savaş dışı kendi turunda (a) `0` Irk (`|races| == 0`) iken *Yarım Kan* ve `0` Sınıf (`|classes| == 0`) iken *Süper Munchkin* oynamaya çalışıp ardından `Elf` + *Yarım Kan* + `Cüce` ve `Keşiş` + *Süper Munchkin* eklediğinde, **WHEN** (a) *Yarım Kan* tek başına (`0` Irk) oynanmak istendiğinde ve sonradan `1` Irk + *Yarım Kan* iken o son Irk lanetle silindiğinde, (b) kapasite doluyken (`Elf` + `Cüce`) yeni bir `Buçukluk` oynayıp `Elf` ile değiştirdiğinde veya `Buçukluk` kartını gönüllü terk edip masaya/ele geri almaya çalıştığında, (c) aynı Irktan çift kopya (`Cüce` + `Cüce`) oynamaya çalıştığında, (d) tek Irklı *Yarım Kan* + `Elf` (`level + |active_monsters| >= 10`) iken canavar ırk cezası vs başka oyuncunun savaşına yardım teklifi denendiğinde ve (e) `CombatSubflow` sırasında kendi Irk/Sınıf kartını gönüllü terk etmeye çalıştığında, **THEN** (a) `0` Irk/`0` Sınıf iken *Yarım Kan*/*Süper Munchkin* reddedilir ve son Irk/Sınıf silinip `0` kalınca *Yarım Kan*/*Süper Munchkin* otomatik `InDiscard` olur; (b) değiştirilen `Elf` ve gönüllü bırakılan `Buçukluk` **asla `InHand` veya `90° InBackpack`'e dönmeden doğrudan `InDiscard` yığınına gider**; (c) mükerrer `Cüce` reddedilir; (d) canavar ırk cezası ve `forbidden_races` iptal edilirken Elf seviye-10 yardım teklifi **hâlâ reddedilir**; (e) savaş içindeki gönüllü Irk/Sınıf terk etme veya değiştirme isteği reddedilir. *(Sınır: `Yarım Kan` olmadan `2.` Irk veya `Süper Munchkin` olmadan `2.` Sınıf eklenmesi reddedilir.)*
2. **`[GDD AC #8(a) — Yarım Kan Kaybı Zorunlu Seçimi]`:**
   - **GIVEN** *Yarım Kan* + `Elf` + `Cüce` taşıyan oyuncudan *Yarım Kan* savaş dışında veya savaşta lanetle silindiğinde, **WHEN** olay çözüldüğünde, **THEN** oyuncu `1` Irk seçip diğerini `InDiscard`'a atar ve bozulan eşyalar `90° InBackpack` olur.
3. **`[GDD AC #9(b — Takma Sakal, d — Ork)]`:**
   - **GIVEN** *Takma Sakal* (`counts_as_dwarf_for_items_and_monsters`) takan insan oyuncu ve `level = 1` vs `level = 3` **Ork** varken, **WHEN** *Takma Sakal* takılıyken Cüce-özel silah/canavar kontrolü ve Ork lanet iptali (`orc_curse_cancel_level_cost = 1`) denendiğinde, **THEN** *Takma Sakal* Cüce silah şartını ve canavarların oyuncuyu Cüce görmesini sağlar (`6` el limiti/sınırsız Büyük eşya hariç); `level = 1` Ork reddedilirken `level = 3` Ork `2`'ye inip laneti iptal eder.

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

## Test Evidence

- `unity-game/Assets/Tests/EditMode/Core/CharacterIdentityTests.cs`

## Files

- **Code:**
  - `unity-game/Assets/Scripts/Core/Character/Munchkin.Core.Character.asmdef`
  - `unity-game/Assets/Scripts/Core/Character/CharacterIdentityService.cs`
  - `unity-game/Assets/Scripts/Core/Character/CharacterState.cs`
- **Tests:**
  - `unity-game/Assets/Tests/EditMode/Core/CharacterIdentityTests.cs`

## Completion Notes

- Kapanış tarihi 2026-12-18.
- Story 4-1 için toplu kapanış kullanıcı tarafından onaylandı.
- Kabul ölçütleri aşağıdaki test kanıtlarıyla eşleştirildi.

- AC 1 kapsamında başlangıç cinsiyeti, Irk/Sınıf kapasitesi, Yarım Kan/Süper Munchkin önkoşulları, mükerrer ırk reddi, değiştirilen/terk edilen kartın doğrudan ıskartaya gitmesi ve tek ırklı Yarım Kan avantajları doğrulandı.
- AC 2 kapsamında savaş içinde ve dışında Yarım Kan kaybı sonrası zorunlu ırk seçimi ve geçersiz ekipmanın InBackpack’e alınması doğrulandı.
- AC 3 kapsamında Takma Sakal’ın Cüce eşya/canavar kimliği ve el/Büyük eşya sınırları, Ork’un seviye bedelli lanet iptali doğrulandı. Savaşta gönüllü kimlik değişikliği kilidi ekipman testleriyle birlikte denetlendi.

- Story testleri `unity-game/Assets/Tests/EditMode/Core/CharacterIdentityTests.cs` içinde 6/6 başarılı.
- Unity 6000.6.11f1 EditMode koşumu 2026-12-18 01.16.48–01.16.49 TRT tarihinde 168/168 başarılı tamamlandı. Sprint 1 regresyonu 95/95, Sprint 2 kapsamı 73/73 başarılı. Başarısız, atlanan veya belirsiz test yok. Unity çıkış kodu 0.
- NUnit kanıtı `C:/Users/user/AppData/Local/Temp/MunchkinPC-Sprint002-20261218-011635-630/EditMode.xml`, koşum logu aynı klasörde `Unity.log` dosyasıdır.
- Kapanış öncesi kaynak, paket ve proje ayarlarının koşumdan sonra değişmediği doğrulandı ve mevcut koşum kanıtı kullanıldı.
