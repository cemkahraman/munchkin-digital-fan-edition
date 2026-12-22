# ADR-0003: Veri Odaklı Kart Kataloğu (snake_case JSON), Newtonsoft.Json DTO Sınırı & Modüler Ek Paket Yükleyici

## Status
Accepted

## Date
2026-12-16

## Last Verified
2026-12-17

## Decision Makers
Kullanıcı + Antigravity (`unity-specialist` doğrulamalı; `TD-ADR skipped — Solo/Lean mode`)

## Summary
`249` benzersiz kart tanımı / `276` fiziksel kopyadan (`base_game` + `unnatural_axe`, gelecek ek paketlere açık) oluşan `snake_case` JSON kataloğunu `Munchkin.Foundation.Data` (`noEngineReferences: true`) içinde izole `Newtonsoft.Json` wire-format DTO'ları, `StringComparer.Ordinal` enum tabloları, `EffectValue` ayrık birleşimi ve eş-konumlu `link.xml` IL2CPP korumasıyla değişmez saf C# `CardDefinition` modellerine yükler. Ayrıca `catalog_manifest.json` üzerindeki dosya başı `sha256` bütünlüğünü doğrular ve `ADR-0002` el sıkışması için `IncrementalHash` tabanlı çerçeveli `32 B` `card_catalog_sha256` özetini üretir.

---

## Engine Compatibility

| Field | Value |
| :--- | :--- |
| **Engine** | `Unity 6000.6.11f1` (`C#`, `URP`, `PC`) |
| **Domain** | `Core` (`Data / Serialization`) |
| **Layer** | `Foundation` |
| **Knowledge Risk** | `MEDIUM` |
| **References Consulted** | `docs/engine-reference/unity/VERSION.md`, `docs/engine-reference/unity/breaking-changes.md`, `docs/engine-reference/unity/deprecated-apis.md`, `docs/engine-reference/unity/current-best-practices.md`, `docs/registry/architecture.yaml`, `docs/card-catalog-schema.md` |
| **Post-Cutoff APIs Used** | `Munchkin.Foundation.Data` içinde doğrudan motor API'si yok (`noEngineReferences: true`); Unity `6000.6` CoreCLR döngüsel değer-tipi serileştirme kısıtından izole saf C# alan modelleri + `com.unity.nuget.newtonsoft-json` (`Newtonsoft.Json.dll`) |
| **Verification Required** | `com.unity.nuget.newtonsoft-json` paketi kurulduğunda `Library/PackageCache` altında tam `Newtonsoft.Json.dll` adının ve Unity `6000.6.11f1` **Project Auditor** sonucunun doğrulanması; ilk IL2CPP PC derlemesinde (Managed Code Stripping açık) `unity-game/Assets/Scripts/Foundation/Data/link.xml` ile tüm DTO üyelerinin eksiksiz deserileştirildiğinin test edilmesi; `#8` (`ADR-0006`) için derleme zamanı (`IPreprocessBuildWithReport`) görsel anahtar (`art_asset_id` / `art_asset_variants[]`) bütünlük testinin eklenmesi |

---

## ADR Dependencies

| Field | Value |
| :--- | :--- |
| **Depends On** | `ADR-0001` *(Accepted olmadan uygulanamaz; `Munchkin.Foundation.Data` izolasyonu ve `Contracts` sınırına dayanır)* |
| **Enables** | `ADR-0002` *(`ConnectionApprovalCallback` içindeki `32 B` `card_catalog_sha256` özetini üretir)*, `ADR-0004`, `ADR-0005`, `ADR-0006`, `ADR-0008` |
| **Blocks** | `#1 Card & Deck Data Engine` JSON katalog yükleyici, deste kurulumu ve kart görsel anahtar eşleme hikayeleri *(henüz epic/story oluşturulmadı)* |
| **Ordering Note** | `ADR-0001` kabul edilmeden `ADR-0003` kabul edilemez; ürettiği deterministik `card_catalog_sha256` değeri `ADR-0002` el sıkışmasının ön koşuludur. |

---

## Context

