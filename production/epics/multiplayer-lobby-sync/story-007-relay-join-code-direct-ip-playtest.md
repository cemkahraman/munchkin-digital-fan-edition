# Story 007: Unity Relay (dtls) Join Code & Direct IP Yedek Bağlantısı Canlı Ağ Doğrulaması

> **Epic**: [Multiplayer & Lobby Sync](EPIC.md)
> **Layer**: Foundation
> **Type**: Integration
> **Status**: In Progress
> **Estimate**: M
> **GDD**: design/gdd/multiplayer-lobby-sync.md
> **Requirement**: TR-net-002
> **ADR Governing Implementation**: ADR-0002
> **ADR Version**: 2026-12-17
> **Manifest Version**: 2026-12-17
> **Engine**: Unity 6000.6.11f1
> **Risk**: HIGH
> **Dependencies**: production/epics/multiplayer-lobby-sync/story-006-ngo2-handshake-spam-bandwidth.md

## Context

`Munchkin PC` özel arkadaş grupları için sıfır kurulumlu **Unity Relay Join Code** (`dtls`) bağlantısı ile Relay servisinin erişilemediği veya Join Code süresinin dolduğu durumlarda tek tıkla geçilebilen **Direct IP:Port** yedek bağlantısını birlikte sunmalıdır. Bu story, `ITransportSessionConnector` adaptörünü (`com.unity.services.multiplayer@2.5.1` + `UnityTransport`) ve `<= 5` sn lobi katılımı ile sıralı sohbet/emote/aksiyon logu canlı ağ doğrulamasını uygular.

## ADR Decision Summary

- **ADR-0002 (`ITransportSessionConnector` & `com.unity.services.multiplayer`):** Standalone `com.unity.services.relay` yerine birleşik `com.unity.services.multiplayer` (`RelayServerData(..., "dtls")`) kullanılır; Direct IP yedeği `UnityTransport.SetConnectionData` üzerinden anlık çalışır; tüm asenkron adımlar taze `UnityEngine.Awaitable` + `destroyCancellationToken` kullanır.

## Control Manifest Rules

- **Approved Libraries / Forbidden APIs:** `com.unity.services.multiplayer` (`2.5.1`) ve `com.unity.transport` (`6.6.0`) kullanılır; eski `com.unity.services.relay` veya `IEnumerator` coroutine'ler yasaktır.
- **Performance Guardrails:** UGS auth + Relay tahsisi `~200–800 ms` async `Awaitable` (anlık Direct IP yedeği).

## Engine Notes

- Unity `6000.6.11f1`, `ProjectSettings.asset` içinde `runInBackground = 1` ayarlıdır (arka plana alınan Listen Server Host donmaz).
- PlayMode testleri `unity-game/Assets/Tests/PlayMode/` altında çalışır; canlı Relay/Direct IP doğrulama kanıtı `production/qa/evidence/multiplayer-lobby-sync-relay-evidence.md` içinde saklanır.

## Acceptance Criteria

1. **`[GDD AC #9 — Playtest / Ağ — Unity Relay Join Code & Direct IP Yedek Geçişi]`:**
   - **GIVEN** farklı bilgisayarlarda (veya Relay erişimi kesilmiş ortamda) başlatılan istemciler, **WHEN** Join Code ile odaya katılındığında veya Relay hatasında Direct IP:Port yedeğine geçildiğinde, **THEN** oyuncular `<= 5` sn içinde lobiye bağlanır; sohbet, hızlı emote ve otomatik aksiyon logu tüm ekranlarda sıralı ve eksiksiz görünür.

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

## Test Evidence

- `unity-game/Assets/Tests/PlayMode/Networking/TransportSessionConnectorTests.cs`
- `production/qa/evidence/multiplayer-lobby-sync-relay-evidence.md` (canlı ağ / Relay + Direct IP doğrulama kanıtı)

## Files

- **Code:**
  - `unity-game/Assets/Scripts/Infrastructure/Networking/TransportSessionConnector.cs`
- **Tests / Evidence:**
  - `unity-game/Assets/Tests/PlayMode/Networking/TransportSessionConnectorTests.cs`
  - `production/qa/evidence/multiplayer-lobby-sync-relay-evidence.md`

## Direct IP uygulama kaydı — 2026-12-18

Kullanıcının onayladığı Bootstrap/Direct IP paketinde composition root, sahnede serileştirilmiş UIDocument ve ağ gateway prefabı, UI Toolkit lobi, Türkçe metin tablosu, IPv4 bağlantı adaptörü ve ayrı süreçli geliştirme probe'u eklendi. Başlangıç kart paketi mevcut lobi varsayılanı olan base_game. Koltuk tokenı aynı adrese yeniden bağlanmak için oturum belleğinde korunuyor.

Gerçek Windows geliştirme buildinde bir Host ve iki Client ile profil/hazır durumu, aynı sıradaki sohbet yayınları, maç açılışı, sekizer kartlık özel el, gizli kartların maskelenmesi, heartbeat ve aynı koltuğa reconnect/resync doğrulandı. Deneme tek bilgisayarda loopback üzerinden yapıldı. [Paket kanıtı](../../qa/bootstrap-direct-ip-2026-12-18.md)

Relay DTLS/Join Code, dış bilgisayarlar arası bağlantı, emote/otomatik aksiyon logunun tam arayüzü ve 6 oyunculu trafik ölçümü bekleniyor. Story In Progress. 1-8, 3-6 ve 4-5 açık.
