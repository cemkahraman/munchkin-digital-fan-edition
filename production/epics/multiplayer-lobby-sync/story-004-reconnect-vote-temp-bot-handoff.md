# Story 004: Kopma Duraklatması (10s+60s), 120s AFK / Bot Devri Oylaması & Atomik Geri Devralma

> **Epic**: [Multiplayer & Lobby Sync](EPIC.md)
> **Layer**: Foundation
> **Type**: Integration
> **Status**: Complete
> **Estimate**: L
> **GDD**: design/gdd/multiplayer-lobby-sync.md
> **Requirement**: TR-net-005
> **ADR Governing Implementation**: ADR-0002, ADR-0008
> **ADR Version**: 2026-12-17
> **Manifest Version**: 2026-12-17
> **Engine**: Unity 6000.6.11f1
> **Risk**: HIGH
> **Dependencies**: production/epics/multiplayer-lobby-sync/story-001-matchserver-lobby-state-clock.md, production/epics/multiplayer-lobby-sync/story-002-privacy-gate-targeted-preview.md, production/epics/multiplayer-lobby-sync/story-003-rtt-compensated-fifo-arbiter.md

## Context

Arkadaş grubu oturumlarında internet kopmaları veya savaş ortası AFK durumları maçı bozmamalıdır. `MatchServer`, `10.0` sn kalp atışı eşiği + `60` sn bekleme (`total_wait_before_vote_sec = 70.0` sn) sonrası kalan oyunculara çoğunluk oylaması açar; `8.0` sn / `10.0` sn tepki pencerelerinde kopma olursa sayaçları dönüşte sıfırdan başlatır, `PausedReconnectWait` anında aktif AI bot sayaçlarını derhâl iptal eder ve geri bağlanan oyuncuya `TempBotControlled → ConnectedHuman` atomik devri ile tam resync gönderir.

## ADR Decision Summary

- **ADR-0002 (Kopma, `ReconnectVote` & Resync):** `10.0 s` kalp atışı zaman aşımında `DisconnectClient` ve `PausedReconnectWait` tetiklenir; `150 ms` çekişme tamponu iptal edilir; dönüşte `PrivacyGate` filtreli tam resync gönderilir.
- **ADR-0008 (`PausedReconnectWait` Bot İptali & Atomik Devir):** `PausedReconnectWait` anında tüm aktif bot `Thinking` zamanlayıcıları derhâl iptal edilir; `TempBotControlled → ConnectedHuman` geçişinde mevcut tek hamle tamamlanır ve hemen ardından tam resync gönderilir.

## Control Manifest Rules

- **Zombie Peer Cleanup:** `10.0 s` heartbeat timeout sonrası `DisconnectClient` ve `UnityTransport.DisconnectTimeoutMS` uyumu sağlanır.
- **Atomic Human Handoff:** `TempBotControlled → ConnectedHuman` geçişinde aktif bot hamlesi tamamlanır (veya `Thinking` iptal edilir) ve `FullMatchResyncDto` gönderilir.

## Engine Notes

- Saf C# koordinatörler (`Munchkin.Application.Match`) `ITimerDriver` arayüzü üzerinden soyutlanır; Unity `AwaitableTimerDriver` adaptörü `ADR-0002` ile sağlanır.

## Acceptance Criteria

1. **`[GDD AC #5 — Formül 2 & 3: Kopma, 60 sn Bekleme, Oylama & Eşitlik]`:**
   - **GIVEN** `4` insan oyunculu maçta Oyuncu D'nin kalp atışı `10.0` sn kesildiğinde, **WHEN** `MatchServer` kopmayı algılayıp `60` sn beklediğinde (`total_wait_before_vote_sec = 70.0` sn), **THEN** kalan `3` seçmene `ReconnectVote` açılır; `2` kişi "Geçici AI Bot" seçerse (`2 > 1.5`) koltuk `TempBotControlled` olup oyun devam eder; `2` seçmenli eşitlikte (`1–1`, `1 > 1.0` false) sonuç **"60 sn Daha Bekle"** olur. *(Çoklu kopmada her koltuk kendi `60` sn sayacını izler; `connected_voters == 0` ise oylama açılmaz; savaş ortası `120` sn AFK'da da aynı çoğunluk oylaması çalışır.)*
