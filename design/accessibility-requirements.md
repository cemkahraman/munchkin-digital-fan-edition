# Accessibility Requirements

> **Status**: Draft Complete
> **Author**: Kullanıcı + Antigravity (`ux-designer`)
> **Last Updated**: 2026-12-17
> **Template**: Accessibility Requirements

## Accessibility Tier Definition

- **Taahhüt Edilen Seviye:** **Tier 2 — Standart PC Masaüstü** (`WCAG 2.1 AA` kontrast, Game Accessibility Guidelines / XAG temel + orta PC erişilebilirlik standartları; [ADR-0005](../docs/architecture/adr-0005-ui-toolkit-input-system-localization.md), [ADR-0006](../docs/architecture/adr-0006-urp-rendergraph-effekseer-sculta-3d-dice.md) ve [control-manifest.md](../docs/architecture/control-manifest.md) ile tam uyumludur).
- **Kapsam:** `3–6` oyunculu arkadaş grubu PC `2.5D` masaüstü kart oyunu (`1280×720` – `3840×2160`, ultra-wide destekli), **yalnızca UI Toolkit** (`UIDocument` + UXML/USS) 2B arayüzü, birincil **Klavye + Fare** girdisi (`InputSystemUIInputModule`, `activeInputHandler: 1`) ve Türkçe-öncelikli yerelleştirme (`ui_tr.json` + `276` kart kataloğu).
- **Tier 2 Temel Taahhütleri:**
  1. **Görsel:** `WCAG 2.1 AA` kontrastı, `%100 / %125 / %150` metin ölçekleme, `5` renk körlüğü / yüksek kontrast teması + zorunlu **metin ve ikon ikizliği**, `.reduced-motion` hareket azaltma modu ve Türkçe SDF okunabilirlik.
  2. **Motor:** Sürükle-bırak (`CardDragManipulator`) yerine eksiksiz tıkla-seç / sağ-tık bağlam menüsü / klavye (`1–9` + `Enter`) alternatifi, yeniden atanabilir klavye kısayolları ve basılı tutma / hızlı tekrar yasağı.
  3. **Bilişsel:** Oynanamayan her kart/buton için açık kural gerekçesi tooltip'i, kalıcı kronolojik aksiyon logu, yıkıcı eylem onayları, hazır hesaplanan `effective_card_bonus` ve tur/takas fazlarında süresiz düşünme hakkı.
  4. **İşitsel:** Sıfır yalnızca-sesli bilgi, bağımsız ses mikseri kanalları + tek tuş `M` sessize alma ve sesli iletişime tam metin alternatifi (`240` karakter sohbet + hızlı emote + aksiyon logu).
- **v1 Kapsam Dışı Bilinçli İstisnalar:** v1 PC Gamepad muafiyeti (`ADR-0005`), Windows UI Automation (`NVDA` / `Narrator`) ekran okuyucu desteği olmaması, dokunmatik/mobil arayüz olmaması ve onaylı rekabetçi GDD (`combat-bribery.md`) sabit `8.0` sn / `10.0` sn reaksiyon sayaçları — ayrıntılar `Known Intentional Limitations` bölümünde belgelenmiştir.

---

## Visual Accessibility

- **Kontrast & Okunabilirlik (`WCAG 2.1 AA`):**
  - Tüm normal gövde metinleri, kart açıklamaları (`description_tr`), sohbet ve aksiyon logu satırları arka plan üzerinde en az **`4.5:1`** kontrast oranını sağlar.
  - Büyük başlıklar, savaş gücü sayaçları (`player_combat_power` vs `monster_combat_power`), seviye rozetleri ve durum ikonları en az **`3.0:1`** kontrast oranını sağlar.
  - `.theme-high-contrast` modunda ana HUD metinleri, çerçeveler ve savaş karşılaştırma başlıkları **`>= 7.0:1`** kontrast hedefler.
- **Metin Ölçekleme (`UiAccessibilitySettings.TextScale`):**
  - `PanelSettings` (`ScaleWithScreenSize`, referans `1920×1080`, `match = 0.5`) üzerinde `.text-scale-100` (`%100`), `.text-scale-125` (`%125`) ve `.text-scale-150` (`%150`) ön-ayarları desteklenir.
  - `1280×720` ile `3840×2160` arasındaki tüm desteklenen çözünürlüklerde (ultra-wide `21:9+` kenar `max-width` sınırıyla) metin taşması, üst üste binme veya kırpılma yasaktır.
