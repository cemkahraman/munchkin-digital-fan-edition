# Story 001: Saf C# MatchServer Çekirdeği, Lobi Durum Makinesi & IServerClock Otoritesi

> **Epic**: [Multiplayer & Lobby Sync](EPIC.md)
> **Layer**: Foundation
> **Type**: Logic
> **Status**: Complete
> **Last Updated**: 2026-12-18
> **Estimate**: M
> **GDD**: design/gdd/multiplayer-lobby-sync.md
> **Requirement**: TR-net-001, TR-net-004
> **ADR Governing Implementation**: ADR-0001, ADR-0002
> **ADR Version**: 2026-12-17
> **Manifest Version**: 2026-12-17
> **Engine**: Unity 6000.6.11f1
> **Risk**: HIGH
> **Dependencies**: production/epics/card-deck-engine/story-001-contracts-asmdef-event-bus.md

## Context

`Multiplayer & Lobby Sync` modülünün karar mantığı (`MatchServer`, `LobbySessionStateMachine`, lobi kural ayarları ve sunucu saat/takvim otoritesi), Unity ağ taşımasından (`NGO 2.x`) tamamen ayrıştırılmış saf C# `Munchkin.Application.Match` derlemesi içinde yaşar. Maç öncesinde `3–6` koltuk, AI bot doldurma, cinsiyet seçimi, `enabled_expansions` ve `allow_helper_bailout_escape` (varsayılan `false`) ayarlanır; herhangi bir kural değişiminde tüm insan oyuncuların **"Hazır"** bayrağı sıfırlanır ve maç başladığı anda oda kuran kişinin hiçbir ayrıcalığı kalmaz. Ayrıca takvim/tarih bazlı kart kuralları (*Oyun Yöneticisinin Bir Yerinden Uydurduğu Yaratık* Cumartesi `-2`) yalnızca tarafsız `IServerClock.UtcNow` ile doğrulanır.

## ADR Decision Summary

- **ADR-0001 (`Munchkin.Application.Match` Saf C# İzolasyonu):** `Munchkin.Application.Match.asmdef` `"noEngineReferences": true`, `"useGUIDs": false` ve açık `rootNamespace` taşır; Unity sahnesi olmadan NUnit EditMode'da çalışır.
- **ADR-0002 (Tarafsız `MatchServer` & `IServerClock` / `IMonotonicClock`):** `MatchServer` oyun otoritesidir; `IServerClock.UtcNow` yalnızca takvim/tarih kart kuralları için kullanılırken, tüm sunucu sayaçları `Stopwatch`-tabanlı `IMonotonicClock` kullanır.

## Control Manifest Rules

- **Pure C# `.asmdef` Isolation:** `Munchkin.Application.Match` içinde `UnityEngine`/`UnityEditor` referansı veya `static Instance` singleton yasaktır.
- **Monotonic Clock vs Server Calendar:** Zamanlayıcılar `Stopwatch`-tabanlı `IMonotonicClock`, takvim kuralları `IServerClock.UtcNow` üzerinden yürütülür; istemci yerel saat beyanına güvenilmez.

## Engine Notes

- Saf C# (`noEngineReferences: true`), `.NET Standard 2.1` uyumlu; `EditMode` testlerinde saat ve oturum durumu doğrudan sahte (`fake`) saat adaptörleriyle test edilebilir.

## Acceptance Criteria

1. **`[GDD AC #1 — Lobi Kurulumu, Modüler Paket, İhanet Kaçışı Ayarı & Eşit Başlangıç]`:**
   - **GIVEN** `3` insan + `1` AI bot koltuklu (`4` koltuk) lobide tüm insan oyuncular cinsiyet (*Kadın*/*Erkek*) seçip **"Hazır"** durumuna geçtikten sonra oda kuran kişi `enabled_expansions = [base_game, unnatural_axe]` ve `allow_helper_bailout_escape = true` (varsayılan `false`'tan değiştirerek) ayarladığında, **WHEN** kural değişimi işlenip tüm oyuncular tekrar **"Hazır"** dedikten sonra maç başlatıldığında, **THEN** kural değişikliği anında tüm Hazır bayrakları otomatik sıfırlanır; tüm oyuncular yeniden onaylayınca `4` koltuk seçili paket ve `allow_helper_bailout_escape` bayrağıyla `InMatch` durumuna geçer, varsayılan kurulumda `allow_helper_bailout_escape == false` taşınır ve maç başladıktan sonra oda kuran kişinin hiçbir ek görme/yönetim yetkisi kalmaz. *(Sınır: `2` koltukla veya cinsiyeti/Hazır onayı eksik oyuncu varken başlatma reddedilir.)*
2. **`[TR-net-004 — Sunucu Takvim/Tarih Otoritesi (IServerClock.UtcNow)]`:**
   - **GIVEN** `MatchServer` üzerinde `IServerClock.UtcNow` Cumartesi gününü gösterirken yerel istemci farklı bir gün bildirdiğinde, **WHEN** takvim bazlı kart kuralı değerlendirildiğinde, **THEN** karar yalnızca `IServerClock.UtcNow` üzerinden verilir; istemci yerel saati dikkate alınmaz.

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

## Test Evidence

- `unity-game/Assets/Tests/EditMode/Match/LobbySessionStateTests.cs`
- `unity-game/Assets/Tests/EditMode/Match/ServerClockAuthorityTests.cs`

## Files

- **Code:**
  - `unity-game/Assets/Scripts/Foundation/Contracts/MatchClocks.cs`
  - `unity-game/Assets/Scripts/Application/Match/Munchkin.Application.Match.asmdef`
  - `unity-game/Assets/Scripts/Application/Match/MatchServer.cs`
  - `unity-game/Assets/Scripts/Application/Match/LobbySessionStateMachine.cs`
  - `unity-game/Assets/Scripts/Application/Match/ServerClock.cs`
  - `unity-game/Assets/Scripts/Application/Match/MonotonicClock.cs`
- **Tests:**
  - `unity-game/Assets/Tests/EditMode/Match/LobbySessionStateTests.cs`
  - `unity-game/Assets/Tests/EditMode/Match/ServerClockAuthorityTests.cs`

## Completion Notes

- **Completed**: 2026-12-18
- **Verification**: Kural değişiminde hazır durumunun sıfırlanması, gerçek katalogla maç kurulumu ve sunucu takviminden Cumartesi kart kuralı doğrulandı.
- **Test Evidence**: Unity `6000.6.11f1` EditMode, bu story için 3/3, Sprint 1 toplamında 95/95 başarılı. NUnit XML ve Unity logu `%TEMP%/MunchkinPC-Sprint001-20261218-004345-778/` dizininde kaydedildi.
- **Closure**: Sprint 1 paketinin toplu kapanışı kullanıcı tarafından onaylandı.
