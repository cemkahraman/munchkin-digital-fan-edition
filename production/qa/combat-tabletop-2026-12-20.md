# İlk savaşlı tur ve zindan hanı masası

2026-12-20. Unity 6000.6.11f1, Windows x64 Mono Development, kayıtlı NetworkLobby sahnesi. Kullanıcının tek paket onayıyla savaş, masa sunumu ve kabul çalışmaları tamamlandı. Sprint 4 açık ve resmî QA sonucu NOT ASSESSED.

## Teslim edilen akış

Gerçek menü ve Direct IP lobisinden üç koltuklu maç açılıyor. Kapıdan Topal Goblin veya Salya Sümük çıktığında sunucu karşılaşmayı oluşturuyor. Masada taraf güçleri, Savaşçı eşitliği, ödül, kaçış değiştiricisi, zar ve sonuç gösteriliyor. Zafer kararı yalnız kazanırken, gönüllü kaçış yalnız yenilirken kabul ediliyor. Sonuçtan sonra tur sonu, gerekli bağış ve saat yönünde sıradaki koltuğa devir tamamlanıyor.

Topal Goblin’in kaçış +1 değeri, Salya Sümük’ün Elf’e karşı +4 koşulu ve Tabana Kuvvet Veren Ayakkabı’nın kaçış +2 etkisi katalogdan okunuyor. İki canavarın kötü sonucu mevcut special_handler_id alanına bağlandı. Goblin bir seviye kaybettiriyor. Sümük kuşanılmış ayak ekipmanını, ekipman yoksa bir seviyeyi alıyor. Seviye 1 altına düşmüyor. Hedefli kötü sonuç eşya üzerindeki laneti de temizliyor.

Yerel bot insanla aynı komut dağıtıcısı ve sunucu doğrulamasını kullanıyor. Uzak istemcinin oyuncu kimliği bağlantıdan çözümleniyor. Karar, karşılaşma kimliği ve fazla doğrulanıyor. Tekrarlı karar ödülü tekrar uygulayamıyor. Desteklenmeyen canavar veya otomatik eşya etkisi açık Türkçe nedenle gösteriliyor ve sonuç üretimi duruyor. Yardım, kart harcanan sınıf hamleleri ve tepki kartlarının kapsam durumu masada görünür.

Sekiz saniyelik zafer penceresi, 150 ms çekişme payı ve on saniyelik kaçış yanıt süresi sunucuda ilerliyor. Yeniden bağlanmada mevcut savaş ve yalnız dönen oyuncunun özel eli kuruluyor. Zorunlu seçimler ilgili sayaçları duraklatıyor. Savaş dışındaki oyuncunun bekleyen cinsiyet laneti cezası kendi savaşı için korunuyor. Lanetli Büyük eşya ve Cüce kaybı kuralları regresyonda doğrulandı.

## Masa

Sıcak han ışığı ve ahşap zemin için özgün bir ortam görseli üretildi. Onaylı referans görseli tasarım kaydı olarak korundu. Kart yüzlerinde verilen PNG, katalogdaki Türkçe ad ve açıklama birlikte kullanılıyor. 249/249 birincil çizimin bayt özeti verilen özgün Sprite veya Texture2D PNG’siyle eşleşiyor. [Çizim özetleri](evidence/combat-tabletop-20261220-171357/card-illustration-hashes.json)

Koltuklar 3, 4, 5 ve 6 oyuncuda eşit açılarla dağılıyor. Her izleyici altta oturuyor. Bütün koltuklar aynı boyut ve kapasitede kimlik, kuşanılmış eşya ve çanta alanına sahip. Yarım Kan ve Süper Munchkin kimlik alanında sınıflandırılıyor. Alan başlığı bütün açık kartları genişletiyor. Kart odağı ve ayrıntı görünümü tam Türkçe açıklamayı açıyor. Pasif çanta, lanet, Hile ve Hamal durumları ayırt ediliyor.

