# Paket 2–3–4 — Birleşik uygulama ve kabul

24 Aralık 2026. Yetki: kullanıcı “iki, üç, dördü aynı anda yapalım; subagentlar kullanabilirsin” dedi ve kesilen çalışmanın devamını istedi. P1'in kaydedilmemiş kaynak değişiklikleri korunarak üç alt ajanla P2/P3/P4 paralel geliştirildi; ortak sözleşme, ağ, karar akışları ve kabul ana ajan tarafından birleştirildi.

**Durum:** P2–P4 kodu uygulandı, birleşik otomatik testler ve aşağıdaki gerçek süreçli ağ kabulü geçti. Yerel Windows buildi güncel. Commit, push veya GitHub sürüm yayını yapılmadı. Fiziksel kullanıcı oynanışı ayrı kabul olarak açık.

## Paket 2 — Ekipman, karakter ve UI

- Şövalye Feneri (`db_knight_light`) tek başına takılabilir; başka başlığın üzerine takılma desteği de sürer. Bir tabana bağlıyken taban kaybedilirse bağlı üst başlık doğru şekilde gider. Başka overlay kartlara toplu kural değişikliği uygulanmadı.
- Kart yüzü, hover/detay ve tooltip'lerde katalogdaki izinli/yasak ırk, sınıf ve cinsiyet koşulları Türkçe gösteriliyor.
- Koltuklarda güncel cinsiyet var; istemci artık lobi değerini değil maçtaki `CharacterState.Gender` değerini alıyor. Cinsiyet laneti sonrası değişiklik yeniden çizimi tetikliyor.
- Yerel kurulumdaki bot cinsiyeti seçimleri başlatma callback'inden gerçek bot koltuklarına aktarılıyor.
- İzleyicinin kendi karakter paneli büyütüldü. El yelpazesi panelin alanını, kartların alt köşeden dönmesini ve dönüşte oluşan yatay taşmayı hesaba alıyor; 20 kart ve 1280/1600/1920 genişlikler, 3/6 koltuk için test var.
- Hile! gerçek handler'ıyla çalışıyor; eldeki uygun ekipman da hedef listesinde. İptal, kart harcamıyor; bağlama ve kuşanma çekirdekte atomik yürütülüyor.
- Masaya konmuş kartı keyfi olarak yeniden gizli ele alma yolu; UI, Pickup komutu, tekli ve toplu kart hareketlerinde kapatıldı. Açıkça kaynaklandırılmış hırsızlık, teslim ve özel kart dönüşleri korunuyor.
- El, kuşanılmış ve çanta ayrı oyun bölgeleri olmaya devam ediyor. Tur sonu 5/6 kart sınırı yalnız el için.

## Paket 3 — İki taraflı canlı takas

- Oyuncu seçimiyle karşılıklı ekran açılıyor. İki oyuncu kendi kartlarını seçiyor; her sütunda verilecek/alınacak kartlar ve onay durumu var.
- Eldeki bütün kategoriler sunulabilir; kuşanılmış ve çantadaki uygun masa kartları da dahil. Kimliğe takılmış sınıf/ırk kartları sunulamaz.
- Sunulmayan rakip el kartları aktarılmıyor. Özel teklif ve teslim DTO'ları yalnız anlaşmanın iki tarafına gidiyor.
- Teklif revizyonlu: kart ekleme/çıkarma iki onayı da sıfırlar. Eski revizyon onayı reddedilir; tek onay teslim başlatmaz. Ret, görüşmeyi kapatmadan yeni teklif hazırlanmasına izin verir; ayrı iptal görüşmeyi kapatır.
- Anlaşma hemen kayda girer. Aktif tarafın kartı kendi turunda, diğer tarafın kartı kendi turunun başında ve Kapıdan önce teslim edilir.
- Bekleyen kart korumaya alınmaz. Çalınma, lanet, satış, oynama veya sahiplik/geçerlilik kaybı teslimi kalıcı olarak başarısız yapabilir. Daha önce verilmiş karşı kart geri sarılmaz.
- Elden gelen kart alıcının eline; masa ekipmanı alıcının çantasına gider. Kimlik/bonus otomatik etkinleştirilmez. Ek kart, Hamal, Hile!, güçlendirici ve bağlı başlık ilişkileri çekirdek olaylarıyla uzlaştırılır; birbirini yok edecek çakışan paketler önceden reddedilir.
- Bekleyen teslimler tamamlanmış tur snapshot'ında saklanır; geri yüklemede sıra ilerlemeden önce geri kurulur. Kapı öncesi teslim tekrar çalıştırılsa da kart çoğalmaz.
- Bot, kendi kartlarından sınırlı bir karşı teklif hazırlayabilir veya uygun anlaşmayı onaylayabilir; sunulmayan gizli eli açığa çıkmaz.
- Durum sınırları: taraf başına en çok 24 teklif kartı, toplam en çok 96 bekleyen kart; katılımcıya bütün kendi bekleyenleri ve son 16 tamamlanan kayıt gösteriliyor. Yoğun gerçek katalog paket ölçümü 26.856/32.768 bayt.

