# Story 001: Klasik 5 Fazlı Tur Durum Makinesi, Tarafsız İlk Koltuk & Saat Yönü Devri

> **Epic**: [Turn State Machine & Win Rules](EPIC.md)
> **Layer**: Core
> **Type**: Logic
> **Status**: Complete
> **Estimate**: M
> **GDD**: design/gdd/turn-state-machine.md
> **Requirement**: TR-turn-001
> **ADR Governing Implementation**: ADR-0001
> **ADR Version**: 2026-12-17
> **Manifest Version**: 2026-12-17
> **Engine**: Unity 6000.6.11f1
> **Risk**: MEDIUM
> **Dependencies**: production/epics/card-deck-engine/story-001-contracts-asmdef-event-bus.md, production/epics/card-deck-engine/story-003-seeded-rng-deck-zone-machine.md

## Context

`Turn State Machine & Win Rules`, Munchkin PC'de `3–6` oyunculu maçların saat yönündeki tur sırasını ve klasik `5` fazlı tur akışını (*Tur Başı Düzenleme → Kapıyı Tekmele → Belaya Bulaş / Odayı Yağmala → Savaş Sonrası Düzenleme & Takas Teslim Kontrolü → Hayırseverlik*) tarafsız `MatchServer` otoritesi altında yürütür (*Hızlı Oyun / Quick Game* varyantı kapalıdır). İlk koltuk `match_seed` ile deterministik ve Host önceliği olmadan seçilir; Kapıdan Canavar çıktığında savaş sonrası *Odayı Yağmala* veya *Belaya Bulaş* fazı atlanır.

## ADR Decision Summary

- **ADR-0001 (`Munchkin.Core.Turn.asmdef` Saf C# İzolasyonu):** `Munchkin.Core.Turn` `"noEngineReferences": true`, `"useGUIDs": false` ve açık `rootNamespace` taşır; yalnızca `Contracts` ve `Cards` modüllerine bağımlıdır (`Core → Feature` kesinlikle yasak). Tüm durum geçişleri Unity sahnesi olmadan EditMode NUnit testleriyle doğrulanır.

## Control Manifest Rules

- **Pure C# Core Assemblies:** `Munchkin.Core.Turn` `.asmdef` dosyasında `"noEngineReferences": true`, `"useGUIDs": false` ve açık `rootNamespace` zorunludur.
- **Strict Acyclic Layering:** Core derlemeleri yalnızca `Contracts`, `Cards` tüketebilir; hiçbir `Feature.*` derlemesine (`Trade`, `Economy`, `Combat`, `AI`) referans veremez.
- **Forbidden Approaches:** `UnityEngine`, `UnityEditor`, `Newtonsoft.Json` veya `static Instance` kullanımı yasaktır; `ITradeObligationQuery` `TurnStateMachine` kurucusuna enjekte edilemez.
- **Performance Guardrails:** Core EditMode test paketi PlayMode olmadan `< 1 s` içinde tamamlanmalıdır.

## Engine Notes

- Saf C# (`noEngineReferences: true`), `.NET Standard 2.1` uyumlu; `EditMode` testleri (`Munchkin.Tests.EditMode`, `UNITY_INCLUDE_TESTS`) altında milisaniyeler içinde çalışır.

## Acceptance Criteria

1. **`[GDD AC #1 — Formül 1: Maç Başlangıcı, Tarafsız İlk Koltuk & Saat Yönü Devri]`:**
   - **GIVEN** `4` oyunculu maçta `match_seed = 918273645` ile `MatchInit` başlatıldığında, **WHEN** tüm oyuncular `4` Kapı + `4` Hazine (`initial_hand_per_deck = 4`) ve `level = 1` ile başlayıp `3.` koltuk (`current_seat_index = 3`) turunu tamamladığında, **THEN** iki özdeş kurulumda `starting_seat_index` deterministik olarak aynı seçilir (`hash64(match_seed, 0x5455524E) % player_count`, Host koltuğuna öncelik verilmez) ve `3.` koltuk bitiminde `next_seat_index = (3 + 1) % 4 = 0` koltuğu `StartOfTurnPrep` fazına geçer. *(Sınır: `player_count < 3` ile `MatchInit` reddedilir.)*
2. **`[GDD AC #2 — Klasik 5 Fazlı Tur Akışı & Canavar Sonrası Faz Yasağı]`:**
   - **GIVEN** aktif oyuncu `StartOfTurnPrep` fazında "Kapıyı Tekmele" aksiyonunu seçtiğinde, **WHEN** (a) Kapıdan **Canavar** çıktığında ve (b) Kapıdan **Lanet/Diğer** çıktığında, **THEN** (a) doğrudan `CombatSubflow` başlar ve savaş bittiğinde `LookForTroubleOrLootTheRoom` atlanarak `PostActionAndTradeGate` fazına geçilir (oyuncu *Odayı Yağmala* veya *Belaya Bulaş* isterse reddedilir); (b) `LookForTroubleOrLootTheRoom` fazı açılır, oyuncu ya *Belaya Bulaş* ya da `1` kapalı Kapı ile *Odayı Yağmala* seçerek `PostActionAndTradeGate` fazına ilerler.

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

## Test Evidence

- `unity-game/Assets/Tests/EditMode/Core/TurnPhaseStateMachineTests.cs`

## Files

- **Code:**
  - `unity-game/Assets/Scripts/Core/Turn/Munchkin.Core.Turn.asmdef`
  - `unity-game/Assets/Scripts/Core/Turn/TurnStateMachine.cs`
  - `unity-game/Assets/Scripts/Core/Turn/TurnSeatOrder.cs`
  - `unity-game/Assets/Scripts/Core/Turn/TurnPhaseTransitionTable.cs`
- **Tests:**
  - `unity-game/Assets/Tests/EditMode/Core/TurnPhaseStateMachineTests.cs`

## Completion Notes

- Kapanış tarihi 2026-12-18.
- Story 3-1 için toplu kapanış kullanıcı tarafından onaylandı.
- Kabul ölçütleri aşağıdaki test kanıtlarıyla eşleştirildi.

- AC 1 kapsamında 3–6 koltukta seed ile deterministik ilk koltuk, 4+4 başlangıç eli, saat yönünde devir ve son koltuktan ilk koltuğa dönüş doğrulandı. Geçersiz koltuk sayısı desteyi değiştirmeden reddedildi.
- AC 2 kapsamında beş fazlı tur akışı, canavar sonrası isteğe bağlı fazın atlanması, canavar olmayan kapıda tek yağmalama veya eldeki canavarla savaş seçimi doğrulandı. MatchServer üzerinden başlangıç seviyesi ve kapı çözümlemesi sınandı.

- Story testleri `unity-game/Assets/Tests/EditMode/Core/TurnPhaseStateMachineTests.cs` içinde 10/10 başarılı.
- Unity 6000.6.11f1 EditMode koşumu 2026-12-18 01.16.48–01.16.49 TRT tarihinde 168/168 başarılı tamamlandı. Sprint 1 regresyonu 95/95, Sprint 2 kapsamı 73/73 başarılı. Başarısız, atlanan veya belirsiz test yok. Unity çıkış kodu 0.
- NUnit kanıtı `C:/Users/user/AppData/Local/Temp/MunchkinPC-Sprint002-20261218-011635-630/EditMode.xml`, koşum logu aynı klasörde `Unity.log` dosyasıdır.
- Kapanış öncesi kaynak, paket ve proje ayarlarının koşumdan sonra değişmediği doğrulandı ve mevcut koşum kanıtı kullanıldı.