- **Tipografi & Türkçe Glif Kapsamı (`ADR-0005`):**
  - Başlık ve kart isimleri için `CaslonAntique-Bold.ttf` statik Türkçe SDF (`Sampling Point Size >= 64`, `Padding >= 8`, `ÇĞİIıÖŞÜçğöşü°×•₺`) kullanılır.
  - `240` karakterlik oyuncu sohbeti, aksiyon logu, kural açıklamaları ve küçük etiketler için yüksek okunabilirlikli **`Dynamic LiberationSans` SDF** yedeği tanımlanır; `1080p` referansında etkin gövde okuma boyutu `%100` ölçekte `>= 16 px` hedeflenir.
- **Renk Körlüğü & Renk-Bağımsız Kodlama (`UiAccessibilitySettings.Colorblind`):**
  - `5` USS teması sunulur: `.theme-default`, `.theme-deuteranopia`, `.theme-protanopia`, `.theme-tritanopia`, `.theme-high-contrast`.
  - **Zorunlu Metin + İkon İkizliği (Yalnızca Renk Yasaktır):** Hiçbir kritik oynanış bilgisi yalnızca renkle iletilmez:
    - *Oynanabilir vs Kilitli Kart:* Parlak çerçeve + oynanabilir rozet vs soluk/kesikli çerçeve + kilit ikonu + kısa kilit nedeni tooltip'i.
    - *Savaş Durumu:* Kazanan/kaybeden net etiket + ok/kılıç ikonu; Savaşçı eşitlik durumunda kalkan ikonu + `"Eşitlik — Savaşçı Kazanır"` metni.
    - *Pasif `90° InBackpack`:* Fiziksel `90°` yatay döndürme + `_Desaturate` + üzeri çizili/pasif rozet ikonu (`Equipped` `0°` dik ve canlıdan şeklen ayrılır).
    - *Ekipman Özel Durumları:* *Hamal* kilit ikonu, *Hile* mühür rozeti, *Lanetli Zamazingo* uyarı üçgeni ikonu ve koltuk bazlı *Pas* rozet metni (`combat-bribery.md`).
- **Hareket Azaltma & Fotosensitivite (`UiAccessibilitySettings.ReducedMotion`):**
  - `.reduced-motion` USS sınıfı tüm UI geçiş sürelerini sıfırlar (`transition-duration: 0s`).
  - `ADR-0006` uyarınca `ReducedMotion == true` iken: 3D kart iniş tween'i `0 ms` anlık yerleşme veya `<= 50 ms` yumuşak solmaya, Sculta 3D zar `0.20` sn hızlı yerleşmeye, 2.5D kamera odak yakınlaştırması anlık/sabit çerçeveye ve `Effekseer` VFX yalnızca hafif solma/mühür parlamasına indirgenir.
  - Saniyede `> 3` parlak tam-ekran flaş veya yüksek kontrastlı çakma efekti kesinlikle yasaktır.

---

## Motor Accessibility

- **Sürükle-Bırak Yerine Zorunlu Tıklama & Klavye Alternatifi:**
  - `CardDragManipulator` (`8–12 px` kazara sürükleme eşiği) birincil masaüstü etkileşimlerinden biri olsa da **hiçbir mekanik sürükle-bırak zorunluluğu taşıyamaz**.
  - Her el kartı ve masa aksiyonu şu üç yöntemle eksiksiz yürütülebilir:
    1. **Tıkla-Seç → Hedefe Tıkla:** Kartı seçip hedef masa bölgesini/canavarı/oyuncuyu tıklama (tek tıklama tabanlı, sürükleme yok).
    2. **Sağ-Tık Bağlam Menüsü (`CameraTransformWorldToPanel`):** `InHand`, `Equipped`, `90° InBackpack` ve *Hamal* kartlarında yasal aksiyonları (`Oyna`, `Kuşan`, `Eline Al`, `Sat`, `Hamal'ı Bırak`) listeleyen menü.
    3. **Klavye (`1–9` + `Enter` / `Esc`):** Eldeki kartı sayı tuşuyla seçip `Enter` ile birincil yasal aksiyonu onaylama veya `Esc` ile iptal etme.