İlk statik incelemede eski `ProposeTrade` uyumluluk yolu üzerinden tahmin edilen rakip el kartının sunulmadan gösterilebileceği fark edildi. Eski komut artık rakipten yalnız açık masa kartı isteyebiliyor; ayrı regresyon testi var. Yeni canlı akışta her taraf kendi gizli kartını kendisi sunuyor.

## Paket 4 — Sınıf, ırk, lanet ve koruma

Ayrıntılı güç matrisi: [p4-class-race-curse-audit-2026-12-24.md](p4-class-race-curse-audit-2026-12-24.md).

- Savaşçı, Keşiş ve Büyücü kullanım bütçeleri oyuncu başına; iki aynı sınıf ortak sayacı tüketmez. Hırsız hainliği `(hırsız, hedef)` başına izlenir.
- Seviye 1 Hırsız hırsızlık yapamaz. Kuralların izin verdiği küçük masa ekipmanlarında lanetli veya Hamal taşımalı hedefler gereksiz yere dışlanmıyor; koruyucu eşya ve başarısız zar bedeli korunuyor.
- Buçukluk, kendi turunda seçtiği bir eşyayı bir kez iki katına satabilir. UI hangi eşyanın ikiye katlanacağını seçtirir; kullanılan hak istemciye iletilir.
- Ork ek seviyesi yalnız tek başına yeterli güç farkıyla kazanılan savaşta. Seviye 1 Ork ödeme yapamaz.
- Oyuncunun Orka attığı lanet, yıkıcı etki uygulanmadan karar durumuna girer: Ork kabul eder veya bir seviye öder. Seçili eşya/kimlik bu karar verilmeden kaybolmaz. Bekleyen kararın saatleri, bot yanıtı, revizyon ve doğru oyuncu doğrulaması var.
- Melez/Süper Munchkin yalnız ilgili tek ırk/sınıf dezavantajını kaldırır; ilgisiz sınıf/cinsiyet/diğer koşullar silinmez. Yardımcının da kimlik koşulları hesaplanır; aynı koşul iki oyuncuda var diye iki kez eklenmez.
- Yardımcı Büyücü kendi eliyle Cazibe Büyüsü kullanabilir. Uçma Büyüsü başarısız kaçış sonrası pencereye bağlıdır. P5'in yardımcıya özel kaçış modeli henüz yokken yardımcı bu eylemle boşa kart harcayamaz.
- Keşiş Dirilişi yalnız açık çekiş için: Kapıyı açarken veya yardımlı savaşın açık Hazine payında. Kapalı oda yağmalama çekişini değiştiremez.
- Açık Hazine payında Keşiş normal çekebilir veya elden kart atıp uygun Hazine ıskartasını alabilir. Önce savaş sahibi, sonra yardımcı payı; aynı çekiş grubunda ödenen kartların tekrar diriltilip döndürülmesi engellenir. Bot/uygunsuz durum normal çekişle ilerler; insan kararı sırasında oyun ve ilgili saatler bekler. Kazanma ilanı hazine kararına takılmaz.
- Oyuncu kaynaklı hedefli lanetlerde atan kişi uygun eşya/ırk/sınıfı seçer; yanlış veya belirsiz hedef kart harcamadan reddedilir. Kapı kaynaklı çözüm ayrı tutulur.
- Folyo Şapka oyuncu kaynaklı laneti engeller; Kapı lanetini engellemez. Pasif/lanetli koruyucu eşya yanlış bağışıklık vermez.
- Lanetli Zamazingo seçilen eşyaya bağlanır; bonus sıfır, gönüllü çıkarma kilidi ve birleşik envanter işareti aynı eşya üzerinde. Çalınma/ölüm/temizleme doğru bağları kaldırır; bekleyen takas teslimi bozulabilir.
- Bir Dilek Yüzüğü tek seçilen laneti kaldırır; bütün kalıcı etkileri topluca temizlemez. Yeni hedef ekranı ana UI'a bağlandı. Açılmış Kapı laneti ve dönüşüm istisnası ayrı yollarını korur.