2. **`[GDD AC #6 — 8.0 sn / 10.0 sn Pencerelerde Kopma & Geçici Bot'tan Geri Devralma]`:**
   - **GIVEN** (a) `PostCombatWindow8s` sayacı `4.2` sn'deyken (veya `150 ms` çekişme tamponu içindeyken) ya da `after_escape_roll` (`10.0` sn) sayacı `3.5` sn'deyken bir oyuncu koptuğunda ve (b) Oyuncu D `TempBotControlled` durumundayken geçerli `session_token` (`16 B`) ile geri bağlandığında, **WHEN** olaylar işlendiğinde, **THEN** (a) `150 ms` tamponu iptal edilip kartlar elde kalır, `8.0` sn / `10.0` sn sayaçları donar, `PausedReconnectWait` anında bot `Thinking` sayaçları iptal edilir ve dönüş/bot devriyle **sıfırdan (`8.0` sn / `10.0` sn)** yeniden başlar; (b) botun mevcut tek atomik hamlesi bitince koltuk `ConnectedHuman` olur ve Oyuncu D gizlilik filtreli tam durum anlık görüntüsünü (*full state resync*) alır.

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

## Test Evidence

- `unity-game/Assets/Tests/EditMode/Match/ReconnectAndBotTakeoverTests.cs`

## Files

- **Code:**
  - `unity-game/Assets/Scripts/Application/Match/ReconnectCoordinator.cs`
  - `unity-game/Assets/Scripts/Application/Match/TakeoverVoteService.cs`
  - `unity-game/Assets/Scripts/Application/Match/SeatHandoffController.cs`
- **Tests:**
  - `unity-game/Assets/Tests/EditMode/Match/ReconnectAndBotTakeoverTests.cs`

## Completion Notes

- Kapanış tarihi 2026-12-18.
- Story 2-4 için toplu uygulama kapanışı ve QA kayıt paketi kullanıcı tarafından onaylandı.

- AC 1 için 10 saniyelik kalp atışı kaybı, toplam 70 saniyede oylama, katı çoğunluk, eşitlikte 60 saniye ek bekleme ve 15 saniyelik oylama zaman aşımı doğrulandı. Çoklu kopmalar ayrı son tarihler taşıdı ve seçmen yokken oylama açılmadı.
- 120 saniyelik AFK oylaması, geçerli oyun aksiyonunda sürenin yenilenmesi ve kopma beklemesinin diğer bağlı insanların AFK süresine eklenmemesi doğrulandı.
- AC 2 için bot Thinking durumunun iptali, geçersiz token reddi, geçerli 16 bayt token ile dönüş, mevcut tek atomik bot hamlesi bitene kadar insan devrinin beklemesi ve tek gizlilik filtreli FullMatchResyncDto üretimi doğrulandı. Tekrarlanan dönüş ek resync üretmedi.
- 8/10 saniyelik tepki pencerelerinin yeniden başlaması, çekişme adaylarının elde kalması ve zorunlu seçim duraklatmasının korunması 3-5 ortak testlerinde doğrulandı. MatchServer.Reconnect.cs bağlantı durumunu ve duraklatmayı birleştiriyor.
- Bu kapanış saf C# koordinatör ve MatchServer entegrasyonu kanıtına dayanıyor. DisconnectRequested, FullResyncReady ve koltuk devri sınırları test edildi. Gerçek NGO DisconnectClient çağrısı, taşıma ayarı, canlı bot/insan devri ve ağ üzerinden resync NOT ASSESSED.

- Story test dosyası `unity-game/Assets/Tests/EditMode/Match/ReconnectAndBotTakeoverTests.cs`, sonuç 10/10 PASS.
- Unity 6000.6.11f1 EditMode koşumu 2026-12-18 12.04.47–12.04.49 TRT tarihinde 212/212 başarılı tamamlandı. Önceki 168 test ve yeni 44 test geçti. Başarısız, atlanan ve belirsiz sonuç sayıları 0, Unity çıkış kodu 0.
- Kanıt klasörü `C:/Users/user/AppData/Local/Temp/MunchkinPC-Sprint003-20261218-120441-813/`. NUnit sonuçları `EditMode.xml`, koşum kaydı `Unity.log` dosyasında. Kapanış öncesi kaynak/paket/proje ayarı değişikliği bulunmadığı kontrol edildi.
- Sprint 3 resmî QA sonucu NOT ASSESSED. [QA kapanış raporu](../../qa/qa-signoff-sprint-003-2026-12-18.md) · [Smoke raporu](../../qa/smoke-sprint-003-2026-12-18.md)