Özel el altta örtüşen yelpaze biçiminde. Fare veya klavye odağı kart yüzünü yükseltiyor ve kenarını aydınlatıyor. Merkezde Kapı/Hazine desteleri, kendi ıskartaları ve karşılaşma alanı bulunuyor. Üst ıskarta kartı motorun gerçek sırasından geliyor. Son bir saniyedeki sunucu kart hareketleri çekme, kuşanma, bağış, ıskarta ve deste yenilenmesi animasyonlarına kaynak oluyor. Rakibe kapalı verilen kartın hareket kaydı kart örneği veya tanım kimliği taşımıyor. Sıra taşı ve portre yazısı aktif koltuğu gösteriyor.

Windows başlangıcı 1920×1080 kenarlıksız tam ekran, FullScreenWindow olarak ayarlandı. Kabul koşumlarında gerçek Windows istemci alanı 1920×1080, pencere başlığı kapalı ve UI panelinin targetTexture alanı boş olarak ölçüldü.

## Çalıştırılan kabul kontrolleri

| Kontrol | Sonuç | Kanıt |
| --- | --- | --- |
| EditMode | PASS, 284/284, sıfır başarısız ve atlanan | [XML](evidence/combat-tabletop-20261220-171357/EditMode-approved.xml) |
| PlayMode | PASS, 13/13, sıfır başarısız ve atlanan | [XML](evidence/combat-tabletop-20261220-171357/PlayMode-approved.xml) |
| Kayıtlı sahneden Windows geliştirme buildi | PASS, NetworkLobbyBuilder.Build, çıkış 0 | [Log](evidence/combat-tabletop-20261220-171357/Build-approved.log) |
| Topal Goblin zaferi | PASS, bir Host ve iki bağımsız Client, tohum 32, üç çıkış 0 | [Host sonucu](evidence/combat-tabletop-20261220-171357/network-victory-approved/host.txt) |
| Topal Goblin başarılı kaçışı | PASS, aynı üç süreç yapısı, tohum 32, üç çıkış 0 | [Host sonucu](evidence/combat-tabletop-20261220-171357/network-escape-approved/host.txt) |
| Salya Sümük kötü sonucu | PASS, aynı üç süreç yapısı, tohum 4478, üç çıkış 0 | [Host sonucu](evidence/combat-tabletop-20261220-171357/network-footwear-approved/host.txt) |
| Yerel bot zaferi | PASS, tohum 12, bot 3’ten koltuk 1’e devir, çıkış 0 | [Sonuç](evidence/combat-tabletop-20261220-171357/local-victory-approved/local.txt) |
| Yerel bot kaçışı | PASS, tohum 455, bot 2’den koltuk 3’e devir, çıkış 0 | [Sonuç](evidence/combat-tabletop-20261220-171357/local-escape-approved/local.txt) |
| 3/4/5/6 koltuklu görsel stres | PASS, iki izleyici, koltuk başına dokuz açık kart, üç envanter alanı | [Sonuç](evidence/combat-tabletop-20261220-171357/gallery-approved/gallery.txt) |
| Gerçek 1080p pencere ve oyun kareleri | PASS, 45 kare ve karşılık gelen ekran ölçümleri | [Toplu doğrulama](evidence/combat-tabletop-20261220-171357/acceptance-summary.json) |
| Windows üzerinden otomatik giriş | Ana menüden yerel kuruluma tek tıklama gözlendi. Sonraki adımlar NOT ASSESSED | [Kayıt](evidence/combat-tabletop-20261220-171357/native-input/result.json) |
| Fiziksel kullanıcı klavye/fare girişi | NOT ASSESSED | İnsan tarafından tamamlanan giriş koşumu kaydedilmedi |

Son kabulde toplam 12 player sürecinin tamamı çıkış 0 bildirdi. Otomasyonlar UI Toolkit NavigationSubmit, odak ve pointer olayları ile normal komut geçidini kullandı. Üç ağ senaryosunun her birinde yetkisiz koltuk kararı ve tekrarlı karar reddedildi. Yetkisiz karar sonrasında Türkçe hata bildiriminin masada görünmesi de denetlendi. Aktif oyuncu zafer ve başarılı kaçış senaryosunda savaş sırasında kopup kendi koltuğuna ve aynı özel kart kimliklerine döndü. Sümük senaryosunda dönen oyuncu koltuk 3’tü. Her süreç kendi özel elini aldı, karşı el ve kapalı deste kimliği denetlendi. [Süreçler ve sonuçlar](evidence/combat-tabletop-20261220-171357/acceptance-summary.json)