### Problem Statement
`unity-game/Assets/StreamingAssets/Data/Cards/` altında yer alan modüler Türkçe kart kataloğu (`catalog_manifest.json` + `4` deste dosyası; `249` benzersiz kart tanımı, `276` fiziksel kopya) şu teknik zorlukları barındırır:
1. **Zengin `snake_case` Şema:** Null alabilen alanlar (`gold_value`, `monster_data`, `enhancer_data`, `special_handler_id`, `required_gender`), iç içe diziler (`conditional_bonuses`, `art_asset_variants`) ve polimorfik `effects[].value` değerleri Unity'nin yerleşik `JsonUtility` aracıyla kayıpsız çözülemez.
2. **Türkçe Yerelleştirme Tuzakları (`I`/`ı`/`İ`):** Büyük/küçük harf duyarsız kültür-duyarlı (`CultureInfo.CurrentCulture`) karşılaştırmalar `"ITEM"` ↔ `"ıtem"` eşlemesini kırabilir; katı `Ordinal` disiplini şarttır.
3. **IL2CPP Stripping & Ağ Eşitleme Güvenliği:** `noEngineReferences: true` kuralını bozmadan IL2CPP'nin reflection tabanlı `[JsonProperty]` DTO sınıflarını budamasını önlemek ve `ADR-0002` el sıkışması için tüm eşler arasında milimetrik olarak aynı `32 B` katalog hash'i üretmek gerekir.

### Constraints
- `data-files.md`: JSON dosya ve anahtar isimleri kesinlikle `snake_case` kalır; kırık/uyumsuz JSON boru hattını hemen durdurmalıdır.
- `ADR-0001` (`docs/registry/architecture.yaml`): `Newtonsoft.Json.dll` bağımlılığı yalnızca `Munchkin.Foundation.Data.asmdef` içinde izole edilir; `Contracts`, `Cards`, `Turn`, `Character`, `Combat` ve `Application.Match` içine `JToken` veya JSON özniteliği sızamaz.
- `docs/card-catalog-schema.md`: `base_game` (`168` kopya) zorunlu, `unnatural_axe` (`108` kopya) lobiye bağlı seçilebilir; ileride gelecek *Keşiş Hataları* vb. ek paketler yalnızca `catalog_manifest.json` ve JSON dosyası eklenerek çalışabilmelidir.

### Requirements
- `TR-card-001 (provisional)`: `276` kartlık `snake_case` JSON şema & DTO yükleyicisi ve modüler ek paket seçimi.
- `TR-card-004 (provisional)`: `effective_card_bonus` hesabı için temiz bağlayıcı `CardBonusSpec` / `CardRestrictions` / `EnhancerSpec` alan modelleri.
- `TR-card-005 (provisional)`: `Munchkin_AllAssets` görsel anahtarlarının (`art_asset_id`, `art_asset_variants`) uzantısız sözleşmesi.
- `ADR-0002` el sıkışması: Tüm dosya ve seçili ek paketler için deterministik `32 B` `card_catalog_sha256`.

---

## Decision

### 1. İzole Veri Derlemesi (`Munchkin.Foundation.Data`) & PC-Özel `ICatalogFileProvider`
- `Munchkin.Foundation.Data.asmdef` (`"noEngineReferences": true`, `"overrideReferences": true`, `"precompiledReferences": ["Newtonsoft.Json.dll"]`, refs: `Munchkin.Foundation.Contracts`).
- Disk erişimi **`ICatalogFileProvider`** (`ReadAllBytes(string relativePath)`) üzerinden soyutlanır; `Munchkin.Bootstrap` içindeki PC adaptörü `Path.Combine(Application.streamingAssetsPath, "Data/Cards", relativePath)` üzerinden senkron (`~350–400 KB`, `< 20 ms`) okuma yapar. *(Bu senkron okuma `platform.target: pc` için kasıtlı bir seçimdir; ileride Android/WebGL/konsol portu gerekirse asenkron `ICatalogFileProvider` adaptörü eklenecektir.)*
- **Path-Traversal Koruması:** `ICatalogFileProvider` mutlak yolları (`Path.IsPathRooted`), `..` üst dizin geçişlerini ve `Data/Cards` kökü dışına taşan normalize yolları anında reddeder.

