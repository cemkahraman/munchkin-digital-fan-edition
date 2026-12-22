# ADR-0001: Saf C# Çekirdek vs Unity Derleme Sınırları (.asmdef) & IDomainEventBus

## Status
Accepted

## Date
2026-12-16

## Last Verified
2026-12-17

## Decision Makers
Kullanıcı + Antigravity (`unity-specialist` doğrulamalı; `TD-ADR skipped — Solo/Lean mode`)

## Summary
Munchkin PC'nin tüm deterministik kart, tur, karakter/ekipman, savaş ve maç orkestrasyon kurallarını `UnityEngine` bağımlılığı olmayan (`noEngineReferences: true`) tek yönlü saf C# `.asmdef` derlemelerine ayırır; sistemler arası gevşek bağlantıyı ise kutulama (boxing) yapmayan, sıfır tahsisli ve örnek bazlı `IDomainEventBus` üzerinden kurar. Böylece NUnit EditMode testleri PlayMode açılmadan milisaniyeler içinde deterministik çalışır, `6000.6` döngüsel serileştirme kısıtları önlenir, UI oyun durumuna doğrudan dokunamaz ve `MatchServer` ile AI Bot birebir aynı kural çekirdeğini paylaşır.

---

## Engine Compatibility

| Field | Value |
| :--- | :--- |
| **Engine** | `Unity 6000.6.11f1` (`C#`, `URP`) |
| **Domain** | `Core` |
| **Layer** | `Foundation` |
| **Knowledge Risk** | `MEDIUM` *(Core/Foundation `.asmdef` ve saf C# kapsamı içindir; `HIGH` riskli `NGO 2.x` / `Multiplayer Services` detayları `ADR-0002`'ye ayrılmıştır)* |
| **References Consulted** | `docs/engine-reference/unity/VERSION.md`, `docs/engine-reference/unity/breaking-changes.md`, `docs/engine-reference/unity/deprecated-apis.md`, `docs/engine-reference/unity/current-best-practices.md` |
| **Post-Cutoff APIs Used** | Saf C# `.asmdef` derlemeleri içinde yok (`noEngineReferences: true`); ince Unity adaptörlerinde Unity 6 `UnityEngine.Awaitable` (`destroyCancellationToken` zorunlu) ve `6000.6` döngüsel değer-tipi serileştirme / `Unity.Hierarchy` derleme hatası kısıtlarından tam izolasyon |
| **Verification Required** | Paketler kurulduktan sonra Unity `6000.6.11f1` Editor içinde **Project Auditor** çalıştırılması; `com.unity.test-framework` kurulduğunda `Munchkin.Tests.EditMode.asmdef` (`UNITY_INCLUDE_TESTS`) test keşfinin doğrulanması; `com.unity.nuget.newtonsoft-json` için `Munchkin.Foundation.Data.asmdef` `precompiledReferences` ve ilk IL2CPP PC derlemesinde `[Preserve]` / `link.xml` kontrolü |

---

## ADR Dependencies

| Field | Value |
| :--- | :--- |
| **Depends On** | None |
| **Enables** | `ADR-0002`, `ADR-0003`, `ADR-0004`, `ADR-0005`, `ADR-0006`, `ADR-0007`, `ADR-0008` |
| **Blocks** | Tüm `Foundation` ve `Core` kodlama hikayeleri *(henüz epic/story oluşturulmadı; kodlama öncesi `Accepted` yapılması zorunludur)* |
| **Ordering Note** | `ADR-0001` kabul edilmeden hiçbir `Foundation`/`Core` hikayesi başlatılmaz. Bu karar ayrıca `architecture.md` (v1) içinde `Foundation.Networking` altında özetlenen `MatchServer` orkestrasyonunu bağımlılık tersine dönmesini önlemek amacıyla **`Munchkin.Foundation.Contracts`** (saf arayüzler), **`Munchkin.Application.Match`** (saf C# `MatchServer` + gizli el filtresi + RTT FIFO) ve ince **`Munchkin.Infrastructure.Networking`** (`NGO 2.x` adaptörü) olarak netleştirir (`architecture.md` sonraki sürümde hizalanacaktır). |

---

## Context

### Problem Statement
Munchkin PC; `276` kartlık (`168` Temel + `108` Deli Balta) veri odaklı bir deste motoru, `5` fazlı tur makinesi, karmaşık ekipman/*Hamal*/*Hile*/*Lanetli Zamazingo* kuralları, açık rüşvet ve çoklu zamanlama penceresi (`PostCombatWindow8s`, `EscapeRollWindow`, `anytime_exile_cancel`) içeren yüksek doğruluk gerektiren bir masaüstü uyarlamasıdır. Tüm bu kurallar doğrudan Unity `MonoBehaviour` veya `ScriptableObject` bileşenlerinin içine gömülürse:
1. Birim testler PlayMode / NetworkManager sahne başlatma maliyeti yüzünden yavaşlar ve kırılganlaşır.
2. Unity `6000.6` ile CoreCLR hazırlığı kapsamında sıkılaşan döngüsel değer-tipi serileştirme engelleri kart/maç grafiğinde derleme sorunları çıkarır.
3. Sunum katmanı (`#8` UI/2.5D masa) ile yetkili sunucu mantığı (`#2` `MatchServer`) arasındaki sınır erir ve UI'dan doğrudan oyun durumu değiştirme riski doğar.

### Constraints
- Tüm kod kökü `unity-game/Assets/Scripts/` altında yaşar; testler `unity-game/Assets/Tests/EditMode/` altında tanımlanır.
- `gameplay-code.md`: Oyun durumu için statik singleton yasaktır (bağımlılık enjeksiyonu zorunludur); oynanış kodundan UI'a doğrudan referans yasaktır.
- `engine-code.md`: Sıcak yollarda (olay yayını dahil) sıfır bellek tahsisi; katı bağımlılık yönü (`Engine <- Gameplay`).
- `ui-code.md`: UI oyun durumuna asla sahip olamaz veya doğrudan değiştiremez; yalnızca olay dinler ve komut gönderir.
- `scene-files.md`: Sahne/varlık düzeni bozulmaz; Unity `.meta` / GUID değerleri uydurulmaz.

### Requirements
- `12` çekirdek geçici teknik gereksinimi (`TR-card-002`, `TR-card-003`, `TR-turn-001..004`, `TR-char-001..005`, `TR-combat-001`) motor bağımsız saf C# ile karşılamak.
- Gizli el filtresi ve `150 ms` RTT telafili FIFO hakemliği dahil sunucu kurallarını `NGO 2.x` ağı kurmadan saniye altı NUnit EditMode testleriyle doğrulamak.
- Sıfır `UnityEngine` bağımlı katmanlar arasında tek yönlü, döngüsüz `.asmdef` derleme sınırları kurmak.

---

## Decision

### 1. Tek Yönlü `.asmdef` Derleme Sınırları (`unity-game/Assets/Scripts/` & `Tests/EditMode/`)
1. **`Munchkin.Foundation.Contracts.asmdef`** (`noEngineReferences: true`)
   - Sahip oldukları: `IDomainEventBus`, `DomainEventHandler<TEvent>`, `EventSubscription`, temel değer-tipi kimlikler (`PlayerId`, `CardInstanceId`, `CardZone`, `TurnPhase`), değişmez `readonly struct` alan olayları, `IMatchCommandGateway`, `ITimerDriver` ve salt okur `ClientViewState` DTO sözleşmeleri.
2. **`Munchkin.Foundation.Data.asmdef`** (`noEngineReferences: true`, `overrideReferences: true`, `precompiledReferences: ["Newtonsoft.Json.dll"]`, refs: `Contracts`)
   - Sahip oldukları: `snake_case` JSON yükleyici ve wire-format DTO sınırları (`Newtonsoft.Json.dll` bağımlılığı yalnızca burada izole edilir).
3. **`Munchkin.Foundation.Cards.asmdef`** (`noEngineReferences: true`, refs: `Contracts`)
   - Sahip oldukları: `ICardDeckEngine`, deterministik `SeededRng`, kart bölge geçiş makinesi, `8` zamanlama penceresi yasallığı (`anytime_exile_cancel` & ölü oyuncu engeli dahil) ve `effective_card_bonus` hesabı.
4. **`Munchkin.Core.Turn.asmdef`** (`noEngineReferences: true`, refs: `Contracts`, `Cards`)
   - Sahip oldukları: `ITurnStateMachine`, `IWinConditionEvaluator`, `DeathLooting` durum yönetimi.
5. **`Munchkin.Core.Character.asmdef`** (`noEngineReferences: true`, refs: `Contracts`, `Cards`, `Turn`)
   - Sahip oldukları: `ICharacterEquipmentService`, cinsiyet/ırk/sınıf, yuva ve `90° InBackpack`, *Hamal*, *Hile*, `item_enhancer` ve *Lanetli Zamazingo* (çalınma/ölümde temizlenir; mekanik geri-takas engeli yok — `ADR-0007`) kuralları.
6. **`Munchkin.Feature.Combat.asmdef`** (`noEngineReferences: true`, refs: `Contracts`, `Cards`, `Turn`, `Character`) *(gelecek Feature modülleri: `Munchkin.Feature.Trade`, `Munchkin.Feature.Economy`, `Munchkin.Feature.AI` da `noEngineReferences: true` kullanacaktır)*
   - Sahip oldukları: `ICombatBriberyEngine`, açık rüşvet, *Cezbedici Dizlikler*, *Truva Atı*, `PostCombatWindow8s` / `EscapeRollWindow` kural durumları (`ITimerDriver` arayüzü üzerinden soyutlanmış).
7. **`Munchkin.Application.Match.asmdef`** (`noEngineReferences: true`, refs: `Contracts`, `Cards`, `Turn`, `Character`, `Combat`, gelecekte `Trade`, `Economy`, `AI`)
   - Sahip oldukları: Saf C# yetkili **`MatchServer`** orkestratörü, istemci başına gizli el filtresi (`PrivacyGate`) ve `150 ms` RTT telafili FIFO kuyruğu. Ağ veya Unity sahnesi olmadan doğrudan EditMode'da test edilebilir.
8. **`Munchkin.Infrastructure.Networking.asmdef`** (`noEngineReferences: false`, refs: `Contracts`, `Data`, `Application.Match`, `NGO 2.x`, `Unity.Services.Multiplayer`, `UnityTransport`)
   - Sahip oldukları: İnce `NGO 2.x` (`[Rpc(SendTo.*)]`) taşıma köprüsü, `RelayService` / Direct IP kurulumu, `UnityEngine.Awaitable` tabanlı `ITimerDriver` ve arka plan şifreli otomatik kayıt adaptörü.
9. **`Munchkin.Presentation.Tabletop.asmdef`** ve **`Munchkin.Presentation.Audio.asmdef`** (`noEngineReferences: false`, refs: `Contracts` + yalnızca kendi motor modülleri — asla `Core` / `Feature` / `Application.Match` veya `Infrastructure.Networking` değil)
   - Sahip oldukları: Salt okur `ClientViewState` tüketimi, `IDomainEventBus` abonelikleri, 2.5D masa / UI / Sculta 3D zar / Effekseer VFX / Audio adaptörleri ve `IMatchCommandGateway` üzerinden sunucuya aksiyon talebi.
10. **`Munchkin.Bootstrap.asmdef`** (`noEngineReferences: false`, tüm runtime derlemelerine referans verir)
    - Sahip oldukları: Oyundaki **tek** Composition Root. Saf C# servisleri yapıcı (constructor) DI ile oluşturur; sahne/NGO tarafından yaratılan `MonoBehaviour` ve `NetworkBehaviour` adaptörlerine ise `StartHost()`/`StartClient()` öncesinde açık `Initialize(...)` metodu ile bağımlılık enjekte eder.
11. **`unity-game/Assets/Tests/EditMode/Munchkin.Tests.EditMode.asmdef`**
    - Yapılandırma: `"includePlatforms": ["Editor"]`, `"references": ["UnityEngine.TestRunner", "UnityEditor.TestRunner", ...]`, `"overrideReferences": true`, `"precompiledReferences": ["nunit.framework.dll"]`, `"autoReferenced": false`, `"defineConstraints": ["UNITY_INCLUDE_TESTS"]`.

### Architecture Diagram

```text
   [Munchkin.Bootstrap] (Tek Composition Root: Constructor DI + Adaptör Initialize)
         │
         ├──► [Munchkin.Presentation.Tabletop / Audio] (Yalnızca Contracts; zero game state)
         ├──► [Munchkin.Infrastructure.Networking]     (NGO 2.x [Rpc(SendTo.*)] + Awaitable ITimerDriver)
         │
         ▼  (Tamamı Saf C# — noEngineReferences: true — Sub-second NUnit EditMode Testi)
   [Munchkin.Application.Match] (Yetkili MatchServer + Gizli El Filtresi + 150ms RTT FIFO)
         │
         ▼
   [Munchkin.Feature.Combat] (ve gelecek Trade / Economy / AI)
         │
         ▼
   [Munchkin.Core.Character] ──► [Munchkin.Core.Turn]
         │                             │
         ▼                             ▼
   [Munchkin.Foundation.Cards]   [Munchkin.Foundation.Data (Newtonsoft.Json izole)]
         │                             │
         └──────────────┬──────────────┘
                        ▼
   [Munchkin.Foundation.Contracts] (IDomainEventBus, EventSubscription, Kimlikler, readonly struct olaylar)
```

### Key Interfaces

```csharp
namespace Munchkin.Foundation.Contracts
{
    public delegate void DomainEventHandler<TEvent>(in TEvent domainEvent) where TEvent : struct;

    /// <summary>
    /// Sıfır kutulama (zero-boxing) sağlayan abonelik belirteci.
    /// İstenirse doğrudan alan olarak saklanıp Dispose edilebilir veya Unsubscribe ile kaldırılabilir.
    /// </summary>
    public readonly struct EventSubscription : IDisposable
    {
        private readonly IDomainEventBus _bus;
        private readonly int _channelId;
        private readonly int _listenerId;

        internal EventSubscription(IDomainEventBus bus, int channelId, int listenerId)
        {
            _bus = bus;
            _channelId = channelId;
            _listenerId = listenerId;
        }

        public void Dispose() => _bus?.Unsubscribe(_channelId, _listenerId);
    }

    public interface IDomainEventBus
    {
        void Publish<TEvent>(in TEvent domainEvent) where TEvent : struct;
        EventSubscription Subscribe<TEvent>(DomainEventHandler<TEvent> handler) where TEvent : struct;
        void Unsubscribe(int channelId, int listenerId);
    }
}
```
*(Not: `ICardDeckEngine`, `ITurnStateMachine`, `ICharacterEquipmentService`, `ICombatBriberyEngine`, `IMatchCommandGateway` ve `ITimerDriver` sözleşmelerinin tamamı `UnityEngine.*` tiplerinden arındırılmış saf C# arayüzleridir.)*

### Implementation Guidelines
1. **Saf C# Zorunluluğu:** `Contracts`, `Cards`, `Turn`, `Character`, `Combat`, `Application.Match` (ve gelecek `Trade`, `Economy`, `AI`) `.asmdef` dosyaları **kesinlikle** `"noEngineReferences": true` ayarlı olmalıdır; `UnityEngine` veya `UnityEditor` çağrısı içeremezler.
2. **Örnek Bazlı (Per-Instance) & Sıfır Tahsisli `DomainEventBus`:** `EventChannel<TEvent>` depolaması **asla `static` olmamalı**, her `DomainEventBus` örneği içinde saklanmalıdır (aksi hâlde EditMode testleri ve *Disable Domain Reload* modunda sızıntı oluşur). Tüm olaylar `readonly struct` olarak tanımlanır; yayın (`Publish`) sırasında yapılan abonelik ekleme/çıkarma işlemleri ertelenmiş (deferred) tamponla uygulanarak sıfır tahsis ve `InvalidOperationException` koruması sağlanır.
3. **Statik Singleton Yasağı:** Hiçbir oyun kuralı sınıfı `static Instance` tutamaz; NGO'nun motor kaynaklı `NetworkManager.Singleton` referansı **kesinlikle** yalnızca `Munchkin.Infrastructure.Networking` içinde kapsüllenir ve hiçbir oyun/sunum modülüne sızdırılmaz.
4. **Sunum Sınırı:** `Presentation.Tabletop` ve `Presentation.Audio` derlemeleri yalnızca `Contracts`'a bağımlıdır; durumu doğrudan değiştiremez, yalnızca `IDomainEventBus` olaylarını dinler ve `IMatchCommandGateway` komutları yollar.
5. **`.asmdef` İsim & Alan Adı Düzeni:** Tüm `.asmdef` referansları isim tabanlı tutulur (`useGUIDs: false`; elle `.meta`/GUID uydurulmaz). Her `.asmdef` açık `rootNamespace` tanımlar ve `unity-game/Assets/Scripts/` altında hiçbir `.cs` dosyası `.asmdef` dışında (`Assembly-CSharp` içinde) bırakılmaz. İç test erişimi için gerektiğinde `[assembly: InternalsVisibleTo("Munchkin.Tests.EditMode")]` eklenir.
6. **`Newtonsoft.Json` İzolasyonu:** `Newtonsoft.Json.dll` precompiled referansı yalnızca `Munchkin.Foundation.Data` içinde (`"overrideReferences": true`) bağlanır; kural katmanları JSON serileştirme detayını bilmez.
7. **`Awaitable` Güvenliği:** `Infrastructure.Networking` adaptörlerindeki `UnityEngine.Awaitable` çağrıları havuzlanmış olduğu için aynı `Awaitable` örneği **asla** iki kez `await` edilmez ve her çağrıya `destroyCancellationToken` (veya bağlı maç `CancellationToken`'ı) geçirilir.
8. **Test Yolu & Strip Koruması:** EditMode testleri `unity-game/Assets/Tests/EditMode/` altında yaşar ve `"defineConstraints": ["UNITY_INCLUDE_TESTS"]` ile oyuncu derlemelerinden otomatik dışlanır.

---

## Alternatives Considered

### Alternative 1: `MonoBehaviour` / `ScriptableObject` Tabanlı Unity-İçi Mimari + `UnityEvent` & Statik Singletonlar
- **Description:** Oyun kuralları, deste yöneticisi ve savaş durumu doğrudan `MonoBehaviour` bileşenleri ve sahne içi `Manager.Instance` singletonları olarak yazılır; sistemler arası iletişim `UnityEvent` üzerinden sağlanır.
- **Pros:** Unity Inspector üzerinden hızlı prototipleme ve ek araç kodu olmadan doğrudan bileşen bağlama.
- **Cons:** EditMode'da saf C# birim testi yazılamaz (PlayMode zorunlu hale gelir); `6000.6` döngüsel değer-tipi serileştirme engellerine açık hâle gelir; `gameplay-code.md` (statik singleton yasağı) ve `ui-code.md` (UI durum sahibi olamaz) kurallarını ihlal eder; AI Bot karar motoru sunucu mantığını paylaşmakta zorlanır.
- **Rejection Reason:** Bakım maliyeti, test yavaşlığı, `6000.6` serileştirme riski ve proje kodlama kurallarıyla doğrudan çelişmesi nedeniyle reddedildi.

### Alternative 2: Unity DOTS / ECS (`Entities`) Çekirdeği
- **Description:** Kartlar, oyuncular ve savaş durumları ECS `IComponentData` ve `ISystem` yapılarıyla modellenir.
- **Pros:** Çok yüksek varlık sayısında Burst/Jobs tabanlı ham CPU verimliliği.
- **Cons:** `3–6` oyunculu ve `276` kartlık sıra tabanlı bir masaüstü oyununda aşırı mimari karmaşıklık; polimorfik kart etkileri için yönetilen (managed) bileşen ihtiyacı doğar ki Unity `6000.6`'da yönetilen ECS bileşenleri kullanımdan kaldırılmıştır (`breaking-changes.md`).
- **Rejection Reason:** Kart oyunu karmaşıklığı ile uyumsuz olması ve `6000.6` yönetilen bileşen kaldırma yönü nedeniyle reddedildi.

---

## Consequences

### Positive
- Tüm çekirdek kurallar (`Cards`, `Turn`, `Character`, `Combat`) ve sunucu orkestrasyonu (`MatchServer`, gizli el filtresi, RTT FIFO) PlayMode veya ağ kurulumu olmadan saniyeler altında NUnit EditMode testleriyle doğrulanır.
- Derleme zamanı `.asmdef` sınırları sayesinde UI katmanının `Core`/`Feature` durumunu değiştirmesi veya kural kodunun `UnityEngine`'e bağlanması derleyici hatasıyla imkânsız hâle gelir.
- Örnek bazlı `DomainEventBus` + `readonly struct EventSubscription` tasarımı sıfır tahsisli olay yayını sağlar ve *Disable Domain Reload* / paralel test sızıntılarını önler.
- `MatchServer` ile gelecek `#9 AI Bot Engine` birebir aynı saf C# kural arayüzlerini tüketebilir.

### Negative
- Yeni bir modül veya çapraz sistem olayı eklendiğinde `Contracts` ve ilgili `.asmdef` tanımlarında açık arayüz/DTO güncellemesi gerektirir (küçük başlangıç şablon yükü).
- `MonoBehaviour` / `NetworkBehaviour` adaptörleri Inspector yerine `Munchkin.Bootstrap` üzerinden açık `Initialize(...)` bağlama akışı gerektirir.

---

## Risks
1. **`Munchkin.Foundation.Data` + `Newtonsoft.Json.dll` & IL2CPP Stripping:** `overrideReferences: true` yapıldığında `Newtonsoft.Json.dll` açıkça `precompiledReferences` içine konmazsa derlenmez; ayrıca ileride IL2CPP PC derlemelerinde özel iç içe `snake_case` DTO'ların silinmemesi için `[Preserve]` / `link.xml` gerekecektir *(ilk paket kurulumunda ve IL2CPP derlemesinde doğrulanacak)*.
2. **`Awaitable` Çift Bekleme / Yaşam Döngüsü Taşması:** İnce ağ/zamanlayıcı adaptöründe aynı `Awaitable` örneğinin iki kez `await` edilmesi kilitlenmeye yol açabilir → **Azaltma:** Tüm zamanlayıcı sarmalayıcıları taze `Awaitable` döndürür ve `destroyCancellationToken` taşır.
3. **`.11f1` Yama Farkları (`NOT SOURCEABLE`):** Paket kurulumundan sonra Unity `6000.6.11f1` içinde **Project Auditor** çalıştırılmadan yama düzeyi uyarılar kesinleştirilemez → **Azaltma:** Paket kurulumu sonrası Project Auditor kapısı Validation Criteria'ya eklendi.
4. **`architecture.md` v1 Senkronu:** `architecture.md` (v1) içinde `Foundation.Networking` altında özetlenen `MatchServer` orkestrasyonu bu ADR ile `Munchkin.Application.Match` + `Munchkin.Infrastructure.Networking` olarak iyileştirildi → **Azaltma:** Sıradaki `architecture.md` revizyonunda (v2) güncellenecektir.

---

## GDD Requirements Addressed

| GDD System | Requirement | How This ADR Addresses It |
| :--- | :--- | :--- |
| `card-deck-engine.md` | `TR-card-002 (provisional)`, `TR-card-003 (provisional)`: Deterministik RNG, bölge geçişleri, `8` zamanlama penceresi & ölü oyuncu engeli | `Munchkin.Foundation.Cards` (`noEngineReferences: true`) içinde saf C# `ICardDeckEngine` olarak izole edilir; bölge olayları `IDomainEventBus` üzerinden sıfır tahsisle yayınlanır |
| `turn-state-machine.md` | `TR-turn-001..004 (provisional)`: `5` fazlı tur döngüsü, Lv `10` zafer kapısı, Paylaşımlı Zafer, zorla Elf `SoloVictory`, `DeathLooting` | `Munchkin.Core.Turn` içinde yalnızca `Contracts` ve `Cards`'a bağımlı deterministik durum makinesi olarak yaşar; NUnit EditMode'da tek başına test edilir |
| `character-equipment.md` | `TR-char-001..005 (provisional)`: Cinsiyet, doğrudan ıskarta Irk/Sınıf, yuvalar + `90° InBackpack`, *Hamal*, *Hile*, `item_enhancer`, *Lanetli Zamazingo* (çalınma/ölümde temizlenir — `ADR-0007`), `120` sn zorunlu seçim duraklatması | `Munchkin.Core.Character` yalnızca `Contracts`, `Cards`, `Turn` ile çalışır; görsel `OnItemEquipped`/`OnItemMovedToBackpack` geri bildirimleri `IDomainEventBus` `readonly struct` olaylarıyla `#8`/`#10`'a aktarılır |
| `combat-bribery.md` | `TR-combat-001 (provisional)`: Güç formülleri, Savaşçı/Ork kuralları & rüşvet/pencere çekirdek akışı | `Munchkin.Feature.Combat` saf C# kuralları yürütür, zamanlayıcıları `ITimerDriver` üzerinden soyutlar ve sunucu orkestrasyonunu `Munchkin.Application.Match` üzerinden alır |

---

## Performance Implications
- **CPU:** `DomainEventHandler<TEvent>(in TEvent)` + ön-tahsilli dizi kanalları sayesinde `Publish` yolunda `<= 0.05 ms` yürütme ve sıcak yolda sıfır GC tahsisi (`engine-code.md`).
- **Memory:** Per-instance `DomainEventBus` kanalları yalnızca aktif maç süresince bellekte tutulur; maç sonunda temizlenir.
- **Load Time:** Saf C# `.asmdef` parçalanması kısmi yeniden derlemeyi hızlandırır; PlayMode olmadan EditMode testleri `< 1 s` içinde koşar.
- **Network:** `MatchServer` (`Application.Match`) ile ağ taşıyıcısı (`Infrastructure.Networking`) ayrı olduğundan ağ katmanı yalnızca filtrelenmiş DTO'ları seri hâle getirir.

---

## Migration Plan
Proje yeşil alan (greenfield) aşamasındadır (`unity-game/Assets/Scripts/` altında henüz mevcut oynanış C# kodu yoktur). Klasör yapısı ve `.asmdef` şablonları `/dev-story` öncesi ilk Foundation iskeletiyle oluşturulacak; `architecture.md` v2 güncellemesinde `Munchkin.Application.Match` iyileştirmesi yansıtılacaktır.

---

## Validation Criteria
1. Tüm saf C# `.asmdef` dosyalarında `"noEngineReferences": true` ve `"useGUIDs": false` doğrulanır; `Presentation` derlemelerinin `Core`/`Feature`/`Application.Match`'e referans veremediği derleme kuralıyla test edilir.
2. Unity Test Runner altında `Munchkin.Tests.EditMode.asmdef` (`UNITY_INCLUDE_TESTS`) sıfır PlayMode başlatmasıyla `DomainEventBus` birim testlerini (sıfır `static` sızıntısı, yeniden girişimli `Dispose`, `Disable Domain Reload` güvenliği) geçirir.
3. Unity Profiler Deep Profile altında `IDomainEventBus.Publish` döngüsünde `0 B` GC Alloc ölçülür.
4. Paketler eklendikten sonra Unity `6000.6.11f1` **Project Auditor** sıfır eski API hatasıyla geçer.

---

## Related
- [Master Architecture v1](architecture.md)
- [Unity 6000.6.11f1 Version Reference](../engine-reference/unity/VERSION.md) · [Breaking Changes](../engine-reference/unity/breaking-changes.md) · [Current Best Practices](../engine-reference/unity/current-best-practices.md)
- [Card & Deck Data Engine GDD](../../design/gdd/card-deck-engine.md) · [Turn State Machine GDD](../../design/gdd/turn-state-machine.md) · [Character & Equipment GDD](../../design/gdd/character-equipment.md) · [Combat & Bribery GDD](../../design/gdd/combat-bribery.md)