- **Basılı Tutma & Hızlı Tekrar Yasağı:**
  - Hiçbir ekranda uzun basılı tutma (hold-to-confirm), hızlı tuş ezme (button mashing) veya piksel-hassas hedefleme gereksinimi yoktur.
- **Yeniden Atanabilir Klavye Kısayolları & `TextField` Odak Koruması (`ADR-0005`):**
  - Tekil `MunchkinInputActions.inputactions` (`InputSystemUIInputModule`, `activeInputHandler: 1`) içindeki tüm masaüstü kısayolları Ayarlar ekranından yeniden atanabilir:
    - Varsayılanlar: `Space` (Pas / Erken-Pas), `Esc` (Modal Kapat / İptal / Menü), `Enter` (Sohbet Odağı), `Tab` (Masa İnceleme), `M` (Sessize Al), `1–9` (Hızlı El Seçimi).
  - **Odak Tuzağı Koruması:** `focusedElement is TextField || focusedElement?.GetFirstAncestorOfType<TextField>() != null` iken tüm oyun kısayolları (`Space`, `M`, `1–9`) otomatik askıya alınır; sohbet/Join Code/Direct IP yazarken yanlış hamle tetiklenmez ve `Esc` yalnızca metin odağını bırakır.
- **Tıklama Hedefi Boyutları & `IPointerUiGate`:**
  - Tüm 2B UI Toolkit butonları ve el kartı etkileşim alanları `1080p` referansında en az **`44×44 px`** etkin tıklama hedefi sunar.
  - `IPointerUiGate` (`IPanel.Pick` + Y-çevrimi) sayesinde HUD panelleri üzerindeki tıklamalar 3D masaya sızmaz ve boş alanlardan 3D kart seçimi engellenmez.
- **v1 Gamepad Durumu:** Kullanıcı onaylı **v1 PC Klavye/Fare muafiyeti** geçerlidir (`ADR-0005`); tekil `InputActionAsset` yapısı ileride gamepad haritası eklenmesine açıktır.

---

## Cognitive Accessibility

- **Açık Kural Geri Bildirimi & Kilit Gerekçeleri:**
  - Oynanamayan her el kartında ve devre dışı bırakılmış her aksiyon butonunda net Türkçe gerekçe gösterilir (ör. *"9. seviye Elf doğrudan kazandıran savaşa katılamaz"*, *"Savaş sırasında ekipman değiştirilemez"*, *"Önce takas sözü verilen kart teslim edilmeli"*, *"Seviye 9'da eşya satarak seviye kazanılamaz"*).
- **Kalıcı Aksiyon Logu & Faz Rehberliği:**
  - Otomatik oyun içi aksiyon logu çekilen açık kartları, oynanan güçlendirmeleri, iptal edilen kartları (*YOK OL!* / *Dilek Yüzüğü*), rüşvet anlaşmalarını ve gecikmeli takas borçlarını kronolojik metin olarak saklayarak hafıza yükünü azaltır.
  - 5 fazlı tur çubuğu mevcut fazı belirgin işaretler ve her fazda yalnızca o anda yasal olan birincil butonları (*Kapıyı Tekmele*, *Belaya Bulaş*, *Odayı Yağmala*, *Turu Bitir*) etkin tutar.