### 2. Sıkı `Newtonsoft.Json` Wire-Format DTO'ları → Değişmez Alan Modelleri
- **DTO Kuralları (IL2CPP AOT Güvenli & `.NET Standard 2.1`):** İç wire DTO'ları (`CatalogManifestDto`, `CardDeckFileDto`, `CardDefinitionDto`, `BonusDto`, `ConditionalBonusDto`, `RestrictionsDto`, `MonsterDataDto`, `EnhancerDataDto`, `TagsDto`, `EffectDto`) açık parametresiz yapıcılara ve somut `T[]` / `List<T>` alanlarına sahiptir; alan modellerine (`CardDefinition`, `LoadedCardCatalog` — `Munchkin.Foundation.Contracts`) dönüştürülüp `IReadOnlyList<T>` / `.NET Standard 2.1` uyumlu salt-okur küme sarmalayıcısı `OrdinalStringSet` (`IReadOnlyCollection<string>` + `Contains(string)`, içte `HashSet<string>(StringComparer.Ordinal)` sarar; `ProjectSettings.asset:683` `.NET Standard 2.1` altında `.NET 5+` `IReadOnlySet<T>` mevcut olmadığından kullanılmaz) / `IReadOnlyDictionary<string, CardDefinition>` olarak dondurulurlar.
- **`JsonSerializerSettings` Disiplini:**
  - `MissingMemberHandling = MissingMemberHandling.Error` *(bilinmeyen/yazım hatalı alanları anında yakalar; ileriye dönük ticari takas: gelecekteki yeni JSON alanı DTO + `schema_version` artışı gerektirir)*
  - `DateParseHandling = DateParseHandling.None` *(polimorfik `JToken` okumasında tarih benzeri dizgelerin sessizce `Date` türüne dönüşmesini önler)*
  - `FloatParseHandling = FloatParseHandling.Double`, `MaxDepth = 32`, `CultureInfo.InvariantCulture`.
- **Eksik Zorunlu Alan Koruması:** `MissingMemberHandling.Error` eksik alanları yakalamadığı için:
  - Null olamayan tüm zorunlu alanlarda **`[JsonProperty("...", Required = Required.Always)]`**,
  - Null alabilen zorunlu alanlarda (`gold_value`, `monster_data`, `enhancer_data`, `special_handler_id`, `required_gender`) **`[JsonProperty("...", Required = Required.AllowNull)]`** zorunludur.
- **`StringComparer.Ordinal` Enum Tabloları & `EffectValue` Ayrık Birleşimi:**
  - `Enum.TryParse(..., ignoreCase: true)` yasaktır; tüm `snake_case` enum alanları (`9` `timing_window`, `10` `category`, `7` `slot`, `3` `overlay_slot`, `2` `bonus_combine_mode`, `deck_type`, `required_gender`) açık `Dictionary<string, TEnum>(StringComparer.Ordinal)` tablolarıyla çözümlenir.
  - Polimorfik `effects[].value` `Foundation.Data` içinde `JToken` olarak okunup `Munchkin.Foundation.Contracts` içindeki **`EffectValue`** ayrık birleşimine (`None | Int | Double | Bool | String | StringList | RawJson`) dönüştürülür; **`Newtonsoft.Json.Linq.JToken` asla `Foundation.Data` dışına sızmaz**.

### 3. Modüler Ek Paket Yükleme (`catalog_manifest.json`) & Fail-Fast Doğrulama
- Yükleyici `catalog_manifest.json` (`schema_version == 1`) üzerinden zorunlu `base_game` (`168` kopya) ile lobi seçimindeki ek paketleri (`unnatural_axe` `108` kopya ve gelecekteki paketleri kod değiştirmeden) yükler.
- Başlatmada aşağıdaki kontrollerden herhangi biri başarısız olursa lobi/maç başlatılmadan net hata fırlatılır (*fail-fast*):
  1. `schema_version == 1` eşleşmesi,
  2. Her dosyada `unique_definitions == cards.Length` ve `total_copies == sum(copy_count)`,
  3. Aktif paketler arasında sıfır mükerrer `card_id` (`StringComparer.Ordinal`),
  4. `copy_count >= 1`, `art_asset_variants.Length == copy_count`, boş olmayan `title_tr` / `art_asset_id` ve geçerli `Ordinal` enum değerleri,
  5. `restrictions` dizilerindeki olası tekrarlar (ör. `cards_base_treasure.json` içindeki `base_kneepads_of_allure` `['cleric', 'cleric']` kaydı) `HashSet<string>(StringComparer.Ordinal)` ile güvenli tekilleştirilir ve tek satırlık yapısal uyarı günlüğe yazılır.

