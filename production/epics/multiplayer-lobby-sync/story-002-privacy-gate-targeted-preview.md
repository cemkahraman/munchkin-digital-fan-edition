# Story 002: PrivacyGate Gizli El Filtresi & Hedefli Takas Önizleme Projeksiyonu

> **Epic**: [Multiplayer & Lobby Sync](EPIC.md)
> **Layer**: Foundation
> **Type**: Integration
> **Status**: Complete
> **Last Updated**: 2026-12-18
> **Estimate**: M
> **GDD**: design/gdd/multiplayer-lobby-sync.md
> **Requirement**: TR-net-001
> **ADR Governing Implementation**: ADR-0001, ADR-0002
> **ADR Version**: 2026-12-17
> **Manifest Version**: 2026-12-17
> **Engine**: Unity 6000.6.11f1
> **Risk**: HIGH
> **Dependencies**: production/epics/multiplayer-lobby-sync/story-001-matchserver-lobby-state-clock.md, production/epics/card-deck-engine/story-007-hidden-hand-privacy-map-peek.md

## Context

Listen Server mimarisinde oyunu başlatan Host oyuncunun yerel istemcisi, oyun mantığıyla aynı bellek alanında çalışsa bile gizli el ve deste verilerine erişememelidir. `PrivacyGate`, her durum güncellemesini veya hedefli takas önizlemesini koltuk bazında filtreleyerek `ClientViewState` / `PublicTableDeltaDto` / `PrivateTradePreviewDto` projeksiyonlarını üretir.

## ADR Decision Summary

- **ADR-0001 (`Munchkin.Application.Match` & `Contracts`):** `PrivacyGate` saf C# `ClientViewState` projeksiyonları üretir ve `CardVisibilityProjector` ile entegre çalışır.
- **ADR-0002 (`PrivacyGate` & `NetworkVariable<T>` Yasağı):** `InDeck`, rakip `InHand` ve özel takas kartları asla `NetworkVariable<T>` veya `PublicTableDeltaDto` içine konulamaz; Host dahil tüm koltuklar `PrivacyGate` filtresinden geçer.

## Control Manifest Rules

- **Versioned Handshake & `PrivacyGate`:** `ClientViewState` koltuk bazında `PrivacyGate` ile filtrelenir.
- **Forbidden Approaches:** `InDeck`, rakip `InHand` veya özel takas kartlarını `NetworkVariable<T>` / `PublicTableDeltaDto` üzerinden çoğaltmak kesinlikle yasaktır.

## Engine Notes

- Saf C# (`Munchkin.Application.Match`), `EditMode` entegrasyon testlerinde Host dahil `4` koltuğun çıktıları doğrulanır.

## Acceptance Criteria

1. **`[GDD AC #3 — Gizlilik Filtresi & Hedefli Takas Önizlemesi]`:**
   - **GIVEN** `4` oyunculu maçta Oyuncu A (yerel istemci / Host) ve Oyuncu C (uzak istemci) kapalı el kartı takas önizlemesi başlattığında, **WHEN** `MatchServer` durum güncellemesini `4` istemciye dağıttığında, **THEN** `InDeck` hiçbir istemciye gönderilmez, her oyuncu yalnızca kendi `InHand` kartlarını görür (diğer oyuncuların yalnızca el kart sayısını alır) ve seçili takas kartının `card_id` değeri **yalnızca** Oyuncu A ve Oyuncu C'ye iletilir (Oyuncu B ve D görmez).

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

## Test Evidence

- `unity-game/Assets/Tests/EditMode/Match/PrivacyGateTests.cs`

## Files

- **Code:**
  - `unity-game/Assets/Scripts/Application/Match/PrivacyGate.cs`
  - `unity-game/Assets/Scripts/Application/Match/ClientViewProjector.cs`
- **Tests:**
  - `unity-game/Assets/Tests/EditMode/Match/PrivacyGateTests.cs`

## Completion Notes

- **Completed**: 2026-12-18
- **Verification**: Dört ayrı koltuk görünümü ve gizli takas kartının iki alıcıyla sınırlanması doğrulandı. Başka maçta üretilen önizleme reddedildi. Canlı taşıma doğrulaması sonraki story kapsamındadır.
- **Test Evidence**: Unity `6000.6.11f1` EditMode, bu story için 2/2, Sprint 1 toplamında 95/95 başarılı. NUnit XML ve Unity logu `%TEMP%/MunchkinPC-Sprint001-20261218-004345-778/` dizininde kaydedildi.
- **Closure**: Sprint 1 paketinin toplu kapanışı kullanıcı tarafından onaylandı.
