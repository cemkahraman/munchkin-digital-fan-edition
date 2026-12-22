# Epic: Multiplayer & Lobby Sync

> **Layer**: Foundation
> **GDD**: design/gdd/multiplayer-lobby-sync.md
> **Architecture Module**: Munchkin.Application.Match, Munchkin.Infrastructure.Networking, Munchkin.Foundation.Data
> **Status**: In Progress
> **Stories**: 7 stories (5 Complete, 2 In Progress, 0 Ready, 0 Blocked)

## Overview

**Multiplayer & Lobby Sync**, Munchkin PC'nin 3–6 oyunculu çevrimiçi oturumlarını, lobi kurulumunu (Join Code / Relay ve yedek Direct IP, karakter cinsiyeti seçimi, boş koltukların AI botlarla doldurulması) ve tüm maç durumu senkronizasyonunu yöneten temel ağ altyapısıdır. Maç boyunca çalışan **Tarafsız Kural Motoru (`MatchServer`)** üzerinden Host dahil tüm oyunculara %100 eşit gizli el ve deste mahremiyeti (`PrivacyGate`), 150 ms RTT telafili eşzamanlı reaksiyon FIFO hakemliği (`compensated_reaction_ms`), tam metin sohbeti, hızlı emote/tepki iletimi, otomatik aksiyon logu ve 10s+60s kopma duraklatması / 120s AFK salt çoğunluk oylamasıyla kesintisiz yeniden bağlanma (*reconnect*) ile Kurtarma Lobisi desteği sağlar.

Mimari sorumluluk dağılımı: `Munchkin.Application.Match` tarafsız `MatchServer`, `PrivacyGate`, `ReactionFifoArbiter` (`Stopwatch` / `IMonotonicClock`) ve `IServerClock.UtcNow` tarih doğrulamasını uygular; `Munchkin.Infrastructure.Networking` Unity `NGO 2.x` (`[Rpc(SendTo.*)]`, `NetworkVariable<T>` yasağı), `com.unity.services.multiplayer` Relay (`dtls`) / Direct IP bağlantısını, spam/boyut sınırlarını (`<= 1024 B` RPC ve `<= 32768 B` parçalı resync) yürütür; `Munchkin.Foundation.Data` ise şifreli tur-sonu otomatik kayıt (`ISaveSnapshotCodec` / `ISaveRepository`, `AES-256-CBC + HMAC-SHA256`) ve eş çoğaltma sözleşmelerini sağlar.

## Governing ADRs

| ADR | Status | Risk | Constraints / Decisions |
| :--- | :--- | :--- | :--- |
| ADR-0001 | Accepted | MEDIUM | Saf C# `.asmdef` izolasyonu (`MatchServer` / `Contracts`) ve per-instance sıfır-tahsisli `IDomainEventBus` |
| ADR-0002 | Accepted | HIGH | `NGO 2.x` (`[Rpc(SendTo.*)]`), `PrivacyGate` (`NetworkVariable<T>` gizli veri yasağı), Relay (`dtls`) / Direct IP, `150 ms` RTT FIFO hakemliği (`Stopwatch` `IMonotonicClock`), `<= 1024 B` RPC ve `<= 32768 B` parçalı resync |
| ADR-0004 | Accepted | MEDIUM | `70 B` Little-Endian AAD + `GZip <= 512 KB` + `AES-256-CBC` + RFC 5869 `HKDF` + `HMACSHA256`, `.NET Standard 2.1` atomik dosya değişimi, eş çoğaltma ve Host düşmesinde Kurtarma Lobisi |
| ADR-0008 | Accepted | LOW | `BotTurnCoordinator` / `PausedReconnectWait` sayaç iptali ve `TempBotControlled -> ConnectedHuman` atomik devri (`<= 2.0 ms/frame`) |

## GDD Requirements

| Req ID | Requirement Summary | Covered by ADR |
| :--- | :--- | :--- |
| TR-net-001 | Tarafsız MatchServer yetkisi, sıfır Host ayrıcalığı ve istemci başına gizli el/deste filtresi (PrivacyGate) | ✅ ADR-0001, ADR-0002 |
| TR-net-002 | NGO 2.x + com.unity.services.multiplayer Relay (dtls) + Direct IP yedeği, sürümlü el sıkışma, spam ve boyut sınırları | ✅ ADR-0002 |
| TR-net-003 | 150 ms RTT telafili (compensated_reaction_ms) eşzamanlı reaksiyon FIFO hakemliği (Stopwatch) | ✅ ADR-0002 |
| TR-net-004 | Sunucu saatiyle takvim/tarih bazlı kart kuralı doğrulaması (IServerClock.UtcNow) | ✅ ADR-0002 |
| TR-net-005 | 10s+60s kopma duraklatması, 120s AFK salt çoğunluk oylaması (vote_bot_takeover_passed), bot devri ve resync | ✅ ADR-0002, ADR-0008 |
| TR-net-006 | Şifreli tur-sonu otomatik kayıt (AES-256-CBC + HMAC-SHA256), eş çoğaltma ve Host düşmesinde Kurtarma Lobisi | ✅ ADR-0004 |

## Definition of Done

- [ ] All stories generated from this epic implemented with passing EditMode/PlayMode unit and integration tests under `unity-game/Assets/Tests/`
- [ ] All 18 GDD acceptance criteria in `design/gdd/multiplayer-lobby-sync.md` verified (QA evidence recorded under `production/qa/evidence/`)
- [ ] Zero architectural rule violations against governing ADRs and `docs/architecture/control-manifest.md`
- [ ] PR-CODE review passed (`skipped — Solo mode` where applicable; test and manifest verification still required)

## Stories

| # | Story | Type | Status | ADR |
| :--- | :--- | :--- | :--- | :--- |
| 001 | [Saf C# MatchServer Çekirdeği, Lobi Durum Makinesi & IServerClock Otoritesi](story-001-matchserver-lobby-state-clock.md) | Logic | Complete | ADR-0001, ADR-0002 |
| 002 | [PrivacyGate Gizli El Filtresi & Hedefli Takas Önizleme Projeksiyonu](story-002-privacy-gate-targeted-preview.md) | Integration | Complete | ADR-0001, ADR-0002 |
| 003 | [150 ms RTT Telafili Reaksiyon FIFO Hakemi (compensated_reaction_ms)](story-003-rtt-compensated-fifo-arbiter.md) | Logic | Complete | ADR-0002 |
| 004 | [Kopma Duraklatması (10s+60s), 120s AFK / Bot Devri Oylaması & Atomik Geri Devralma](story-004-reconnect-vote-temp-bot-handoff.md) | Integration | Complete | ADR-0002, ADR-0008 |
| 005 | [Şifreli Tur-Sonu Otomatik Kayıt (AES-256-CBC + HMAC-SHA256), Eş Çoğaltma & Kurtarma Lobisi](story-005-encrypted-autosave-recovery-lobby.md) | Integration | Complete | ADR-0004, ADR-0002 |
| 006 | [NGO 2.x Taşıma Köprüsü, Sürümlü El Sıkışma, Paket Boyutu & Spam/Bant Genişliği Koruması](story-006-ngo2-handshake-spam-bandwidth.md) | Integration | In Progress | ADR-0002 |
| 007 | [Unity Relay (dtls) Join Code & Direct IP Yedek Bağlantısı Canlı Ağ Doğrulaması](story-007-relay-join-code-direct-ip-playtest.md) | Integration | In Progress | ADR-0002 |