### 4. Dosya Başı `sha256` Bütünlüğü & Çerçeveli `IncrementalHash` (`card_catalog_sha256`)
- **Dosya Başı Doğrulama:** `catalog_manifest.json` içinde listelenen her aktif dosyanın UTF-8 BOM-temizlenmiş ve `\r\n → \n` satır sonu normalleştirilmiş SHA-256 özeti `files[].sha256` ile doğrulanır (Player derlemelerinde uyuşmazlıkta anında ret).
- **Çerçeveli Birleşik Özet (`32 B` `card_catalog_sha256`):** `ADR-0002` `ConnectionApprovalCallback` el sıkışması için aktif dosyaların ham baytlarını birleştirmek yerine **`IncrementalHash.CreateHash(HashAlgorithmName.SHA256)`** kullanılarak deterministik çerçeveli özet üretilir:
  - `schema_version` (`int32` little-endian) + `catalog_manifest.json` sırasındaki her aktif dosya için (`expansion_id` + `'\0'` + `file` + `'\0'` + `32 B` dosya `sha256`). Böylece geçici büyük bellek tamponu oluşmaz ve paket sınırları belirsizliğe kapalıdır.

### 5. Görsel Anahtar Sözleşmesi (`Resources.Load()` Yasak) & Eş-Konumlu `link.xml`
- **`Resources.Load()` Kesinlikle Yasak:** `Foundation.Data` yalnızca uzantısız `art_asset_id` / `art_asset_variants[copyIndex]` anahtarlarını taşır (`Sprite`/`Texture2D` referansı yok). Unity Player derlemelerinde ham `Assets/Art/Cards/Illustrations/` yolları doğrudan yüklenemeyeceği için `#8` (`ADR-0006`) bu anahtarları **Addressables** veya derleme zamanı (`IPreprocessBuildWithReport`) doğrulanan **`SpriteAtlas` / `CardArtRegistry` ScriptableObject** ile eşler; **`Resources.Load()` yasaktır**.
- **Eş-Konumlu `link.xml`:** `noEngineReferences: true` sınırını bozacak `[UnityEngine.Scripting.Preserve]` yerine **`unity-game/Assets/Scripts/Foundation/Data/link.xml`** içine `<assembly fullname="Munchkin.Foundation.Data" preserve="all"/>` ile birlikte `ADR-0004` kripto/sıkıştırma tiplerinin (`System.Security.Cryptography.Aes`, `HMACSHA256`, `System.IO.Compression.GZipStream`) korunumu eklenerek IL2CPP Managed Code Stripping güvenliği sağlanır.

### Architecture Diagram

```text
  [StreamingAssets/Data/Cards/*.json] ──► [PC File Adapter (Munchkin.Bootstrap)]
                                                  │ ReadAllBytes + Path-Traversal Guard
                                                  ▼
  ┌────────────────────────────────────────────────────────────────────────────┐
  │ Munchkin.Foundation.Data (noEngineReferences: true)                        │
  │  • Newtonsoft.Json.dll (Isolated via overrideReferences + link.xml)        │
  │  • Required.Always / AllowNull · DateParseHandling.None · MaxDepth = 32   │
  │  • StringComparer.Ordinal Enum Tables · JToken -> EffectValue Dönüşümü    │
  │  • File sha256 Check + Framed IncrementalHash -> 32B card_catalog_sha256   │
  └──────────────────────────┬─────────────────────────────────────────────────┘
                             │ Değişmez LoadedCardCatalog + 32B SHA-256
                             ▼
  [Munchkin.Foundation.Contracts] ──► [#1 Cards] / [#2 Application.Match (ERR_CATALOG)] / [#8 Addressables]
```

### Key Interfaces

