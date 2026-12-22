# Sprint 1 QA Planı

- Tarih: 2026-12-17
- İş akışı: `/qa-plan sprint`
- Motor ve test aracı: Unity 6000.6.11f1, Unity Test Framework 1.8.0, NUnit EditMode
- Kapsam: Kart ve Deste Motoru ile Çok Oyunculu Lobi ve Senkronizasyon, toplam 9 story
- Kaynak: [Sprint 1 planı](../sprints/sprint-001.md), [Sprint durumu](../sprint-status.yaml), [Kart ve Deste Motoru GDD](../../design/gdd/card-deck-engine.md), [Çok Oyunculu Lobi GDD](../../design/gdd/multiplayer-lobby-sync.md), [Control Manifest](../../docs/architecture/control-manifest.md)

Bu plan test gereksinimlerini tanımlar. Aşağıdaki dosya yolları story’lerin `Test Evidence` bölümlerinden alınmıştır. Test sonuçları uygulama sırasında kaydedilecektir.

## Test özeti

| ID | Öncelik | Tür | Otomatik doğrulama | Manuel doğrulama |
| --- | --- | --- | --- | --- |
| 1-1 | Must Have | Logic | EditMode birim ve derleme sınırı testleri | Performans ölçüm koşullarını ve çıktısını kaydet |
| 1-2 | Must Have | Logic | EditMode katalog ve veri doğrulama testleri | Sprint smoke kontrolünde iki paket seçimini doğrula |
| 1-3 | Must Have | Logic | EditMode dağıtım, RNG ve kart bölgesi testleri | Sprint smoke kontrolünde tekrarlanabilir dağıtımı doğrula |
| 1-4 | Must Have | Logic | EditMode bonus ve kart etkileşimi testleri | — |
| 1-5 | Must Have | Logic | EditMode zamanlama ve yasallık testleri | — |
| 1-6 | Must Have | Logic | EditMode sabit saat, RTT ve iptal testleri | Sprint smoke kontrolünde tek kart kilidini doğrula |
| 1-7 | Should Have | Integration | EditMode oyuncu görünümü ve Harita testleri | Teslim edilirse dört oyuncu görünümünü smoke çıktısıyla doğrula |
| 2-1 | Should Have | Logic | EditMode lobi geçişleri ve saat testleri | Teslim edilirse hazır durumunun sıfırlanmasını doğrula |
| 2-2 | Nice to Have | Integration | EditMode dört oyunculu PrivacyGate testi | Teslim edilirse alıcılara göre projeksiyon çıktısını doğrula |

## Otomatik test senaryoları

Dosya yolları proje köküne göredir. Numaralandırılmış kabul ölçütleri ilgili story dosyasındaki sırayı izler.

### 1-1 — Saf C# sözleşmeler, .asmdef sınırları ve DomainEventBus

[Story ve kabul ölçütleri](../epics/card-deck-engine/story-001-contracts-asmdef-event-bus.md)

Dosyalar: `unity-game/Assets/Tests/EditMode/Foundation/DomainEventBusTests.cs` ve `unity-game/Assets/Tests/EditMode/Foundation/OrdinalStringSetTests.cs`. Tahmin: 8–10 senaryo.

- K1. Contracts, Data ve Cards derlemelerinin açık `rootNamespace`, `noEngineReferences: true` ve `useGUIDs: false` ile derlendiğini doğrula. Contracts proje derlemelerine bağımlı olmamalı ve Newtonsoft.Json referansı Data sınırında kalmalı.
- K2. İki bus örneği birbirinden bağımsız kalır. Yayın sırasında kendini kaldıran veya yeni dinleyici ekleyen abonelikler koleksiyon hatasına yol açmaz ve değişiklikler sonraki yayında uygulanır. `EventSubscription.Dispose()` aboneliği kaldırır. Isıtılmış `Publish` yolunda `0 B` GC ve `<= 0.05 ms` ölçümünü kaydet.
- K3. `OrdinalStringSet`, Türkçe `I/ı/İ/i` değerlerini ordinal karşılaştırır. `EffectValue` desteklenen türleri `JToken` sızdırmadan taşır. Sahip veya bölge değişimi olayı eski ve yeni değerleri içerir.

