# Bootstrap ve Direct IP Paket Raporu

- Tarih 2026-12-18.
- Kullanıcı Bootstrap, Direct IP lobisi, ağ sahnesi/prefabı ve ayrı süreçli doğrulama paketini onayladı.
- Unity 6000.6.11f1, Windows x64, Mono geliştirme buildi.
- Paket uygulaması ve otomatik kontroller PASS. Sprint 4 resmî QA sonucu NOT ASSESSED.
- 4-4 Complete. 2-6 ve 2-7 In Progress. 1-8, 3-6 ve 4-5 açık.

## Uygulananlar

- Munchkin.Bootstrap içinde constructor DI, oturuma özel event bus/clock/MatchServer ve Initialize çağrılarından sonra transport başlangıcı.
- NetworkLobby sahnesinde serileştirilmiş UIDocument ve URP lobi kamerası. MatchGateway ağ prefabı ve istemci örneğini Initialize sonrasında NGO spawn yoluna veren prefab handler.
- UI Toolkit ile IPv4/port, masa açma/katılma, oyuncu adı/cinsiyet, hazır durumu, maç açılışı, sohbet ve ayrılma.
- Bağımsız Data/Localization köküne sabitli dosya sağlayıcı ve Türkçe UI tablosu. Presentation yalnız Contracts üzerinden komut ve durum tüketiyor.
- Oturum kapanışında NGO callback temizliği, sonraki bağlantı için yeni servis örnekleri ve aynı adrese maç içi dönüşte bellekte tutulan koltuk tokenı.
- Başlangıç kart paketi mevcut base_game varsayılanı. Relay kurulumu bu paketin sonraki aşamasında.

## Test sonuçları

| Kontrol | Sonuç | Kanıt |
| --- | --- | --- |
| EditMode | PASS, 264/264 | Önceki 258 test aynı tam adlarıyla başarılı. Bir lobi sorgulama ve beş yerelleştirme regresyonu eklendi. |
| PlayMode | PASS, 10/10 | Sekiz endpoint senaryosu, iki kez temiz host başlatma/kapatma ve kayıtlı sahnenin UI/komut entegrasyonu. |
| UI normal olay yolu | PASS | NavigationSubmit ile masa açma, profil kaydetme ve hazır olma. Test ayrılmayı doğrudan bağlantı servisi üzerinden çağırdı. Panel bağlantısı, görünür genişlik ve düğmeler sınandı. |
| Windows x64 Mono geliştirme buildi | PASS | Build-complete.log Success, çıkış kodu 0. |
| Gerçek Direct IP | PASS | Aynı bilgisayarda bağımsız bir Host ve iki Client süreci, tüm çıkış kodları 0. |
| Sohbet sırası | PASS | Üç süreçte aynı 1,2,3 gönderici sırası. |
| Maç açılışı ve gizlilik | PASS | Üç koltuğun hazır durumu gözlendi. İlk probe ad ve cinsiyet alanlarını üç görünümde karşılaştırmadı. Üç elin de boyutu 8. Her istemci kendi sekiz kartını aldı. Karşı el ve deste kimlikleri görünmedi. |
| Heartbeat ve reconnect | PASS | 2,5 saniye sonunda bağlantı açıktı. Bir istemci maç sırasında ayrıldı ve aynı koltukta sekiz özel kart gördü. Bu probe kart kimliklerini karşılaştırmadı ve sunucuda alınan heartbeat sayısını ölçmedi. Dönüş sonrası sohbet RPC'si üç süreçte de alındı. |
| UI render çıktısı | PASS | 1280×720 RenderTexture çıktısı incelendi. Türkçe metinler, kontrast ve düğme düzeni doğrulandı. |

EditMode koşumu 2026-12-18 16.47.16–16.47.18 TRT tarihinde tamamlandı. EditMode ve PlayMode başarısız/atlanan test sayıları 0. Son test koşumundan sonra Assets, Packages ve ProjectSettings altında kod, assembly, JSON, stil, sahne, prefab veya ayar değişikliği bulunmadı.

Son süreç denemesinde başlangıçtan ilk koltuk durumuna süre Host için 281 ms, Client 1 için 378 ms, Client 2 için 369 ms. Deneme loopback IPv4 üzerinde yapıldı. Bu ölçüm dış ağ bağlantı süresini veya Relay gecikmesini kapsamıyor.

