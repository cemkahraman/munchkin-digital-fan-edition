# Sprint 2 QA Planı

- Tarih: 2026-12-18
- Motor: Unity 6000.6.11f1, NUnit EditMode
- Kapsam: 7 aktif Logic story ve 2 önkoşul bekleyen story
- Plan: [Sprint 2](../sprints/sprint-002.md)

## Test senaryoları

Aşağıdaki dosyalar proje köküne göre verilmiştir. Senaryolar uygulama gereksinimlerini tanımlar.

### 3-1 — Beş fazlı tur motoru

[Story ve kabul ölçütleri](../epics/turn-state-machine/story-001-turn-phase-machine-seat-order.md)

Kanıt yolu: `unity-game/Assets/Tests/EditMode/Core/TurnPhaseStateMachineTests.cs`.

Aynı seed aynı ilk koltuğu seçer. 3–6 koltuk için saat yönünde devir ve son koltuktan ilk koltuğa dönüş doğrulanır. Beş faz için yasal geçişler ve canavar sonrası yasak geçiş sınanır.

### 3-2 — Seviye sınırları ve zafer

[Story ve kabul ölçütleri](../epics/turn-state-machine/story-002-level-clamp-win-condition-evaluator.md)

Kanıt yolu: `unity-game/Assets/Tests/EditMode/Core/WinConditionEvaluatorTests.cs`.

Seviye alt sınırı, 1000 altın satış eşiği ve kazandırmayan kaynakla 9→10 yasağı sınanır. Seviyesi canavar sayısıyla 10’a ulaşacak Elf’in gönüllü yardım teklifi reddedilir. Cezbedici Dizlikler ile zorlanan 9. seviye Elf’in savaş zaferi ayrı vakada tekil zafer üretir. İlahi Müdahale, Ork farkı ve Jabberwock vakaları doğrulanır. İlgili olay gelmeden durum değişmez, geçerli olay sonucu bir kez üretir.

### 3-3 — Takas teslim kilidi ve Charity

[Story ve kabul ölçütleri](../epics/turn-state-machine/story-003-trade-delivery-gate-charity-phase.md)

Kanıt yolu: `unity-game/Assets/Tests/EditMode/Core/TradeGateAndCharityPhaseTests.cs`.

Bekleyen teslim Charity geçişini durdurur. Reddedilen tur bitirme isteği dağıtımı başlatmaz ve kartları değiştirmez. Borç kapanınca geçiş açılır. En düşük seviyede eşitlik, el sınırı, Charity sırasında satış ve indirme reddi ile Noel Dayı kuralı doğrulanır.

### 3-4 — Ölüm yağması, canlanma ve iptal

[Story ve kabul ölçütleri](../epics/turn-state-machine/story-004-death-looting-respawn-exile-hooks.md)

Kanıt yolu: `unity-game/Assets/Tests/EditMode/Core/DeathLootingAndRespawnTests.cs`.

Klasik yağma sırası, Bekçi Murtaza’nın yağmayı engellemesi ve sıradaki turda 4+4 canlanma eli doğrulanır. Aynı faz yeniden değerlendirildiğinde ölüm olayı, yağma ve canlanma çekimi tekrarlanmaz. Hamal ve Hile yağması 4-3 ile ortak entegrasyon senaryosunda doğrulanır. YOK OL! iptali doğru faza yönlendirir.

### 3-5 — Kopmada duraklatma ve otomatik kayıt

Durum: Önkoşul bekliyor. 2-3 → 2-4 kopma akışı ve 2-5 şifreli kayıt tamamlanacak.

[Story ve kabul ölçütleri](../epics/turn-state-machine/story-005-turn-paused-autosave-trigger.md)

Kanıt yolu: `unity-game/Assets/Tests/EditMode/Core/TurnPauseAndAutosaveTriggerTests.cs`.

Charity kopma anında donar ve kaldığı yerden sürer. 8 ve 10 sn sayaçları bağlantı dönüşünde yeniden başlar. Zorunlu lanet seçimi kaldığı süreden devam eder. Kayıt olayı yalnızca TurnEndAutosave adımında çıkar.

### 3-6 — Tur, kilit ve zafer görsel geri bildirimi

Durum: Önkoşul bekliyor. Oynanabilir sahne, HUD ve canlı 3–6 oyunculu oturum gerekiyor.

