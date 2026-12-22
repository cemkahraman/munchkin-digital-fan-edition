# ADR-0002: NGO 2.x Ağ Yetkisi, Gizli El Filtresi, Unified Relay/Direct IP & RTT FIFO Hakemliği

## Status
Accepted

## Date
2026-12-16

## Last Verified
2026-12-17

## Decision Makers
Kullanıcı + Antigravity (`unity-specialist` doğrulamalı; `TD-ADR skipped — Solo/Lean mode`)

## Summary
`3–6` oyunculu Listen Server maçlarında sıfır Host avantajı ve sıfır gizli el sızıntısı için tüm yetkili doğrulama, gizli el filtresi ve `150 ms` RTT telafili FIFO hakemliğini saf C# `Munchkin.Application.Match` içine yerleştirir; ağ taşımasını ise `Munchkin.Infrastructure.Networking` altında Unity `6000.6.11f1` `NGO 2.x` (`[Rpc(SendTo.*)]`), büyük yeniden bağlanma paketleri için `CustomMessagingManager` (`ReliableFragmentedSequenced`), birleşik `com.unity.services.multiplayer` Relay (`dtls`) + tek tık Direct IP yedeği ve `Stopwatch` + `Awaitable` zamanlayıcı adaptörüyle yürütür.

---

## Engine Compatibility