## Kalıcı kanıt

[Kanıt klasörü](evidence/direct-ip-2026-12-18/) içindeki dosyalar geçici test klasöründen kopyalandı.

- [EditMode NUnit XML](evidence/direct-ip-2026-12-18/EditMode-complete.xml) ve [Unity günlüğü](evidence/direct-ip-2026-12-18/EditMode-complete.log).
- [PlayMode NUnit XML](evidence/direct-ip-2026-12-18/PlayMode-complete.xml) ve [Unity günlüğü](evidence/direct-ip-2026-12-18/PlayMode-complete.log).
- [Windows build günlüğü](evidence/direct-ip-2026-12-18/Build-complete.log).
- [Host](evidence/direct-ip-2026-12-18/host-delivery.txt), [Client 1](evidence/direct-ip-2026-12-18/client1-delivery.txt), [Client 2](evidence/direct-ip-2026-12-18/client2-delivery.txt) sonuçları ve aynı adlardaki .log dosyaları.
- [Panel yerleşimi](evidence/direct-ip-2026-12-18/ui-delivery.txt) ve [lobi render çıktısı](evidence/direct-ip-2026-12-18/ui-delivery.txt.png).

Çalıştırılabilir build `unity-game/Builds/NetworkLobby/MunchkinPC.exe`. Yanındaki MunchkinPC_Data, MonoBleedingEdge, UnityPlayer.dll ve diğer build bağımlılıkları birlikte tutulmalı. Unity Editor giriş sahnesi `unity-game/Assets/Scenes/NetworkLobby.unity`, Build Settings içinde etkin.

## Giderilen sorunlar

Runtime NetworkManager örneğinin NetworkConfig alanı açıkça oluşturuldu. Başlamamış lobide zorunlu seçim sorgusunun null karakter koleksiyonuna erişmesi düzeltildi. Gateway nesnesinin transport öncesi NetworkObject parent değişimi ve yinelenen spawn girişimi kaldırıldı. UIDocument sahnede serileştirilerek panel bağlantısı düzeltildi. Son render çıktısında taşan düğmeler ve metin alanı kontrastı düzeltildi. Regresyon ve PlayMode testleri bu normal giriş yollarını kapsıyor.

## Açık kontroller ve mevcut uyarılar

- Relay DTLS/Join Code, dış bilgisayarlar arası bağlantı, sürüm/katalog uyuşmazlığının canlı UI reddi ve 6 oyunculu ölçülmüş trafik NOT ASSESSED.
- UI Toolkit olay yolu otomatik test edildi. Son arayüz için fiziksel klavye/fare kontrolü tamamlanamadı. Bilgisayar denetim aracı Transport closed hatası verdi. Görsel kanıt oyun içi RenderTexture çıktısından alındı.
- Masa/HUD, kart etkileşimleri, tam savaş/kart etkisi çözümü, tam maç, Windows IL2CPP Release, Project Auditor ve hedef donanım performansı NOT ASSESSED.
- Katalog yükleyici base_cheese_grater_of_peace, base_mace_of_sharpness ve base_kneepads_of_allure için mevcut yinelenen kısıt uyarılarını yayımlıyor. Bu paket katalog verisini değiştirmedi.
- Effekseer/FixedShader derlemesinde üçüncü taraf integer modulus/divide performans uyarıları var. C# derleyici hata/uyarısı bulunmadı.

## Oynanabilirliğe kalan işler

Teknik Direct IP lobisi ve maçın ilk kart dağıtımı çalışıyor. Oynanabilir maç için masa/HUD ve kart komutları, savaş/kart etkilerinin uçtan uca çözümü, takas/ekonomi ve gerekli bot davranışları bağlanmalı. Ardından Relay, 3–6 oyunculu tam maç, kurtarma ve Windows Release kontrolleri tamamlanmalı. Gerçekleşmiş hız ve bu işlerin kalan kapsamı ölçülmeden kesin teslim tarihi verilmedi.

## Masa ve ilk savaşsız tur

Sonraki paket, ayrılma düğmesini, reconnect sonrası el kimliklerini, profil alanlarını ve Host tarafında heartbeat RPC sayısını doğruladı. [Masa paketi ve kanıt](tabletop-turn-2026-12-18.md)
