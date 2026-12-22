# Sprint 4 QA Değerlendirmesi

- Tarih 2026-12-18.
- Kapsam 2-6, 4-4 ve Bootstrap/Direct IP ek paketiyle 2-7'nin Direct IP bölümü.
- Otomatik test sonucu PASS, resmî QA sonucu NOT ASSESSED.
- Sprint 4 açık. Bu kayıt mevcut kanıt ve kapanış kararını içeriyor.

[Sprint planı](../sprints/sprint-004.md) · [QA planı](qa-plan-sprint-004-2026-12-18.md) · [Smoke değerlendirmesi](smoke-sprint-004-2026-12-18.md)

## Story kararları

| Story | Durum | Gerekçe |
| --- | --- | --- |
| 2-6 | In Progress | Gerçek 3 süreçli RPC/reconnect başarılı. Sürüm ve farklı katalog için canlı UI reddi doğrulandı. Altı oyuncuda trafik kabulü bekleniyor. |
| 4-4 | Complete | Özel eşya, ölüm, kayıt ve zorunlu seçim entegrasyonunun otomatik kabul kontrolleri başarılı. Kullanıcının lanetli Büyük eşya kararı uygulandı. |
| 2-7 | In Progress | Direct IP ve Bootstrap uygulandı. Relay DTLS/Join Code ve dış bilgisayarlar arası doğrulama bekleniyor. |

## Özel eşya kapanışındaki kanıtın doğrulanması

Unity 6000.6.11f1 NUnit XML 258/258 başarılı, 0 başarısız ve 0 atlanan içeriyor. Kaynak, paket ve proje ayarlarının koşumdan sonra değişmediği doğrulandı. Koşum tekrar edilmedi. Kanıt klasörü `C:/Users/user/AppData/Local/Temp/MunchkinPC-Sprint004-CursedBig-20261218-124401/`. Dosyalar `EditMode.xml` ve `Unity.log`.

Önceki 212 senaryodan 211'i değişmeyen tam adlarıyla başarılı. Tek savaş seçimi testi üç parametreli senaryoya genişletilmiş. Temel davranış korunmuş, net test sayısı 46 artmış. Ağ korumaları 18/18, özel eşya testleri 26/26, savaş seçimi entegrasyonu 3/3 başarılı.

## Açık kabul kontrolleri

Relay DTLS/Join Code, dış bilgisayarlar arası bağlantı, 6 oyunculu trafik, masa/HUD, kart etkileşimleri, tam maç, IL2CPP Windows Release, Project Auditor ve hedef donanım ölçümü NOT ASSESSED. Saf bütçe testleriyle ağ performansı kabulü verilmedi. Bu eksikler nedeniyle 2-6, 2-7 ve Sprint 4 açık tutuldu.

## Bootstrap sonrası güncel değerlendirme

Bootstrap composition root, sahne/prefab, Direct IP lobisi ve ayrı süreçli ağ düzeneği tamamlandı. Teknik lobi UI olayları PlayMode'da doğrulandı. Windows x64 Mono geliştirme buildi üretildi. Bir Host ve iki Client aynı bilgisayarda gerçek transport üzerinden profil/hazır, sohbet, maç açılışı, özel el gizliliği ve reconnect/resync denemesini geçti. [Güncel kanıt ve sınırlamalar](bootstrap-direct-ip-2026-12-18.md)

Ardından Relay bağlantısı, masa/HUD/kart etkileşimi ve eksik savaş/kart etkileri tamamlanmalı. Son adımda 3–6 oyunculu uçtan uca maç ve IL2CPP Windows Release doğrulanmalı. 1-8, 2-7, 3-6 ve 4-5 açık.

## Masa ve ilk savaşsız tur

265/265 EditMode, 11/11 PlayMode ve üç oyunculu loopback turu geçti. Altı oyuncuda gerçek trafik ölçümü 2-6 için açık. Sprint 4 resmî QA sonucu NOT ASSESSED. [Masa paketi ve kanıt](tabletop-turn-2026-12-18.md)

## İlk savaşlı tur ve han masası — 2026-12-20

Son taban 284/284 EditMode, 13/13 PlayMode ve başarılı Windows x64 Mono Development buildi. Üç loopback Host+iki Client savaş koşumu ve iki yerel bot koşumu zafer/kaçış/kötü sonuç sonrasında tur devrini tamamladı. Reconnect, özel el gizliliği, görünür yetkisiz komut reddi ve tek ödül kontrol edildi. 3–6 koltuk gerçek 1080p kenarlıksız tam ekranda karşılaştırıldı. Dolu envanter görüntüleri katalog test durumlarından üretildi.

Fiziksel kullanıcı girişi, canlı deste yenileme animasyonu, Relay/dış bilgisayarlar, altı oyunculu trafik, tam maç, canlı dosyadan kurtarma, IL2CPP ve performans kabulü açık. Resmî QA sonucu NOT ASSESSED. 2-6/2-7 In Progress ve Sprint 4 açık. [Güncel paket raporu](combat-tabletop-2026-12-20.md)
