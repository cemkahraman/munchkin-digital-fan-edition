# Unity — Sürüm Referansı

> **Son doğrulama (Last verified)**: 2026-12-17

| Alan | Değer |
| :--- | :--- |
| **Motor Sürümü** | `6000.6.11f1` (`6000.6.11f1 (34837772f4f8)`) |
| **Proje Sabitleme Tarihi** | 2026-12-16 |
| **Sabitleme Anında Kurulu Sürüm** | `6000.6.11f1 (34837772f4f8)` (`unity-game/ProjectSettings/ProjectVersion.txt` dosyasından doğrulandı) |
| **Dil & İşleme Hattı (Render Pipeline)** | `C#` · `URP` (`project.yaml`) |
| **LLM Bilgi Kesim Noktası** | Unity 6.0 / erken 6.x (kesim sonrası aralık: `6000.1` → `6000.6`) |
| **Genel Risk Düzeyi** | **HIGH** — Unity `6000.6`, kesim sonrası API kaldırmaları, NGO 2.x RPC sözdizimi, birleşik Multiplayer Services SDK ve varsayılan URP RenderGraph mimarisi içerir |

## Kurulu Paket Durumu (`unity-game/Packages/manifest.json` & `packages-lock.json`)

- **Kurulu & Kilitli (`2026-12-17` doğrulandı):**
  - `com.unity.render-pipelines.universal@17.6.0` (URP native RenderGraph — `6000.6` sürümünde Compatibility Mode kaldırılmıştır; `MunchkinURPAsset.asset`: HDR Off, MSAA `2x`, Opaque/Depth Off, SRP Batcher On, Shadow Distance `25`; `GraphicsSettings` & `QualitySettings` atanmış)
  - `com.unity.netcode.gameobjects@2.14.0` (`NGO 2.x`)
  - `com.unity.services.multiplayer@2.5.1` (Birleşik Relay / Multiplayer Services SDK)
  - `com.unity.transport@6.6.0` (geçişli kilit)
  - `com.unity.inputsystem@1.20.2` (`activeInputHandler: 1`)
  - `com.unity.ugui@2.6.0` (yalnızca `EventSystem` / `InputSystemUIInputModule` derleme bağımlılığı için; sahnede çalışma zamanı uGUI yok)
  - `com.unity.nuget.newtonsoft-json@3.2.2` (`Library/PackageCache` altında `Runtime/Newtonsoft.Json.dll` ve `AOT/Newtonsoft.Json.dll` doğrulandı)
  - `com.unity.test-framework@1.8.0`
  - `org.effekseer.effekseerforunity@1.80.8` (`EffekseerURPRenderPassFeature` `MunchkinURPAsset_Renderer.asset` üzerinde ekli; `EffekseerSettings.asset`: `RendererType = Unity`, `enableURPRasterPass = 1`, `enableDistortion = 0`, `enableDepth = 0`, `DoStartNetworkAutomatically = 0`, `effectInstances = 2048`, `maxSquares = 2048` ve `PlayerSettings.preloadedAssets` içinde)
  - `com.unity.ide.rider@3.1.0`, `com.unity.ide.visualstudio@2.0.26` ve yerleşik `com.unity.modules.*` modülleri
- **Doğrulanmış `ProjectSettings.asset` Kilitleri:** `companyName: EbenCem Studio`, `productName: Munchkin PC`, `m_ActiveColorSpace: 1` (`Linear`), `runInBackground: 1`, `apiCompatibilityLevel: 6` (`.NET Standard 2.1`), `activeInputHandler: 1` (`Input System Package (New)`).
- **Planlanan (henüz `manifest.json`'a eklenmedi):** Yok (`QQ-02` paket kurulumu tamamlandı; Unity Editör'de isteğe bağlı **Project Auditor** çalıştırılabilir).

## Alan Bazlı Risk Matrisi

| Motor Alanı | Risk | Etkilenen Munchkin PC Sistemleri |
| :--- | :--- | :--- |
| Ağ & Çok Oyunculu (`NGO 2.x` + `Multiplayer Services`) | **HIGH** | `#2 Multiplayer`, `#3 Turn`, `#5 Combat`, `#6 Delayed Trade` |
| Görüntüleme (`URP RenderGraph` + `Effekseer`) | **HIGH** | `#8 2.5D Tabletop, 3D Dice & VFX` |
| Arayüz & Girdi (`UI Toolkit` / `uGUI` / `InputSystem`) | **HIGH** | `#8 Tabletop`, `#1–#5` HUD/Menüler |
| Fizik & Çekirdek C# (`linearVelocity`, `Awaitable`, serileştirme) | **MEDIUM** | `#8` 3D Zar Fiziği, `#1–#5` Çalışma Zamanı & Sayaçlar |
| Saf C# Simülasyon, JSON DTO, Ses | **LOW** | `#1`, `#3`, `#4`, `#5`, `#9`, `#10` |

## Kaynak Doğrulama & Eksikler

- Unity `6000.6` ana kırıcı değişiklikleri, NGO 2.x, Birleşik Multiplayer Services, URP RenderGraph, `Rigidbody.linearVelocity` ve `Awaitable` bilgileri 2026-12-16 tarihinde resmi Unity dokümantasyon arama özetlerinden doğrulandı.
- `NOT SOURCEABLE` — `6000.6.11f1` tekil yama sürümüne (`.11f1` fark listesine) ait yama düzeyi hata düzeltme listesi genel `6000.6` sürüm özetlerinde yer almamaktadır; paketler kurulduktan sonra Unity `6000.6.11f1` Editor içindeki yerleşik **Project Auditor** çalıştırılarak yama düzeyi uyarılar doğrulanmalıdır.
