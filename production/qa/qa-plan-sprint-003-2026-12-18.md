# Sprint 3 QA Planı

- Tarih 2026-12-18.
- Motor Unity 6000.6.11f1, C#, .NET Standard 2.1.
- Kapsam 2-3, 2-4, 2-5 ve 3-5.
- Regresyon tabanı mevcut 168 başarılı EditMode testi.

[Sprint 3 planı](../sprints/sprint-003.md) · [Sprint durumları](../sprint-status.yaml) · [Kontrol manifesti](../../docs/architecture/control-manifest.md)

Bu belge planlanan senaryoları tanımlar. Sonuçlar uygulama sonrası çalıştırılmış kanıtla kaydedilecek.

## 2-3 — Gecikme telafili reaksiyon hakemi

[Story ve kabul ölçütleri](../epics/multiplayer-lobby-sync/story-003-rtt-compensated-fifo-arbiter.md)

Planlanan test dosyası `unity-game/Assets/Tests/EditMode/Match/ReactionFifoArbiterTests.cs`.

- 2050 ms/0 ms yarı-RTT, 2090 ms/60 ms ve 2250 ms/400 ms girdileri 2050, 2030 ve 2100 ms üretir. Telafi 150 ms ile sınırlanır ve ikinci oyuncu kazanır.
- Host 7950 ms ve uzak 8000 ms/60 ms yarı-RTT vakasında uzak oyuncunun 7940 ms sonucu kazanır. Host’un 8000 ms isteği sıkı küçük-olma sınırında reddedilir.
- 20 ms varış ve 60 ms yarı-RTT sonucu 0 ms olur.
- Monotonik saat, komut kuyruğunun yeniden giriş koruması, tek kart kabulü ve kaybeden kartların elde kalması MatchServer girişinde doğrulanır. Mevcut hakem testleri de çalışır.

## 2-4 — Kopma, oylama ve atomik geri devralma

[Story ve kabul ölçütleri](../epics/multiplayer-lobby-sync/story-004-reconnect-vote-temp-bot-handoff.md)

Planlanan test dosyası `unity-game/Assets/Tests/EditMode/Match/ReconnectAndBotTakeoverTests.cs`.

- Dört insanlı maçta 10 saniyelik kalp atışı kaybından sonra kopma algılanır. Sonraki 60 saniyelik beklemenin sonunda kalan üç seçmene oylama açılır.
- Üç seçmende iki bot oyu geçici bot devrini sağlar. İki seçmende 1–1 eşitlik 60 saniye daha bekleme üretir. Bağlı seçmen yoksa oylama açılmaz.
- Çoklu kopmada koltukların bekleme süreleri ayrı izlenir. Savaş içi 120 saniye AFK aynı çoğunluk kuralını kullanır.
- 8 saniyelik pencerenin 4,2 saniyesinde, 150 ms çekişme tamponunda ve 10 saniyelik kaçış penceresinin 3,5 saniyesinde kopma sınanır. Tampon iptal edilir, kartlar elde kalır ve bot Thinking zamanlayıcıları iptal edilir.
- İnsan dönüşü veya bot devri sonrası 8/10 saniyelik tepki pencereleri tam süreden yeniden başlar.
- Geçerli 16 bayt session_token ile dönüşte mevcut tek atomik bot hamlesi tamamlanır, koltuk ConnectedHuman olur ve gizlilik filtreli tam resync alır. Geçersiz kimlik bilgisi ve tekrarlanan dönüş komutlarında durum tutarlılığı sınanır.

## 2-5 — Şifreli kayıt ve kurtarma

[Story ve kabul ölçütleri](../epics/multiplayer-lobby-sync/story-005-encrypted-autosave-recovery-lobby.md)

Planlanan test dosyası `unity-game/Assets/Tests/EditMode/Foundation/EncryptedAutosaveRecoveryTests.cs`.