## Ölçülen savaş sonuçları

| Senaryo | Sunucu sonucu | Tur sonu |
| --- | --- | --- |
| Goblin, tohum 32, ekipman kuşanılmış | Oyuncu 4, canavar 1. Koltuk 2 seviye 1→2 ve bir kapalı hazine aldı. Ödül bir kez uygulandı | Bağış tamamlandı, tur 2 ve aktif koltuk 3 |
| Goblin, tohum 32, ekipmansız | Oyuncu 1, canavar 1. Zar 4 + Goblin 1 = 5, kaçış başarılı. Ödül yok | Bağış tamamlandı, tur 2 ve aktif koltuk 3 |
| Sümük, tohum 4478, Muskalı Takunya | Oyuncu 1, canavar 1. Zar 4 + 0, kaçış başarısız. Ayak ekipmanı Hazine ıskartasına gitti, seviye 1 kaldı | Bağış tamamlandı, tur 2 ve aktif koltuk 1 |

Her senaryoda üç sürecin karşılaşma, sonuç, zar, seviye ve el adedi kaydı aynı çıktı. Canavar Kapı ıskartasına geçti. Hazine kartının yüzü yalnız yetkili elde gösterildi.

## Görsel kanıtın kapsamı

Dolu masa karşılaştırmaları gerçek Windows player içinde, herkese açık katalog tanımlarından kurulan görsel test durumlarıyla alındı. Koltuk başına üç kimlik, üç kuşanılmış kart ve üç çanta kartı yerleştirildi. Bu durumlar yoğunluk, eşit alan, taşma ve okunabilirliği sınar. Ağ savaşları ve yerel bot koşumları gerçek MatchServer durumuyla yürütüldü.

Üç, dört, beş ve altı kişilik düzenlerde iki izleyicinin yönü, eşit açılı dağılım, koltuk çakışmaları, merkezin açıklığı ve aynı kart kapasitesi ölçüldü. UI Toolkit’in piksele yuvarlaması için genişlik/yükseklik karşılaştırmasında 1,1 piksel eşik kullanıldı. Başlangıçta bir koltuk 345, diğerleri 346 piksel ölçüldü. Kapasite ve stil ölçüsü aynı. El için 1, 8 ve 20 kart durumları denetlendi. Kalabalık elde odaktaki kartın eylem düğmelerinin ekran sınırları içinde kaldığı programatik olarak ölçüldü. Ek eylem karesiyle birlikte son altı koşum 45 oyun karesi içeriyor.

- [Üç kişi](evidence/combat-tabletop-20261220-171357/gallery-approved/table-3-viewer-1.png)
- [Dört kişi](evidence/combat-tabletop-20261220-171357/gallery-approved/table-4-viewer-1.png)
- [Beş kişi](evidence/combat-tabletop-20261220-171357/gallery-approved/table-5-viewer-1.png)
- [Altı kişi](evidence/combat-tabletop-20261220-171357/gallery-approved/table-6-viewer-1.png)
- [Altı kişi, diğer izleyici ve kart odağı](evidence/combat-tabletop-20261220-171357/gallery-approved/table-6-viewer-2-hover.png)
- [Gerçek ağ savaşında aktif oyuncu](evidence/combat-tabletop-20261220-171357/network-victory-approved/client1-combat.png)

Windows giriş otomasyonunda ana menüden yerel kuruluma tıklama gözlendi. Sonraki adım öncesinde araç iki kez kullanıcı girdisi algıladığını bildirdi. Ek Windows giriş denemesi durduruldu ve kimliği doğrulanan test player süreci kapatıldı. Fiziksel giriş kabulü açık tutuldu.

Deste yenileme motoru EditMode regresyonunda doğrulandı. Canlı Windows oyununda deste tüketip yenileme animasyonunu izleyen ayrı kabul koşumu NOT ASSESSED. Çekme, kart açma, ekipman kaybı, ıskarta ve tur devri son ağ/bot koşumlarında gerçek sunucu durumundan yürütüldü.

