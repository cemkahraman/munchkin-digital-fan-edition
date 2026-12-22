# Görsel masa, ana menü ve yerel oyun

Unity 6000.6.11f1, Windows x64 Mono Development. Başlangıç sahnesi NetworkLobby. Sprint 4 açık, resmî QA sonucu **NOT ASSESSED**.

## Teslim edilen akış

Ana menüde **Yerel Oyun** ve **Çevrim İçi Oyun** bulunur. Yerel kurulum dört koltukla açılır. Oyuncu, bir insan ve 2–5 bot için koltuk sayısını ayarlayabilir, her koltuğa altı özgün portreden birini seçebilir. Çevrim içi giriş mevcut IPv4 lobisine açılır. Portre seçimi ağ durumuyla çoğaltılır.

Masa her izleyiciyi alt koltuğa yerleştirir. Eldeki kartların kimlikleri sahibinin projeksiyonunda kalır. Kuşanılmış ve çantadaki kartlar sahibinin önünde, karşılaşma kartları ortada gösterilir. Kart seçimi Türkçe başlık, açıklama ve çizimi büyütür. 249 kart tanımının her biri proje içindeki birincil katalog çizimine bağlıdır. Aynı tanımın fiziksel kopyaları aynı çizimi kullanır. [Görsel eşleme ve test sayımları](evidence/visual-table-2026-12-19/verification.txt)

Yerel oturum ağ bağlantısı açmadan MatchServer üzerinden ilerler. Sunucu botun hazırlık, kapı, yağma, tur sonu ve bağış işlemlerini oyun kurallarıyla denetler. Oyuncunun UI komutları Contracts geçidinden iletilir. Savaş fazında çözümün beklediği masada belirtilir.

## Doğrulama

| Kontrol | Sonuç ve kanıt |
| --- | --- |
| EditMode | 266/266 geçti. Önceki 265 tam ad korundu. Ek testte tohum 11 ile savaşsız bot turu insana devredildi ve ağ kodlamasında portre korundu. [XML](evidence/visual-table-2026-12-19/EditMode-art.xml) |
| PlayMode | 11/11 geçti. İki test grubunda da başarısız veya atlanan test sıfır. [XML](evidence/visual-table-2026-12-19/PlayMode-art.xml) |
| Windows build | Kayıtlı sahne ile Build giriş noktası başarılı. Sahne, gateway prefabı ve build ayarlarının özetleri önceki teslimle aynı. [Build logu](evidence/visual-table-2026-12-19/Build-releasecheck.log) · [Özetler](evidence/visual-table-2026-12-19/protected-assets.txt) |
| Yerel player | İki mod düğmesi, dört varsayılan koltuk, insan portresini değiştirme, 3 ve 6 kişilik masaya oturma, 2 ve 5 bot, koltukların çakışmaması, altta izleyici, özel el, kart ayrıntısı ve menüye dönüş kontrol edildi. [Sonuç](evidence/visual-table-2026-12-19/local-delivery/local.txt) · [Ana menü](evidence/visual-table-2026-12-19/local-delivery/home.png) · [Kurulum](evidence/visual-table-2026-12-19/local-delivery/setup.png) · [Altı kişilik masa](evidence/visual-table-2026-12-19/local-delivery/table-6.png) |
| Dört bağımsız süreç | Bir Host ve üç Client, IPv4 loopback. Dört hazır profil, portreler, başlangıçta kişi başına 8 özel kart, aynı sohbet sırası, bağlantının heartbeat aralığı boyunca sürmesi ve kuşanma sonrası gizlilik doğrulandı. Her süreç açık kartın aynı örneğini (10), sahibini (2), çizimini ve ayrıntı başlığını gördü. Oyuncu 2 ayakkabıyı kuşanınca özel eli yediye indi. Dört görünümün her birinde kendi koltuğu altta. [Host](evidence/visual-table-2026-12-19/network-delivery/host.txt) · [Client 1](evidence/visual-table-2026-12-19/network-delivery/client1.txt) · [Client 2](evidence/visual-table-2026-12-19/network-delivery/client2.txt) · [Client 3](evidence/visual-table-2026-12-19/network-delivery/client3.txt) |
| Render | 1280×720 UI Toolkit RenderTexture. Açık ayakkabı sahibinin ekranında altta, Host ekranında solda ve iki ekranda da düz okunuyor. Kurulum etiketlerinin kontrastı artırıldı, masa sohbeti açılır hâle getirildi, uzun başlık için açık kart genişletildi. [Sahibinin ekranı](evidence/visual-table-2026-12-19/network-delivery/client1-table.png) · [Host ekranı](evidence/visual-table-2026-12-19/network-delivery/host-table.png) |
| Üç süreçli regresyon | Sabit tohum 2 ile Client 2 kopup aynı koltuğa ve özel kart kimliklerine döndü. Sohbet RPC'sinden sonra bir savaşsız tur, yağma ve bağış tamamlandı. Üç süreç tur 2 ve aktif koltuk 3 bildirdi. Host 6 istemci heartbeat RPC'si aldı. Sürümü eski bildiren istemci ve yerelde geçerli farklı kataloglu istemci Türkçe ret nedenini arayüzde doğruladı. [Host](evidence/visual-table-2026-12-19/network-regression-final/host.txt) · [Dönen istemci](evidence/visual-table-2026-12-19/network-regression-final/client2.txt) · [Sürüm reddi](evidence/visual-table-2026-12-19/network-regression-final/client-version.txt) · [Katalog reddi](evidence/visual-table-2026-12-19/network-regression-final/client-catalog.txt) |