### 1-2 — Modüler JSON kart kataloğu ve SHA-256

[Story ve kabul ölçütleri](../epics/card-deck-engine/story-002-modular-card-catalog-loader.md)

Dosya: `unity-game/Assets/Tests/EditMode/Foundation/CardCatalogLoaderTests.cs`. Tahmin: 10–12 senaryo.

- K1. Temel paketi `73 + 95 = 168`, Deli Balta dâhil paketi `117 + 159 = 276` kopya olarak yükle. Her kartta genişleme ve görsel anahtarları bulunmalı, görsel varyant sayısı kopya sayısına eşit olmalı.
- K1 uç durumları. Bozuk JSON, bilinmeyen veya eksik zorunlu alan, ordinal mükerrer kart kimliği ve manifestteki benzersiz tanım ya da toplam kopya sayısı uyuşmazlığının yüklemeyi ve maç başlangıcını engellediğini doğrula.
- K2. Geçerli şema sürümüyle aynı girdi deterministik 32 bayt katalog özeti üretir. Dosya hash uyuşmazlığı, mutlak yol ve `..` geçişi reddedilir. Görsel anahtarları `ICardArtProvider` sınırında kalır.

### 1-3 — SeededRng, deste yaşam döngüsü ve dokuz kart bölgesi

[Story ve kabul ölçütleri](../epics/card-deck-engine/story-003-seeded-rng-deck-zone-machine.md)

Dosyalar: `unity-game/Assets/Tests/EditMode/Cards/DeckLifecycleTests.cs` ve `unity-game/Assets/Tests/EditMode/Cards/CardZoneStateMachineTests.cs`. Tahmin: 15–20 parametrik senaryo.

- K1. Her paket seçimi için 3, 4, 5 ve 6 oyuncuya kişi başı dört Hazine ve dört Kapı verilir. Deste kalanı `deste_toplamı - 4 × oyuncu_sayısı` ile eşleşir. Temel için Hazine `61/57/53/49`, Kapı `83/79/75/71`. Deli Balta dâhil Hazine `105/101/97/93`, Kapı `147/143/139/135`.
- K2. Aynı seed aynı sırayı üretir. Çoklu çekim sırasında deste tükenirse ıskarta yeni sayaçla karışır. `InCombat` ve `Resolving` kartları karışıma katılmaz. RNG durumu kaydedilip geri yüklendiğinde sonraki çekimler aynıdır.
- K3. Deste ve ıskarta boşken çekim sıfır kart döndürür, kart üretmez ve tur ilerler. Deste boş bildirimi doğrulanır.
- K4. Pasif ekipman `InBackpack` olur ve el limitinden sayılmaz. Tek kullanımlık kart indirilemez. Geri alma, faz, canlılık ve el sınırlarına bağlıdır. Bölge değişimi olayı yayınlanır. `ExiledFromMatch` kartı yenilemeye dönmez, Gelmiş Gelmiş dönüşümünde örnek kimliği korunur.

### 1-4 — Koşullu bonus, eşya geliştirici ve lanet kaynağı

[Story ve kabul ölçütleri](../epics/card-deck-engine/story-004-effective-bonus-enhancer-curse-origin.md)

Dosya: `unity-game/Assets/Tests/EditMode/Cards/EffectiveCardBonusTests.cs`. Tahmin: 10–14 parametrik senaryo.

- K1. Viking Kaskı İnsan için +1, Elf için +3 verir. İki koşul eşleşince örnek eşya `sum` ile +6, `max` ile +4 verir. Eşleşme yoksa taban bonus kalır. Takma Sakal yalnızca ilgili kısıtı karşılar. `ignore_restrictions` gerçek kimlikten gelen bonusu değiştirmez. Lanetli Zamazingo, geliştirici dâhil bonusu sıfırlar.
- K2. Geliştirici tek başına oynanamaz veya başka eşyaya taşınamaz. Eşya satılır, yok edilir veya ıskartaya giderse geliştirici ıskartaya gider. Hırsızlık, takas ve Ölüm Yağması durumunda eşyayı izler.
- K3. Folyo Şapka yalnızca `player_played`, Muskalı Takunya yalnızca `kick_open_door` kaynaklı laneti engeller. `card_effect` ayrı bir vaka olarak kontrol edilir.