```csharp
// Munchkin.Foundation.Contracts (Saf C# — noEngineReferences: true)
namespace Munchkin.Foundation.Contracts
{
    public enum EffectValueKind { None, Int, Double, Bool, String, StringList, RawJson }

    public readonly struct EffectValue
    {
        public EffectValueKind Kind { get; }
        public long IntValue { get; }
        public double DoubleValue { get; }
        public bool BoolValue { get; }
        public string StringValue { get; }
        public IReadOnlyList<string> StringListValue { get; }
    }

    public interface ICatalogFileProvider
    {
        // Mutlak yol ve ".." geçişlerini reddeder; yalnızca Cards kökü altındaki göreli dosyaları okur.
        byte[] ReadAllBytes(string relativePath);
    }

    public interface ICardCatalogLoader
    {
        LoadedCardCatalog LoadAndValidate(IReadOnlyCollection<string> enabledExpansionIds, bool verifyManifestHashes);
    }

    public sealed class LoadedCardCatalog
    {
        public IReadOnlyList<string> EnabledExpansionIds { get; }
        public IReadOnlyDictionary<string, CardDefinition> CardsById { get; } // StringComparer.Ordinal
        public byte[] CatalogSha256 { get; }                                  // 32 byte çerçeveli özet
        public int TotalPhysicalCopies { get; }
    }
}
```

### Implementation Guidelines
1. **Tam `Ordinal` Disiplini:** Tüm `card_id`, `expansion_id`, `art_asset_id`, `special_handler_id` sözlükleri `StringComparer.Ordinal` ile oluşturulur; enum çözümlerinde **asla** `Enum.TryParse(..., ignoreCase: true)` kullanılmaz, açık `Ordinal` eşleme tablosu zorunludur.
2. **Sıkı JSON Okuma:** Tüm DTO alanları `Required.Always` veya `Required.AllowNull` taşır; `MissingMemberHandling.Error`, `DateParseHandling.None`, `FloatParseHandling.Double`, `MaxDepth = 32` ve `CultureInfo.InvariantCulture` zorunludur.
3. **`JToken` & `Newtonsoft.Json` Sızıntı Yasağı:** `Foundation.Data` dışında hiçbir derleme `Newtonsoft.Json` veya `JToken` referansı alamaz; polimorfik değerler daima `EffectValue` olarak dışa verilir.
4. **IL2CPP AOT & `link.xml`:** DTO'lar parametresiz yapıcı ve somut `T[]` / `List<T>` kullanır; `unity-game/Assets/Scripts/Foundation/Data/link.xml` her zaman DTO sınıflarını korur.
5. **Görsel Yükleme Kuralı:** Kart illüstrasyonları için **`Resources.Load()` asla kullanılmaz**; `#8` (`ADR-0006`) `art_asset_id` ve `art_asset_variants[]` anahtarlarını Addressables veya derleme-doğrulamalı `SpriteAtlas`/`CardArtRegistry` ile çözer.

---

## Alternatives Considered

### Alternative 1: Unity Yerleşik `UnityEngine.JsonUtility` ile Doğrudan Deserileştirme
- **Description:** Ek paket kurmadan Unity'nin yerleşik `JsonUtility` serileştiricisini DTO sınıfları üzerinde kullanmak.
- **Pros:** Harici `.dll` gerektirmez (`Newtonsoft.Json.dll` yok) ve varsayılan düşük bellek ayak izi sunar.
- **Cons:** `int? gold_value`, `null` alt nesneler (`monster_data`, `enhancer_data`), `Dictionary` ve polimorfik `effects[].value` değerlerini desteklemez; `MissingMemberHandling.Error` veya `Required.Always` doğrulaması sunmaz.
- **Rejection Reason:** Mevcut `276` kartlık JSON şemasıyla uyumsuz olduğu ve `snake_case` eksik/fazla anahtar hatalarını yakalayamadığı için reddedildi.

### Alternative 2: `ScriptableObject` Statik Kart Veritabanı
- **Description:** Kartları JSON yerine Unity Editor içinde `.asset` `ScriptableObject` dosyaları olarak tutup doğrudan prefab/sahne üzerinden referans vermek.
- **Pros:** Inspector içinde sürükle-bırak `Sprite` referansı bağlamak kolaydır.
- **Cons:** `data-files.md` (`snake_case` JSON zorunluluğu) ile çelişir; kart verilerini `UnityEngine.Object` bağımlılığına bağlayarak `ADR-0001` saf C# (`noEngineReferences: true`) testlerini bozar; modüler ek paket JSON eklemeyi ve `card_catalog_sha256` ağ hash kontrolünü zorlaştırır.
- **Rejection Reason:** Veri odaklı JSON standardı, saf C# test izolasyonu ve ek paket modülerliğiyle çeliştiği için reddedildi.