Dört kişilik koşumda başlatmadan ilk koltuk durumuna süreler Host 328 ms, istemciler 367, 357 ve 378 ms. Bunlar tek bilgisayardaki oturum açılış süreleridir. Arayüzde NavigationSubmit olayları programatik gönderildi. Son değişiklik açık kartın stil genişliğiydi. Ardından Windows buildi, dört süreçli kabul ve yerel görsel kontroller tekrarlandı.

İlk katalog ret denemesinde alternatif test kopyasının manifest özeti Windows satır sonlarıyla hesaplandığı için istemci ağ bağlantısına ulaşmadan yerel doğrulamada durdu. Test kopyasının satır sonları düzeltildi ve ret kontrolü bağımsız istemciyle tekrarlandı. Ana katalog dosyaları korunmuştur. Katalogdaki üç yinelenen kısıt ve Effekseer/FixedShader tamsayı işlem uyarıları sürüyor.

## Sprint ve sonraki kabul kapıları

Foundation/Core story dosyalarında 21/26 Complete. 2-6 ve 2-7 In Progress, 1-8, 3-6 ve 4-5 Ready. Devirdeki 264/10 otomasyon sayıları Direct IP paketine aitti. Bir önceki savaşsız tur tesliminde 265/11 ve istemci üzerinden sürüm/katalog reddi zaten kayıtlıydı. Proje kökü Git deposu olarak algılanmadı.

Cüce kaybında lanetli Büyük eşyaların korunması ve diğer Büyük eşyaların çantaya alınması EditMode regresyon kapsamındadır. GDD ve zorunlu kayıp testlerinde hedefli yok etme, eşyanın ıskartaya gitmesiyle bağlı laneti de kaldırır. [Kural](../../design/gdd/character-equipment.md) · [Testler](../../unity-game/Assets/Tests/EditMode/Core/CursedThingyBoomerangAndDeathTests.cs)

1. **Savaşlı tur.** Canavar açılışından zafer veya kaçışa, kart etkileri ve ödül ya da kötü sonuçtan sonraki oyuncuya devre kadar üç koltukta aynı sonuç. Botun karşılaşmada ilerleyebilmesi. Direct IP üzerinden gerçek komut ve özel görünüm mevcut olduğu için oynanabilirliği şu anda bu adım sınırlıyor.
2. **Uzak bağlantı ve ağ bütçesi.** Relay DTLS/Join Code ile iki ayrı bilgisayarın aynı masaya girmesi, altı oyuncuda toplam trafik ölçümü ve iletişim/aksiyon kayıtları.
3. **Tam maç ve kurtarma.** Takas, ekonomi ve bot kararlarıyla 3–6 kişilik oyunun zafer koşuluna ulaşması, kayıtlı maçtan dönüşte koltuk ve durumun eşleşmesi.
4. **Yayın kabulü.** Fiziksel klavye/fare, Windows IL2CPP Release, Project Auditor ve hedef donanımda ölçüm. Bu pakette bu kontroller, harici ağ ve tam maç çalıştırılmadı.
