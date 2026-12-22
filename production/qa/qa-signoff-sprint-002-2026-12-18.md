# Sprint 2 QA Kapanış Raporu

- Tarih 2026-12-18.
- Proje aşaması Production.
- Kapsam yedi aktif Logic story.
- Story uygulama testleri **PASS**.
- Resmî QA sonucu **NOT ASSESSED**.
- Story kapanışı ve QA yazma paketi kullanıcı tarafından toplu olarak onaylandı.

[Sprint planı](../sprints/sprint-002.md) · [QA planı](qa-plan-sprint-002-2026-12-18.md) · [Sprint durumu](../sprint-status.yaml) · [Smoke raporu](smoke-sprint-002-2026-12-18.md)

## Teslim edilen story’ler

| Story | Tür | EditMode test kanıtı | Sonuç |
| --- | --- | --- | --- |
| 3-1 | Logic | TurnPhaseStateMachineTests 10/10 | PASS |
| 3-2 | Logic | WinConditionEvaluatorTests 15/15 | PASS |
| 3-3 | Logic | TradeGateAndCharityPhaseTests 5/5 | PASS |
| 3-4 | Logic | DeathLootingAndRespawnTests 8/8 | PASS |
| 4-1 | Logic | CharacterIdentityTests 6/6 | PASS |
| 4-2 | Logic | EquipmentSlotsAndBackpackTests 10/10 | PASS |
| 4-3 | Logic | HirelingCheatAndGearBonusTests 18/18 | PASS |
| 4-2 ek entegrasyon kanıtı | Integration test | CombatEquipmentChoiceIntegrationTests 1/1 | PASS |

Yedi story fixture’ında 72 test ve ek entegrasyon fixture’ında 1 test olmak üzere Sprint 2 kapsamı 73/73 başarılı. Sprint 1 regresyonu ortam testi dahil 95/95 başarılı. Birleşik koşum 168/168 başarılı, başarısız/atlanan/belirsiz sonuç sayıları 0. Kabul ölçütlerinin testlerle eşleştirilmesi her story’nin Completion Notes bölümünde kayıtlıdır.

## Çalıştırılmış kanıtın doğrulanması

Unity 6000.6.11f1 EditMode koşumu 2026-12-18 01.16.48–01.16.49 TRT tarihinde tamamlandı. Unity logunda çıkış kodu 0 ve NUnit XML’de Passed sonucu doğrulandı. Kaynak, paket ve proje ayarlarının koşumdan sonra değişmediği kontrol edilerek mevcut test kanıtı kullanıldı.

Kanıt klasörü `C:/Users/user/AppData/Local/Temp/MunchkinPC-Sprint002-20261218-011635-630/`. NUnit sonuçları `EditMode.xml`, Unity koşum kaydı `Unity.log` dosyasında bulunur. Bu kanıtlar geçici klasördedir.

`Munchkin.Core.Turn.dll` ve `Munchkin.Core.Character.dll`, `unity-game/Library/ScriptAssemblies/` altında mevcut. Core fixture süreleri toplamı 0,152868 saniye. Toplam EditMode test süresi 1,1741604 saniye.

Hamal/Hile içeren ölüm yağması, Hamal ile eşyasının yağmalanması ve Hile’nin ıskartaya ayrılması ortak testte başarılı. Savaş sırasında Cüce ırkının zorunlu kaybında ekipman seçimi tamamlanana kadar savaş saatinin durması ve sonra devam etmesi MatchServer entegrasyonunda başarılı.

## Hata değerlendirmesi ve açık doğrulamalar

QA kayıtlarında kapsam içi açık S1/S2 hata kaydı bulunmadı. Mevcut EditMode koşumunda başarısız test bulunmuyor. Bu değerlendirmede yeni hata kaydı açılmadı.

| Açık doğrulama | Durum | Gereken kanıt |
| --- | --- | --- |
| Menü/lobi açılışı, klavye/fare ve HUD | NOT ASSESSED | Oynanabilir Unity sahnesinde canlı gözlem. |
| Relay/Direct IP ve Host–Client | NOT ASSESSED | Çalışan lobi üzerinden gerçek bağlantı oturumu. |
| 3–6 oyuncuda faz, kilit ve zafer görsel geri bildirimi | NOT ASSESSED | Canlı istemcilerde gözlem, zamanlama ve ekran görüntüsü. |
| Şifreli kayıt/kurtarma ve kopmada tur duraklatma | NOT ASSESSED | 2-3 → 2-4 kopma akışı ve 2-5 şifreli kayıt uygulaması sonrası doğrulama. |
| FPS ve uzun oturum bellek/GC | NOT ASSESSED | Oynanabilir yapıda hedef donanım ölçümü. |

Assets altında Unity sahnesi bulunmadı ve EditorBuildSettings.asset sahne listesi boş. Oynanabilir yapı açılışı ile canlı Host–Client oturumu için çalıştırılmış kanıt bulunmadığından resmî QA sonucu NOT ASSESSED olarak kaydedildi.

## Kapanış kararı

Sprint 2’nin yedi aktif story’si Complete ve sprint kayıtları done olarak kapatıldı. Story uygulama testleri PASS. Sprint smoke ve QA kayıtları mevcut kanıtla tamamlandı. Oynanabilir yapı onayı açık doğrulamaları bekliyor.

3-5 aktif sprint kapsamı dışında ve 2-3 → 2-4 ile 2-5 bağımlılıklarını bekliyor. 3-6 oynanabilir sahne, HUD ve 3–6 oyunculu canlı oturumu bekliyor. İki epic’in kısmi tamamlanma durumu In Progress olarak kayıtlıdır.
