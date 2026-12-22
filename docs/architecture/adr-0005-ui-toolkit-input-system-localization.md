# ADR-0005: Arayüz Yığını (Yalnızca UI Toolkit), InputSystemUIInputModule, Klavye/Fare Girdisi & Hafif Yerelleştirme

## Status
Accepted

## Date
2026-12-17

## Last Verified
2026-12-17

## Decision Makers
Kullanıcı + Antigravity (`unity-specialist` doğrulamalı; `TD-ADR skipped — Solo/Lean mode`)

## Summary
Munchkin PC'nin tüm 2B arayüz ekranlarını (Lobi, Kurtarma Lobisi, 5 Fazlı Tur HUD'ı, Açık Rüşvet Panosu, `8.0` sn / `10.0` sn geri sayımlar, sohbet/aksiyon logu, bağlam menüleri, ayarlar ve yerel oyuncunun `InHand` el yelpazesi) Unity `6000.6.11f1` üzerinde çalışma zamanında `uGUI` karıştırmadan yalnızca **UI Toolkit** (`UIDocument`, UXML/USS, Runtime Data Binding, `[UxmlElement]`) ile kurar ve `ADR-0006` 3D dünya masasıyla sınırı `IPanel.Pick` tabanlı `IPointerUiGate` üzerinden ayırır. Girdi katmanını `InputSystemUIInputModule` (`activeInputHandler: 1`) + klavye/fare (kullanıcı onaylı v1 Gamepad istisnasıyla), görsel çözünürlüğünü derleme-doğrulamalı `CardArtRegistry` + `SpriteAtlas` ve metin yönetimini `snake_case` JSON okuyan sıfır-tahsisli `ILocalizationService` ile sınırlar.

---

## Engine Compatibility

| Field | Value |
| :--- | :--- |
| **Engine** | `Unity 6000.6.11f1` (`C#`, `.NET Standard 2.1`, `URP`, `PC`) |
| **Domain** | `UI & Input` |
| **Layer** | `Presentation` |
| **Knowledge Risk** | `HIGH` |
| **References Consulted** | `docs/engine-reference/unity/VERSION.md`, `docs/engine-reference/unity/breaking-changes.md`, `docs/engine-reference/unity/deprecated-apis.md`, `docs/engine-reference/unity/current-best-practices.md`, `docs/engine-reference/unity/modules/rendering-ui-input.md`, `docs/registry/architecture.yaml`, `unity-game/ProjectSettings/ProjectSettings.asset`, `unity-game/Packages/manifest.json` |
| **Post-Cutoff APIs Used** | Unity 6 UI Toolkit Runtime Data Binding (`Unity.Properties.CreateProperty`, `[GeneratePropertyBag]`, `INotifyBindablePropertyChanged`, `DataBinding`, `BindingMode.ToTarget`, `BindingUpdateTrigger.OnSourceChanged`), `[UxmlElement]` (`partial` sınıf) / `[UxmlAttribute]`, `UIDocument` + `PanelSettings` (`ScaleWithScreenSize`), `PanelTextSettings` + TextCore SDF `FontAsset`, `InputSystemUIInputModule` (`actionsAsset`), `PointerManipulator`, `RuntimePanelUtils.ScreenToPanel` / `CameraTransformWorldToPanel`, `IPanel.Pick` |
| **Verification Required** | `com.unity.inputsystem`, `com.unity.render-pipelines.universal` ve (yalnızca `EventSystem` + `InputSystemUIInputModule` için — veya Unity 6 bağımsız `PanelInputConfiguration` doğrulanarak) `com.unity.ugui` paketleri kurulduğunda `unity-game/ProjectSettings/ProjectSettings.asset:685` içindeki `activeInputHandler` değerinin `0` yerine `1` (`Input System Package (New)`) yapılması; Unity `6000.6.11f1` **Project Auditor** çalıştırılması; `RuntimePanelUtils.ScreenToPanel` Y-ekseni çevrimi (`Screen.height - screenPos.y`) ile `rootVisualElement.pickingMode = PickingMode.Ignore` ayarının 3D masa tıklamalarıyla doğrulanması; `TextField` iç `TextInput` odaklanmasında `Space`/`M`/`1–9` kısayollarının bastırılması; `CaslonAntique-Bold.ttf` Türkçe glif kapsamı (`ÇĞİIıÖŞÜçğöşü°×•₺`) ve `Dynamic` `LiberationSans` SDF yedeğinin `1280×720`–`3840×2160` ve `%100–%150` metin ölçeklerinde sınanması; `[GeneratePropertyBag]`, eş-konumlu `link.xml` ve `[UxmlElement]` kontrolleri için **IL2CPP Release (`Managed Stripping Level = Medium`)** duman derlemesi yapılması |

---

## ADR Dependencies

| Field | Value |
| :--- | :--- |
| **Depends On** | `ADR-0001`, `ADR-0003` *(tümü `Accepted`)* |
| **Enables** | `ADR-0006` *(2B arayüz ↔ 3D masa raycast sınırı ve `CameraTransformWorldToPanel` bağlam menüsü ankrajı)*, `/ux-design` |
| **Blocks** | `#8 2.5D Tabletop, 3D Dice & VFX` arayüz/girdi hikayeleri ile `#1–#5` Lobi, HUD, Açık Rüşvet, Reaksiyon Geri Sayımı ve Ekipman/Bağlam Menüsü arayüz hikayeleri *(henüz epic/story oluşturulmadı)* |
| **Ordering Note** | `ADR-0001` (saf `Presentation.Tabletop` sınırları) ve `ADR-0003` (`no_resources_load_for_card_art` ve `ICatalogFileProvider` JSON düzeni) kabul edilmiştir; `ADR-0006` (`2.5D Masaüstü / URP RenderGraph / Effekseer / Sculta 3D Zar`) bu ADR'nin `IPointerUiGate` ve 2B `InHand` / 3D masa ayrımına dayanır. |

---

## Context