## Birleşik ağ ve kaynak güvenliği

Yeni alanlar `ClientMatchState`, koltuk durumu, komutlar ve bounded wire codec üzerinden taşınıyor. Bağlantı/istemci durum protokolü **6**; bütün oyuncular aynı güncel buildi kullanmalı.

Gerçek ağ koşumu, gateway'in sayaç yuvarlarken `ClientMatchState` kopyasından yeni alanları düşürdüğünü yakaladı. `WithClocks` artık takas, teslim ve Ork/Keşiş kararlarını koruyor; iki özel regresyon testi bu yolu kapsıyor. İlk başarısız ağ logları saklandı, son kabulde kullanılmadı.

`NetworkLobby.unity`, `MatchGateway.prefab` ve `EditorBuildSettings.asset` değişmedi: build öncesi/sonrası 3/3 hash eşleşti. Yeni davranış mevcut kayıtlı sahne üzerinden kuruldu; sahne/prefab yeniden üretilmedi.

## Kabul kanıtları

Yerel kanıt kökü: `production/qa/evidence/p234-20261224/` (gitignore kapsamında).

| Kontrol | Sonuç | Kanıt |
| --- | --- | --- |
| Tam EditMode | **464/464 PASS**, başarısız/atlanan 0 | [editmode-06.xml](evidence/p234-20261224/editmode-06.xml) |
| Tam PlayMode/UI | **31/31 PASS**, başarısız/atlanan 0 | [playmode-04.xml](evidence/p234-20261224/playmode-04.xml) |
| Son Windows x64 Mono Development build | **PASS**, Unity çıkış 0 | [build-02.log](evidence/p234-20261224/build-02.log) |
| Gerçek 1 host + 2 client canlı takas | **3/3 PASS**; normal UI teklif/iki onay, iki tam tur, Kapıdan önce teslim, üçüncü oyuncu gizliliği | [host](evidence/p234-20261224/live-network-02/host.txt), [client1](evidence/p234-20261224/live-network-02/client1.txt), [client2](evidence/p234-20261224/live-network-02/client2.txt) |
| Ağ senaryosunun somut sonucu | Tohum 27; A=2, B=3, C=1. A kendi turunda verdi; C'nin kartı tur 3 başında, C Kapı çekmeden önce teslim oldu. Üç süreç aynı sonucu bildirdi. | Aynı üç rol dosyası; [çalıştırıcı](evidence/p234-20261224/run-live-network.ps1) |
| Gerçek ağdaki iki taraf ekranı | Teklifler ve alınacak/verilecek kartlar karşılıklı incelendi | [C/host ekranı](evidence/p234-20261224/live-network-02/host-trade.png), [A/client ekranı](evidence/p234-20261224/live-network-02/client1-trade.png) |
| 3/6 koltuk UI galerisi | **PASS**, 10 PNG; büyük panel, koşul detayı, takas, 1920×1080 ve 1280×720 | [galeri sonucu](evidence/p234-20261224/gallery-01/result.txt), [6 koltuk/720p](evidence/p234-20261224/gallery-01/table-6-720.png), [kart koşulu](evidence/p234-20261224/gallery-01/restrictions-3.png) |
| 20 kartlık el / panel sınırı | 1280/1600/1920 genişlik ve 3/6 koltuk; dönen kartlar kendi panelini örtmüyor | `Paket2CharacterUiTests`, son PlayMode XML |
| Ağ paket bütçesi | 276 katalog kopyası, 96 bekleyen +16 geçmiş, 48 teklif kartı, 64 hareket ve 6 koltuk içeren fixture: **26.856/32.768 bayt** | `TradeWireBudgetTests`, son EditMode XML çıktı bölümü |
| Son çalışma logları | Son 3 ağ rolü ve galeri logunda exception/assert/timeout taraması: **0 eşleşme** | `live-network-02/*.log`, `gallery-01/player.log` |
| Korunan sahne/prefab/build listesi | **3/3 hash eşleşti** | [protected-after-build.json](evidence/p234-20261224/protected-after-build.json) |

