# Sprint 4 — Ağ Köprüsü ve Özel Eşya Entegrasyonu

- Plan tarihi 2026-12-18.
- Kullanıcı uygulama ve planlama paketini onayladı.
- Proje Production, iş akışı `standard`, ekip modu `solo_assisted`.
- Başlangıç ve bitiş takvimi henüz belirlenmedi.
- Regresyon tabanı Unity 6000.6.11f1 EditMode 212/212.

## Kapsam

| ID | Story | Durum | Tahmin |
| --- | --- | --- | --- |
| 2-6 | [NGO taşıma köprüsü ve paket korumaları](../epics/multiplayer-lobby-sync/story-006-ngo2-handshake-spam-bandwidth.md) | In Progress | 2,5 iş günü |
| 4-4 | [Lanetli eşya, Bumerançer ve ölüm entegrasyonu](../epics/character-equipment/story-004-cursed-thingy-boomerang-death-afk.md) | Complete | 1,5 iş günü |
| 2-7 | [Direct IP lobisi ve Relay/Join Code doğrulaması](../epics/multiplayer-lobby-sync/story-007-relay-join-code-direct-ip-playtest.md) | In Progress | Ek paket henüz tahminlenmedi |

Tahmin toplamı 4 iş günü. Gerçekleşmiş süre ve teslim tarihi ayrıca ölçülmelidir.

Kullanıcı Bootstrap, Direct IP lobisi, ağ sahnesi/prefabı ve ayrı süreçli doğrulama ek paketini onayladı. Yukarıdaki 4 iş günü ilk iki story'nin plan tahminidir. Ek paketin süresi ölçülmedi.

## Uygulama

- Networking assembly, sürümlü el sıkışması, kimliği taşıma katmanından çözülen komutlar, koltuk tokenları ve yeniden bağlanma köprüsü eklendi.
- Komutlar 960 bayt gövde sınırıyla taşınıyor. Özel mesajlar 32768 bayt sınırında doğrulanıyor. Sohbet, emote, komut ve çıkış bütçeleri monotonik saatle sınırlandırılıyor.
- Lanetli eşyanın gönüllü taşıma kilidi, sıfır bonusu, çalınma/ölüm temizliği ve hedefli zorunlu kaybı bağlandı.
- Bumerançer dönüşleri kayıp nedenine göre izleniyor. Bekleyen dönüşler deste yenilemesinden korunuyor ve sürümlü kayıt bölümünde saklanıyor.
- Zorunlu seçim yapan oyuncu MatchServer üzerinden ağ güncellemesine iletiliyor.
- Teknik bağımlılıklar nedeniyle Cards taşıma sınırı ve deste yenilemesi, sözleşmeler, MatchServer, lobi ve reconnect kodları da güncellendi.

## Özel eşya paketi kapandığındaki doğrulama

[QA planı ve çalıştırılmış kanıt](../qa/qa-plan-sprint-004-2026-12-18.md)

4-4 otomatik kabul ölçütleri ve kullanıcı kural kararı doğrulanarak kapatıldı. 2-6 gerçek NGO oturumu ve ölçülmüş trafik beklediği için In Progress. Sprint açık. 1-8, 2-7, 3-6 ve 4-5 açık kalıyor. Bootstrap, oynanabilir sahne, HUD, Relay/Direct IP oturumu, savaş ve kart etkisi çözümü sonraki paketleri gerektiriyor.

Bu aşamadaki tam EditMode koşumu 258/258 başarılı, 46 ek senaryo dahil. Canlı ağ ve görsel doğrulamalar NOT ASSESSED.

[Sprint 4 smoke değerlendirmesi](../qa/smoke-sprint-004-2026-12-18.md) · [QA değerlendirmesi](../qa/qa-signoff-sprint-004-2026-12-18.md)

## Bootstrap ve Direct IP ek paketi

Composition root, NetworkLobby sahnesi, MatchGateway prefabı, UI Toolkit lobi ve IPv4 adaptörü uygulandı. Windows x64 Mono geliştirme buildi üretildi. Üç bağımsız yerel süreçte gerçek oturum, profil/hazır durumu, sohbet, maç açılışı, kart gizliliği ve reconnect/resync doğrulandı. [Güncel paket raporu](../qa/bootstrap-direct-ip-2026-12-18.md)

İlk 258 testlik kayıt özel eşya kapanışının tarihsel kanıtıdır. Güncel otomasyon ve ağ kanıtları ek paket raporunda tutuluyor. Relay, dış bilgisayarlar arası oturum, 6 oyunculu trafik, masa/HUD/kart etkileşimleri, tam savaş/kart etkileri ve IL2CPP kabul kontrolleri açık.

## Masa ve ilk savaşsız tur

Kullanıcı onaylı paket tamamlandı. Üç süreçte savaşsız tur, bağış ve sonraki koltuğa devir, gerçek istemcide sürüm/katalog reddi, 265/265 EditMode ve 11/11 PlayMode doğrulandı. Sprint açık. [Paket raporu](../qa/tabletop-turn-2026-12-18.md)

## Yerel oyun ve oyuncuya göre görsel masa

266/266 EditMode, 11/11 PlayMode, yerelde 3 ve 6 koltuklu kurulum ve dört Direct IP sürecinde aynı açık kartın oyuncuya göre görünümü doğrulandı. Savaşlı tur ve tam maç kabulü açık. [Paket raporu](../qa/visual-table-2026-12-19.md)

## İlk savaşlı tur ve zindan hanı masası — 2026-12-20

Kullanıcı onaylı paket tamamlandı. Topal Goblin ve Salya Sümük ile sunucu yetkili zafer, kaçış, kötü sonuç, bağış ve tur devri uygulandı. Yerel bot aynı komut yolundan ilerliyor. 284/284 EditMode, 13/13 PlayMode ve kayıtlı sahneden NetworkLobbyBuilder.Build ile Windows x64 Mono Development buildi başarılı.

Son buildde üç ayrı Host+iki Client koşumu ile zafer, başarılı kaçış ve ayakkabı kaybı doğrulandı. Yeniden bağlanma, özel el gizliliği, yetkisiz kararın görünür reddi ve ödülün tek uygulanması geçti. İki yerel bot koşumu ve 3/4/5/6 koltuğun iki izleyicili 1080p kenarlıksız tam ekran görsel kabulü tamamlandı. Dolu envanterler katalog görsel test durumlarıdır. 12 player süreci çıkış 0 ve 45 oyun karesi kaydedildi. [Paket raporu ve kanıtlar](../qa/combat-tabletop-2026-12-20.md)

Sprint açık ve resmî QA NOT ASSESSED. 4-4 Complete, 2-6/2-7 In Progress, 1-8/3-6/4-5 Ready. Fiziksel giriş, canlı deste yenileme animasyonu, Relay/dış ağ, altı oyunculu trafik, tam maç, canlı dosyadan kurtarma, IL2CPP ve performans kabulü açık.