### 1-5 — Kart oynama yasallığı ve zamanlama pencereleri

[Story ve kabul ölçütleri](../epics/card-deck-engine/story-005-timing-windows-dead-level10-guards.md)

Dosya: `unity-game/Assets/Tests/EditMode/Cards/CardTimingAndWindowTests.cs`. Tahmin: 12–16 parametrik senaryo.

- K1. Aktif savaşta iksir, lanet ve Dilek Yüzüğü FIFO akışında çözülür. İksir uygulanır. Lanet ile iptal kartı ıskartaya gider ve lanet yan etkisi oluşmaz.
- K2. Rakibin savaş dışı turunda `anytime` kabul edilir. Elden `immediate_on_draw` reddedilir. `immediate_on_draw_or_own_turn` kendi turunda savaş dışında kabul edilir.
- K3. Ölü oyuncunun altı yasak zamanlama etiketiyle gönderdiği kartlar elinde kalır. Canlı oyuncunun geçerli canavar ve güçlendirici hamleleri `InCombat` bölgesine geçer.
- K4. Seviye 9’da normal seviye kartı reddedilir. Kapıdan açılan İlahi Müdahale, iki uygun Keşiş için de seviye artış olayını üretir.

### 1-6 — 8 sn savaş sonu tek kart kilidi ve YOK OL!

[Story ve kabul ölçütleri](../epics/card-deck-engine/story-006-post-combat-8s-lock-exile-cancel.md)

Dosya: `unity-game/Assets/Tests/EditMode/Cards/PostCombatWindow8sTests.cs`. Tahmin: 12–16 parametrik senaryo.

- K1. Sabit sunucu saatiyle yerel 0 ms ve uzak 120 ms RTT girdilerini karşılaştır. 150 ms tamponda RTT telafisiyle daha erken tepki veren yasal kart kazanır. Eşit sürede seed tabanlı kura kullanılır. Telafi edilmiş tam 8000 ms reddedilir. 8040 ms’de gelen ve 7980 ms’ye telafi edilen paket kabul edilebilir. Yasal kart yoksa sonuç 8150 ms’de kesinleşir.
- K2. Yanlış zamanlama etiketi kilidi tüketmez. Sonraki ilk yasal kart kabul edilir.
- K3. Uygunsuz `any_combat` ve `anytime` kartları ile savaş sahibi veya yardımcının kendi kilidini kapatması reddedilir. Kilitliyken Dilek Yüzüğü laneti etkisizleştirir ve üçüncü normal kart reddedilir. YOK OL! hedefi kalıcı çıkarır ve harcanan kilit korunur.
- K4. İlahi Müdahale veya aktif canavara YOK OL! uygulanınca hedef desteye geri dönmez. Canavar iptalinde Odayı Yağmala açılmaz. Kaçış penceresinde 10 sn sayaç baştan başlar.

### 1-7 — Gizli el ve deste mahremiyeti, Harita önizlemesi

[Story ve kabul ölçütleri](../epics/card-deck-engine/story-007-hidden-hand-privacy-map-peek.md)

Dosya: `unity-game/Assets/Tests/EditMode/Cards/CardVisibilityPrivacyTests.cs`. Tahmin: 4–6 senaryo.

- K1. Host dâhil dört oyuncunun projeksiyonu ayrı değerlendirilir. Her oyuncuya kendi elindeki kimlikler ve diğer ellerin sayıları verilir. Kapalı deste kimlikleri görünmez.
- K2. Harita oynandığında üstteki üç Kapı kartı yalnızca oynayan oyuncuya gider. Host dâhil diğer oyuncular önizlemeyi alamaz ve sırayı değiştiremez.

### 2-1 — MatchServer, lobi durum makinesi ve sunucu saati

[Story ve kabul ölçütleri](../epics/multiplayer-lobby-sync/story-001-matchserver-lobby-state-clock.md)

