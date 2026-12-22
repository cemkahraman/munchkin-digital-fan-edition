# Sprint 3 QA Kapanış Raporu

- Tarih 2026-12-18.
- Proje aşaması Production.
- Kapsam 2-3, 2-4, 2-5 ve 3-5.
- Story uygulama testleri **PASS**.
- Resmî QA sonucu **NOT ASSESSED**.
- Toplu story kapanışı ve bu QA kayıt paketi kullanıcı tarafından onaylandı.

[Sprint planı](../sprints/sprint-003.md) · [QA planı](qa-plan-sprint-003-2026-12-18.md) · [Sprint durumu](../sprint-status.yaml) · [Smoke raporu](smoke-sprint-003-2026-12-18.md)

## Story bazlı test sonuçları

| Story | Tür | EditMode kanıtı | Sonuç |
| --- | --- | --- | --- |
| 2-3 | Logic | ReactionFifoArbiterTests 10/10 | PASS |
| 2-4 | Integration | ReconnectAndBotTakeoverTests 10/10 | PASS |
| 2-5 | Integration | EncryptedAutosaveRecoveryTests 17/17 | PASS |
| 3-5 | Integration | TurnPauseAndAutosaveTriggerTests 7/7 | PASS |

Yeni testler 44/44 başarılı. Önceki Sprint 1 ve Sprint 2 regresyonu 168/168 başarılı. Birleşik koşum 212/212 başarılı. Başarısız, atlanan ve belirsiz sonuç sayıları 0. Kabul ölçütleri, test kapsamı ve açık canlı doğrulamalar her story’nin Completion Notes bölümünde kayıtlıdır.

## Kanıtın doğrulanması

Unity 6000.6.11f1 EditMode koşumu 2026-12-18 12.04.47–12.04.49 TRT tarihinde tamamlandı. Unity logunda çıkış kodu 0 ve NUnit XML’de Passed sonucu doğrulandı. Toplam test süresi 1,2948434 saniye. Önceki 168 testin tam adları son XML ile karşılaştırıldı. Assets, Packages ve ProjectSettings girdilerinde koşum sonrasında değişiklik bulunmadığı kontrol edilerek mevcut kanıt kullanıldı.

Kanıt klasörü `C:/Users/user/AppData/Local/Temp/MunchkinPC-Sprint003-20261218-120441-813/`. Sonuçlar `EditMode.xml`, koşum kaydı `Unity.log` dosyasında. Bu kanıtlar geçici klasördedir.

## Entegrasyon kapsamı

RTT telafisi ve komut kuyruğu MatchServer girişinde doğrulandı. Kopma/oylama, token doğrulama, atomik bot-insan devri ve gizlilik filtreli resync saf C# koordinatörlerle sınandı. Kopma öncesi kuyrukta kalan komutlar geçersizleştirildi. Geçerli aksiyonlar AFK saatini yeniledi ve kopma beklemesi diğer bağlı insanların AFK süresinden çıkarıldı.

Kayıt doğrulaması AES-256-CBC ve HMAC-SHA256 zarfını, boyut sınırlarını, GZip bombası reddini, atomik dosya değiştirmeyi, eşzamanlı yazımı ve hata sonrası yeniden denemeyi kapsıyor. Üçüncü tur sonundan dördüncü tur başına restorasyon, ilk koltuktan farklı kurtarma Host’u, kart/sıra/RNG, Hamal/Hile/geliştirici bağlantıları, seviye/cinsiyet cezası, sürgün ve ölü koltuk durumu test edildi. Kalıcı botlar çoğaltma callback’inin alıcılarından çıkarıldı.

Alt sistem snapshot katılımcısıyla bekleyen takas verisinin taşınma sözleşmesi test edildi. Gerçek takas sistemi ve canlı bot motoruyla uçtan uca doğrulama açık. Tam restorasyon için DeckState.cs, DeathLootingResolver.cs ve TurnEvents.cs de güncellendi. Snapshot DTO’larının IL2CPP koruma kayıtları link.xml içine eklendi.

Charity durumu kopma boyunca korundu. Tepki pencereleri tam süreden yeniden başladı. Zorunlu Cüce ekipman seçimi sırasında kopma/dönüş, 300 ms’de duran savaş saatini korudu ve seçimden sonra saat 325 ms’ye devam etti. Tur sonu olayı ve şifreli kayıt bağlantısı tek seferli olarak test edildi.

## Performans kanıtı

Ölçümler 96 kartlık EditMode test kurulumunda alındı. Snapshot kopyası 50 tekrarın ortalamasında 0,047020 ms, tek kayıt başlığı listeleme 20 tekrarın ortalamasında 0,260915 ms, çıkış kuyruk tahliyesi 46,257000 ms oldu. Bu testteki 1 ms, 5 ms ve 2000 ms eşikleri geçti. Hedef donanım ve tam oyun oturumu ölçümü açık.

## Hata değerlendirmesi ve açık kontroller

QA kayıtlarında kapsam içi açık S1/S2 hata kaydı bulunmadı. Son koşumda başarısız test bulunmuyor. Bu değerlendirmede yeni hata kaydı açılmadı.

| Açık kontrol | Sonuç | Gereken kanıt |
| --- | --- | --- |
| Menü/lobi, HUD ve klavye/fare | NOT ASSESSED | Oynanabilir Unity sahnesinde canlı gözlem. |
| Relay/Direct IP Host–Client kopma/dönüş | NOT ASSESSED | Gerçek taşıma adaptörü üzerinden oturum. |
| NGO DisconnectClient, taşıma ayarı ve ağ üzerinden resync | NOT ASSESSED | Ağ köprüsü ve gerçek istemcilerle doğrulama. |
| Gerçek bot-insan devri ve takas entegrasyonu | NOT ASSESSED | İlgili sistemlerle çalışan maç. |
| CustomMessagingManager çoğaltması ve yeni Join Code ile kurtarma | NOT ASSESSED | Başka oyuncunun kaydından gerçek oda açılması ve devam. |
| Windows Mono/IL2CPP ve Project Auditor | NOT ASSESSED | Build/araç koşumu ve logları. |
| Hedef donanım FPS ve uzun oturum bellek/GC | NOT ASSESSED | Oynanabilir yapıda ölçüm. |

Assets altında Unity sahnesi bulunmadı ve EditorBuildSettings.asset sahne listesi boş. Canlı ağ/kurtarma ve yapı kanıtları bekleniyor. Resmî QA sonucu NOT ASSESSED olarak kaydedildi.

## Kapanış kararı

Dört story Complete ve sprint kayıtları done olarak toplu onayla kapatıldı. Otomatik uygulama testleri PASS. Smoke ve QA raporları mevcut kanıtı ve açık doğrulamaları kaydediyor. Multiplayer epic’i 5/7, tur epic’i 5/6 tamamlandı ve ikisi In Progress durumunda. 2-6 ve 2-7 ağ köprüsü/canlı ağ kapsamını, 3-6 oynanabilir sahne, HUD ve 3–6 oyunculu canlı oturumu bekliyor.