| Field | Value |
| :--- | :--- |
| **Engine** | `Unity 6000.6.11f1` (`C#`, `URP`) |
| **Domain** | `Networking` |
| **Layer** | `Foundation` *(uygulama orkestrasyonu `ADR-0001` gereği saf C# `Munchkin.Application.Match`'te izole edilir)* |
| **Knowledge Risk** | `HIGH` |
| **References Consulted** | `docs/engine-reference/unity/VERSION.md`, `docs/engine-reference/unity/breaking-changes.md`, `docs/engine-reference/unity/deprecated-apis.md`, `docs/engine-reference/unity/current-best-practices.md`, `docs/engine-reference/unity/modules/networking.md`, `docs/registry/architecture.yaml` |
| **Post-Cutoff APIs Used** | `NGO 2.x` `[Rpc(SendTo.*)]`, `RpcInvokePermission.Everyone`, `SendTo.SpecifiedInParams`, `RpcDelivery`, `RpcTarget.Single(..., RpcTargetUse.Temp)`, `com.unity.services.multiplayer` (`RelayService` / `MultiplayerService` / `RelayServerData`), `UnityTransport` (`SetRelayServerData`, `SetConnectionData`, `MaxPayloadSize`, `GetCurrentRtt`), `CustomMessagingManager` (`ReliableFragmentedSequenced`), `UnityEngine.Awaitable` (`destroyCancellationToken`) |
| **Verification Required** | `QQ-02`: `com.unity.netcode.gameobjects` (2.x) ve `com.unity.services.multiplayer` kurulduğunda `manifest.json` içindeki kesin paket sürümlerinin sabitlenmesi ve Unity `6000.6.11f1` **Project Auditor** çalıştırılması; `RelayService` / `AllocationUtils.ToRelayServerData` vs `MultiplayerService.Instance.CreateSessionAsync`, `RpcDelivery`, `RpcTarget.Single(Temp)`, `DeferLocal` (Listen Server re-entrancy), `UnityTransport.MaxPayloadSize` ve `60` dakikalık soak testinde Relay Join Code ömrü / UGS anonim oturum token yenilemesinin doğrulanması |

---

## ADR Dependencies

| Field | Value |
| :--- | :--- |
| **Depends On** | `ADR-0001`, `ADR-0003` *(tümü `Accepted` olmadan uygulanamaz; `ADR-0001` `.asmdef` ayrımına ve `ADR-0003` `32 B` `card_catalog_sha256` özetine dayanır)* |
| **Enables** | `ADR-0004`, `ADR-0006`, `ADR-0007`, `ADR-0008` |
| **Blocks** | Tüm çok oyunculu lobi, ağ eşitleme, savaş reaksiyon penceresi ve gecikmeli takas hikayeleri *(henüz epic/story oluşturulmadı)* |
| **Ordering Note** | `ADR-0001` kabul edilmeden `ADR-0002` kabul edilemez. `ADR-0004` (Şifreli Otomatik Kayıt) bu ADR'nin Listen Server Host düşmesinde canlı göç yapmama kararını doğrudan tamamlar. |

---

## Context

### Problem Statement
Munchkin PC `3–6` arkadaş oyuncuyu ek barındırma sunucusu maliyeti olmadan Listen Server (Host-Client) modelinde buluştururken üç kritik ağ riskini aynı anda çözmek zorundadır:
1. **Sıfır Host Ayrıcalığı & Gizli El Koruması:** Host oyunu kendi makinesinde barındırsa bile kapalı desteyi (`InDeck`), diğer oyuncuların elini (`InHand`) veya tek taraflı zaman avantajını asla elde edememelidir.
2. **Sıkı Reaksiyon Pencereleri & MTU Gerçeği:** Savaş sonu `8.0` sn müdahale (`PostCombatWindow8s`), `10.0` sn kaçış tepki penceresi (`after_escape_roll`), `150 ms` çekişme tamponu ve `<= 32768 B` kopma sonrası tam durum eşitlemesi tek paket MTU sınırını aşmadan deterministik sırayla çalışmalıdır.
3. **Kesintisiz Arkadaş Grubu Deneyimi:** Unity Relay kesintisinde Direct IP yedek bağlantısı, Wi-Fi dalgalanması (`10.0` sn heartbeat eşiği) vs kopma beklemesi (`60` sn), `vote_bot_takeover_passed` ve savaş ortası `mandatory_choice_afk_sec = 120` sn AFK oylaması zombi eş bırakmadan yönetilmelidir.

### Constraints
- `ADR-0001` (`docs/registry/architecture.yaml`): Oyun kuralları/gizlilik filtresi/RTT FIFO saf C# `Munchkin.Application.Match` içinde kalır (`noEngineReferences: true`); `NetworkManager.Singleton` ve kablo DTO'ları (`INetworkSerializable`/`FastBufferWriter`) yalnızca `Munchkin.Infrastructure.Networking` içinde kapsüllenir.
- `network-code.md`: Sunucu her oynanış durumu için tek yetkilidir; tüm ağ mesajları sürüm numaralıdır; gelen her paket boyutu ve alan aralığı okuma/tahsis öncesi doğrulanır; ağ günlükleri hız sınırlıdır; bant genişliği bütçesi izlenir.
- `modules/networking.md`: `NGO 2.x` içinde eski `[ServerRpc]`/`[ClientRpc]` yasaktır (`[Rpc(SendTo.*)]` zorunlu); standalone `com.unity.services.relay` yerine birleşik `com.unity.services.multiplayer` kullanılır.
- `game-pillars.md`: Host ayrıcalığı yoktur; yerel oyuncunun UI'ı dahi filtrelenmiş `ClientViewState` tüketir.

### Requirements
- `9` geçici teknik gereksinimi karşılamak: `TR-net-001..005 (provisional)` (`multiplayer-lobby-sync.md`) ve `TR-combat-002..005 (provisional)` (`combat-bribery.md`), ek olarak `card-deck-engine.md` el sıkışma katalog hash'i ve `[Provisional]` `delayed-trade.md` hedefli özel önizleme gereksinimleri.
- GDD formülleri: `compensated_reaction_ms`, `total_wait_before_vote_sec = 70.0` sn (`10.0 + 60`), `vote_bot_takeover_passed = (votes_for_bot > connected_voters / 2)`, `server_out_kbps` (`~26.5 KB/s` ortalama, `<= 52.5 KB/s` zirve).

---

## Decision

### 1. Taşıma & Lobi Adaptörü (`ITransportSessionConnector` — `Munchkin.Infrastructure.Networking`)
- Ağ oturumu kurulumu `Munchkin.Infrastructure.Networking` içinde **`ITransportSessionConnector`** arayüzü arkasında kapsüllenir (böylece `RelayService` / `AllocationUtils.ToRelayServerData` vs `MultiplayerService.Instance.CreateSessionAsync` farkı kurulumda tek adaptörde sabitlenir).
- **Birincil Mod (Çevrimiçi Arkadaş Lobisi — Unity Relay):** `UnityServices.InitializeAsync()` → `AuthenticationService.Instance.SignInAnonymouslyAsync()` → `RelayService.Instance.CreateAllocationAsync(maxPlayers - 1)` *(veya yeniden bağlanma boşluğu için `maxPlayers`)* → `GetJoinCodeAsync(...)` → `RelayServerData(..., "dtls")` → `UnityTransport.SetRelayServerData(...)` → `NetworkManager.StartHost()` / `StartClient()`.
- **Yedek Mod (LAN / Direct IP):** UGS erişilemez veya Join Code süresi dolmuşsa lobi ekranından tek tıkla `UnityTransport.SetConnectionData(ipAddress, port)` ile doğrudan Host/Client bağlantısına geçilir.
- `NetworkManager.Singleton`, `MatchNetworkBridge` ve tüm `INetworkSerializable` / `FastBufferWriter` kablo tipleri **yalnızca** `Munchkin.Infrastructure.Networking` içinde yaşar; `Contracts`'taki saf C# DTO'lara haritalanır.

### 2. Sürümlü İkili El Sıkışma & Koltuk Kimliği (`ConnectionApprovalCallback`)
- Bağlanan her istemci `NetworkManager.NetworkConfig.ConnectionData` içinde **`<= 128 B`** kompakt ikili `ConnectionPayload` gönderir: `ushort protocol_version` + `32 B` `card_catalog_sha256` + `16 B` `client_seat_token` (`128-bit` kriptografik `RandomNumberGenerator` ile oturum başında üretilip yalnızca o oyuncuya gizlice iletilir).
- `NetworkManager.ConnectionApprovalCallback` tüm uyuşmazlıklarda kısa yerelleştirilebilir ASCII kodları döner (`ERR_VERSION`, `ERR_CATALOG`, `ERR_FULL`, `ERR_SEAT_TOKEN` — istemci UI yerelleştirme sözlüğünden çevrilir, uzun metin gönderilmez).
- **Host Kendi Onayı & Koltuk Eşlemesi:** `ConnectionApproval = true` iken `request.ClientNetworkId == NetworkManager.ServerClientId` için Host kendini temiz onaylar; tüm oyuncular için `response.CreatePlayerObject = false` ayarlanır ve tekil sahne/sunucu nesnesi `MatchNetworkBridge` kullanılır. Yeniden bağlanmalarda NGO yeni bir `ulong ClientId` verdiğinden `Infrastructure.Networking` içindeki `SeatRegistry`, `ngoClientId ↔ SeatId` eşlemesini token ile güncelleyip eski bağlantıyı anında düşürür.

### 3. Sıfır Host Avantajı, Gizli El Filtresi & MTU/Parçalama Ayrımı
- **Gizli Kartlarda `NetworkVariable<T>` Yasağı:** `InDeck`, diğer oyuncuların `InHand` kartları ve özel takas önizlemeleri için asla `NetworkVariable<T>` kullanılmaz. Listen Server'ın yerel istemci arayüzü bile `MatchServer`'ın özel belleğini doğrudan okuyamaz; tüm istemciler gibi `PrivacyGate` tarafından filtrelenmiş `ClientViewState` deltalarını tüketir.
- **Kablo Kanalı Ayrımı (`<= 1024 B` RPC vs `<= 32768 B` Parçalı Resync):**
  - **Oynanış Komutları, Rüşvet, Sohbet & Artımlı Deltalar (`<= 1024 B` tavan):**
    - İstemci → Sunucu: `[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone, Delivery = RpcDelivery.Reliable)]` — gönderen kimliği **asla** paket gövdesinden okunmaz, yalnızca `RpcParams.Receive.SenderClientId → SeatId` ile doğrulanır. Listen Server yerel yeniden-girişim (re-entrancy) çakışmasını önlemek için `MatchServer` gelen tüm komutları komut kuyruğuna alır (+ kurulumda NGO `DeferLocal` bayrağı doğrulanır).
    - Sunucu → Açık Masa: `[Rpc(SendTo.ClientsAndHost, Delivery = RpcDelivery.Reliable)]` (`PublicTableDeltaDto` — sıfır gizli kart kimliği).
    - Sunucu → Özel El / Hedefli Takas Önizlemesi: `[Rpc(SendTo.SpecifiedInParams, Delivery = RpcDelivery.Reliable)]` + **`RpcTarget.Single(targetClientId, RpcTargetUse.Temp)`** *(geçici hedef nesnesi asla önbelleğe alınmaz)*.
  - **Kopma Sonrası Tam Durum Yeniden Eşitlemesi (`FullMatchResyncDto`, `<= max_packet_bytes = 32768`):**
    - NGO `RpcDelivery.Reliable` tek paket MTU (~`1300–1400 B`) sınırına tabi olduğundan tam durum resync'leri **`CustomMessagingManager.SendNamedMessage(..., NetworkDelivery.ReliableFragmentedSequenced)`** + yapılandırılmış `UnityTransport.MaxPayloadSize` üzerinden gönderilir *(UTP/Relay daha düşük sınır dayatırsa uygulama düzeyinde `<= 1024 B` parçalama uygulanır)*.

### 4. Monotonik Saat (`Stopwatch`), `150 ms` RTT Telafili FIFO & Sunucu Sayaçları
- **Monotonik Saat (`IMonotonicClock`):** `ReactionFifoArbiter` (`Munchkin.Application.Match`) içindeki `arrival_offset_ms` ve tüm pencere süreleri `Time.timeScale` ve NTP saat sıçramalarından tamamen bağışık **`Stopwatch.GetTimestamp()`** ile ölçülür. `IServerClock.UtcNow` yalnızca takvim/tarih bazlı kart kuralları için kullanılır.
- **`150 ms` Çekişme Hakemliği (`compensated_reaction_ms`):** `ReactionFifoArbiter` saf C# formülünü uygular: `clamp(arrival_offset_ms - min(half_rtt_ms, 150), 0, post_combat_window_sec * 1000)`. Host yerel istemcisi için `UnityTransport.GetCurrentRtt(ServerClientId)` çağrılmaz (`half_rtt_ms = 0 ms` doğrudan atanır) ancak `150 ms` (`contention_window_ms`) bekleme tamponu yine uygulanır; böylece uzak oyuncu (`half_rtt_ms <= 150`) yerel Host'a karşı haksız gecikme kaybetmez.
- **Zamanlayıcı Adaptörü (`AwaitableTimerDriver : ITimerDriver`):** `PostCombatWindow8s` (`8.0` sn), `EscapeRollWindow` (`10.0` sn), `PausedReconnectWait` (`60` sn) ve `mandatory_choice_afk_sec` (`120` sn) süreleri `IMonotonicClock` geçen süresini izleyerek taze `UnityEngine.Awaitable` + bağlı `CancellationTokenSource` + `destroyCancellationToken` ile sürülür (aynı `Awaitable` örneği asla iki kez `await` edilmez).
- **Kazanma Penceresi & Oylama Formülü:** `vote_bot_takeover_passed = (votes_for_bot > connected_voters / 2)`; eşitlikte (ör. `1/2`) veya `15` sn oylama zaman aşımında bot devralmaz (`+60` sn daha beklenir); `connected_voters == 0` iken oylama açılmaz.

### 5. Kopma, Zombi Eş Temizliği, Host Düşmesi Politikası & Güvenlik (`network-code.md`)
- **Heartbeat & Zombi Eş Temizliği:** `heartbeat_interval_sec = 1.0` (`RpcDelivery.Unreliable`) + `heartbeat_timeout_sec = 10.0` sn. `10.0` sn kalp atışı kesildiğinde `NetworkManager.DisconnectClient(staleClientId)` açıkça çağrılır ve `UnityTransport.DisconnectTimeoutMS` uyumlu ayarlanır (`30000 ms` varsayılanının zombi eş veya Relay slotu tutması önlenir).
- **Duraklatma & Yeniden Başlatma Kuralları:** Kopma anında oyun `PausedReconnectWait` (`60` sn) ile donar, tamamlanmamış `150 ms` çekişme kıyaslamaları iptal edilir (kartlar elde kalır). Dönüşte veya `TempBotControlled` devralımında normal savaş kaldığı yerden devam ederken `8.0` sn `PostCombatWindow8s` ve `10.0` sn `after_escape_roll` sayaçları **sıfırdan (`8.0` / `10.0` sn)** başlar. Geçici bot devralmış oyuncu döndüğünde botun başlattığı mevcut tek atomik hamle tamamlanır, ardından koltuk `ConnectedHuman`'a geçer ve filtrelenmiş `FullMatchResyncDto` gönderilir.
- **Canlı Host Göçü Yok (v1 Politikası):** Listen Server Host düşer veya çökerse canlı Host Migration yapılmaz; NGO oturumu sonlanır ve oyuncular `ADR-0004` kapsamındaki en güncel şifreli tur-sonu otomatik kaydıyla yeni oda açıp devam eder.
- **Paket & Hız Sınırı Güvenliği:** `FastBufferReader` her dizi/metin okumasından önce uzunluk sınırını ve `reader.TryBeginRead(...)` değerini doğrular (OOM DoS koruması); `max_chat_chars = 240`, `chat_cooldown_sec = 1.0`, `emote_cooldown_sec = 2.0` ve oynanış RPC'leri için istemci başı token-bucket hız sınırı uygulanır; ağ hataları hız sınırlı loglanır ve `OnDestroy` içinde tüm NGO/CustomMessaging geri çağrıları temizlenir (*Disable Domain Reload* güvenliği).

### Architecture Diagram

```text
  [Uzak İstemci #1..N]                 [Host Yerel İstemci UI (#8)]
         │  RPC (<=1024B) + Relay(dtls)          │  IMatchCommandGateway (Aynı Yerel Kuyruk!)
         └──────────────┬────────────────────────┘
                        ▼
  ┌─────────────────────────────────────────────────────────────────────┐
  │ Munchkin.Infrastructure.Networking (noEngineReferences: false)       │
  │  • ITransportSessionConnector (Multiplayer Services Relay / Direct) │
  │  • ConnectionApprovalCallback (<=128B İkili Payload + SeatRegistry)  │
  │  • MatchNetworkBridge ([Rpc(SendTo.*)] + CustomMessagingManager)    │
  │  • AwaitableTimerDriver (Stopwatch Monotonic Clock + CT)            │
  └──────────────────────────┬──────────────────────────────────────────┘
                             │ Saf C# DTO / Komut Kuyruğu
                             ▼
  ┌─────────────────────────────────────────────────────────────────────┐
  │ Munchkin.Application.Match (Saf C# — noEngineReferences: true)      │
  │  • MatchServer Komut Kuyruğu (Re-entrancy koruması + Rate Limit)    │
  │  • ReactionFifoArbiter (150ms RTT FIFO — Host: 0ms + 150ms Hold)     │
  │  • PrivacyGate (PublicTableDeltaDto vs PrivateHandDeltaDto Filtre)  │
  └─────────────────────────────────────────────────────────────────────┘
```

### Key Interfaces

```csharp
// Munchkin.Foundation.Contracts (Saf C# — noEngineReferences: true)
namespace Munchkin.Foundation.Contracts
{
    public interface IMonotonicClock
    {
        long CurrentTicks { get; }
        double ElapsedMillisecondsSince(long startTicks);
    }

    public interface ITransportSessionConnector
    {
        Task<SessionJoinInfo> StartHostRelayAsync(int maxConnections, CancellationToken ct);
        Task<bool> StartClientRelayAsync(string joinCode, CancellationToken ct);
        bool StartHostDirectIp(string bindIp, ushort port);
        bool StartClientDirectIp(string serverIp, ushort port);
    }
}

// Munchkin.Infrastructure.Networking (İnce NGO 2.x Adaptörü)
namespace Munchkin.Infrastructure.Networking
{
    public sealed class MatchNetworkBridge : NetworkBehaviour
    {
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone, Delivery = RpcDelivery.Reliable)]
        public void SubmitCommandServerRpc(byte[] commandPayload, RpcParams rpcParams = default) { /* SenderClientId -> SeatId, <= 1024B */ }

        [Rpc(SendTo.ClientsAndHost, Delivery = RpcDelivery.Reliable)]
        public void BroadcastPublicDeltaClientRpc(byte[] publicDeltaPayload) { /* <= 1024B, gizli kart içermez */ }

        [Rpc(SendTo.SpecifiedInParams, Delivery = RpcDelivery.Reliable)]
        public void SendPrivateDeltaClientRpc(byte[] privateDeltaPayload, RpcParams rpcParams = default) { /* RpcTarget.Single(..., Temp) */ }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone, Delivery = RpcDelivery.Unreliable)]
        public void SendHeartbeatServerRpc(uint clientSeq, RpcParams rpcParams = default) { }
    }
}
```

### Implementation Guidelines
1. **Gizli El & Host Kısıtı:** `InDeck` veya başka oyuncuların `InHand` kartları **asla** `NetworkVariable<T>` veya `PublicTableDeltaDto` ile taşınamaz; Host yerel istemci UI'ı dahi yalnızca kendi koltuğuna filtrelenmiş `PrivateHandDeltaDto` + `PublicTableDeltaDto` verisini görür.
2. **Yetkili Gönderen Doğrulaması:** Sunucu **asla** istemcinin paket içinde beyan ettiği `PlayerId`'ye güvenmez; gönderen koltuk yalnızca `RpcParams.Receive.SenderClientId → SeatRegistry` üzerinden çözülür.
3. **Kablo Boyut & Kanal Disiplini:** Tek paketlik `[Rpc]` çağrıları `<= 1024 B` altında tutulur; `<= 32768 B` (`max_packet_bytes`) tam durum eşitlemeleri yalnızca `CustomMessagingManager` (`ReliableFragmentedSequenced`) veya uygulama parçalaması ile gönderilir.
4. **`RpcTargetUse.Temp` & `FastBufferReader` Güvenliği:** `RpcTarget.Single(..., RpcTargetUse.Temp)` hedefleri **asla** alan/değişken olarak önbelleğe alınmaz (`Persistent` kullanılırsa `Dispose` zorunludur); her `FastBufferReader` okumasından önce `TryBeginRead` + boyut üst sınırı doğrulanır.
5. **Monotonik Zaman & Temizlik:** `150 ms` FIFO ve pencere süreleri `Time.timeScale` yerine `IMonotonicClock` (`Stopwatch`) ile ölçülür; `Awaitable` çağrıları her seferinde taze örnek + `destroyCancellationToken` taşır; `OnDestroy` içinde tüm NGO/CustomMessaging geri çağrıları çözülür (*Disable Domain Reload* uyumu).

---

## Alternatives Considered

### Alternative 1: Üçüncü Parti Ağ Kütüphanesi (Mirror / Fish-Net) + Özel Dedicated Server
- **Description:** NGO 2.x yerine Mirror/Fish-Net kullanmak ve lobi/maçlar için merkezi dedicated sunucu kümesi barındırmak.
- **Pros:** Olgun topluluk ekosistemi; dedicated sunucuda Host oyuncunun makinesinin kapanma riski olmaz.
- **Cons:** Unity 6 resmi `com.unity.services.multiplayer` / *Try Relay in Editor* hattından kopar; arkadaş grubu oyunu için süresiz sunucu barındırma maliyeti ve operasyon yükü getirir.
- **Rejection Reason:** `game-pillars.md` ve `multiplayer-lobby-sync.md` içinde seçilen sıfır barındırma maliyetli arkadaş grubu Listen Server + Unity Relay Join Code mimarisiyle uyumsuz olduğu için reddedildi.

### Alternative 2: Filtresiz `NGO NetworkVariable<T>` Tam Durum Replikasyonu
- **Description:** Tüm oyuncu ellerini, kapalı desteleri ve masa durumunu standart `NetworkVariable<T>` / `NetworkList<T>` alanlarıyla tüm eşlere otomatik eşitlemek.
- **Pros:** Daha az özel RPC ve delta serileştirme kodu.
- **Cons:** `NetworkVariable<T>` varsayılan olarak bağlı tüm istemcilere (ve Host yerel sürecine) aynı veriyi eşitler; kapalı destelerin ve rakiplerin gizli ellerinin sızmasına (veya bellek okuma hilesine) zemin hazırlar.
- **Rejection Reason:** `game-pillars.md` Anti-Pillar #1 (sıfır Host avantajı & tam gizli el koruması) ilkesini doğrudan ihlal ettiği için reddedildi.

---

## Consequences

### Positive
- Host dahil hiçbir istemci `InDeck` veya rakip `InHand` kartlarını ağ üzerinden almaz.
- `ReactionFifoArbiter` ve `PrivacyGate` saf C# (`Munchkin.Application.Match`) içinde kaldığı için ağ paketi göndermeden EditMode'da yüzlerce eşzamanlı yarış ve sızıntı testi koşturulabilir.
- Küçük `<= 1024 B` RPC kanalı ile `<= 32768 B` parçalı resync kanalının ayrılması büyük yeniden bağlanma paketlerinin güvenilirliğini garanti eder.
- `10.0` sn kopmada `DisconnectClient` ve uyumlu `DisconnectTimeoutMS` zombi eşleri temizleyerek arkadaşların hızlıca geri dönmesini sağlar.

### Negative
- Özel filtreli `PublicTableDeltaDto` / `PrivateHandDeltaDto` + `CustomMessagingManager` parçalama kodu, düz `NetworkVariable<T>` kullanımına kıyasla daha fazla ilk kurulum kodu gerektirir.
- Listen Server Host düştüğünde canlı göç olmadığı için oyuncuların `ADR-0004` otomatik kaydından yeni lobi kurup geri katılması gerekir.

---

## Risks
1. **NGO 2.x / `com.unity.services.multiplayer` Kesin API Farkları (`QQ-02`):** Paketler henüz `manifest.json`'a kurulmadığından `AllocationUtils.ToRelayServerData` vs `MultiplayerService.Instance.CreateSessionAsync`, `RpcDelivery`, `RpcTarget.Single(Temp)`, `DeferLocal` ve `UnityTransport.MaxPayloadSize` derleme anında doğrulanmalıdır → **Azaltma:** `ITransportSessionConnector` adaptörü arkasında izole edildi ve kurulum sonrası **Project Auditor** kapısı zorunlu kılındı.
2. **Uzun Maçlarda Relay Join Code & UGS Token Ömrü:** `30–60+` dakikalık maçların sonunda kopan bir oyuncu Join Code süresi dolmuşsa geri bağlanamayabilir → **Azaltma:** `60` dk soak testinde Join Code / UGS anonim oturum ömrü doğrulanacak ve Direct IP yedeği her zaman hazır tutulacaktır.
3. **Listen Server Yerel RPC Re-entrancy Bozulması:** Host kendi UI'ından senkron RPC attığında komut sırası karışabilir → **Azaltma:** `MatchServer` gelen her komutu önce kuyruğa alır (tek iş parçacıklı sıralı yürütme) + kurulumda `DeferLocal` davranışı test edilir.
4. **Hatalı/Kötü Niyetli Paketle OOM Saldırısı:** `FastBufferReader` içinde kontrolsüz dizi tahsisi → **Azaltma:** `<= 1024 B` RPC tavanı, `<= 32768 B` resync tavanı, `TryBeginRead` ön kontrolü ve istemci başı token-bucket hız sınırı zorunludur.

---

## GDD Requirements Addressed

| GDD System | Requirement | How This ADR Addresses It |
| :--- | :--- | :--- |
| `multiplayer-lobby-sync.md` | `TR-net-001..005 (provisional)`: Tarafsız `MatchServer` & gizli el filtresi, Unified Relay + Direct IP, `150 ms` `compensated_reaction_ms`, sunucu saati, `10s+60s` kopma & `120s` AFK `vote_bot_takeover_passed`, `server_out_kbps` & paket güvenliği | `PrivacyGate`, `ITransportSessionConnector` (Relay `dtls` / Direct IP), `ReactionFifoArbiter` (`Stopwatch` monotonik saat), `IServerClock.UtcNow`, `DisconnectClient`, hız sınırı ve kanal boyut tavanlarıyla eksiksiz karşılar |
| `combat-bribery.md` | `TR-combat-002..005 (provisional)`: Açık rüşvet, *Cezbedici Dizlikler*, `allow_helper_bailout_escape` ikamesi, `PostCombatWindow8s` (`8.0` sn kopmada sıfırlama), `EscapeRollWindow` (`10.0` sn) & sunucu zarı | Eşzamanlı rüşvet/müdahale komutlarını `SendTo.Server` + `150 ms` RTT FIFO kuyruğundan geçirir, `AwaitableTimerDriver` ile `8.0` sn / `10.0` sn sayaçlarını yönetip kopmada sıfırlar |
| `card-deck-engine.md` | El sıkışmada katalog hash doğrulaması (`card_catalog_sha256`), `contention_window_ms = 150`, `InDeck`/`InHand` gizliliği & `post_combat_window_sec = 8.0` | `<= 128 B` ikili `ConnectionPayload` ile katalog uyuşmazlıklarını `ERR_CATALOG` koduyla reddeder ve bölge/zamanlama deltalarını `PrivacyGate` ile süzer |
| `delayed-trade.md` `[Provisional]` | Takas yapan yalnızca iki oyuncuya özel gizli el kartı önizlemesi | `[Rpc(SendTo.SpecifiedInParams)]` + geçici `RpcTarget.Single(targetClientId, RpcTargetUse.Temp)` ile yalnızca ilgili iki koltuğa teslim eder |

---

## Performance Implications
- **CPU:** Sabit `1.0` sn heartbeat ve olay odaklı (delta-based) RPC ile çerçeve başına sıfıra yakın ağ CPU yükü; `FastBufferReader` tahsis öncesi sınır kontrolleri.
- **Memory:** `RpcTargetUse.Temp` hedefleri tek kullanımlıktır; `PublicTableDeltaDto` / `PrivateHandDeltaDto` yalnızca değişen delta alanlarını taşır.
- **Load Time:** Lobi başlatmada UGS anonim oturum + Relay tahsisi tek seferlik asenkron `Awaitable` gecikmesi (`~200–800 ms`) ekler; başarısızlıkta anlık Direct IP yedeği açılır.
- **Network (`server_out_kbps`):** `1.0` sn `Unreliable` heartbeat (`~0.3 KB/s`), delta RPC (`~4.0 KB/s`) ve hız sınırlı sohbet/emote (`~1.0 KB/s`) ile `3` oyuncuda `~10.6 KB/s`, `6` oyuncuda ortalama `~26.5 KB/s` ve zirve yükte `<= 52.5 KB/s` (`~420 kbps`) bant genişliğinde kalır.

---

## Migration Plan
Yeşil alan (greenfield) projesidir (`unity-game/Packages/manifest.json` içinde henüz `NGO 2.x` ve `Multiplayer Services` kurulu değildir). Paketler kurulurken exact sürümler `VERSION.md` ve `manifest.json`'a işlenecek, `MatchNetworkBridge` ve `ITransportSessionConnector` `Munchkin.Infrastructure.Networking` altına yazılacaktır.

---

## Validation Criteria
1. Paket kurulumundan sonra `Unity 6000.6.11f1` **Project Auditor** sıfır kullanımdan kalkmış ağ API uyarısı (`[ServerRpc]`/`[ClientRpc]`/`Relay` eski API'leri yok) ile geçer.
2. EditMode `Munchkin.Tests.EditMode` testleri ağ açmadan `ReactionFifoArbiter` (`0 ms` Host vs `60 ms` `half_rtt_ms` uzak oyuncu `150 ms` yarışı) ve `PrivacyGate` (`InDeck` + rakip `InHand` sıfır sızıntı) testlerini geçirir.
3. Çoklu eş (Listen Server + uzak istemci) entegrasyon testinde hatalı `protocol_version` / katalog hash'i `ERR_VERSION` / `ERR_CATALOG` ile reddedilir; `10.0` sn kopmada `DisconnectClient`, `60` sn sonrası eşitlikte `+60` sn bekleme ve geri dönüşte `8.0` sn / `10.0` sn sıfırlaması doğrulanır.
4. `6` oyunculu yoğun savaş/reaksiyon yükünde sunucu çıkış trafiği `<= 52.5 KB/s` tavanı altında ve `max_packet_bytes = 32768` sınırı içinde ölçülür; *Disable Domain Reload* PlayMode yeniden başlatmalarında sıfır sızan NGO geri-çağrısı doğrulanır.

---

## Related
- [ADR-0001: Saf C# Çekirdek vs Unity Derleme Sınırları & IDomainEventBus](adr-0001-pure-csharp-core-asmdef-event-bus.md)
- [Master Architecture v1](architecture.md) · [Architecture Stances Registry](../registry/architecture.yaml)
- [Unity 6000.6.11f1 Networking Module Reference](../engine-reference/unity/modules/networking.md) · [Version Reference](../engine-reference/unity/VERSION.md)
- [Multiplayer & Lobby Sync GDD](../../design/gdd/multiplayer-lobby-sync.md) · [Combat & Bribery GDD](../../design/gdd/combat-bribery.md) · [Card & Deck Engine GDD](../../design/gdd/card-deck-engine.md)