Testler; yeni davranışların yanında P1 hazırlık ve mevcut temel kuralların regresyonunu da kapsıyor. Eski atomik takas, kapalı çekiş Dirilişi ve yanlış `HandSlotDelta` test beklentileri yeni açık kurallara uyarlandı; başarısızlıkları gizlemek için test atlanmadı. Son testlerde 0 atlanan var.

## Görsel ve manuel test sınırları

Girdiler UI Toolkit olaylarıyla programatik gönderildi. Görüntüler çalışan UI'ın ekran dışı render hedefinden alındı; görünür Windows masaüstü/fiziksel fare-klavye kabulü değildir. Ağ takası görüntüleri gerçek ayrı süreçlerin gerçek yetkili durumundan; galeri ise yalnız herkese açık katalog verilerinden üretilmiş, açıkça etiketlenmiş yerleşim fixture'ıdır. Galeri karşı oyuncunun gerçek gizli elini okumaz.

Son buildde ayrıca P1'in gerçek yerel 3/6 başlangıç koşumunu tekrar başlatma denemesi **çalıştırılmadı**: otomatik onay inceleyicisi kullanım sınırına takıldığı için süreç oluşturulmadı. Bu güvenlik reddi değil, inceleme altyapısı sınırıydı; engel başka yöntemle aşılmadı. Son 464/31 otomatik test içinde P1 başlangıç regresyonları ve gerçek ağ kabulünde ortak hazırlık akışı geçti. Bu ek koşumun yapılmış olduğu iddia edilmiyor.

Farklı bilgisayarlar, altı insanlı ağ, Relay, tam maç ve fiziksel kullanıcı oynanışı bu pakette doğrulanmadı.

## Kullanılacak yerel build ve sonraki işler

`unity-game/Builds/NetworkLobby/MunchkinPC.exe` güncel. Yanındaki Data/Mono/UnityPlayer ve diğer bağımlılıkları birlikte kullanılmalı. Güncel uygulama, sunum, ağ ve bootstrap assembly hash'leri [build-assembly-hashes.json](evidence/p234-20261224/build-assembly-hashes.json) içinde.

Uygulanan kayıtlar: **P2 U-02/03/12/14/17/21; P3 U-05/09/10/24; P4 U-07/11/13/18/20/27** ve bunların ilgili U-22 UI kısmı.

Sıradaki kapsam P5: savaşçı × canavar başına ayrı kaçış, yardımcıya kendi kaçışı, Eküri, Görünmezlik, canavar saldırmama/takip istisnaları ve müdahale süresi. P6 Harita/Su Bulma ve P7 genel bot devri de açık. Bu işler P2–P4 bitti diye kapatılmadı.