## Kesintiden sonraki tamamlama

Son görünür komut reddi düzeltmesinden sonra EditMode-approved, PlayMode-approved ve Build-approved tamamlandı. Player tekrarları otomatik onay incelemesinin kullanım limiti yüzünden bekledi. Kullanıcının devam isteği sonrasında aynı onay yolu üzerinden altı yeni approved koşumu çalıştırıldı. Üç ağ koşumu, iki yerel bot koşumu ve görsel galeri başarıyla tamamlandı. Eski koşum dizinleri korunuyor. Önceki dört toplu manifestin kopyaları manifest-history-delivery dizininde saklanıyor.

## Regresyon ve korunan çalışma

Önceki 266 EditMode ve 11 PlayMode senaryosu karşılaştırıldı. Katalog işleyicileri değiştiği için iki parametreli katalog testinin beklenen özet metni güncellendi. Bu ad eşleştirmesi sonrasında eksik senaryo sıfır. EditMode’da 18, PlayMode’da iki senaryo eklendi. [Karşılaştırma](evidence/combat-tabletop-20261220-171357/verification.json)

Lanetli Büyük eşyanın limiti doldurması, Cüce kaybında takılı kalması, diğer uygun Büyük eşyaların çantaya geçmesi ve hedefli kayıpta lanetin temizlenmesi sınandı. Zorunlu seçim sırasında zafer ve kaçış sayaçlarının korunması mevcut entegrasyon testlerine eklendi. Savaşa katılmayan oyuncunun bekleyen cinsiyet cezası için regresyon eklendi.

NetworkLobby.unity, MatchGateway.prefab ve EditorBuildSettings.asset özetleri önceki QA kaydıyla aynı. Proje kökü ve unity-game Git deposu olarak algılanmadı. Dosya kapsamı zaman damgaları, bilinen yeni ikon kopyaları ve bayt özetleriyle kaydedildi. [Dosya kapsamı](evidence/combat-tabletop-20261220-171357/file-scope.json) · [Build dosyaları](evidence/combat-tabletop-20261220-171357/build-files.json)

İlk geliştirme koşumlarında eksik assembly referansı, katalog testlerinin eski özetleri, UI durum imzasında sayısal oyuncu kimliği kullanımı, yakalanmayan InvalidDataException ve piksel yuvarlama eşiği düzeltildi. İlk exclusive tam ekran koşumu görüntü geçişinde kaldı. Gizli pencere denemesinde pencere tanıtıcısı sıfır ölçüldü. Son kabul FullScreenWindow ve görünür test player pencereleriyle tekrarlandı. Ön koşumlar aynı yeni kanıt kökünde kendi adlarıyla tutuluyor.

## Sprint ve sonraki kabul işleri

Foundation/Core toplamı 21/26 Complete. 4-4 Complete, 2-6 ve 2-7 In Progress. 1-8, 3-6 ve 4-5 Ready. Bu dar paket yardım/pazarlık, çoklu canavar, genel pas mutabakatı, genel tepki kartları ve savaş kaynaklı ölüm/yağma çalışmalarının öncesindeki oynanabilir ilk savaşlı turu teslim ediyor.

Relay ve dış bilgisayarlar arası bağlantı, altı oyunculu ağ trafiği, tam maç, dosyadan canlı maç kurtarma, IL2CPP Release, Project Auditor, hedef donanım performansı ve fiziksel giriş sonraki kabul işleri olarak açık. Katalogdaki yinelenen kısıt uyarıları sürüyor. Önceki Effekseer shader uyarılarının performans kabulü bu pakette yapılmadı. Sprint 4 resmî QA sonucu NOT ASSESSED olarak korunuyor.

Çalıştırılabilir dosya unity-game/Builds/NetworkLobby/MunchkinPC.exe. Aynı dizindeki MunchkinPC_Data, MonoBleedingEdge, UnityPlayer.dll ve diğer build bağımlılıkları birlikte kullanılmalı.