### Problem Statement
Munchkin PC (`QQ-01`), `3–6` arkadaş oyuncunun `1280×720` ile `3840×2160` arası PC monitörlerinde yüksek metin okunabilirliğiyle Lobi/Kurtarma Lobisi, 5 Fazlı Tur HUD'ı, `240` karakterlik sohbet, otomatik aksiyon logu, Açık Rüşvet Pazarlık Panosu, `8.0` sn / `10.0` sn yüksek gerilimli geri sayımlar, `90° InBackpack` / *Hamal* bağlam menüleri ve oyuncunun kendi kapalı elini (`InHand`) yönetmesini gerektirir. Aynı anda 2.5D masaüstünde dik `Equipped` kartlar, yatay `90°` pasif eşyalar ve Sculta 3D zarlar yer alacaktır. Bu iki katman arasında net bir arayüz yığını, girdi yönlendirme kapısı ve yerelleştirme sınırı kurulmazsa:
1. Unity 6.x içinde `UI Toolkit` ile çalışma zamanı `uGUI` bileşenlerinin karıştırılması `InputSystemUIInputModule` ve `PanelSettings` arasında tıklama kaçmasına (fall-through) ve çift odak/olay tetiklenmesine yol açar (`breaking-changes.md`).
2. `ProjectSettings.asset:685` üzerinde hâlen `activeInputHandler: 0` (eski Input Manager) tanımlı olduğundan `InputSystemUIInputModule` ve klavye kısayolları kurulum sonrası sessizce çalışmaz hâle gelir.
3. Oyuncu sohbet kutusuna veya Join Code alanına yazı yazarken `TextField` iç öğesi odaklandığında oyun kısayolları (`Space`, `M`, `1–9`) yanlışlıkla hamle tetikleyebilir.
4. `UI Toolkit` runtime binding ve `[UxmlElement]` kaynak üreteci, IL2CPP kod budama (Managed Code Stripping) ve `.NET Standard 2.1` (C# 9.0) sınırları gözetilmeden yazılırsa derleme veya yayın sırasında kırılır.

### Constraints
- **`ADR-0001` (`docs/registry/architecture.yaml`):** `Munchkin.Presentation.Tabletop` yalnızca `Munchkin.Foundation.Contracts` ve Unity UI/Input/TextCore modüllerine referans verebilir; asla `Core`, `Feature`, `Application.Match`, `Infrastructure.Networking` veya `Newtonsoft.Json` alamaz. `ui_direct_state_mutation`, `static_game_state_singleton` ve `static_event_subscriber_list` yasaktır.
- **`ADR-0003` (`docs/registry/architecture.yaml`):** `no_resources_load_for_card_art` ve `no_culture_sensitive_id_or_enum_parsing` (`StringComparer.Ordinal`) zorunludur; kart adları/açıklamaları `ADR-0003` kataloğunda kalır.
- **`data-files.md`:** Yerelleştirme JSON anahtarları ve dosya adları `snake_case` olmalıdır (`ui_tr.json`).
- **`ui-code.md` ve Kullanıcı Onaylı v1 PC Gamepad İstisnası:**
  - UI oyun durumuna asla sahip olamaz; tüm kullanıcı metinleri yerelleştirme sisteminden gelir; ölçeklenebilir metin, renk körlüğü modları (yalnızca renge dayalı olmayan bilgi), atlanabilir/azaltılmış hareket animasyonları, olay veriyolu üzerinden ses (`#10`), minimum–maksimum çözünürlük uyumu zorunludur.
  - **Kullanıcı Onaylı İstisna (PC v1 Gamepad Muafiyeti):** `ui-code.md` genel olarak gamepad desteği öngörse de, kullanıcı PC masaüstü kart oyunu deneyimi için v1 kapsamında **yalnızca Klavye + Fare** girdisinin yeterli olduğuna karar vermiştir (`2026-12-17`). Bu istisna v1 kapsamı için bilinçli olarak belgelenmiştir; mimari `InputSystemUIInputModule` ve tekil `InputActionAsset` üzerine kurularak ileride gamepad eklenmesine kırmadan açık bırakılır.
- **`unity-game/ProjectSettings/ProjectSettings.asset:685`:** `activeInputHandler: 0` → `com.unity.inputsystem` kurulumuyla birlikte `1` (`Input System Package (New)`) yapılmalıdır.

### Requirements
- **`TR-ui-001 (provisional)` (UI & Input bölümü):** 2B arayüz, okunabilir el kartları, 2B/3B raycast ayrımı, klavye/fare kısayolları ve erişilebilirlik.
- **Onaylı `#1–#5` GDD `## UI Requirements` kapsamı:**
  - `#1 Card & Deck`: Kart önizleme/tooltip (`title_tr`, `description_tr`, `effective_card_bonus`, `gold_value`, `is_big`, `slot`, kısıtlar), oynanabilirlik çerçevesi + kilit gerekçesi, `90° InBackpack` *"Kuşan / Eline Al"* ve `8.0` sn geri sayım + aksiyon logu.
  - `#2 Multiplayer`: Oda Kur (Join Code kopyala + Direct IP), Katıl, Kayıttan Devam Et, `3–6` koltuk listesi, bot ekle/çıkar, ek paket (`base_game`/`unnatural_axe`) ve `allow_helper_bailout_escape` anahtarı, cinsiyet seçici, Hazır butonu, `240` karakter sohbet, hızlı emote çubuğu, RTT göstergesi, `60` sn kopma banner'ı, bot devralma oylaması ve hata kodu sözlüğü (`ERR_VERSION`, `ERR_CATALOG`, `ERR_FULL`, `ERR_SEAT_TOKEN`).
  - `#3 Turn State`: 5 fazlı tur çubuğu, yasal aksiyon butonları, takas teslim kilidi, `Charity` fazlalık/paylaşım istemi, `DeathLooting` ve `SoloVictory`/`SharedVictory` banner'ı.
  - `#4 Character`: Kompakt oyuncu kartı/yuva doluluk göstergesi, `90° InBackpack` ve *Hamal* (*"Hamal'ı Bırak & Eşyayı Çöz"* onay uyarılı) bağlam menüleri.
  - `#5 Combat & Bribery`: Yüksek kontrastlı güç karşılaştırması, kilitlenen Açık Pazarlık Panosu, koltuk bazlı *Pas* rozetleri, `PostCombatWindow8s` (`8.0` sn) ve `EscapeRollWindow` (`10.0` sn) halkaları/çubukları, yenilirken *"Kaçışa Geç"*, *"Hamal'ı Kurban Et & Kaç"*, *İnek Atar 3000* ve `1` Hazine seçim penceresi.

---

## Decision

### 1. Tekil 2B Arayüz Yığını — Yalnızca UI Toolkit & Paket Sınırı (`QQ-01` Çözümü)
- **Yalnızca UI Toolkit (`UIDocument` + UXML + USS + Runtime Data Binding):** Tüm 2B ekranlar, HUD panelleri, modallar, sohbet/aksiyon logu, kart tooltip'leri, bağlam menüleri ve yerel oyuncunun kapalı eli (`InHand`) **yalnızca UI Toolkit** ile inşa edilir.
- **Paket vs Derleme Sınırı (`com.unity.ugui` İstisnası):**
  - `breaking-changes.md` gereği sahnelerde çalışma zamanı `uGUI` bileşenleri (`Canvas`, `GraphicRaycaster`, `RectTransform` HUD, `TextMeshProUGUI`) **kesinlikle yasaktır** (`no_ugui_mixed_with_ui_toolkit`).
  - Ancak `EventSystem` ve `InputSystemUIInputModule` derleme düzeyinde `com.unity.ugui` paketine dayandığı için `manifest.json` planlı paket listesinde `com.unity.ugui` **yalnızca `EventSystem` + `InputSystemUIInputModule` altyapısı için** (veya Unity `6000.6.11f1` Editör'de bağımsız `PanelInputConfiguration` modu doğrulanana dek) izinli tutulur; **`UnityEngine.UI` referansı `Munchkin.Presentation.Tabletop.asmdef` içine kesinlikle eklenmez** (derleme zamanı kilidi).
  - Çift girdi tetiklenmesini önlemek amacıyla `InputSystemUIInputModule.actionsAsset` ile bağımsız `PanelInputConfiguration` **asla** aynı anda bağlanmaz.
- **Unity 6 Modern Kontrol & AOT Kuralları:**
  - Eski `UxmlFactory` ve `UxmlTraits` yasaktır (`breaking-changes.md`). Tüm özel UI kontrolleri **`partial`** sınıf üzerinde `[UxmlElement]` ve `[UxmlAttribute]` kullanır.
  - Veri bağlama kullanılan tüm Presentation ViewModel sınıfları `[GeneratePropertyBag]` ile işaretlenir (`Unity.Properties.CreateProperty` + `INotifyBindablePropertyChanged`), HUD bağlamaları varsayılan olarak **`BindingMode.ToTarget`** + **`BindingUpdateTrigger.OnSourceChanged`** kullanır ve `unity-game/Assets/Scripts/Presentation/Tabletop/link.xml` ile IL2CPP Managed Code Stripping'e karşı korunur.

### 2. Yerel Oyuncunun Eli (`2D InHand Dock`) vs 3D Masa (`ADR-0006`) & `CardDragManipulator`
- **2B El Yelpazesi (`InHand`):** Yerel oyuncunun kendi kapalı eli ekranın altındaki UI Toolkit el panelinde render edilir; böylece Türkçe kart başlıkları, `effective_card_bonus` rozetleri, oynanabilirlik çerçevesi, kilit gerekçesi tooltip'i ve `%100–%150` metin ölçekleme her çözünürlükte keskin kalır. Eğrisel/örtüşen el yelpazesi için `ListView` zorlanmaz; Presenter havuzlanmış `CardSlotElement` örneklerini uzlaştırıp her birine `slot.dataSource = cardVm` atar.
- **Masadaki 3D Kartlar (`ADR-0006`):** Masaya oynanmış/kuşanılmış dik `Equipped` kartlar, `90°` yatay pasif `InBackpack` eşyaları, desteler ve Sculta 3D zarlar 3D dünya uzayında yaşar. Bir 3D masa kartına sağ tıklandığında sunum-içi bir istek üretilir; `worldPos` kamera önünde mi (`camera.WorldToViewportPoint(worldPos).z > 0`) kontrol edildikten sonra `RuntimePanelUtils.CameraTransformWorldToPanel` ile panel koordinatına dönüştürülüp UI Toolkit bağlam menüsü ekran sınırlarına kırpılarak (`clamp`) açılır.
- **`CardDragManipulator : PointerManipulator` (2B El → 3D Masa Sürükle-Bırak):**
  - Tıklama ile sürüklemeyi ayırmak için `8–12 px` hareket eşiği uygulanır; sürükleme başladığında işaretçi yakalanır (`CapturePointer`) ve `pickingMode = PickingMode.Ignore` ayarlı hafif bir 2B sürükleme hayaleti gösterilir.
  - Bırakma anında `PointerUpEvent.position` (panel koordinatı) **asla** doğrudan `Camera.ScreenPointToRay`'e verilmez; `Pointer.current.position.ReadValue()` ekran uzayı koordinatı + ön-tahsisli `RaycastHit[]` tamponuyla **`Physics.RaycastNonAlloc`** çalıştırılır (`engine-code.md`). Hedef masa bölgesi/canavar/oyuncu çözümlenir ve durum değiştirmek yerine `IMatchCommandGateway` komutu gönderilir.
  - Alt-Tab, modal kesintisi, zamanlayıcı dolması veya kartın `ClientViewState` elinden çıkması hâlinde takılı hayalet kalmaması için `PointerCaptureOutEvent`, `PointerCancelEvent`, `Esc`/sağ tık iptali ve `ClientViewState` kart-silme aboneliği hayaleti zorunlu temizler.

### 3. Input System (`activeInputHandler: 1`), Klavye/Fare Kısayolları & `IPointerUiGate`
- **Tekil `InputActionAsset` (`MunchkinInputActions.inputactions`):** `UI` ve `TabletopShortcuts` aksiyon haritaları ayrılır; `EventSystem` yalnızca `InputSystemUIInputModule` kullanır (`StandaloneInputModule` yasak). `ProjectSettings.asset:685` `activeInputHandler` değeri `1` yapılır.
- **v1 Klavye + Fare Kapsamı (Onaylı Gamepad Muafiyeti):** Fare (tıkla, sağ tıkla, sürükle-bırak, tekerlek kaydırma) ve klavye kısayolları (`Space` Pas/Erken-Pas, `Esc` Modal Kapat/İptal/Menü, `Enter` Sohbet Odağı, `Tab` Masa İnceleme, `M` Sessize Al, `1–9` Hızlı El Seçimi) desteklenir; gamepad bağlamaları v1'de zorunlu tutulmaz.
- **`TextField` Odak Tuzağı Koruması:** UI Toolkit'te odak çoğu zaman `TextField` yerine içindeki `TextInput` (`TextElement`) öğesinde olduğundan, `IPointerUiGate.IsTextInputFocused` kontrolü **`focusedElement is TextField || focusedElement?.GetFirstAncestorOfType<TextField>() != null`** biçiminde yapılır. `FocusInEvent`, `FocusOutEvent` ve `DetachFromPanelEvent` ile `TabletopShortcuts` haritası otomatik askıya alınır/açılır; sohbet/Join Code/Direct IP yazarken `Space`/`M`/`1–9` asla hamle tetiklemez, `Esc` yalnızca metin odağını bırakır.
- **`IPointerUiGate` (`IPanel.Pick` ile 2B/3B Raycast Kapısı):** Input System callback'lerinde bayat durum ve uyarı üreten `EventSystem.IsPointerOverGameObject()` **kullanılmaz**. Bunun yerine `UIDocument` açılışında (`OnEnable()`) `uiDocument.rootVisualElement.pickingMode = PickingMode.Ignore` (ve tüm tam ekran düzen sarmalayıcıları `PickingMode.Ignore`) yapılır; `IPointerUiGate.IsPointerOverBlockingUi(Vector2 screenPosition)` kayıtlı aktif `IPanel`'ları yüksek `sortingOrder`'dan düşüğe **Y-ekseni çevrilmiş** koordinatla (`new Vector2(screenPosition.x, Screen.height - screenPosition.y)`) `RuntimePanelUtils.ScreenToPanel` → `panel.Pick(panelPos) != null` üzerinden sorgular. Böylece HUD boşluklarından 3D masaya tıklanabilir, gerçek UI panellerinden ise 3D'ye tıklama kaçmaz.

### 4. `UIDocument` Yaşam Döngüsü, Sıfır-Tahsisli Geri Sayımlar & Ses Olayı
- **`UIDocument` `OnEnable()` / `Bootstrap.Initialize(...)` Koruması:** `UIDocument` devre dışı bırakılıp yeniden açıldığında `rootVisualElement` yeniden kurulur. Bu yüzden `Awake()`/`Start()` içinde `Q<T>()` önbelleklemesi **yasaktır**. Presenter sınıfları tüm `Q<T>()` sorgularını, `dataSource` atamasını, `RegisterCallback` / manipülatör eklemelerini ve `IDomainEventBus` aboneliklerini `BindUi()` içinde yapar; `OnEnable()` yalnızca `if (_isInitialized) BindUi();` çağırır, `Bootstrap.Initialize(...)` ise `if (isActiveAndEnabled) BindUi();` ile sıralama yarışını kapatır, `OnDisable()` tüm abonelikleri/geri çağrıları kesin olarak söker (*Disable Domain Reload* güvenli).
- **Sıfır Tahsisli Sayaçlar (`8.0s`, `10.0s`, `60s`, `120s`):**
  - İlerleme çubukları Yoga yerleşim yeniden hesaplamasını önlemek için `style.width = Length.Percent(...)` yerine **`style.scale`** (`Scale(x = normalized, y = 1)`, `transform-origin: left center`) ile güncellenir.
  - Süre etiketleri çalışma zamanında dize birleştirme/formatlama yapmaz; statik ön-tahsisli `0.0 sn..10.0 sn` (`101` girdi) ve `0 sn..120 sn` (`121` girdi) lookup tablolarından okunur (`0 B` GC). Tüm geri sayımlar yalnızca sayaç aktifken çalışan tekil bir `UiTickDriver` üzerinden sürülür.
- **UI Sesleri (`#10`):** Arayüz buton/kart/uyarı sesleri doğrudan `AudioSource` çalmaz; `IDomainEventBus.Publish(new UiSoundRequestedEvent(...))` ile `#10 Tabletop Audio`'ya aktarılır (`ui-code.md`).

### 5. `ICardArtProvider` v1 PC Stratejisi (`ADR-0003` Uyumu)
- `276` kart görseli (`~2–4` BC7 `SpriteAtlas`), `15` çerçeve ve `75` avatar PC bellek bütçesine rahatça sığdığından v1 PC için derleme zamanında doğrulanan **`CardArtRegistry` + `SpriteAtlas`** kilidi seçilir (`Resources.Load()` yasak).
- `ICardArtProvider`, senkron **`bool TryGetCardIllustration(string artAssetId, out Sprite sprite)`** (ve `TryGetFrame`/`TryGetAvatar`) imzası sunar; eksik/bozuk anahtarda asla `null` dönmez, gömülü yer tutucu sprite verir. İleride ek paketlerde Addressables akışına geçmek gerekirse arayüzü kırmamak için `Awaitable PreloadAsync(CancellationToken ct)` kancası korunur.

### 6. Hafif `ILocalizationService` (`snake_case` JSON, C# 9.0 / `.NET Standard 2.1`)
- `com.unity.localization` yerine `ADR-0001`/`ADR-0003` mimarisiyle birebir uyumlu hafif bir sistem kurulur:
  - `Munchkin.Foundation.Contracts` (`noEngineReferences: true`): `ILocalizationFileProvider` (`Data/Localization` köküne sabitli — `ADR-0003` `ICatalogFileProvider` kesinlikle `Data/Cards` köküne kilitli kalır ve yeniden kullanılmaz; `ADR-0008` `IAiProfileFileProvider` deseniyle uyumludur), `ILocalizationService`, `LocaleChangedEvent` (`IDomainEventBus` üzerinden yayınlanır; ayrı C# `event` tutulmaz).
  - `Munchkin.Foundation.Data` (`noEngineReferences: true`, `link.xml`): `JsonLocalizationLoader`, `Munchkin.Bootstrap` tarafından `StreamingAssets/Data/Localization` köküne (mutlak yol ve `..` traversal reddiyle) sabitlenen `ILocalizationFileProvider`, sıkı `Newtonsoft.Json` (`MissingMemberHandling.Error`, `DateParseHandling.None`, `MaxDepth = 32`) ve `Dictionary<string, string>(StringComparer.Ordinal)` kullanarak `StreamingAssets/Data/Localization/ui_tr.json` (ileride `ui_en.json`) dosyasını yükler.
- **C# 9.0 Sıfır-Tahsisli `Format` & Enjeksiyon Koruması:** Unity 6 / `.NET Standard 2.1` C# 13 `params ReadOnlySpan<T>` desteklemediğinden `ILocalizationService` açık `1`, `2` ve `3` parametreli sıfır-tahsisli `Format` aşırı yüklemeleri + `4+` parametre için `IReadOnlyDictionary<string, string>` yedeği sunar. Yer tutucular (`{player_name}`, `{level}`) zincirleme `string.Replace` yerine **tek geçişli `StringBuilder` tarayıcı** ile çözülür; böylece bir oyuncunun adı `{level}` içerse bile ikinci kez ikame edilemez (yer tutucu enjeksiyonu engellenir).
- **Tekil Metin Sahipliği (Split-Brain Önlemi):** Kart başlıkları (`title_tr`) ve kart kural metinleri (`description_tr`) yalnızca `ADR-0003` kart JSON'larına aittir. Tüm UI etiketleri, butonlar, tooltip şablonları, `ADR-0002` ağ hata kodları (`ERR_VERSION`, `ERR_CATALOG`, `ERR_FULL`, `ERR_SEAT_TOKEN`) ve otomatik aksiyon logu şablonları yalnızca `ui_tr.json` içinde yaşar. Eksik anahtar EditMode testlerinde hata fırlatır, çalışma zamanında `[MISSING:anahtar]` döner.

### 7. Çözünürlük Ölçekleme, Erişilebilirlik & Türkçe TextCore SDF Fontlar
- **`PanelSettings`:** `ScaleWithScreenSize`, referans `1920×1080`, `ScreenMatchMode.MatchWidthOrHeight` (`match = 0.5`). `1280×720` ile `3840×2160` arası desteklenir; ultra geniş (21:9+) ekranlarda masaüstü HUD kenar boşlukları üst genişlik (max-width) sınıfıyla dengelenir.
- **USS Erişilebilirlik Sınıfları:** Kök `VisualElement` üzerinde `.text-scale-100`, `.text-scale-125`, `.text-scale-150`; renk körlüğü/yüksek kontrast temaları `.theme-default`, `.theme-deuteranopia`, `.theme-protanopia`, `.theme-tritanopia`, `.theme-high-contrast` (tüm kritik savaş gücü, kilit, *Pas* ve süre durumlarında **metin + ikon** zorunludur; yalnızca renk yasaktır); `.reduced-motion` (`transition-duration: 0s`, atlanabilir animasyonlar).
- **Türkçe SDF Fontlar (`TextCore`):** `CaslonAntique-Bold.ttf` başlıklar için `Sampling Point Size >= 64`, `Padding >= 8` ve önceden üretilmiş ASCII + Türkçe (`ÇĞİIıÖŞÜçğöşü°×•₺`) statik atlas ile kurulur; `240` karakterlik oyuncu sohbeti için `PanelTextSettings` içinde **Dynamic** `LiberationSans` SDF yedek fontu zorunlu tanımlanır.

### Architecture Diagram

```text
[Klavye & Fare (InputSystemUIInputModule)]
        │
        ├──► [IPointerUiGate (IPanel.Pick + Y-Flip + TextField Odak Kontrolü)]
        │         ├──► UI Üzerindeyse ──► [UIDocument (UI Toolkit / USS / Runtime Binding)]
        │         │                              ├── 2B El Yelpazesi (CardDragManipulator)
        │         │                              ├── Lobi / HUD / Rüşvet / 8s-10s / Sohbet / Log
        │         │                              └── 3D Kart Sağ-Tık Bağlam Menüsü
        │         └──► Boş HUD Alanıysa ─► [ADR-0006 3D Masa Physics.RaycastNonAlloc]
        │
        ▼ (Salt Olay & Komut — Sıfır Oyun Durumu Sahipliği)
[Munchkin.Presentation.Tabletop] ──(yalnızca Contracts)──► [IMatchCommandGateway] / [IDomainEventBus]
        ▲                                                         ▲
        └── [ICardArtProvider (SpriteAtlas)]                      └── [ILocalizationService (Foundation.Data)]
```

### Key Interfaces

```csharp
namespace Munchkin.Foundation.Contracts
{
    public enum UiSoundCue
    {
        ButtonClick,
        CardHover,
        CardPlay,
        CardLocked,
        TimerTickWarning,
        BribeOfferPlaced,
        NotificationAlert
    }

    public readonly struct UiSoundRequestedEvent
    {
        public UiSoundCue Cue { get; }
        public UiSoundRequestedEvent(UiSoundCue cue) => Cue = cue;
    }

    public readonly struct LocaleChangedEvent
    {
        public string PreviousLocale { get; }
        public string NewLocale { get; }
        public LocaleChangedEvent(string previousLocale, string newLocale)
        {
            PreviousLocale = previousLocale;
            NewLocale = newLocale;
        }
    }

    public enum TextScalePreset { Scale100 = 100, Scale125 = 125, Scale150 = 150 }
    public enum ColorblindMode { Default, Deuteranopia, Protanopia, Tritanopia, HighContrast }

    public readonly struct UiAccessibilitySettings
    {
        public TextScalePreset TextScale { get; }
        public ColorblindMode Colorblind { get; }
        public bool ReducedMotion { get; }

        public UiAccessibilitySettings(TextScalePreset textScale, ColorblindMode colorblind, bool reducedMotion)
        {
            TextScale = textScale;
            Colorblind = colorblind;
            ReducedMotion = reducedMotion;
        }
    }

    /// <summary>
    /// ADR-0003 ICatalogFileProvider'dan (Data/Cards) ayrı, Data/Localization köküne sabitli sağlayıcı.
    /// </summary>
    public interface ILocalizationFileProvider
    {
        byte[] ReadAllBytes(string relativePath);
    }

    /// <summary>
    /// .NET Standard 2.1 / C# 9.0 uyumlu, StringComparer.Ordinal anahtarlı ve
    /// tek geçişli yer tutucu taramalı hafif yerelleştirme sözleşmesi.
    /// </summary>
    public interface ILocalizationService
    {
        string CurrentLocale { get; }
        string Get(string key);
        string Format(string key, string arg0Name, string arg0Value);
        string Format(string key, string arg0Name, string arg0Value, string arg1Name, string arg1Value);
        string Format(string key, string arg0Name, string arg0Value, string arg1Name, string arg1Value, string arg2Name, string arg2Value);
        string Format(string key, IReadOnlyDictionary<string, string> args);
    }
}

namespace Munchkin.Presentation.Tabletop
{
    public interface IPointerUiGate
    {
        bool IsPointerOverBlockingUi(UnityEngine.Vector2 screenPosition);
        bool IsTextInputFocused { get; }
    }

    public interface ICardArtProvider
    {
        bool TryGetCardIllustration(string artAssetId, out UnityEngine.Sprite sprite);
        bool TryGetFrame(string frameId, out UnityEngine.Sprite sprite);
        bool TryGetAvatar(string avatarId, out UnityEngine.Sprite sprite);
        UnityEngine.Awaitable PreloadAsync(System.Threading.CancellationToken cancellationToken);
    }

    public interface IUiScreenCoordinator
    {
        void PushModal(string modalId);
        void PopModal(string modalId);
        bool TryDismissTopModal();
        void ShowTabletopContextMenu(Munchkin.Foundation.Contracts.CardInstanceId cardId, UnityEngine.Vector3 worldAnchor);
        void HideTabletopContextMenu();
    }
}
```

### Implementation Guidelines
1. `Munchkin.Presentation.Tabletop` **asla** `UnityEngine.UI` referansı almamalı, sahnelere runtime `Canvas` / `GraphicRaycaster` / `TextMeshProUGUI` eklememeli ve `InputSystemUIInputModule.actionsAsset` ile `PanelInputConfiguration`'ı asla aynı anda bağlamamalıdır.
2. Tüm özel UI Toolkit öğeleri **`partial`** sınıf üzerinde `[UxmlElement]` / `[UxmlAttribute]` kullanmalı; eski `UxmlFactory` / `UxmlTraits` **asla** kullanılmamalıdır. Bindable ViewModel sınıfları `[GeneratePropertyBag]` taşımalı ve `unity-game/Assets/Scripts/Presentation/Tabletop/link.xml` içinde korunmalıdır.
3. Her `UIDocument` Presenter sınıfı `Awake()`/`Start()` içinde `Q<T>()` önbelleklemesi **yapmamalı**; `OnEnable()` içinde `rootVisualElement.pickingMode = PickingMode.Ignore` ayarlayıp `_isInitialized` korumasıyla `BindUi()` çalıştırmalı ve `OnDisable()` içinde tüm geri çağrı ve `EventSubscription` nesnelerini temizlemelidir.
4. `IPointerUiGate` **asla** Input System callback'leri içinden `EventSystem.IsPointerOverGameObject()` çağırmamalı; `Screen.height - screenPos.y` Y-çevrimi ile `RuntimePanelUtils.ScreenToPanel` + `IPanel.Pick` kullanmalıdır.
5. `CardDragManipulator` `Camera.ScreenPointToRay` için `Pointer.current.position.ReadValue()` + ön-tahsisli `Physics.RaycastNonAlloc` kullanmalı, sürükleme hayaletini `PickingMode.Ignore` yapmalı ve `PointerCaptureOutEvent`/`PointerCancelEvent`/kart kaybı durumlarında hayaleti mutlaka temizlemelidir.
6. Kısayollar (`Space`, `M`, `1–9`) `focusedElement is TextField || focusedElement?.GetFirstAncestorOfType<TextField>() != null` iken **asla** tetiklenmemelidir.
7. Geri sayım çubukları `style.width` yerine `style.scale` ve önceden ayrılmış süre dizileri kullanmalı; UI sesleri yalnızca `IDomainEventBus` (`UiSoundRequestedEvent`) ile tetiklenmelidir.
8. Kullanıcıya dönük hiçbir sabit metin C# veya UXML içine yazılmamalı; tüm UI dizgeleri `ILocalizationFileProvider` (`Data/Localization` köküne sabitli — `ADR-0003` `ICatalogFileProvider` `Data/Cards` arayüzü asla yeniden kullanılmaz) ve `ILocalizationService` (`StringComparer.Ordinal`, tek geçişli `StringBuilder`) üzerinden gelmelidir. Kart başlık/kural metinleri yalnızca `ADR-0003` kataloğunda kalmalıdır.

---

## Alternatives Considered

### Alternative 1: Yalnızca İzole `uGUI` (`Canvas` + `TextMeshPro` + `InputSystemUIInputModule`)
- **Description:** Lobi, HUD, Rüşvet, Sohbet, Log ve 2B el yelpazesinin tamamı `Canvas` ve `TextMeshProUGUI` ile kurulur; `UI Toolkit` kullanılmaz.
- **Pros:** 2B kart yelpazesi ve `<sprite>` satır içi metin ikonları Unity ekosisteminde uzun süredir olgundur.
- **Cons:** Lobi tabloları, dinamik aksiyon logu, `%100–%150` metin ölçekleme ve 5 renk körlüğü teması `uGUI` içinde çok sayıda ek `LayoutGroup` / `TMP` alt bileşen ve dikkatli `Canvas` rebuild bölme yükü getirir; ayrıca Unity 6.x içinde URP uGUI bağımlılıklarını ayrıştırmaktadır.
- **Rejection Reason:** USS tema/erişilebilirlik hızı, Unity 6 Runtime Data Binding ve daha düşük düzen bakım maliyeti nedeniyle yalnızca UI Toolkit tercih edildi.

### Alternative 2: Hibrit Yığın (`UI Toolkit` Lobi/HUD + `uGUI` El/Savaş Overlay)
- **Description:** Lobi/Ayarlar UI Toolkit'te, el kartları ve savaş overlay'i `uGUI` Canvas üzerinde çalışır.
- **Pros:** Her alt sistem kendi güçlü yönünü kullanabilir görünür.
- **Cons:** `breaking-changes.md` uyarısına göre iki farklı raycaster, iki ayrı odak yöneticisi, tıklama kaçması, çift tema/font hattı ve `PanelSettings`/`Canvas` sıralama çatışmaları doğurur.
- **Rejection Reason:** Karmaşıklık, çift raycast/odak hatası riski ve bakım yükü nedeniyle reddedildi.

### Alternative 3: 3D Dünya Uzayında El Kartları + `com.unity.localization`
- **Description:** Oyuncunun kapalı eli (`InHand`) 3D kamera önünde fan olarak render edilir ve metinler `com.unity.localization` Addressables tablolarından çekilir.
- **Pros:** Fiziksel kart perspektifi hissi ve resmi editör StringTable araçları.
- **Cons:** 3D perspektifte uzun Türkçe kart metinleri küçük çözünürlüklerde (`1280×720`) ve `%150` metin ölçeğinde okunabilirliğini kaybeder; `com.unity.localization` ise mevcut `snake_case` JSON düzenimiz için gereksiz paket/Addressables karmaşıklığı ekler.
- **Rejection Reason:** Okunabilirlik, erişilebilirlik (`%100–%150` metin ölçeği) ve hafif `snake_case` JSON uyumu nedeniyle reddedildi.

---

## Consequences

### Positive
- Tek 2B UI yığını (`UI Toolkit`) sayesinde sıfır raycaster çakışması, tek USS erişilebilirlik/renk körlüğü sistemi ve `Munchkin.Presentation.Tabletop` içinde net `.asmdef` izolasyonu sağlanır.
- `IPanel.Pick` + `PickingMode.Ignore` ile 2B HUD ve `ADR-0006` 3D masa tıklamaları birbirini bozmadan birlikte çalışır.
- `ILocalizationService` ile tüm Lobi, HUD, Rüşvet ve `ADR-0002` ağ hata kodları tek `snake_case` JSON sözlüğünden EditMode'da doğrulanabilir.
- Sıfır-tahsisli sayaçlar (`style.scale` + statik tablolar) `8.0` sn / `10.0` sn kritik pencerelerinde kare takılmasını önler.

### Negative
- Eğrisel 2B el yelpazesi (`InHand`) ve sürükle-bırak için özel `CardSlotElement` havuz uzlaştırıcısı ve `CardDragManipulator` yazılması gerekir.
- IL2CPP AOT derlemelerinde `[GeneratePropertyBag]` + eş-konumlu `link.xml` disiplininin korunması ve duman derlemesiyle doğrulanması zorunludur.
- `ui-code.md` genel Gamepad kuralına v1 PC kapsamı için açık bir kullanıcı istisnası belgelenmiş olur.

---

## Risks
1. **IL2CPP Managed Code Stripping (`[UxmlElement]` / `Unity.Properties`):** Release IL2CPP derlemesinde string yollarıyla bağlanan ViewModel özellikleri veya özel UXML öğeleri budanabilir → **Azaltma:** Tüm bindable ViewModel'lere `[GeneratePropertyBag]`, `Munchkin.Presentation.Tabletop/link.xml` ve paket kurulumu sonrası IL2CPP Release (`Medium` stripping) duman derlemesi kapısı.
2. **`CaslonAntique-Bold.ttf` Eksik Türkçe Glifleri:** Tarihsel fontlarda `Ğ`, `İ`, `ı`, `Ş`, `₺` gibi karakterler eksik olabilir → **Azaltma:** İlk TextCore `FontAsset` üretiminde `ÇĞİIıÖŞÜçğöşü°×•₺` kapsamı test edilir; eksikler için `PanelTextSettings` içinde `Dynamic` `LiberationSans` SDF yedeği bağlanır.
3. **`TextField` İç Öğe Odak Kaçağı:** `focusedElement` doğrudan `TextField` yerine iç `TextInput` dönüp kısayolları kaçırabilir → **Azaltma:** `GetFirstAncestorOfType<TextField>()` kontrolü ve PlayMode/InputTest odak testi zorunludur.
4. **`CardDragManipulator` Takılı Hayalet & Koordinat Kayması:** Alt-Tab/modal kesintisinde veya farklı çözünürlüklerde hayalet takılabilir ya da 3D raycast şaşabilir → **Azaltma:** `PointerCaptureOutEvent`/`PointerCancelEvent`/kart kaybı temizliği ve `Pointer.current.position.ReadValue()` ekran uzayı raycast'i.
5. **`.11f1` API / `PanelInputConfiguration` Farkları (`NOT SOURCEABLE`):** Paket kurulumundan sonra `com.unity.ugui` gerekliliği veya `ScreenToPanel` davranışı `6000.6.11f1` Editöründe doğrulanmalıdır → **Azaltma:** Paket kurulumu sonrası **Project Auditor** + Editör doğrulaması `Verification Required` maddelerine işlendi.

---

## GDD Requirements Addressed

| GDD System | Requirement | How This ADR Addresses It |
| :--- | :--- | :--- |
| `#8 2.5D Tabletop` (`[Provisional]`) | `TR-ui-001 (provisional)`: UI Toolkit/InputSystemUIInputModule, 2B/3B raycast ayrımı, klavye/fare desteği | Yalnızca UI Toolkit 2B yığını, `IPointerUiGate` (`IPanel.Pick` + Y-flip), `CardDragManipulator` ve `activeInputHandler: 1` ile adreslenir |
| `card-deck-engine.md` | Kart önizleme/tooltip, oynanabilirlik çerçevesi, `90° InBackpack` menüsü, `8` sn çubuğu & aksiyon logu | 2B `InHand` havuzlu `CardSlotElement` yelpazesi, `CameraTransformWorldToPanel` sağ-tık menüsü, `style.scale` sayaç ve log ViewModel'i |
| `multiplayer-lobby-sync.md` | Lobi/Kurtarma Lobisi, ek paket/bailout anahtarları, `240` kar. sohbet, emote, `60` sn / bot oylaması & `ERR_*` kodları | UI Toolkit formları, `TextField` kısayol bastırma, `ILocalizationService` hata kodları ve `Bootstrap` / `UIDocument` bağlaması |
| `turn-state-machine.md` | 5 fazlı tur çubuğu, takas kilidi, `Charity` paylaşım istemi, `DeathLooting`, `SoloVictory`/`SharedVictory` banner | Salt okur `ClientViewState` projeksiyonu ve `IMatchCommandGateway` aksiyon butonları |
| `character-equipment.md` | Kompakt oyuncu kartı/yuvalar, `90° InBackpack` & *Hamal* bırakma onay menüsü | `UIDocument` modal yığını (`IUiScreenCoordinator`) ve `CameraTransformWorldToPanel` bağlam menüleri |
| `combat-bribery.md` | Yüksek kontrast güç başlığı, Açık Pazarlık, *Pas* rozetleri, `8.0` sn / `10.0` sn sayaç, *Kaçışa Geç*, *Hamal* kurban, `1` Hazine seçimi & renk+ikon | USS `.theme-*` yüksek kontrast/renk körlüğü paletleri + zorunlu metin/ikon ikizliği ve sıfır-tahsisli sayaç tabloları |

---

## Performance Implications
- **CPU:** `BindingMode.ToTarget` + `OnSourceChanged` (saniyede sürekli kirli-ağaç yoklaması yok), `style.scale` (Yoga reflow yok), ön-tahsisli sayaç dizileri (`0 B` GC) ve `Physics.RaycastNonAlloc` (`0 B` GC) ile UI kare süresi `<= 0.5 ms` hedeflenir.
- **Memory:** `276` kart için ~`2–4` BC7 `SpriteAtlas`, havuzlanmış `CardSlotElement` düğümleri ve ön-tahsisli küçük string tabloları (`< 5 KB`).
- **Load Time:** `ui_tr.json` ve `CardArtRegistry` maç öncesi tek seferde (`< 20 ms`) yüklenir.
- **Network:** Etkisi yok (`Presentation` yalnızca `ADR-0002` `ClientViewState` deltalarını tüketir).

---

## Migration Plan
Proje yeşil alan (greenfield) aşamasındadır (`unity-game/Assets/Scripts/Presentation/Tabletop/` henüz oluşturulmamıştır). Paket kurulumunda `com.unity.inputsystem`, `com.unity.render-pipelines.universal` ve `com.unity.ugui` (yalnızca `EventSystem`/`InputSystemUIInputModule` için) eklenip `ProjectSettings.asset:685` `activeInputHandler: 1` yapılacaktır; ardından `/ux-design` ekran/HUD spesifikasyonları ve `/dev-story` `.asmdef` + `link.xml` iskeleti kurulacaktır.

---

## Validation Criteria
1. `Munchkin.Presentation.Tabletop.asmdef` içinde `UnityEngine.UI` referansı bulunmaz; sahne/prefab denetiminde sıfır `Canvas` / `GraphicRaycaster` / `TextMeshProUGUI` / `StandaloneInputModule` doğrulanır.
2. `activeInputHandler == 1` iken boş HUD alanından 3D masa kartına tıklama geçer, HUD/Modal üzerinden 3D'ye tıklama geçmez (`IPanel.Pick` + Y-flip testi) ve `TextField` odaklıyken `Space`/`M`/`1–9` kısayolları tetiklenmez.
3. EditMode testleri `ILocalizationService` için `StringComparer.Ordinal`, eksik anahtar tespiti, tek geçişli yer tutucu enjeksiyonu korumasını ve `ui_tr.json` ↔ `ADR-0002` `ERR_*` kodlarının kapsanmasını doğrular.
4. `1280×720`–`3840×2160` çözünürlüklerde, `%100–%150` metin ölçeklerinde ve 5 USS temasında tüm Türkçe karakterler (`ÇĞİIıÖŞÜçğöşü`) taşma/kesilme olmadan görünür; `IL2CPP Release (Medium stripping)` duman derlemesi hatasız çalışır ve Unity **Project Auditor** temiz geçer.

---

## Related
- [Master Architecture v1](architecture.md) · [Architecture Stances Registry](../registry/architecture.yaml)
- [ADR-0001](adr-0001-pure-csharp-core-asmdef-event-bus.md) · [ADR-0003](adr-0003-card-catalog-json-newtonsoft-dto-loader.md)
- [Unity 6000.6.11f1 Version Reference](../engine-reference/unity/VERSION.md) · [Rendering, UI & Input Reference](../engine-reference/unity/modules/rendering-ui-input.md) · [Breaking Changes](../engine-reference/unity/breaking-changes.md) · [Deprecated APIs](../engine-reference/unity/deprecated-apis.md)
- [Card & Deck GDD](../../design/gdd/card-deck-engine.md) · [Multiplayer GDD](../../design/gdd/multiplayer-lobby-sync.md) · [Turn State GDD](../../design/gdd/turn-state-machine.md) · [Character GDD](../../design/gdd/character-equipment.md) · [Combat & Bribery GDD](../../design/gdd/combat-bribery.md)
