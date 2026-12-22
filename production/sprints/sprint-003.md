# Sprint 3 — Kopma, Geri Bağlanma ve Şifreli Kayıt

- Plan tarihi 2026-12-18.
- Durum dört story’nin uygulama kapanışı tamamlandı, resmî QA sonucu NOT ASSESSED.
- Proje aşaması Production, iş akışı `standard`, ekip modu `solo_assisted`.
- Yapımcı değerlendirmesi `PR-SPRINT skipped — Solo mode`.
- Başlangıç, bitiş ve fiilî kapasite henüz belirlenmedi.

[QA planı](../qa/qa-plan-sprint-003-2026-12-18.md) · [Sprint durumları](../sprint-status.yaml)

## Hedef ve başlangıç durumu

Reaksiyon sıralaması, kopma/geri bağlanma, geçici bot koltuk devri ve şifreli kayıt akışlarını mevcut MatchServer ve tur motoruna bağlamak. Deterministik testlerle zamanlayıcı, gizlilik, duraklatma ve durum restorasyonunu doğrulamak.

Sprint 2’nin yedi aktif story’si tamamlandı. Birleşik Unity 6000.6.11f1 EditMode tabanı 168/168 başarılı, Sprint 1 regresyonu 95/95 ve Sprint 2 kapsamı 73/73 başarılı. Sprint 2’nin resmî QA sonucu NOT ASSESSED. Menü, HUD ve canlı Host–Client doğrulaması oynanabilir sahneyi bekliyor. [Sprint 2 kapanışı](../qa/qa-signoff-sprint-002-2026-12-18.md)

## Kapsam ve uygulama sırası

| Sıra | ID | Story | Başlama koşulu | İş günü |
| --- | --- | --- | --- | ---: |
| 1 | 2-3 | [150 ms RTT telafili reaksiyon FIFO hakemi](../epics/multiplayer-lobby-sync/story-003-rtt-compensated-fifo-arbiter.md) | 2-1 ve 1-6 tamamlandı. | 1,5 |
| 2 | 2-4 | [Kopma, oylama ve atomik koltuk devri](../epics/multiplayer-lobby-sync/story-004-reconnect-vote-temp-bot-handoff.md) | 2-1, 2-2 ve 2-3 tamamlandı. | 2,5 |
| 3 | 2-5 | [Şifreli otomatik kayıt ve kurtarma](../epics/multiplayer-lobby-sync/story-005-encrypted-autosave-recovery-lobby.md) | 2-1, 1-2 ve 1-3 tamamlandı. | 2,5 |
| 4 | 3-5 | [Tur duraklatma ve kayıt tetikleyicisi](../epics/turn-state-machine/story-005-turn-paused-autosave-trigger.md) | 3-1, 2-4 ve 2-5 tamamlandı. | 1,5 |

Toplam tahmin 8 iş günü. M için 1,5 ve L için 2,5 iş günü kullanıldı. Takvim ve kapasite bu tahminden türetilmedi. 2-5’in teknik önkoşulları hazır, tabloda önerilen uygulama sırası izlenecek. Bağımlılıklar tamamlandıkça bekleyen kayıtlar geliştirmeye hazır duruma alınacak.

3-5 bu planın onayıyla kapsama alındı. Bağımlılıklarıyla birlikte uygulama ve otomatik test kapanışı tamamlandı. 3-6 oynanabilir sahne, HUD ve 3–6 oyunculu canlı oturumu bekliyor.

## Uygulama ve mimari kontroller

- 2-3 için mevcut PostCombatWindowArbiter, IMonotonicClock ve MatchServer komut girişleri incelenerek ortak mantık yeniden kullanılacak.
- 2-4 için 10 saniyelik kopma algısı, koltuk başına 60 saniyelik bekleme, çoğunluk oylaması, 120 saniyelik AFK ve atomik insan/bot devri bağlanacak. Gizlilik filtreli tam resync doğrulanacak.
- 2-5 için kart, RNG, tur ve karakter durumu snapshot ile eksiksiz taşınacak. Şifreli zarf, atomik disk yazımı, insan eşlere çoğaltma ve kurtarma akışı uygulanacak.
- 3-5 için kopma ve savaş içi zorunlu seçim duraklatması ilgili sayaç kurallarıyla birleştirilecek. Kayıt yalnızca uygun TurnEndAutosave adımında tetiklenecek.
- Core derleme sınırları ve .NET Standard 2.1 uyumu korunacak. Governing ADR ve manifest sürümü uygulama öncesi denetlenecek. [Kontrol manifesti](../../docs/architecture/control-manifest.md)

## QA ve riskler

Mevcut 168 test yeni story testleriyle birlikte Unity 6000.6.11f1 EditMode içinde çalıştırılacak. Kod değişikliği sonrasında yeni NUnit XML ve Unity logu alınacak. Keşfedilen, geçen, başarısız ve atlanan test sayıları ile çıkış kodu kaydedilecek. [QA senaryoları](../qa/qa-plan-sprint-003-2026-12-18.md)

| Konu | Doğrulama yaklaşımı |
| --- | --- |
| Mevcut hakem ile yeni komut girişinin ayrışması | Aynı sınır senaryoları hakem ve MatchServer girişinde sınanacak. |
| Kopma, oylama, bot hamlesi ve insan dönüşünün çakışması | Sahte saat ve kontrollü hamle tamamlanmasıyla olay sıraları sınanacak. |
| Snapshot sırasında kısmi durum okunması | Değişmez kopya, kart korunumu ve eksiksiz round-trip doğrulanacak. |
| Takas ve bot sistemlerinin kalan entegrasyonu | Mevcut sözleşmeler, sahip olunan veri ve açık bağımlılıklar story kayıtlarında belirtilecek. |
| Oynanabilir sahne ve canlı ağ kanıtı eksikliği | Canlı kopma/dönüş, Relay/Direct IP ve başka oyuncunun kaydından oda açma gerçek oturumla doğrulanacak. Çalıştırılmış kanıtı bulunmayan kontroller NOT ASSESSED kaydedilecek. |

## Tamamlanma ölçütleri

- [x] Dört story’nin otomatik kabul ölçütleri ve bağımlılıkları doğrulandı, kapanış kanıtları kaydedildi. Canlı kontroller NOT ASSESSED.
- [x] Mevcut 168 test ve yeni EditMode testleri birlikte geçti.
- [x] Kopma, oylama, atomik devir, kayıt/restorasyon ve tur-sonu tetikleyicisi EditMode entegrasyonları doğrulandı.
- [x] NUnit XML ve Unity logu saklandı, story bazlı sonuçlar QA raporuna işlendi.
- [x] Sprint smoke ve canlı kontroller mevcut kanıta göre değerlendirildi, açık doğrulamalar belirtildi.
- [x] Kapsam içi açık S1/S2 hatalar değerlendirildi ve QA kapanış raporu yazıldı.

## Kapanış kaydı

2026-12-18 tarihinde dört story toplu onayla kapatıldı. Unity EditMode 212/212, önceki regresyon 168/168 ve yeni testler 44/44 başarılı. Canlı ağ, gerçek oturumda kurtarma ve yapı kontrolleri NOT ASSESSED. [Smoke raporu](../qa/smoke-sprint-003-2026-12-18.md) · [QA kapanış raporu](../qa/qa-signoff-sprint-003-2026-12-18.md)
