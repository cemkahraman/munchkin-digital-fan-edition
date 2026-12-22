# Sprint 4 QA Planı ve Uygulama Kanıtı

- Tarih 2026-12-18.
- Kapsam 2-6, 4-4 ve onaylı Bootstrap/Direct IP ek paketiyle 2-7'nin Direct IP bölümü.
- Motor Unity 6000.6.11f1, .NET Standard 2.1.
- Önceki taban 212 başarılı EditMode testi.

## Otomatik kontroller

- El sıkışması sürümü, katalog özeti, bozuk boyutlar, token kopyalama, bot koltuğu koruması, kapasite ve bağlantı devri.
- Komut token bucket, sohbet/emote/günlük aralıkları ve paylaşılan çıkış bütçesi.
- 276 kartlık Charity komutunun 960 bayt sınırı, her kısaltılmış gövdenin reddi, bilinmeyen komut ve sıfır sıra numarası.
- Gerçek NGO FastBufferReader üzerinden bozuk uzunluğun gövde ayrılmadan reddi ve sınırdaki gövdenin round-trip kontrolü.
- Karşı oyuncunun gizli el ve deste kartlarının istemci durum çözücüsünde reddi.
- Lanetli eşyanın atomik değişim ve gönüllü taşıma kilidi, temizliği ve zorunlu kayıp nedenleri.
- Bumerançer kayıp nedenleri, doğru oyuncunun sonraki turunda dönüş, ölüm iptali ve deste yenilemesi koruması.
- Lanet ve bekleyen dönüşlerin kayıt round-trip kontrolü, bozuk kaydın reddi.
- Eşya güçlendiricisinin lanetli toplamı sıfırlaması ve çalınmada yeni sahibe taşınması.
- Mevcut savaşta Cüce kaybı testinde zorunlu seçim aktörünün açılması ve temizlenmesi.

## Bootstrap teslimindeki canlı kontroller

| Kontrol | Sonuç | Gereken kanıt |
| --- | --- | --- |
| Gerçek NGO Host–Client RPC ve reconnect | PASS | Bir Host ve iki Client, aynı bilgisayarda ayrı Windows süreçleri |
| Direct IP lobi ve maç açılışı | PASS | Gerçek transport, profil/hazır, sohbet, gizlilik ve reconnect |
| Relay DTLS Join Code | NOT ASSESSED | Relay adaptörü ve gerçek servis oturumu |
| 3–6 oyuncuda ölçülmüş toplam ağ trafiği | NOT ASSESSED | Profiler/transport ölçümü |
| Teknik lobi ve Windows x64 Mono geliştirme buildi | PASS | Sahne, UI Toolkit paneli ve ayrı süreçli oturum |
| Masa/HUD, kart etkileşimi ve tam maç | NOT ASSESSED | İlgili arayüz ve savaş/kart etkisi paketleri |

Saf koruma bütçesi testleri gerçek ağ trafiği ölçümünü tamamlamıyor. [QA değerlendirmesi](qa-signoff-sprint-004-2026-12-18.md) ve [smoke değerlendirmesi](smoke-sprint-004-2026-12-18.md) yazıldı. 4-4 Complete, 2-6 In Progress. Resmî QA sonucu NOT ASSESSED ve sprint açık.

## Özel eşya kapanışındaki kanıt

- Unity 6000.6.11f1 EditMode sonucu 258/258 başarılı, 0 başarısız, 0 atlanan. Süreç çıkış kodu 0.
- Önceki 212 testin tamamı korundu. Önceki tabana eklenen toplam 46 senaryo çalıştı.
- Networking ve Core.Character derlemeleri üretildi. Derleyici CS hata/uyarısı görülmedi.
- 120 saniyelik zorunlu seçimde heartbeat gönderen oyuncular arasında yalnızca seçim aktörü için bot oylaması açıldığı sınandı.
- NUnit kanıtı `C:/Users/user/AppData/Local/Temp/MunchkinPC-Sprint004-CursedBig-20261218-124401/EditMode.xml`.
- Unity günlüğü `C:/Users/user/AppData/Local/Temp/MunchkinPC-Sprint004-CursedBig-20261218-124401/Unity.log`.

## Karara bağlanan kural birleşimi

Kullanıcı 2026-12-18 tarihinde lanetli Büyük eşyanın bonus vermese de limiti doldurduğunu ve Cüce kaybında takılı kalacağını belirtti. Diğer aktif Büyük eşyalar mevcut pasif çanta kuralıyla InBackpack'e alınır. Birden fazla lanetli Büyük eşyanın tümü takılı kalır. Normal ekipman boş yuvalarda kullanılabilir. Yeni Büyük eşya takılması reddedilir. Cüce kaybı laneti temizlemez. Laneti kaldıran büyü, ölüm ve hırsızlık temizleme yollarıdır.

Bir, iki ve üç lanetli Büyük eşya için gerçek kimlik kaldırma girişinden regresyon senaryoları eklendi. MatchServer üzerinden savaş ortası Cüce kaybında otomatik uzlaştırma, lanetin korunması ve savaş saatinin devam etmesi de sınanıyor. Kural yanıtı engeli giderildi.

## Bootstrap sonrası güncel kanıt

Güncel sonuçlar, kalıcı NUnit/Unity logları, ağ süreç kayıtları ve lobi render çıktısı [Bootstrap/Direct IP raporunda](bootstrap-direct-ip-2026-12-18.md) tutuluyor. 2-6 ve 2-7 In Progress. Resmî QA sonucu NOT ASSESSED. Son UI kabul kontrolü otomatik NavigationSubmit olaylarıyla yapıldı. Fiziksel klavye/fare ve dış bilgisayarlar arası oturum kanıtı bekleniyor.

## Masa ve ilk savaşsız tur

Kabul kontrolleri çalıştırıldı. Savaşsız tur, bağış, sıralı devir, reconnect kart kimlikleri, heartbeat RPC ve iki uyumsuzluk nedeninin UI üzerinden reddi doğrulandı. [Masa paketi ve kanıt](tabletop-turn-2026-12-18.md)

## İlk savaşlı tur ve han masası — 2026-12-20

284/284 EditMode, 13/13 PlayMode ve kayıtlı sahneden Windows geliştirme buildi başarılı. Son buildde üç Direct IP savaş senaryosu, iki yerel bot koşumu ve iki izleyicili 3–6 koltuk 1080p görsel galeri tamamlandı. Yetkisiz kararın görünür reddi, reconnect, özel el gizliliği ve tek ödül doğrulandı. Dolu envanterler katalog test durumlarını kullanıyor. Fiziksel giriş ve canlı deste yenileme animasyonu kabulü açık. Sprint 4 resmî QA NOT ASSESSED. [Güncel kapsam ve kanıt](combat-tabletop-2026-12-20.md)
