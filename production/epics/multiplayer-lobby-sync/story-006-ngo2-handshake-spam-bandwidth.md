# Story 006: NGO 2.x Taşıma Köprüsü, Sürümlü El Sıkışma, Paket Boyutu & Spam/Bant Genişliği Koruması

> **Epic**: [Multiplayer & Lobby Sync](EPIC.md)
> **Layer**: Foundation
> **Type**: Integration
> **Status**: In Progress
> **Estimate**: L
> **GDD**: design/gdd/multiplayer-lobby-sync.md
> **Requirement**: TR-net-002
> **ADR Governing Implementation**: ADR-0002
> **ADR Version**: 2026-12-17
> **Manifest Version**: 2026-12-17
> **Engine**: Unity 6000.6.11f1
> **Risk**: HIGH
> **Dependencies**: production/epics/multiplayer-lobby-sync/story-001-matchserver-lobby-state-clock.md, production/epics/multiplayer-lobby-sync/story-002-privacy-gate-targeted-preview.md, production/epics/card-deck-engine/story-002-modular-card-catalog-loader.md

## Context

`Munchkin.Infrastructure.Networking`, saf C# `MatchServer` çekirdeğini Unity `NGO 2.14.0` üzerine bağlayan ince taşıma köprüsüdür. İkili `ConnectionPayload` el sıkışmasıyla (`protocol_version`, `32 B` `card_catalog_sha256`, `16 B` `client_seat_token`) uyumsuz istemcileri daha lobiye girmeden reddeder; tüm `[Rpc(SendTo.*)]` (`<= 1024 B`) ve `CustomMessagingManager` (`<= 32768 B`) mesajlarında gönderen koltuğu `RpcParams.Receive.SenderClientId → SeatRegistry` üzerinden doğrular, `FastBufferReader` sınırlarını denetler ve sohbet/emote spam'i ile çıkış bant genişliğini (`<= 52.5 KB/s`) kontrol altında tutar.

## ADR Decision Summary

- **ADR-0002 (`NGO 2.x` Taşıma Köprüsü & Güvenlik):** `[ServerRpc]`/`[ClientRpc]` yasaktır; yalnızca `[Rpc(SendTo.*)]` (`InvokePermission = RpcInvokePermission.Everyone` gerektiğinde) ve `CustomMessagingManager` (`ReliableFragmentedSequenced`) kullanılır. `CreatePlayerObject = false`, `<= 128 B` `ConnectionPayload`, yerelleştirilebilir `ERR_*` kodları, `FastBufferReader` `TryBeginRead` + boyut sınırı, token-bucket hız sınırı, `DisconnectClient` (`10.0 s` + `UnityTransport.DisconnectTimeoutMS`) ve `OnDestroy` callback temizliği zorunludur.

## Control Manifest Rules

- **Unified NGO 2.x RPCs & Authoritative Sender Resolution:** Gönderen kimliği yalnızca `RpcParams.Receive.SenderClientId → SeatRegistry` ile çözülür; gelen RPC payload içindeki `PlayerId`'ye asla güvenilmez.
- **Forbidden Approaches:** `[ServerRpc]`/`[ClientRpc]`, `RpcTarget.Single(..., RpcTargetUse.Temp)` önbellekleme, sınır kontrolsüz `FastBufferReader` okuması veya `OnDestroy` temizliği eksik callback'ler yasaktır (`Disable Domain Reload` güvenliği).
- **Performance Guardrails:** Tekil `[Rpc]` `<= 1024 B`, parçalı `CustomMessagingManager` resync `<= 32768 B`, `3` oyuncu `~10.6 KB/s`, `6` oyuncu ortalama `~26.5 KB/s`, tepe `<= 52.5 KB/s`.

## Engine Notes

- Unity `6000.6.11f1` + `com.unity.netcode.gameobjects@2.14.0` + `com.unity.transport@6.6.0`; `AwaitableTimerDriver` her beklemede taze `Awaitable` + `destroyCancellationToken` kullanır (aynı `Awaitable` iki kez `await` edilmez).

## Acceptance Criteria