---

## Consequences

### Positive
- Mevcut `249` kart tanımı (`276` kopya) ve gelecek ek paketler tek bir `catalog_manifest.json` üzerinden kod değişikliği olmadan yüklenir.
- `Required.Always`/`AllowNull` + `MissingMemberHandling.Error` + dosya başı `sha256` kontrolü veri bozulmalarını lobi açılmadan önce yakalar.
- `Foundation.Contracts` ve kural motoru (`Cards`, `Turn`, `Character`, `Combat`) `Newtonsoft.Json`'dan tamamen bağımsız kalır; Türkçe `I`/`ı`/`İ` yerelleştirme hataları `Ordinal` tablolarıyla sıfırlanır.
- Çerçeveli `IncrementalHash` `32 B` `card_catalog_sha256` özeti `ADR-0002` el sıkışmasıyla doğrudan bütünleşir.

### Negative
- **`MissingMemberHandling.Error` İleri Uyumluluk Bedeli:** Gelecek bir ek pakete yeni bir opsiyonel JSON alanı eklendiğinde eski oyun istemcisi dosyayı reddeder; yeni alanların DTO + `schema_version` artışı ile birlikte sürülmesi gerekir.
- **PC-Özel Senkron `StreamingAssets` Sınırı:** `ICatalogFileProvider` başlangıçta PC için senkron `File.ReadAllBytes` varsayar; ileride mobil/WebGL portu yapılırsa asenkron sağlayıcı gerektirir.

---

## Risks
1. **IL2CPP Stripping ile DTO Üyelerinin Silinmesi:** Release PC (IL2CPP) derlemesinde `[JsonProperty]` üyeleri budanırsa runtime'da deserileştirme bozulabilir → **Azaltma:** `unity-game/Assets/Scripts/Foundation/Data/link.xml` + parametresiz DTO yapıcıları + Validation Criteria #3.
2. **`Newtonsoft.Json.dll` Referans Adı / Paket Eksikliği:** `com.unity.nuget.newtonsoft-json` henüz `manifest.json`'da kurulu değil → **Azaltma:** Paket kurulumunda `Library/PackageCache` tam `.dll` adı ve **Project Auditor** doğrulanacaktır.
3. **Kullanılmayan `Assets/Art/...` Görsellerinin Player Derlemesinden Düşmesi:** Ham dosya yolları Unity Player'da paketlenmez → **Azaltma:** `Resources.Load()` yasaklandı; `ADR-0006` Addressables/`CardArtRegistry` + `IPreprocessBuildWithReport` anahtar denetimi zorunlu kılındı.
4. **Şema Belgesi Senkronu:** `docs/card-catalog-schema.md` Bölüm 2 örneğinde `"unique_definitions"` eksikti → **Azaltma:** Bu ADR ile eş zamanlı olarak Bölüm 2 örneği güncellenmiştir.

---

## GDD Requirements Addressed

| GDD System | Requirement | How This ADR Addresses It |
| :--- | :--- | :--- |
| `card-deck-engine.md` | `TR-card-001 (provisional)`: `276` kartlık (`168` Base + `108` Deli Balta, modüler ek paket) `snake_case` JSON şema & DTO yükleyici | `Munchkin.Foundation.Data` içinde `catalog_manifest.json` + sıkı `Newtonsoft.Json` DTO doğrulayıcısı ve `EffectValue` birleşimi ile eksiksiz yükler |
| `card-deck-engine.md` | `TR-card-004 (provisional)`: `effective_card_bonus` için koşullu bonus/kısıt alanları | `CardBonusSpec`, `CardRestrictions` (`HashSet Ordinal`), `MonsterSpec` ve `EnhancerSpec` değişmez alan modellerini sağlar |
| `card-deck-engine.md` | `TR-card-005 (provisional)`: `Munchkin_AllAssets` görsel anahtar eşleme sözleşmesi | `art_asset_id` / `art_asset_variants[copyIndex]` uzantısız sözleşmesini sunar ve `#8` (`ADR-0006`) için `Resources.Load()` olmadan Addressables/`CardArtRegistry` eşlemesine zemin hazırlar |
| `multiplayer-lobby-sync.md` | El sıkışmada kart katalog hash doğrulaması (`card_catalog_sha256`, `ADR-0002` `ERR_CATALOG`) | `catalog_manifest.json` dosya başı `sha256` doğrulaması üzerine `IncrementalHash` çerçeveli `32 B` özet üretir |
| `docs/card-catalog-schema.md` | Tüm `cards_*.json` kök ve alan sözleşmeleri (`schema_version`, `unique_definitions`, `total_copies`, `Ordinal`) | Tüm şema alanlarını `Required.Always`/`AllowNull` ile zorlar; Bölüm 2 örneği `"unique_definitions": 72` ile hizalandı |

