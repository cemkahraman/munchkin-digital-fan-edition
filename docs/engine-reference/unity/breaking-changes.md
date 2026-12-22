# Unity 6 (`6000.0 → 6000.6`) — Kırıcı Değişiklikler (Breaking Changes)

> **Son doğrulama (Last verified)**: 2026-12-16 · **Hedef**: Unity `6000.6.11f1` (PC / Windows)

## `6000.0 → 6000.6` Çekirdek & C# Kodlama

1. **Eski `Unity.Hierarchy` API'leri Artık Derleme Hatası Verir (`6000.6`):**
   - `6.0`, `6.3` ve `6.5` sürümlerinde eski (obsolete) işaretlenen API'ler `6000.6` ile uyarı yerine doğrudan **derleme hatası** üretir (ör. `Hierarchy.GetAllNodeTypeHandlersBase()` yerine `EnumerateNodeTypeHandlersBase()` kullanılmalıdır).
2. **Döngüsel Değer-Tipi Serileştirme Sıkılaştırması (`6000.6`):**
   - `[SerializeReference]` kullanılmadan doğrudan veya karşılıklı referans döngüsü içeren yapılar CoreCLR hazırlığı kapsamında katı serileştirme/derleme engellerine takılır. Kart ve maç çalışma zamanı durumu, döngüsel grafik gerektiren yerlerde Unity Inspector serileştirmesinden ayrıştırılmış saf C# modellerinde tutulmalıdır.
3. **Shader Derleyici Pragma Değişikliği (`6000.6`):**
   - `#pragma enable_d3d11_debug_symbols` ve `#pragma enable_ray_tracing_shader_debug_symbols` kaldırılma sürecindedir → bunun yerine birleşik `#pragma enable_debug_symbols` kullanılmalıdır.
4. **Package Manager Eski Paket Zorlaması (`6000.6`):**
   - Yaşam döngüsü sonuna ulaşmış paketler için Package Manager doğrudan **Deprecated packages** uyarısı gösterir.
5. **Fizik Hız Özelliği Yeniden Adlandırıldı (`6000.0+`):**
   - `Rigidbody.velocity` ve `Rigidbody2D.velocity` kaldırılmıştır/derleme hatası verir → **`Rigidbody.linearVelocity`** ve **`Rigidbody2D.linearVelocity`** kullanılmalıdır.
6. **DOTS / Entities (Bilgi Amaçlı — Munchkin PC'de Kullanılmıyor):**
   - Ayrı `Entities Hierarchy` penceresi ve yönetilen (managed) bileşenler `6000.6`'da kullanımdan kaldırılmıştır.
7. **Android OpenGLES 3.0 Desteği Kaldırıldı (`6000.6`, en az OpenGLES 3.1):**
   - Hedef platform PC (`platform.target: pc`) olduğundan kapsam dışıdır; kayıt amaçlı eklenmiştir.

## Ağ & Çok Oyunculu (`NGO 2.x` + `Multiplayer Services`)

- Eski `[ServerRpc]` / `[ClientRpc]` öznitelikleri ve `requireOwnership` parametresi NGO 2.x içinde kullanımdan kaldırılmıştır → yerine birleşik **`[Rpc(SendTo.*)]`** ve `InvokePermission = RpcInvokePermission.*` gelmiştir.
- Bağımsız `com.unity.services.relay` paketi yerine birleşik **`com.unity.services.multiplayer`** SDK kullanılır (`RelayServerData(allocation, "dtls")` oluşturularak `UnityTransport.SetRelayServerData(...)` metoduna verilir).

## Görüntüleme, Arayüz & Girdi (`URP` + `UI Toolkit` + `Input System`)

- **URP RenderGraph** varsayılan görüntüleme mimarisidir; eski `ScriptableRenderPass` içinde manuel `CommandBuffer` / `RTHandle` yönetimi uyarı ve hatalara yol açar.
- **URP içinden uGUI Ayrıştırması:** Yeni Unity 6.x ara sürümleri eski uGUI bağımlılıklarını çekirdek URP içinden temizlemektedir.
- **UI Toolkit Özel Kontrolleri & Raycasting:** Eski reflection tabanlı özel UXML öznitelikleri derlenmez; `uGUI` ve `UI Toolkit` eşgüdümsüz karıştırıldığında `InputSystemUIInputModule` ve `PanelSettings` üzerinden tıklama kaçması (fall-through) veya çift gezinme tetiklenmesi yaşanır.

## Kaynak Eksikleri
- `NOT SOURCEABLE` — Genel `6000.6` sürüm notları dışında tekil `6000.6.11f1` yamasına özel kırıcı değişiklikler; paket kurulumu sonrası Unity Editor içinde **Project Auditor** ile doğrulanmalıdır.