1. **`[GDD AC #2 — El Sıkışma Sürüm & Katalog Hash Doğrulaması]`:**
   - **GIVEN** `MatchServer` `protocol_version = 1` ve geçerli `32 B` kart katalog SHA-256 hash'i ile çalışırken, **WHEN** farklı `protocol_version` veya değiştirilmiş bir JSON kart kataloğuyla bir istemci bağlanmaya çalıştığında, **THEN** el sıkışma (`ConnectionApprovalCallback`) reddedilir, istemci `OfflineIdle` durumuna döner ve yerelleştirilebilir `ERR_*` koduyla uyumsuzluk nedeni açıkça bildirilir.
2. **`[GDD AC #8 — Formül 4: Paket Boyutu, Spam Koruması & Bant Genişliği]`:**
   - **GIVEN** `6` oyunculu maçta bir istemci `241` karakterlik sohbet (`max_chat_chars = 240`), `1.0` sn içinde 2. sohbet mesajı (`chat_cooldown_sec = 1.0`), `2.0` sn içinde 2. emote (`emote_cooldown_sec = 2.0`) veya `32769` baytlık (`max_packet_bytes = 32768`) paket gönderdiğinde, **WHEN** `MatchServer` / `PacketGuardAndRateLimiter` paketleri doğruladığında, **THEN** kural dışı tüm paketler düşürülüp diğer oyunculara yayınlanmaz, güvenlik günlüğü hız sınırlı tutulur ve `6` oyunculu normal trafik `server_out_kbps <= 52.5` KB/s (`420` kbps) içinde kalır.

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

## Test Evidence

- `unity-game/Assets/Tests/EditMode/Networking/HandshakeAndPacketGuardTests.cs`

## Files

- **Code:**
  - `unity-game/Assets/Scripts/Infrastructure/Networking/Munchkin.Infrastructure.Networking.asmdef`
  - `unity-game/Assets/Scripts/Infrastructure/Networking/NgoMatchCommandGateway.cs`
  - `unity-game/Assets/Scripts/Infrastructure/Networking/ConnectionApprovalHandler.cs`
  - `unity-game/Assets/Scripts/Infrastructure/Networking/SeatRegistry.cs`
  - `unity-game/Assets/Scripts/Infrastructure/Networking/PacketGuardAndRateLimiter.cs`
  - `unity-game/Assets/Scripts/Infrastructure/Networking/AwaitableTimerDriver.cs`
- **Tests:**
  - `unity-game/Assets/Tests/EditMode/Networking/HandshakeAndPacketGuardTests.cs`

## Uygulama kaydı — 2026-12-18

Onaylı Sprint 4 paketinde kod ve otomatik testler uygulandı. Birleşik Unity EditMode sonucu 258/258 başarılı, 0 başarısız ve 0 atlanan, çıkış kodu 0. Önceki taban 212/212, ek senaryolar 46/46. Ayrıntılar ve geçici NUnit/Unity.log yolları [Sprint 4 QA kaydında](../../qa/qa-plan-sprint-004-2026-12-18.md) bulunur.

Story In Progress tutuldu. Gerçek NGO Host–Client oturumu ve ölçülmüş ağ trafiği kabul kontrolleri NOT ASSESSED. Özel eşya kapasite çakışması kullanıcı kararıyla çözüldü. [Sprint 4 QA değerlendirmesi](../../qa/qa-signoff-sprint-004-2026-12-18.md) kalan kontrolleri izler.

## Bootstrap sonrası doğrulama — 2026-12-18

Üç bağımsız Windows sürecinde gerçek Direct IP NGO komut RPC'si, sohbet yayını, filtreli state ve reconnect/resync başarılı. Lobi başlamadan GetMandatoryChoiceActor sorgusunun null karakter koleksiyonuna erişmesi düzeltildi ve regresyon testi eklendi. Gerçek sürüm/katalog uyumsuzluğu reddinin arayüz kanıtı ve 6 oyunculu ölçülmüş toplam trafik bekleniyor. Story In Progress. [Paket kanıtı](../../qa/bootstrap-direct-ip-2026-12-18.md)
