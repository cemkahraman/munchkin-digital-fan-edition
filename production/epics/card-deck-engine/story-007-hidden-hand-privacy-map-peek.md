# Story 007: Gizli El / Deste Mahremiyet Projeksiyonu & T.C. Zindan Yolları Haritası Özel Önizlemesi

> **Epic**: [Card & Deck Data Engine](EPIC.md)
> **Layer**: Foundation
> **Type**: Integration
> **Status**: Complete
> **Last Updated**: 2026-12-18
> **Estimate**: M
> **GDD**: design/gdd/card-deck-engine.md
> **Requirement**: TR-card-002, TR-card-003
> **ADR Governing Implementation**: ADR-0001
> **ADR Version**: 2026-12-17
> **Manifest Version**: 2026-12-17
> **Engine**: Unity 6000.6.11f1
> **Risk**: MEDIUM
> **Dependencies**: production/epics/card-deck-engine/story-003-seeded-rng-deck-zone-machine.md

## Context

Munchkin PC'de oyunu başlatan (Host) oyuncu dahil tüm oyuncular %100 eşit görünürlük kurallarına tabidir: hiç kimse kapalı destedeki (`InDeck`) kart kimliklerini, rakiplerin `InHand` kart kimliklerini veya başka bir oyuncunun *T.C. Zindan Yolları Haritası* (*Find a Map*) ile baktığı üst `3` Kapı kartını göremez. Bu story, `Card & Deck Data Engine` katmanında koltuk bazlı salt-okur görünürlük projeksiyonunu (`CardVisibilityProjector`) ve özel deste önizleme/sıralama hizmetini (`PrivateDeckPeekService`) kurarak `#2 Multiplayer & Lobby Sync` (`PrivacyGate`, `ADR-0002`) ile olan entegrasyon sınırını sağlar.

## ADR Decision Summary

- **ADR-0001 (`Munchkin.Foundation.Cards` & `Munchkin.Foundation.Contracts`):** Görünürlük projeksiyonu saf C# `.asmdef` sınırları içinde `ClientViewState` kart projeksiyon DTO'larını üretir; hiçbir gizli `card_id` genel durum nesnesine sızdırılmaz. *(Ağ üzerinden koltuğa özel gönderim `#2 multiplayer-lobby-sync` / `ADR-0002` `PrivacyGate` tarafından tüketilir.)*

## Control Manifest Rules

- **Privacy Boundary:** `InDeck` veya rakip `InHand` kart kimlikleri asla genel duruma/delta DTO'larına yazılamaz; Host yerel istemcisi dahil tüm koltuklar aynı filtreden geçer.
- **Pure C# `.asmdef` Isolation:** `Munchkin.Foundation.Cards` içinde `"noEngineReferences": true`, sıfır `static` durum.

## Engine Notes

- Saf C# (`noEngineReferences: true`), `.NET Standard 2.1` uyumlu; `EditMode` entegrasyon testlerinde `4` oyunculu yerel Host + `3` uzak koltuk projeksiyonları doğrulanır.

## Acceptance Criteria

1. **`[GDD AC #2 — Gizli El Mahremiyeti & Tam Oyuncu Eşitliği]`:**
   - **GIVEN** 4 oyunculu (yerel istemcili Host Oyuncu A + 3 uzak oyuncu, tüm oyuncular eşit statüde) maçta her oyuncunun `InHand` bölgesinde `4` Kapı + `4` Hazine kartı varken, **WHEN** Oyuncu A'nın istemcisi durum güncellemesini aldığında, **THEN** yalnızca kendi `InHand` kartlarının `card_id` değerlerini ve diğer `3` oyuncunun yalnızca el kart sayısını (`8`) görür; kapalı destedeki (`InDeck`) veya başkalarının elindeki hiçbir `card_id` Oyuncu A'nın (Host dahil) projeksiyonuna iletilmez.
2. **`[GDD AC #15(d) — Deli Balta: T.C. Zindan Yolları Haritası Gizliliği & Sıralama]`:**
   - **GIVEN** Host dışındaki bir oyuncunun oynadığı *T.C. Zindan Yolları Haritası* (*Find a Map*) varken, **WHEN** önizleme ve yeniden sıralama uygulandığında, **THEN** `door_deck`'in en üstündeki `3` Kapı kartı yalnızca oynayan oyuncunun projeksiyonuna gizli önizleme olarak iletilir (Host dahil diğer istemciler görmez) ve yalnızca oynayan oyuncunun gönderdiği yeni sıra sunucu destesine uygulanır.

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

## Test Evidence

- `unity-game/Assets/Tests/EditMode/Cards/CardVisibilityPrivacyTests.cs`

## Files

- **Code:**
  - `unity-game/Assets/Scripts/Foundation/Contracts/ClientViewState.cs`
  - `unity-game/Assets/Scripts/Foundation/Cards/CardVisibilityProjector.cs`
  - `unity-game/Assets/Scripts/Foundation/Cards/PrivateDeckPeekService.cs`
- **Tests:**
  - `unity-game/Assets/Tests/EditMode/Cards/CardVisibilityPrivacyTests.cs`

## Completion Notes

- **Completed**: 2026-12-18
- **Verification**: Host dâhil ayrı koltuk görünümleri, Harita sıralaması ve eski önizlemelerin reddi doğrulandı.
- **Test Evidence**: Unity `6000.6.11f1` EditMode, bu story için 3/3, Sprint 1 toplamında 95/95 başarılı. NUnit XML ve Unity logu `%TEMP%/MunchkinPC-Sprint001-20261218-004345-778/` dizininde kaydedildi.
- **Closure**: Sprint 1 paketinin toplu kapanışı kullanıcı tarafından onaylandı.
