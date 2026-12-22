# Unity 6 (`6000.6.11f1`) — Güncel En İyi Uygulamalar

> **Son doğrulama (Last verified)**: 2026-12-16

## 1. Saf C# Yetkili Çekirdek + İnce Unity Adaptörü
- Deterministik Munchkin oyun kurallarını (`CardDeckEngine`, `TurnStateMachine`, `CharacterEquipment`, `CombatBriberyEngine`, `SeededRng`) `UnityEngine` bağımlılığı olmayan saf C# derlemelerinde (`.asmdef`) tutun.
- Bu yaklaşım anlık NUnit EditMode birim testleri (`tests/unit/`), CoreCLR-uyumlu sıfır serileştirme döngüsü ve `MatchServer` ile Yapay Zeka Botları arasında birebir aynı kural motorunu garanti eder.

## 2. `Awaitable` ile Asenkron Akış
- Ana iş parçacığındaki sunum ve ağ beklemeleri için Unity 6 `Awaitable` yapısını tercih edin (`Awaitable.NextFrameAsync()`, `Awaitable.WaitForSecondsAsync(...)`, `Awaitable.FixedUpdateAsync()`).
- **Kritik güvenlik kuralı:** `Awaitable` nesneleri dahili olarak havuzlanır — **aynı `Awaitable` örneğini asla iki kez `await` etmeyin** (tanımsız davranış/kilitlenme oluşturur). `MonoBehaviour` bağlı beklemelerde daima `destroyCancellationToken` geçin.

## 3. Ağ Yetkisi & Gizli El Koruması (`NGO 2.x`)
- Birleşik `[Rpc(SendTo.*)]` özniteliklerini ve sunucu taraflı istemci başına filtrelenmiş durum deltalarını (`SendTo.SpecifiedInParams` / hedefli `RpcParams`) kullanarak `InDeck` ve diğer oyuncuların `InHand` kartlarının asla yetkisiz istemcilere veya Host yerel görünümüne sızmamasını sağlayın.
- `UnityTransport` üzerinde birincil yol olarak `Relay Unity Transport` (`dtls`), yedek yol olarak ise LAN/çevrimdışı arkadaş oturumları için Direct IP bağlantısını destekleyin.

## 4. URP RenderGraph & Effekseer
- URP **RenderGraph** yolunu native olarak açık tutun (üçüncü parti bir eklenti kırılmadıkça Compatibility Mode açmayın).
- Yerel doğrulama: `org.effekseer.effekseerforunity` (`EffekseerURPRenderPassFeature.cs:234`) zaten `RecordRenderGraph` metodunu geçersiz kılmaktadır.
- 2.5D masaüstü ışıklandırma ve VFX geçişlerini profillerken **RenderGraph Viewer** aracını kullanın.

## 5. Veri Odaklı `snake_case` JSON Sözleşmesi
- Proje veri kuralları (`data-files.md`) gereği tüm kart/ayar JSON anahtarları `snake_case` kalır.
- İç içe sözlükler ve polimorfik kart efektleri için `JsonUtility` yerine aktarım sınırı DTO'ları / `SnakeCaseNamingStrategy` ile `Newtonsoft.Json` (`com.unity.nuget.newtonsoft-json`) kullanın.

## 6. Arayüz & Girdi Mimarisi
- Katman başına tek ve net bir arayüz yığını seçin (ör. Lobi, HUD, Rüşvet/Reaksiyon pencereleri için Unity 6 çalışma zamanı veri bağlamalı **UI Toolkit** veya izole **uGUI** — kesin seçim ADR ile kilitlenecektir); 2.5D masa kartları (`Equipped` dik vs `90°` yatay `InBackpack`) ve Sculta 3D zarları ise 3D dünya uzayında yaşar.
- Paket kurulumundan sonra Unity `6000.6.11f1` içinde **Project Auditor** çalıştırarak eski API uyarılarını erken yakalayın.
