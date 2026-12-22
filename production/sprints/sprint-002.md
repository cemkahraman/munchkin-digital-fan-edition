# Sprint 2 — Tur Akışı ve Karakter Ekipmanı

- Plan tarihi: 2026-12-18
- Başlangıç ve bitiş: Belirlenmedi.
- İş akışı: `standard`. `PR-SPRINT skipped — Solo mode`.
- QA: [Sprint 2 QA planı](../qa/qa-plan-sprint-002-2026-12-18.md)

## Hedef

Tur, seviye ve zafer akışını karakter kimliği ve ekipman kurallarıyla birleştirip Unity EditMode testleriyle doğrulamak.

Sprint 1’de dokuz story tamamlandı ve 95 EditMode testi geçti. Önceki sprintten açık story devretmiyor. Oynanabilir yapı doğrulaması [Sprint 1 QA raporunda](../qa/qa-signoff-sprint-001-2026-12-18.md) açık. Sprint 2’nin aktif hedefi sahnesiz EditMode testleriyle gösterilebilir.

## Aktif kapsam

Önce 3-1 tamamlanır. Ardından 3-2, 3-3 ve 3-4 ile karakter hattı 4-1 → 4-2 → 4-3 ilerler. İş günü tahmini 11,5. Sprint tarihleri ve fiilî kapasite henüz belirlenmedi.

| ID | Story | İş günü | Bağımlılıklar |
| --- | --- | ---: | --- |
| 3-1 | [Beş fazlı tur motoru](../epics/turn-state-machine/story-001-turn-phase-machine-seat-order.md) | 1,5 | 1-1, 1-3 |
| 3-2 | [Seviye sınırları ve zafer](../epics/turn-state-machine/story-002-level-clamp-win-condition-evaluator.md) | 1,5 | 3-1 |
| 3-3 | [Takas teslim kilidi ve Charity](../epics/turn-state-machine/story-003-trade-delivery-gate-charity-phase.md) | 1,5 | 3-1 |
| 3-4 | [Ölüm yağması, canlanma ve iptal](../epics/turn-state-machine/story-004-death-looting-respawn-exile-hooks.md) | 1,5 | 3-1, 1-6 |
| 4-1 | [Karakter kimliği, ırk ve sınıf](../epics/character-equipment/story-001-character-identity-race-class.md) | 1,5 | 1-1, 3-1 |
| 4-2 | [Ekipman yuvaları ve pasif eşya](../epics/character-equipment/story-002-equipment-slots-big-limit-backpack.md) | 2,5 | 4-1, 1-3 |
| 4-3 | [Hamal, Hile ve toplam ekipman bonusu](../epics/character-equipment/story-003-hireling-cheat-total-gear-bonus.md) | 1,5 | 4-2, 1-4 |

## Önkoşul bekleyen kapsam

Bu iki story plan görünümünde durur. Önkoşulları karşılanınca yeni kapsam kararıyla aktif sprint listesine alınabilir.

| ID | Story | Önkoşul |
| --- | --- | --- |
| 3-5 | [Kopmada duraklatma ve otomatik kayıt](../epics/turn-state-machine/story-005-turn-paused-autosave-trigger.md) | 2-3 → 2-4 kopma akışı ve 2-5 şifreli kayıt tamamlanacak. |
| 3-6 | [Tur, kilit ve zafer görsel geri bildirimi](../epics/turn-state-machine/story-006-turn-flow-lock-victory-feedback.md) | Oynanabilir sahne, HUD ve canlı 3–6 oyunculu oturum gerekiyor. |

## Tamamlanma ölçütleri

- [x] Yedi aktif story tamamlandı ve kabul ölçütleri test kanıtıyla eşleştirildi.
- [x] Unity EditMode’da yeni story testleri ve Sprint 1 regresyon paketi geçti.
- [x] Sprint smoke kontrolü mevcut test kanıtıyla değerlendirildi. Oynanabilir yapı sonucu NOT ASSESSED olarak kaydedildi.
- [x] Açık S1/S2 hata kalmadı ve QA kapanış raporu yazıldı.

## Kapanış kaydı

2026-12-18 tarihinde yedi aktif story kapatıldı. Mevcut Unity EditMode kanıtı 168/168 başarılı, Sprint 1 regresyonu 95/95 ve Sprint 2 kapsamı 73/73 başarılı. QA kayıtlarında kapsam içi açık S1/S2 hata kaydı bulunmadı. Resmî QA sonucu **NOT ASSESSED**. Oynanabilir sahne ve canlı Host–Client doğrulamaları açık. [Smoke raporu](../qa/smoke-sprint-002-2026-12-18.md) · [QA kapanış raporu](../qa/qa-signoff-sprint-002-2026-12-18.md)