- AES-256-CBC ve HMAC-SHA256 snapshot round-trip doğrulanır. Ham kayıtta düz metin card_id bulunmaz. Bozuk HMAC ve farklı MatchId reddedilir.
- 524288 bayt açılmış veri ve 65536 bayt disk zarfı sınırları doğrulanır. GZip sınırını aşan girdi kontrollü reddedilir.
- Atomik yazım, eksik geçici dosya artığı ve bozuk son kayıtta önceki sağlam tur kaydından kurtarma doğrulanır. Eşzamanlı/tekrarlanan yazımda tutarlı son durum denetlenir.
- Üçüncü tur sonu kaydı dördüncü turun başına döner. Paket seçimi, allow_helper_bailout_escape, ExiledFromMatch, match_seed, RNG durumu, shuffle_counter, deste/el/bölge sıraları, karakter/ekipman ve bekleyen takas verisi korunur. Kart korunumu kontrol edilir.
- Şifreli zarf yalnızca uzak insan eşlere çoğaltılır, bot alıcılar atlanır. CustomMessagingManager zarfı 32768 bayt sınırında doğrulanır.
- Ana iş parçacığında değişmez kopya en fazla 1 ms, kurtarma başlık taraması 5 ms altında ve çıkış kuyruk tahliyesi en fazla 2000 ms hedefleri ölçülür. Ölçüm ortamı kaydedilir.
- .NET Standard 2.1, HKDF uygulaması ve kriptografi/GZip tiplerinin link.xml korunumu denetlenir. Windows Mono/IL2CPP ve Project Auditor sonuçları çalıştırılabildiğinde kanıtlandırılır.

## 3-5 — Tur duraklatma ve kayıt tetikleyicisi

[Story ve kabul ölçütleri](../epics/turn-state-machine/story-005-turn-paused-autosave-trigger.md)

2-4 ve 2-5 bağımlılıkları bu toplu kapanışta tamamlandı. Planlanan test dosyası `unity-game/Assets/Tests/EditMode/Core/TurnPauseAndAutosaveTriggerTests.cs`.

- Charity sırasında PausedReconnectWait fazı ve dağıtım durumunu korur. İnsan dönüşünde veya bot devrinde kaldığı yerden devam eder.
- Kopma sonrası 8/10 saniyelik tepki sayaçları yeniden başlar. CombatPaused zorunlu seçim süresi kaldığı milisaniyeden devam eder.
- Üst üste kopma ve zorunlu seçim duraklatmasında her neden çözülene kadar uygunsuz ilerleme engellenir.
- OnTurnCompleted ve şifreli kayıt yalnızca TurnEndAutosave adımında, savaş/aktif sayaç/duraklatma bulunmadığında üretilir. Tekrarlanan değerlendirme aynı tur için çift kayıt üretmez.
- Core assembly’ler Feature veya Data katmanına bağımlılık eklemeden Application.Match üzerinden kayıt ve kopma akışına bağlanır.

## Canlı ve yapı kontrolleri

| Kontrol | Gerekli kanıt |
| --- | --- |
| Menü/lobi ve klavye/fare | Oynanabilir sahnede canlı gözlem. |
| Relay/Direct IP Host–Client | Gerçek bağlantı, kopma, dönüş ve gizli el resync gözlemi. |
| Başka oyuncunun kayıt paketinden kurtarma | Yeni oda/Join Code, koltuklara dönüş, Hazır ve aynı maç durumuyla devam. |
| Bot-insan koltuk devri | Canlı oturumda tek hamle sınırı ve kontrolün geri verilmesi. |
| Windows Mono/IL2CPP, Project Auditor ve performans | Çalıştırılan yapı/araç sürümü, log ve ölçüm sonuçları. |

Çalıştırılmış kanıtı bulunmayan kontroller NOT ASSESSED kaydedilecek. 3-6 oynanabilir sahne, HUD ve 3–6 oyunculu canlı oturum önkoşullarını bekliyor. [Kritik akış listesi](../../tests/smoke/critical-paths.md)

## Smoke ve QA kapanışı

- [x] Unity derlemesi ve test keşfi başarılı, koşum sıfır testle sonuçlanmadı.
- [x] Mevcut 168 test ve yeni story testleri birlikte geçti.
- [x] Story otomatik kabul ölçütleri testlerle eşleştirildi ve bağımlılıklar doğrulandı. Açık canlı doğrulamalar raporlandı.
- [x] NUnit XML, Unity logu, koşum zamanı, test sayıları ve çıkış kodu kaydedildi.
- [x] Canlı/yapı kontrol sonuçları kanıtlarıyla veya NOT ASSESSED olarak kaydedildi.
- [x] Kapsam içi açık S1/S2 hatalar değerlendirildi, smoke ve QA kapanış raporları yazıldı.

## Kapanış sonucu

2026-12-18 tarihinde mevcut Unity 6000.6.11f1 EditMode kanıtıyla 212/212 başarılı sonuç doğrulandı. Önceki 168 test ve yeni 44 test geçti. Story bazlı kanıtlar ve açık kontroller raporlara işlendi. Resmî QA sonucu **NOT ASSESSED**. Canlı ağ, kurtarma, build ve Project Auditor kanıtları bekleniyor. [Smoke raporu](smoke-sprint-003-2026-12-18.md) · [QA kapanış raporu](qa-signoff-sprint-003-2026-12-18.md)
