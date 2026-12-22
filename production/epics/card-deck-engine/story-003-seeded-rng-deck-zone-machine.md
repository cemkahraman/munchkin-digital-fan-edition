# Story 003: Deterministik SeededRng, Deste Yaşam Döngüsü & 9 Bölgeli Kart Durum Makinesi

> **Epic**: [Card & Deck Data Engine](EPIC.md)
> **Layer**: Foundation
> **Type**: Logic
> **Status**: Complete
> **Last Updated**: 2026-12-18
> **Estimate**: M
> **GDD**: design/gdd/card-deck-engine.md
> **Requirement**: TR-card-002
> **ADR Governing Implementation**: ADR-0001, ADR-0004
> **ADR Version**: 2026-12-17
> **Manifest Version**: 2026-12-17
> **Engine**: Unity 6000.6.11f1
> **Risk**: MEDIUM
> **Dependencies**: production/epics/card-deck-engine/story-001-contracts-asmdef-event-bus.md, production/epics/card-deck-engine/story-002-modular-card-catalog-loader.md

## Context

`Card & Deck Data Engine`'in çekirdek simülasyonu, her fiziksel kart kopyasına benzersiz bir `instance_id` atayıp `9` bölgeden (`InDeck`..`ExiledFromMatch`) yalnızca birinde tutar; `match_seed >= 1` ve serileştirilebilir PRNG (`SeededRng`) ile başlangıç dağıtımı (`4` Kapı + `4` Hazine) ve deste yenilemesini tamamen deterministik yürütür. Bu story, deste durum makinesini, `90° InBackpack` pasif kalıcı eşya kurallarını, `ExiledFromMatch` kalıcı kutu bölgesini ve *Gelmiş Gelmiş* dönüşümünde `instance_id` korunumunu uygular.

## ADR Decision Summary