---

## Performance Implications
- **CPU:** Oyun başında ~`350–400 KB` JSON tek seferde `< 20 ms` altında yüklenip dondurulur; maç sırasında JSON parsing veya `JToken` okuma maliyeti **`0 ms`** (`0 B` tahsis) olur.
- **Memory:** `LoadedCardCatalog` maç boyunca tekil salt okur bellek nesnesi olarak paylaşılır (~`< 1 MB`); `IncrementalHash` geçici dev birleştirme tamponu ayırmaz.
- **Load Time:** Senkron `File.ReadAllBytes` PC SSD/HDD üzerinde başlangıç sahnesine ihmal edilebilir gecikme ekler.
- **Network:** Katalog tüm istemcilerde yerel okunur; ağ üzerinden yalnızca `32 B` `card_catalog_sha256` taşınır (`0` ekstra kart veri trafiği).

---

## Migration Plan
`unity-game/Assets/StreamingAssets/Data/Cards/` altındaki `catalog_manifest.json` ve `4` kart JSON dosyası zaten mevcuttur; henüz C# yükleyici yazılmamıştır (greenfield). `com.unity.nuget.newtonsoft-json` paketi eklendikten sonra `Munchkin.Foundation.Data` ve eş-konumlu `link.xml` oluşturulacaktır.

---

## Validation Criteria
1. `EditMode` testleri (`Munchkin.Tests.EditMode`): Gerçek `StreamingAssets/Data/Cards/` dosyalarından `base_game` (`168` kopya) ve `base_game + unnatural_axe` (`276` kopya) yüklenir; bilinmeyen JSON anahtarı, eksik zorunlu alan (`Required.Always`), `art_asset_variants.Length != copy_count`, `..` path-traversal ve Türkçe `tr-TR` kültürü altında `StringComparer.Ordinal` hata/koruma testleri geçer.
2. `catalog_manifest.json` dosya başı `sha256` kontrolü ve iki eşdeğer yüklemede (`CRLF` vs `LF` normalize edilmiş) birebir aynı `32 B` çerçeveli `card_catalog_sha256` özeti üretildiği doğrulanır.
3. `com.unity.nuget.newtonsoft-json` kurulumu sonrası Unity `6000.6.11f1` **Project Auditor** temiz geçer; ilk **IL2CPP PC Release** derlemesinde (Managed Code Stripping açık) `link.xml` ile tüm `249` kart tanımının hatasız yüklendiği doğrulanır.
4. `Foundation.Contracts`, `Cards`, `Turn`, `Character` ve `Combat` derlemelerinde sıfır `Newtonsoft.Json` / `Resources.Load` referansı bulunduğu kontrol edilir.

---

## Related
- [ADR-0001: Saf C# Çekirdek vs Unity Derleme Sınırları & IDomainEventBus](adr-0001-pure-csharp-core-asmdef-event-bus.md)
- [ADR-0002: NGO 2.x Ağ Yetkisi, Gizli El Filtresi, Unified Relay/Direct IP & RTT FIFO](adr-0002-ngo2-authority-privacy-relay-rtt-fifo.md)
- [Kart Kataloğu JSON Şeması](../card-catalog-schema.md) · [Master Architecture v1](architecture.md) · [Architecture Stances Registry](../registry/architecture.yaml)
- [Card & Deck Data Engine GDD](../../design/gdd/card-deck-engine.md) · [Multiplayer & Lobby Sync GDD](../../design/gdd/multiplayer-lobby-sync.md)