[Story ve kabul ölçütleri](../epics/turn-state-machine/story-006-turn-flow-lock-victory-feedback.md)

Kanıt yolu: `production/qa/evidence/turn-state-machine-flow-victory-evidence.md`.

3–6 oyunculu canlı maçta 150 ms içinde faz vurgusu, aktif koltuk, takas kilidi ve tekil/ortak zafer banner’ı her istemcide doğrulanır. Ekran görüntüsü ve kullanıcı/geliştirici onayı kaydedilir.

### 4-1 — Karakter kimliği, ırk ve sınıf

[Story ve kabul ölçütleri](../epics/character-equipment/story-001-character-identity-race-class.md)

Kanıt yolu: `unity-game/Assets/Tests/EditMode/Core/CharacterIdentityTests.cs`.

Irk ve sınıf dönüşümleri, Yarım Kan ve Süper Munchkin önkoşulları, savaş kilidi, zorunlu Yarım Kan kayıp seçimi, Takma Sakal ve Ork kuralları doğrulanır.

### 4-2 — Ekipman yuvaları ve pasif eşya

[Story ve kabul ölçütleri](../epics/character-equipment/story-002-equipment-slots-big-limit-backpack.md)

Kanıt yolu: `unity-game/Assets/Tests/EditMode/Core/EquipmentSlotsAndBackpackTests.cs`.

Atomik ekipman değişimi ve çakışma reddi, ek yuvalar ve Büyük eşya sınırı doğrulanır. Başarısız değişim kart bölgelerini ve kullanılan yuvaları değiştirmez. InBackpack’e indirme ve geri alma için el limiti, savaş, ölüm ve Charity yasakları sınanır.

### 4-3 — Hamal, Hile ve toplam ekipman bonusu

[Story ve kabul ölçütleri](../epics/character-equipment/story-003-hireling-cheat-total-gear-bonus.md)

Kanıt yolu: `unity-game/Assets/Tests/EditMode/Core/HirelingCheatAndGearBonusTests.cs`.

Hamal kurbanı ve kayıp akışları, ikinci Hamal yasağı, Hile’nin kısıt kaldırma sınırı ve Hamal ile birleşememesi doğrulanır. Toplama yalnızca aktif ekipman ve bağlı etkileri katkı verir. Pasif eşya eklemek veya kaldırmak toplamı değiştirmez. Toplam yapay tavana takılmaz. Hamal ve Hile yağması 3-4 ile ortak senaryoda kapsanır.

## Smoke ve QA kapanışı

- [x] Unity editör derlemesi geçer ve test koşumu sıfır testle sonuçlanmaz.
- [x] Sprint 1’in 95 testlik regresyon paketi ile Sprint 2’nin yeni EditMode testleri birlikte geçer.
- [x] Koltuk ve tur geçişi, zafer, takas kilidi ve Charity, ölümden dönüş ile kimlik ve ekipman akışları doğrulanır.
- [x] NUnit XML, Unity logu ve herhangi bir manuel kanıt QA raporunda kayıtlıdır.
- [x] Oynanabilir sahne veya canlı ağ oturumu varsa açılış ve bağlantı smoke kontrolü çalışır. Kanıt eksikse ilgili sonuç `NOT ASSESSED` kaydedilir.
- [x] Açık S1/S2 hatalar değerlendirilir ve teslim edilen her story için sonuç yazılır.

## Kapanış sonucu

2026-12-18 tarihli değerlendirmede mevcut Unity EditMode kanıtı kullanıldı. Toplam 168/168 test başarılı, Sprint 1 regresyonu 95/95 ve Sprint 2 kapsamı 73/73 başarılı. XML/log kayıtları ve story bazlı sonuçlar QA raporunda yer alıyor. QA kayıtlarında kapsam içi açık S1/S2 hata kaydı bulunmadı. Oynanabilir sahne ve canlı ağ kanıtları bekleniyor. Resmî QA sonucu **NOT ASSESSED**. Kontrol listesindeki kanıt eksikliğinde NOT ASSESSED kaydetme koşulu yerine getirildi. [Smoke raporu](smoke-sprint-002-2026-12-18.md) · [QA kapanış raporu](qa-signoff-sprint-002-2026-12-18.md)
