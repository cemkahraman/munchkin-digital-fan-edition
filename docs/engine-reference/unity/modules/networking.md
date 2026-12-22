# Unity 6 Modül Referansı — Ağ & Çok Oyunculu (`NGO 2.x` + `Multiplayer Services`)

> **Son doğrulama (Last verified)**: 2026-12-17 · **Risk Düzeyi**: HIGH

## Kurulu Paketler (`unity-game/Packages/manifest.json` & `packages-lock.json`)
1. `com.unity.netcode.gameobjects@2.14.0` (NGO `2.x`)
2. `com.unity.services.multiplayer@2.5.1` (Birleşik Oturum / Relay SDK — bağımsız `com.unity.services.relay` paketinin yerini alır)
3. `com.unity.transport@6.6.0` (NGO/Multiplayer geçişli kilidi; `UnityTransport` bileşenini sağlar)

## Munchkin PC İçin Gerekli Taşıma Modları (`multiplayer-lobby-sync.md`)
- **Birincil (Çevrimiçi Arkadaş Lobisi — Unity Relay):** `UnityServices.InitializeAsync()` → `AuthenticationService.Instance.SignInAnonymouslyAsync()` → `RelayService.Instance.CreateAllocationAsync(maxConnections)` → `GetJoinCodeAsync(...)` → `new RelayServerData(allocation, "dtls")` → `UnityTransport.SetRelayServerData(relayServerData)` → `NetworkManager.Singleton.StartHost()` / `StartClient()`.
- **Yedek (LAN / Direct IP):** UGS erişilemediğinde veya oyuncular Direct IP seçtiğinde Relay tahsisi olmadan `UnityTransport.SetConnectionData(ipAddress, port)` ile doğrudan bağlantı.

## NGO 2.x Birleşik RPC Kalıpları
- İstemciden Sunucuya aksiyon isteği (açık savaş ve reaksiyon kuyruğunda sahip olmayan oyuncular da gönderebilir):
  ```csharp
  [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
  public void SubmitCardActionServerRpc(CardActionDto action, RpcParams rpcParams = default) { }
  ```
- Sunucudan Belirli İstemciye gizli el / özel durum (Host veya rakip sızıntısı sıfır):
  ```csharp
  [Rpc(SendTo.SpecifiedInParams)]
  public void SendPrivateHandClientRpc(PrivateHandDeltaDto delta, RpcParams rpcParams = default) { }
  ```
- Sunucudan Tüm İstemcilere açık masa durumu:
  ```csharp
  [Rpc(SendTo.ClientsAndHost)]
  public void BroadcastTableDeltaClientRpc(PublicTableDeltaDto delta) { }
  ```

## Yerel Test & Kaynak Notu
- Unity 6 `NetworkManager` denetçisi, derleme almadan yerel çoklu eş testi için **Try Relay in the Editor** seçeneğini destekler.
- Kesin paket sürümleri `2026-12-17` tarihinde `unity-game/Packages/manifest.json` ve `packages-lock.json` üzerinden doğrulanarak sabitlenmiştir (`com.unity.netcode.gameobjects@2.14.0`, `com.unity.services.multiplayer@2.5.1`, `com.unity.transport@6.6.0`).
