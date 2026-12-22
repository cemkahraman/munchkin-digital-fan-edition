# Sprint 1 — Foundation

- Durum: Taslak
- Başlangıç ve bitiş: Production geçişi netleşince belirlenecek.
- Yapımcı değerlendirmesi: PR-SPRINT skipped — Solo mode.
- QA Plan Gate: A seçildi. Kodlama başlamadan önce `/qa-plan sprint` çalıştırılacak.

## Sprint hedefi

Kart kataloğunu, deterministik deste ve kart bölgelerini, kart oynama yasallığını ve savaş sonu tek kart kilidini Unity EditMode testleriyle doğrulanabilir hâle getirmek.

## Hedefin önkoşulları

| Önkoşul | Durum |
| --- | --- |
| Unity 6000.6.11f1 ve EditMode Test Framework | Kurulu. Ortam smoke testi geçmiş. |
| Başlangıç kart verisi ve katalog manifesti | [Katalog manifesti](../../unity-game/Assets/StreamingAssets/Data/Cards/catalog_manifest.json) ve temel kart verileri mevcut. Katalog doğrulaması 1-2 kapsamında. |
| Saf C# derleme sınırları ve test edilebilir event bus | 1-1 kapsamında oluşturulacak. |

Hedef, sahnesiz EditMode testleriyle gösterilebilir. Ayrı milestone ve risk kaydı bulunmadığı için plan mevcut story listesine dayanır.

## Kapasite

| Kalem | İş günü |
| --- | ---: |
| Tahmini brüt kapasite | 20 |
| Tampon (%20) | 4 |
| Kullanılabilir kapasite | 16 |
| Must Have | 11 |
| Should Have | 3 |
| Nice to Have | 1,5 |
| Toplam story tahmini | 15,5 |

Planlama tahmininde M 1,5 iş günü, L 2,5 iş günü olarak hesaplandı. Story sahipleri henüz atanmadı.

## Görevler

### Must Have