- **Yıkıcı / Geri Alınamaz Eylemlerde Açık Onay:**
  - *Hamal'ı Bırak & Eşyayı Çöz* (Hamal'ın ıskartaya gideceğini belirtir), *Irk/Sınıf Bırak* (kartın doğrudan `InDiscard`'a gideceğini belirtir), *Altın İçin Eşya Sat* (küsurat Altının yanacağını belirtir) ve *Kaçışa Geç* işlemlerinde net sonuç özetli onay istenir.
- **Hesaplama & Görsel Karmaşa Azaltma:**
  - Kart önizleme/tooltip'i hem taban bonusu hem hesaplanmış `effective_card_bonus` değerini, savaş başlığı ise toplam `player_combat_power` vs `monster_combat_power` farkını hazır gösterir.
  - `#8` HUD yerleşiminde `<= 4–6` eşzamanlı üst-düzey bilgi grubu korunur (`gdd-cross-review-2026-12-16.md`).
- **Zaman Baskısı & AFK Koruması:**
  - Normal tur fazlarında (`StartOfTurnPrep`, `KickOpenTheDoor`, `LookForTroubleOrLootTheRoom`, `PostActionAndTradeGate`, `Charity`) ve `TradeProposalSession` takas pazarlıklarında **sabit yanıt zaman aşımı yoktur** (`ADR-0007`).
  - Zorunlu savaş içi seçimlerde `mandatory_choice_afk_sec = 120` sn ve bağlantı kopmalarında `PausedReconnectWait` (`60` sn + çoğunluk oylaması) ile oyun kilitlenmeden korunur. *(Sabit `8.0` sn / `10.0` sn reaksiyon sayaçları için bkz. `Known Intentional Limitations`.)*

---

## Auditory Accessibility

- **Sıfır Yalnızca-Sesli Bilgi Kuralı:**
  - Hiçbir oyun olayı veya kritik uyarı yalnızca sesle iletilmez. Kapı açılışı, *İlahi Müdahale*, *YOK OL!*, açık rüşvet teklifi, `8.0` sn / `10.0` sn geri sayımlar, kaçış zarı sonucu (`serverResultFace`), *Kötü Şeyler*, ölüm yağması ve kopma/oynama uyarıları her zaman eşzamanlı görsel gösterge + otomatik aksiyon logu satırı + görsel VFX/banner ile sunulur.
- **Bağımsız Ses Kanalları & Tek Tuş Sessize Alma:**
  - `#10 Tabletop Audio` mikseri **Ana Ses (Master)**, **Efektler (SFX)**, **Arayüz (UI)** ve **Masa Ambiyansı** için `%0–%100` bağımsız ses sürgüleri ve anlık **`M` sessize alma** kısayolu sağlar.
  - `.efkefc` VFX dosyalarında gömülü ses kesinlikle yasaktır (`ADR-0006`); tüm efekt/UI sesleri `IDomainEventBus` (`UiSoundRequestedEvent`, `DiceBounceSfxEvent`) üzerinden kontrollü miksere yönlendirilir.
- **Sesli İletişime Tam Metin Alternatifi:**
  - Discord sesli iletişimi tamamen isteğe bağlıdır; `240` karakterlik oyun içi tam metin sohbeti, hızlı emote çubuğu ve otomatik aksiyon logu sayesinde ses veya mikrofon kullanmayan oyuncular oyunun tüm sosyal/pazarlık akışına %100 eşit katılır.

---

## Platform Accessibility API Integration

- **Hedef Platform:** Windows 10/11 PC (`Unity 6000.6.11f1`, `UI Toolkit` + `InputSystemUIInputModule`).
- **DPI & Çözünürlük Ölçekleme:** `PanelSettings` (`ScaleWithScreenSize`, referans `1920×1080`, `match = 0.5`) Windows DPI ölçeklemesi altında `1280×720` ile `3840×2160` pencerelerde düzen bütünlüğünü korur; ultra-wide (`21:9+`) monitörlerde HUD yan kenar boşlukları üst genişlik (`max-width`) kuralıyla dengelenir (`ADR-0005`).
- **Oyun İçi Erişilebilirlik Profili (`UiAccessibilitySettings`):** İşletim sistemi düzeyinde Unity `UI Toolkit` için otomatik OS hareket/kontrast sorgusu yerine v1'de oyun içi **Ayarlar** ekranından yönetilen ve yerel konfigürasyonda saklanan `TextScalePreset` (`100` / `125` / `150`), `ColorblindMode` (`5` tema) ve `ReducedMotion` (`bool`) bayrakları uygulanır.
- **Ekran Okuyucu / Windows UI Automation (UIA):** v1 kapsamında `NVDA` / `Narrator` UIA ağacı entegrasyonu yer almaz (`Known Intentional Limitations` altında belgelenmiştir).

---

## Per-Feature Accessibility Matrix

| Özellik / Ekran | Görsel (`Tier 2`) | Motor (`Tier 2`) | Bilişsel (`Tier 2`) | İşitsel (`Tier 2`) |
| :--- | :--- | :--- | :--- | :--- |
| **Lobi, Oda Kur/Katıl & Kurtarma Lobisi (`#2`)** | `>= 4.5:1` kontrast; `%100–%150` ölçekli form alanları; `ERR_*` kodları metin + hata ikonuyla gösterilir | Tam klavye gezinimi (`Tab` / `Enter` / `Esc`), tek tık Join Code kopyalama; `TextField` odaklandığında oyun kısayolları bastırılır | Ayar değişiminde *"Hazır sıfırlandı"* açık uyarısı; `allow_helper_bailout_escape` ve ek paket açıklamaları | Oda giriş/hazır/hata sesleri zorunlu görsel toast & durum metniyle ikizlenir |
| **5 Fazlı Tur Çubuğu, Ölüm Yağması & `Charity` (`#3`, `#7`)** | Aktif koltuk & faz etiketi yüksek kontrast + ikonla ayrılır; `DeathLooting` havuzu net listelenir | Tüm birincil faz butonları (`Kapıyı Tekmele`, `Belaya Bulaş`, `Odayı Yağmala`, `Turu Bitir`) tek tıkla çalışır (`>= 44×44 px`) | Yalnızca mevcut fazdaki yasal aksiyonlar etkin; `pending_trade_deliveries > 0` kilit nedeni gösterilir; `Charity` sayacı + onay | Tur geçişi ve zafer banner'ı eşzamanlı görsel + aksiyon logu satırı üretir |
| **2B `InHand` Yelpazesi & 3D Kart / `90° InBackpack` / *Hamal* (`#1`, `#4`, `#8`)** | Oynanabilir çerçeve vs kilit ikonu; `90°` yatay + `_Desaturate` + pasif rozeti; *Hamal*/*Hile*/*Lanetli Zamazingo* ikonları | Sürükle-bırak (`8–12 px` eşik) **veya** tıkla-seç / sağ-tık bağlam menüsü / `1–9` + `Enter` alternatifi (`IPanel.Pick` kapılı) | Tooltip'te taban + hesaplanmış `effective_card_bonus` + kilit nedeni; *Hamal* bırakmada ıskarta onay uyarısı | Kart oynama, kuşanma ve reddetme sesleri görsel çerçeve/animasyon ve log ile eşleşir |
| **Savaş, Açık Rüşvet & `8.0` sn / `10.0` sn Sayaçlar (`#5`)** | Yüksek kontrast güç karşılaştırması; Savaşçı eşitlik kalkanı; `5` temalı `8.0s`/`10.0s` halka + sayısal etiket | Tek tık/tek tuş `Space` *Pas*; *"Kaçışa Geç"*, *"Hamal'ı Kurban Et"* ve `1` Hazine seçimi klavye/tıklamayla erişilebilir | Katılım engeli (ör. `9.` seviye Elf) buton üzerinde gerekçeli kilit; kilitlenen teklif ve `PostCombatLockedSingle` etiketi | `8.0s`/`10.0s` tik sesleri opsiyonel; tüm *Pas*, müdahale ve zar sonuçları görsel + logda görünür |
| **Gecikmeli Takas (`#6`)** | Gizli el önizlemesi yalnızca iki tarafta yüksek kontrast kart kartuşuyla; borçlu kartta takas mührü ikonu | Teklif ve teslim tek tıklama ile (zaman aşımı yok); sağ-tık veya panel butonuyla teslim | `TradeProposalSession` süresizdir; `Soft Obligation Lock` hangi kartın neden kilitli olduğunu açıklar | Takas teklifi, teslim ve ara-tur otomatik iptal bildirimleri görsel kartuş + aksiyon logunda görünür |
| **3D Sculta Zar & Effekseer VFX (`#8`)** | `.reduced-motion` ile zar `0.20s` hızlı yerleşme ve hafif VFX solması; `> 3/sn` flaş yasak | Zar sonucu sunucu yetkili (`match_seed`); piksel-hassas tıklama veya zamanlı refleks gerektirmez | Zar sonucu (`1–6`), toplam kaçış bonusu ve başarı/Kötü Şeyler metni net bannerda özetlenir | `DiceBounceSfxEvent` (`>= 45 ms` debounce) yalnızca eşlikçidir; sonuç metin + 3D üst yüzle verilir |
| **Sohbet, Hızlı Emote & Aksiyon Logu (`#2`, `#8`)** | `Dynamic LiberationSans` Türkçe SDF; `240` kar. sayacı yüksek kontrastlı | `Enter` sohbet odağı, `Esc` metin odağından çıkış; `TextField` odaklanmasında kısayol bastırma | Kronolojik aksiyon logu masa hafıza yükünü azaltır; kopyalanabilir kurallar | Discord sesine tam alternatif: tüm iletişim ve masa olayları metin + hızlı emote ile akar |
| **Masaüstü Ses Mikseri (`#10`)** | Ayarlar menüsünde sayısal `%0–%100` etiketli sürgüler + açık *"Sessiz"* rozeti | `M` tek tuş sessize alma (yeniden atanabilir); sürgüler tıklama + ok tuşlarıyla çalışır | Net kanal etiketleri (*Ana Ses*, *Efektler*, *Arayüz*, *Ambiyans*) | `.efkefc` içinde sıfır gömülü ses; tüm sesler kontrollü mikser kanallarından geçer |

---

## Accessibility Test Plan

1. **Otomatik EditMode / PlayMode Testleri (`Munchkin.Tests.EditMode` & `PlayMode`):**
   - `ILocalizationService` Türkçe karakter (`ÇĞİIıÖŞÜçğöşü°×•₺`) kapsamı ve sıfır eksik UI anahtarı testi (`ui_tr.json`).
   - `IPointerUiGate.IsTextInputFocused` testi: `TextField` iç `TextInput` odaklıyken `Space`, `M`, `1–9` oyun kısayollarının kesinlikle tetiklenmediğini doğrular (`ADR-0005`).
   - `UiAccessibilitySettings` testi: `.text-scale-100/125/150`, `5` `.theme-*` sınıfı ve `.reduced-motion` değişimlerinin kök `VisualElement` sınıflarını, kart tween süresini (`0–50 ms`) ve zar süresini (`0.20 s`) doğru güncellediğini doğrular.
   - Sürüklemesiz giriş testi: Tıkla-seç / sağ-tık bağlam menüsü / `1–9` + `Enter` akışının bir kartı elden masaya oynama ve `90° InBackpack` kuşanma komutlarını sürükleme olmadan ürettiğini doğrular.
2. **Manuel Doğrulama Matrisi (Pre-Release / Polish Kapısı Öncesi):**
   - **Çözünürlük & Ölçekleme:** `1280×720`, `1920×1080`, `3840×2160` ve `21:9` ultra-wide çözünürlüklerde `%100` ile `%150` metin ölçeğinde Lobi, 5 Fazlı HUD, Açık Rüşvet ve `240` karakterlik sohbet taşma/kesilme denetimi.
   - **Renk Körlüğü & Renksiz Denetim:** `5` tema üzerinde Deuteranopia / Protanopia / Tritanopia simülasyonu + tam gri tonlama (grayscale) altında oynanabilir/kilitli kart, kazanan/kaybeden savaş, `90° InBackpack`, *Hamal*, *Hile*, *Lanetli Zamazingo* ve *Pas* ayrımının %100 okunabilir olduğunun doğrulanması.
   - **Sıfır Ses Testi:** Ses tamamen kapalıyken (`Master = 0%` veya `M` sessiz) `3+` turluk tam bir maçın (savaş, rüşvet, `8.0` sn / `10.0` sn sayaç, kaçış zarı, takas, `Charity`) yalnızca görsel ve aksiyon logu üzerinden eksiksiz oynanması.
   - **Sürüklemesiz Tam Maç Testi:** Fare sürükleme hareketi yapılmadan yalnızca sol tık, sağ tık ve klavye kısayollarıyla tam bir tur + savaş + takas + ekipman değişiminin tamamlanması.

---

## Known Intentional Limitations

1. **v1 PC Gamepad Muafiyeti ([ADR-0005](../docs/architecture/adr-0005-ui-toolkit-input-system-localization.md)):** Kullanıcı onaylı karar gereği v1 yalnızca **Klavye + Fare** girdisini hedefler; gamepad bağlamaları v1'de zorunlu tutulmaz. Mimari tekil `MunchkinInputActions.inputactions` üzerinden gelecekteki gamepad desteğine açık tutulmuştur.
2. **Sabit `8.0` sn (`PostCombatWindow8s`) ve `10.0` sn (`EscapeRollWindow`) Reaksiyon Sayaçları ([combat-bribery.md](gdd/combat-bribery.md), [entities.yaml](registry/entities.yaml)):** Çok oyunculu rekabetçi masa gerilimi ve ani kart müdahalesi kuralları gereği bu iki pencere v1'de `8.0` sn ve `10.0` sn olarak sabittir. Erişilebilirlik yükünü azaltmak için `150 ms` RTT telafisi, bağlantı kopmasında sayacın sıfırdan başlaması, tek tuş `Space` erken pası ve yüksek kontrastlı görsel halka + tıklama/klavye alternatifi uygulanır.
3. **Windows Ekran Okuyucu (`NVDA` / `Narrator` / UIA) Desteği Yok (v1):** `2.5D` uzamsal masa düzeni, 3D dünya kartları ve özel arkadaş grubu PC v1 kapsamı nedeniyle Windows UI Automation ekran okuyucu köprüsü v1'de yer almaz.
4. **Dokunmatik / Mobil Arayüz Yok ([project.yaml](../project.yaml)):** Proje yalnızca PC masaüstü (`1280×720` – `3840×2160`) için tasarlanmıştır.
5. **Türkçe-Öncelikli v1 Yerelleştirme (`ADR-0003`, `ADR-0005`):** v1 kart kataloğu (`276` kart) ve arayüz metinleri (`ui_tr.json`) Türkçedir; `ILocalizationService` mimarisi ek dil JSON'larına hazırdır.

---

## Audit History

| Tarih | Kapsam | Sonuç | Notlar |
| :--- | :--- | :--- | :--- |
| `2026-12-17` | İlk `/ux-design accessibility` tanımı | `Draft Complete` (İnceleme Bekliyor) | **Tier 2 — Standart PC Masaüstü** taahhüt edildi; `ADR-0005`/`0006`, `control-manifest.md` ve `5/5` MVP GDD ile hizalandı |
| *Planlanan* | `/ux-review accessibility-requirements` | *Bekliyor* | Pre-Production / Production kapısı öncesi doğrulama |

---

## External Resources

- **W3C WCAG 2.1 (Level AA):** Kontrast oranları (`>= 4.5:1` metin, `>= 3.0:1` büyük metin/UI bileşenleri) ve renk-dışı bilgi aktarımı ilkeleri.
- **Game Accessibility Guidelines (Basic & Intermediate):** Metin boyutu, renk körlüğü, özelleştirilebilir kontroller, hareket azaltma ve ses/altyazı eşdeğerliği kriterleri.
- **Xbox Accessibility Guidelines (XAGs):** `XAG 101` (Metin Görüntüleme), `XAG 102` (Kontrast), `XAG 106` (Görsel Dikkat Dağıtıcılar / Hareket Azaltma), `XAG 107` (Yeniden Atanabilir Girdi) ve `XAG 115` (Ses Çıkışı).
- **Unity `6000.6` UI Toolkit & TextCore Reference:** `PanelSettings` ölçekleme, USS tema sınıfları ve TextCore SDF Türkçe glif üretimi ([ADR-0005](../docs/architecture/adr-0005-ui-toolkit-input-system-localization.md)).

---

## Open Questions

1. **Oyuncu Yolculuğu Haritası Eksikliği (`design/player-journey.md`):** `design/player-journey.md` henüz oluşturulmamıştır (`ux-design` Faz 2b); oyuncu duygu/bağlam doğrulaması için `.claude/docs/templates/player-journey.md` şablonundan hazırlanması önerilir.
2. **Türkçe SDF Glif Kapsamı (`ADR-0005`):** `CaslonAntique-Bold.ttf` içindeki `ÇĞİIıÖŞÜçğöşü°×•₺` glif kapsamı ve eksik gliflerde `Dynamic LiberationSans` yedek fontuna görsel geçiş Unity 6 Editör'de ilk SDF üretiminde doğrulanacaktır.
3. **Mipmap + `%150` Ölçek Netliği (`ADR-0005` / `ADR-0006`):** `SpriteAtlas` Mipmap açıkken `1280×720` çözünürlükte `%150` metin ölçeğindeki 2B el kartı keskinliği Editör'de test edilecektir.
4. **HUD Bilgi Yoğunluğu Tavanı (`/ux-design hud`):** `#8` HUD tasarımında eşzamanlı üst-düzey bilgi gruplarının `<= 4–6` sınırında tutulduğu `/ux-design hud` aşamasında doğrulanacaktır.
