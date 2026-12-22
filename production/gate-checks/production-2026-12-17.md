# Pre-Production → Production Geçiş Kontrolü

- Tarih: 2026-12-17
- Proje: Munchkin PC
- Kontrol: `/gate-check production`
- İş akışı: `standard`
- İnceleme modu: Solo. Director Panel atlandı. Karar proje dosyaları ve mevcut doğrulama kanıtlarına dayanıyor.
- Geçiş sonucu: **CONCERNS · 0 bloklayıcı**
- Karar durumu: Bulguların kabulü ve aşama değişikliği için kullanıcı onayı bekleniyor.

## Doğrulanan koşullar

| Kontrol | Sonuç ve kanıt |
| --- | --- |
| Mevcut aşama | `project.yaml` ve `production/stage.txt` dosyaları `Pre-Production` olarak eşleşiyor. |
| Sprint planı ve backlog | [Sprint 1 planı](../sprints/sprint-001.md) ve [durum dosyası](../sprint-status.yaml) 9 mevcut story’ye bağlanıyor. [Epic dizini](../epics/index.md) 2 Foundation ve 2 Core epic ile toplam 26 Ready story içeriyor. |
| Uygulamaya hazırlık | Sprint 1’in 6 Must Have story’si yeniden kontrol edildi ve Ready. Kabul ölçütleri, bağımlılıklar, güncel Control Manifest sürümü, aktif TR kayıtları, kabul edilmiş ADR’ler ve test kanıtı yolları mevcut. |
| MVP tasarımı | [Sistem dizinindeki](../../design/gdd/systems-index.md) 5 MVP GDD onaylı. Standard için gerekli bölümler mevcut. [Çapraz GDD incelemesinde](../../design/gdd/gdd-cross-review-2026-12-16.md) 0 bloklayıcı kalmış. |
| Mimari | [Ana mimari](../../docs/architecture/architecture.md) ve [Control Manifest](../../docs/architecture/control-manifest.md) mevcut. 8 ADR kabul edilmiş. Unity 6000.6.11f1 uyumluluk ve ADR bağımlılık bölümleri doğrulandı. [Son mimari inceleme](../../docs/architecture/architecture-review-2026-12-17.md) CONCERNS ve 0 bloklayıcı kaydediyor. |
| QA planı | [Sprint 1 QA planı](../qa/qa-plan-sprint-001-2026-12-17.md) 9 story’nin senaryolarını, planlanan test yollarını ve smoke kapsamını tanımlıyor. |
| Mevcut test kanıtı | Unity 6000.6.11f1 ile 17 Aralık 2026 saat 16.14’te alınan EditMode XML sonucu, `EnvironmentSmokeTests` için 1/1 başarılı. Geçiş kontrolü sırasında yeni bir Unity test koşumu yapılmadı. Sprint story testleri uygulama sırasında eklenecek. |
| UX altyapısı | [Erişilebilirlik gereksinimleri](../../design/accessibility-requirements.md) ve [etkileşim kalıpları](../../design/ux/interaction-patterns.md) mevcut. |

## Açık bulgular

| Bulgu | Etki |
| --- | --- |
| Oynanabilir Vertical Slice, prototip raporu ve belgelenmiş playtest bulunamadı. | Çekirdek döngünün uçtan uca oynanışı ve oyuncu deneyimi doğrulanmayı bekliyor. Standard geçişte bu bulgu CONCERNS düzeyinde. |
| Art bible ve varlık envanteri bulunamadı. | Görsel üretim kapsamı ve varlık gereksinimleri henüz bu belgelerle izlenemiyor. |
| Ana menü, HUD ve duraklatma için ekran bazlı UX dokümanları ve inceleme kayıtları bulunamadı. | Ekran kapsamı, erişilebilirlik uygulaması ve ilgili GDD gereksinimleri ekran bazında doğrulanmayı bekliyor. |
| Project Auditor ve oyun performansı için güncel ölçüm kanıtı bulunamadı. | Ortam smoke testi temel çalışmayı gösteriyor. Editör denetimi ve hedef donanımda performans ölçümü ileride kanıtlanacak. |

Önceki [Pre-Production kontrolü](pre-production-2026-12-17.md), Unity paketleri ve proje ayarlarını doğrulayıp Project Auditor’ı sonraki çalışmaya bırakmıştı. Bu raporda aynı açık doğrulama ayrı olarak gösterildi.

## Geçiş kararı

Sprint planı, Foundation ve Core epic’leri, izlenebilir story’ler ve Sprint 1 QA planı mevcut. Standard iş akışında açık bulgularla geçiş, kullanıcının bunları açıkça kabul etmesini gerektirir. Aşama onaylandığında `project.yaml` ve `production/stage.txt` birlikte güncellenir.

Onaylanan geçişten sonraki ilk uygulama adımı [1-1 — Saf C# sözleşmeler, asmdef ve DomainEventBus](../epics/card-deck-engine/story-001-contracts-asmdef-event-bus.md) için `/dev-story` taslağıdır.