| ID | Story | İş günü | Bağımlılıklar | Kabul ölçütü özeti |
| --- | --- | ---: | --- | --- |
| 1-1 | [Saf C# sözleşmeler, asmdef ve DomainEventBus](../epics/card-deck-engine/story-001-contracts-asmdef-event-bus.md) | 1,5 | — | Derleme sınırları korunur. Event bus örnekleri yalıtılır, yayın sırasında abonelik değişiklikleri güvenle uygulanır ve sıcak yolda 0 B GC hedefi doğrulanır. |
| 1-2 | [Modüler kart kataloğu ve manifest SHA-256](../epics/card-deck-engine/story-002-modular-card-catalog-loader.md) | 2,5 | 1-1 | Temel paket 168, Deli Balta ile 276 kart kopyası yükler. Şema, yol ve hash doğrulamaları geçersiz girdileri reddeder. |
| 1-3 | [SeededRng, deste ve dokuz kart bölgesi](../epics/card-deck-engine/story-003-seeded-rng-deck-zone-machine.md) | 1,5 | 1-1, 1-2 | 3–6 oyuncuya başlangıç dağıtımı doğrulanır. Aynı seed ve geri yüklenen RNG durumu aynı çekimleri üretir. Boş deste ile bölge geçişleri test edilir. |
| 1-4 | [Koşullu bonus, eşya geliştirici ve lanet kaynağı](../epics/card-deck-engine/story-004-effective-bonus-enhancer-curse-origin.md) | 1,5 | 1-1, 1-2, 1-3 | Koşullu bonuslar, bağlı geliştiricinin yaşam döngüsü ve lanet kaynağına göre koruma doğrulanır. |
| 1-5 | [Kart oynama yasallığı ve dokuz zamanlama penceresi](../epics/card-deck-engine/story-005-timing-windows-dead-level10-guards.md) | 1,5 | 1-1, 1-3 | FIFO ve iptaller, ölü oyuncu kısıtı ve seviye 9→10 kuralları EditMode testlerinden geçer. |
| 1-6 | [8 sn savaş sonu tek kart kilidi ve YOK OL!](../epics/card-deck-engine/story-006-post-combat-8s-lock-exile-cancel.md) | 2,5 | 1-3, 1-5 | 8 sn sınırı ve 150 ms RTT yarış senaryoları doğrulanır. Geçersiz kart kilidi tüketmez. YOK OL! hedefi kalıcı olarak `ExiledFromMatch` bölgesine taşır. |

### Should Have

| ID | Story | İş günü | Bağımlılıklar | Kabul ölçütü özeti |
| --- | --- | ---: | --- | --- |
| 1-7 | [Gizli el ve deste mahremiyeti, Harita önizlemesi](../epics/card-deck-engine/story-007-hidden-hand-privacy-map-peek.md) | 1,5 | 1-3 | Rakiplerin el kartı kimlikleri gizli kalır. Harita önizlemesindeki üç kartı yalnızca oynayan oyuncu görür ve sıralar. |
| 2-1 | [MatchServer, lobi durum makinesi ve sunucu saati](../epics/multiplayer-lobby-sync/story-001-matchserver-lobby-state-clock.md) | 1,5 | 1-1 | Lobi koşulları, kural değişince hazır durumunun sıfırlanması ve maçın yalnızca yeterli hazır koltukla başlaması doğrulanır. Tarih kuralları sunucu saatini kullanır. |

### Nice to Have

| ID | Story | İş günü | Bağımlılıklar | Kabul ölçütü özeti |
| --- | --- | ---: | --- | --- |
| 2-2 | [PrivacyGate ve hedefli takas önizlemesi](../epics/multiplayer-lobby-sync/story-002-privacy-gate-targeted-preview.md) | 1,5 | 1-7, 2-1 | Dört koltuğun görünümü doğrulanır. Takasa seçilen gizli kartın kimliği yalnızca iki takas tarafına iletilir. |

## Önceki sprintten devreden işler

Sprint 1 ilk sprint olduğu için devreden iş bulunmuyor.

## Riskler ve dış bağımlılıklar

| Risk | Olasılık | Etki | Önlem |
| --- | --- | --- | --- |
| Katalog veya kart verisi uyuşmazlığı, deste testlerini geciktirir. | Orta | Yüksek | 1-2 kapsamında paket sayıları, şema ve hash erken doğrulanır. |
| RTT ve zaman penceresi sınırları sonuçları kararsızlaştırır. | Orta | Yüksek | 1-6 kapsamında sabit zaman ve RTT girdileriyle sınır değerleri test edilir. |
| Solo kapasite tahminden düşük kalır. | Orta | Orta | Tampon korunur. Önce Must Have story’ler tamamlanır. |

Sprint hedefi için canlı Relay oturumu veya birden fazla fiziksel istemci gerekmiyor. Production geçiş kararı kodlama başlamadan önce alınacak.

## Tamamlanma ölçütleri

- [ ] Tüm Must Have story’ler tamamlandı.
- [ ] Teslim edilen story’lerin kabul ölçütleri ve ilgili EditMode birim veya entegrasyon testleri geçti.
- [ ] Sprint QA planı hazırlandı ve sprint smoke kontrolü geçti.
- [ ] QA raporu `APPROVED` veya `APPROVED WITH CONDITIONS` sonucunu verdi.
- [ ] Teslim edilen özelliklerde açık S1 veya S2 hata kalmadı.
- [ ] Varsa tasarım sapmaları kaydedildi, kod gözden geçirildi ve birleştirildi.

## Uygulama sırası

1. `/qa-plan sprint`
2. Altı Must Have story için `/story-readiness`
3. `/gate-check production`
4. `/dev-story production/epics/card-deck-engine/story-001-contracts-asmdef-event-bus.md`
