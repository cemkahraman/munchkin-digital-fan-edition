# Direct IP masasında ilk savaşsız tur

Sprint 4 kapsamında Windows x64 Mono geliştirme buildinde bir Host ve iki Client, aynı bilgisayarda bağımsız süreçlerde çalıştı. İki ek istemci yalnız uyumsuzluk kontrolü için bağlandı. Beş sürecin çıkış kodu 0. [Süreç kaydı](evidence/tabletop-turn-2026-12-18/acceptance-001209/processes.json)

## Masa ve kurallar

Sunucu aktif koltuğu, fazı, özel el görünümünü ve bağışta verilmesi gereken kart sayısını üretir. UI Toolkit masası, oyuncunun kendi elini ve herkese açık masa kartlarını gösterir. Hazırlıkta ekipman kartı için kuşanma komutu vardır. Bağışta her kart için alıcı veya izin verilen ıskarta seçilebilir. Sunucu komutları tekrar doğrular. Yeni bağış alanı için istemci durum biçimi ve el sıkışması sürümü 2'ye yükseltildi.

Ağ oturumu tamamlanan turu sunucuda bir kez ilerletir. Canavar çıktığında arayüz gerçek savaş fazını gösterir. Savaş çözümü, kalıcı kayıt ve kurtarma sonraki paketlerdedir.

## Çalıştırılan kontroller

| Kontrol | Sonuç ve kapsam |
| --- | --- |
| EditMode | 265/265 başarılı. Önceki 264 test aynı tam adlarıyla geçti. Sabit tohumla gerçek katalogdan açılan sıradan kapı, bağış fazı, yalnız bağışçının fazla kart sayısını alması ve tek seferlik tur devri sınandı. [XML](evidence/tabletop-turn-2026-12-18/EditMode.xml) |
| PlayMode | 11/11 başarılı. Önceki 10 test aynı tam adlarıyla geçti. Sahnedeki ayrılma düğmesi de NavigationSubmit ile çalıştırıldı. Aktif koltuğun komutu, diğer koltuktaki görünüm ve savaş fazında sahte tamamlama eyleminin bulunmaması kontrol edildi. [XML](evidence/tabletop-turn-2026-12-18/PlayMode.xml) · [Ad karşılaştırması](evidence/tabletop-turn-2026-12-18/regression.txt) |
| Build | Unity 6000.6.11f1 StandaloneWindows64 Mono Development başarılı. NetworkLobby sahnesi, MatchGateway prefabı ve EditorBuildSettings için SHA-256 özetleri önce ve sonra eşleşti. [Build günlüğü](evidence/tabletop-turn-2026-12-18/Build.log) · [Önce](evidence/tabletop-turn-2026-12-18/before-sha256.txt) · [Sonra](evidence/tabletop-turn-2026-12-18/after-sha256.txt) |
| Üç süreçli tur | base_game, tohum 2. Koltuk 2 gerçek masa düğmeleriyle kapıyı açtı, çözdü, odayı yağmaladı, tur sonunu ve bağışı onayladı. Üç süreçte de tur 2 ve aktif koltuk 3 gözlendi. Açılışta üç profilin adı, başlangıç cinsiyeti ve hazır durumu her süreçte karşılaştırıldı. Sohbet sırası üçünde de 1,2,3. [Host](evidence/tabletop-turn-2026-12-18/acceptance-001209/host.txt) · [Client 1](evidence/tabletop-turn-2026-12-18/acceptance-001209/client1.txt) · [Client 2](evidence/tabletop-turn-2026-12-18/acceptance-001209/client2.txt) |
| Gizlilik ve reconnect | Açılışta her görünüm yalnız kendi sekiz kartını aldı. Client 2 yeniden bağlandığında koltuğu, özel kartlarının örnek ve tanım kimlikleri eşleşti. Dönüş sohbeti tüm süreçlerde alındı. Tur 2 görünümünde de karşı el ve deste sızıntısı kontrol edildi. Host, kontrol noktasına kadar 5 istemci heartbeat RPC'si aldı. |
| Sürüm ve katalog reddi | Önceki protokol değerini bildiren istemci ve kendi manifestiyle geçerli, içeriği farklı JSON kataloğu yükleyen istemci UI üzerinden katıldı. İki istemci kapanışı tamamlayıp masaya girmeden ayrı Türkçe nedenleri gösterdi. [Sürüm](evidence/tabletop-turn-2026-12-18/acceptance-001209/client-version.txt) · [Katalog](evidence/tabletop-turn-2026-12-18/acceptance-001209/client-catalog.txt) · [Kopyanın içerik özetleri](evidence/tabletop-turn-2026-12-18/acceptance-001209/catalog-fixture.json) |
| Render | 1280×720 RenderTexture. Hazırlık fazında aktif koltuk, oyuncu başına el sayısı, yerel el, kuşanma ve kapı düğmeleri. Girdi olayları programatik üretildi. [Aktif oyuncu görüntüsü](evidence/tabletop-turn-2026-12-18/acceptance-001209/client2-table.txt.png) |

İlk koltuk durumuna süreler Host 240 ms, Client 1 326 ms ve Client 2 326 ms. Ölçüm aynı makinede IPv4 loopback üzerinden alındı. Ön denemede farklı kataloglu kopya ayağa kalkarken Host tur senaryosunu bitirip kapandı. İstemci kapanışı zaman aşımına uğradı. Yukarıdaki kabul koşumunda Host lobide her iki ret sonucunu bekledi.

## Açık kabul ölçütleri

2-6 için altı oyuncuda gerçek trafik ve spam/boyut sınırlarının canlı kabulü açık. 2-7 için Relay DTLS/Join Code, dış bilgisayarlar arası bağlantı, emote ve otomatik aksiyon logu açık. 1-8, 3-6 ve 4-5 için tam görsel kabul açık. Resmî Sprint 4 QA sonucu NOT ASSESSED.

Bir sonraki oynanabilir kilometre taşı üç oyuncuda savaşlı turun tamamlanmasıdır. Ardından uzak bağlantı ve trafik ölçümü, 3–6 oyunculu tam maç ve kurtarma, son olarak Windows IL2CPP Release, Project Auditor, fiziksel giriş ve hedef donanım ölçümleri gerekir.