- **ADR-0001 (`Munchkin.Foundation.Cards` Saf C# & `IDomainEventBus`):** `ICardDeckEngine`, `SeededRng` ve kart bölge durum makinesi `"noEngineReferences": true` ile `Munchkin.Foundation.Cards` içinde uygulanır; bölge/sahiplik değişimleri `IDomainEventBus` üzerinden `CardOwnershipOrZoneChangedEvent` yayınlar.
- **ADR-0004 (`SeededRng` Serileştirilebilir Durum):** `System.Random` kesinlikle yasaktır; `SeededRng` `Xoshiro256**` veya `PCG32` iç durumunu dışa aktarabilir ve snapshot'tan birebir geri yükleyebilir olmalıdır.

## Control Manifest Rules

- **Serializable PRNG:** `SeededRng` serileştirilebilir `Xoshiro256**` veya `PCG32` durumu ile uygulanmalıdır (`System.Random` yasak).
- **Pure C# Isolation:** `Munchkin.Foundation.Cards` içinde `UnityEngine`, `UnityEditor` veya `static` oyun durumu bulunamaz.

- **Performans doğrulaması:** Karıştırma maç başında ve deste yenilenirken, bölge geçişleri kart işlemi sırasında çalışır. EditMode testlerinde normal çekimin yeniden karıştırma yapmadığını ve çoklu çekimde sayaç artışının yalnızca deste yenilemesinde gerçekleştiğini doğrula.

## Engine Notes

- Saf C# (`noEngineReferences: true`), `.NET Standard 2.1` uyumlu; `MatchSnapshot` uyumluluğu için `SeededRng` durumu `ulong` değer-tipleri olarak dışa/içe aktarılır (`6000.6` döngüsel değer-tipi serileştirme kısıtından izole).

## Acceptance Criteria

1. **`[GDD AC #3 — Formül 1: Başlangıç Dağıtımı & Gerçek Deste Aralıkları]`:**
   - **GIVEN** yalnızca Temel Oyun (`73` Hazine, `95` Kapı) ile Temel + Deli Balta (`117` Hazine, `159` Kapı) tam desteleri, **WHEN** `3`, `4`, `5` veya `6` oyuncuya her desteden `4`'er kart dağıtıldığında, **THEN** her oyuncunun `InHand` bölgesinde `4` Kapı + `4` Hazine bulunur ve ortadaki destelerde Temel'de sırasıyla `61/57/53/49` Hazine · `83/79/75/71` Kapı, Temel + Deli Balta'da ise `105/101/97/93` Hazine · `147/143/139/135` Kapı kalır; hiçbir oyuncu sayısında maçın başlamasına engel yoktur.
2. **`[GDD AC #4 — Formül 3: Deterministik Karıştırma & Aktif Kart Hariç Yenileme]`:**
   - **GIVEN** aynı `match_seed = 918273645` (`match_seed >= 1`, `shuffle_stream_seed = hash64(match_seed, deck_type_id, shuffle_counter)`) ile başlatılan iki maçta `treasure_deck` içinde `1`, `InDiscard` içinde `5`, `InCombat` içinde `2` kart varken bir oyuncu `3` Hazine kartı çektiğinde, **WHEN** çekim çalıştırıldığında, **THEN** iki maçta da birebir aynı kart sırası çekilir, `shuffle_counter` `0`'dan `1`'e çıkar, `InCombat` (ve `Resolving`) içindeki kartlar yeniden karıştırmaya alınmaz ve oyuncuya toplam `3` kart verilir; ayrıca `SeededRng` durumu serileştirilip geri yüklendiğinde sonraki çekimler birebir aynı kalır.
3. **`[GDD AC #5 — Boş Deste + Boş Iskarta]`:**
   - **GIVEN** `door_deck` (`0` kart) ve `door_discard` (`0` kart) aynı anda boşken, **WHEN** aktif oyuncu `1` Kapı kartı çekmeye çalıştığında, **THEN** işlem `0` kart döndürür, yeni kart üretilmez, maç kilitlenmeden sonraki faza geçer ve aksiyon loguna *"Deste ve ıskarta boş — kart çekilemedi"* olayı yazılır.
4. **`[GDD AC #14 — Yan Çevrilmiş Pasif Eşya (90° InBackpack), El Sınırı & ExiledFromMatch / Gelmiş Gelmiş]`:**
   - **GIVEN** bir oyuncu kuşanılı bir eşyasını çıkardığında veya kısıtı bozulduğunda, **WHEN** durum değişimi işlendiğinde, **THEN** (a) `OnCardOwnershipOrZoneChanged` olayı yayınlanır, (b) eşya ele geri dönmeden masada `90° InBackpack` olur ve el limitinden sayılmaz (yalnızca kalıcı `equipment` indirilebilir; `one_shot` indirilemez); oyuncu yalnızca kendi turunda `StartOfTurnPrep`/`PostActionAndTradeGate` fazlarında, savaş dışında, canlıyken ve el limiti (`< 5` / Cüce `< 6`) dolmamışsa eline (`InHand`) geri alabilir; ayrıca `ExiledFromMatch` bölgesindeki kart hiçbir yenilemede desteye/ıskartaya dönmez ve *Gelmiş Gelmiş* dönüşümünde `instance_id` korunur.

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

## Test Evidence

- `unity-game/Assets/Tests/EditMode/Cards/DeckLifecycleTests.cs`
- `unity-game/Assets/Tests/EditMode/Cards/CardZoneStateMachineTests.cs`

## Files

- **Code:**
  - `unity-game/Assets/Scripts/Foundation/Contracts/CardDrawUnavailableEvent.cs`
  - `unity-game/Assets/Scripts/Foundation/Cards/SeededRng.cs`
  - `unity-game/Assets/Scripts/Foundation/Cards/CardInstance.cs`
  - `unity-game/Assets/Scripts/Foundation/Cards/DeckState.cs`
  - `unity-game/Assets/Scripts/Foundation/Cards/CardDeckEngine.cs`
  - `unity-game/Assets/Scripts/Foundation/Cards/CardZoneTransitionTable.cs`
- **Tests:**
  - `unity-game/Assets/Tests/EditMode/Cards/DeckLifecycleTests.cs`
  - `unity-game/Assets/Tests/EditMode/Cards/CardZoneStateMachineTests.cs`

## Completion Notes

- **Completed**: 2026-12-18
- **Verification**: 3–6 koltuk için ilk dağıtım, deterministik yenileme, RNG geri yükleme ve kart bölgeleri doğrulandı. Boş çekim bir alan olayı üretir. Tam tur ilerlemesi Core katmanı kapsamındadır.
- **Test Evidence**: Unity `6000.6.11f1` EditMode, bu story için 14/14, Sprint 1 toplamında 95/95 başarılı. NUnit XML ve Unity logu `%TEMP%/MunchkinPC-Sprint001-20261218-004345-778/` dizininde kaydedildi.
- **Closure**: Sprint 1 paketinin toplu kapanışı kullanıcı tarafından onaylandı.