Dosyalar: `unity-game/Assets/Tests/EditMode/Match/LobbySessionStateTests.cs` ve `unity-game/Assets/Tests/EditMode/Match/ServerClockAuthorityTests.cs`. Tahmin: 6–8 senaryo.

- K1. Üç insan ve bir botla paket veya ihanet kaçışı ayarı değişince insan hazır durumları sıfırlanır. Tüm gerekli seçimler ve hazır onayı tamamlanınca seçili kurallarla `InMatch` durumuna geçilir. İki koltuk, eksik cinsiyet seçimi veya eksik hazır onayı başlangıcı engeller. Varsayılan ihanet kaçışı ayarı kapalıdır.
- K2. İstemci günü sunucudan farklıyken tarih kuralı yalnızca `IServerClock.UtcNow` üzerinden çözülür.

### 2-2 — PrivacyGate ve hedefli takas önizlemesi

[Story ve kabul ölçütleri](../epics/multiplayer-lobby-sync/story-002-privacy-gate-targeted-preview.md)

Dosya: `unity-game/Assets/Tests/EditMode/Match/PrivacyGateTests.cs`. Tahmin: 3–4 senaryo.

- K1. Dört oyuncunun her biri kendi elini ve rakip el sayılarını görür. Kapalı deste verisi tüm çıktılarda gizlidir. Takasa seçilen gizli kartın kimliği yalnızca takas taraflarına ulaşır. Host hem takas tarafı hem de taraf dışı koltuk olarak kontrol edilir.

## Manuel QA ve smoke kontrolü

Uygulama tamamlandıktan sonra geliştirici `/smoke-check sprint` ile sonuçları gözden geçirir. Unity Test Runner’ın güncel NUnit çıktısı saklanır. Başarı için ilgili testlerin keşfedilmiş olması ve koşumun sıfır hatayla tamamlanması gerekir.

- [ ] Ortam smoke testi ve yeni sprint EditMode testleri birlikte çalışıyor.
- [ ] İki paket seçimi 168 ve 276 kart kopyasıyla yükleniyor. Geçersiz katalog maç başlangıcını engelliyor.
- [ ] Aynı seed ile başlangıç elleri aynı, yeniden karıştırma sırasında aktif kartlar yerlerinde.
- [ ] 8 sn pencere ilk geçerli kartla kilitleniyor. Erken reddedilen kart kilidi tüketmiyor. Zaman sınırı ve kaybeden kartın elde kalması kanıtlandı.
- [ ] 1-1 performans ölçümünde platform, ölçüm koşulları, süre ve GC sonucu kaydedildi.
- [ ] 1-7 veya 2-2 teslim edildiyse alıcı bazlı çıktılarda üçüncü tarafa kart kimliği sızmadığı doğrulandı.
- [ ] 2-1 teslim edildiyse ayar değişiminde hazır bayrakları sıfırlanıyor ve yeniden onaydan sonra maç başlıyor.

Her manuel kontrolde story ID’si, senaryo ve gözlenen sonuç QA kanıtına işlenir. Test çalıştırma yönergesi [Test Infrastructure](../../tests/README.md) belgesinde yer alır.

## Playtest kapsamı

Sprint 1’deki mantık ve projeksiyon story’leri için canlı oyuncu oturumu gerekmiyor. Kart ve Deste Motoru GDD K16’nın görsel sayaç ve kilit geri bildirimi, bu davranışı uygulayan card-deck-engine story-008’de doğrulanır. Relay Join Code ve Direct IP playtesti multiplayer-lobby-sync story-007 kapsamındadır.

## Tamamlanma ölçütleri

- [ ] Teslim edilen her story’nin kabul ölçütleri ilgili otomatik testle veya belgelenmiş manuel kanıtla doğrulandı.
- [ ] Story’de listelenen NUnit dosyaları mevcut ve yeni Unity EditMode koşumunda başarılı.
- [ ] Sprint smoke kontrolü tamamlandı ve sonuçları kaydedildi.
- [ ] Açık S1/S2 hata veya çözülmemiş regresyon kalmadı.
- [ ] Kod incelemesi kaydedildi ve şartları karşılayan story’ler `/story-done` ile tamamlandı.
