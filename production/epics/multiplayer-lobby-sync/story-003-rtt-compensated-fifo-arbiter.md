# Story 003: 150 ms RTT Telafili Reaksiyon FIFO Hakemi (compensated_reaction_ms)

> **Epic**: [Multiplayer & Lobby Sync](EPIC.md)
> **Layer**: Foundation
> **Type**: Logic
> **Status**: Complete
> **Estimate**: M
> **GDD**: design/gdd/multiplayer-lobby-sync.md
> **Requirement**: TR-net-003
> **ADR Governing Implementation**: ADR-0002
> **ADR Version**: 2026-12-17
> **Manifest Version**: 2026-12-17
> **Engine**: Unity 6000.6.11f1
> **Risk**: HIGH
> **Dependencies**: production/epics/multiplayer-lobby-sync/story-001-matchserver-lobby-state-clock.md, production/epics/card-deck-engine/story-006-post-combat-8s-lock-exile-cancel.md

## Context

`PostCombatWindow8s` penceresinde Host oyuncunun `0 ms` yerel bağlantı avantajı kazanmasını önlemek için `MatchServer`, `Stopwatch`-tabanlı `IMonotonicClock` ile varış farkını (`arrival_offset_ms`) ve istemcinin ölçülen yarı-RTT değerini (`min(half_rtt_ms, 150)`) kullanarak `compensated_reaction_ms` hesaplar ve komut kuyruğunu re-entrancy korumalı işler.

## ADR Decision Summary

- **ADR-0002 (`IMonotonicClock` & `150 ms` RTT Contention FIFO):** Tüm sunucu zamanlayıcıları ve `arrival_offset_ms` `Stopwatch`-tabanlı `IMonotonicClock` ile ölçülür; Host `0 ms` RTT alır, uzak istemciler en fazla `150 ms` telafi edilir ve komut kuyruğu yeniden giriş (re-entrancy) korumalıdır.

## Control Manifest Rules

- **Monotonic Clock & `150 ms` RTT Contention FIFO:** `Stopwatch`-backed `IMonotonicClock` (`0 ms` Host + `150 ms` contention hold) zorunludur.
- **Performance Guardrails:** Tekil `PostCombatWindow8s` çözümlemesinde sıfır `static` durum ve deterministik kıyaslama.

## Engine Notes

- Saf C# (`Munchkin.Application.Match`), `EditMode` testlerinde `IMonotonicClock` enjeksiyonu ile milisaniye sınırları deterministik test edilir.

## Acceptance Criteria

1. **`[GDD AC #4 — Formül 1: compensated_reaction_ms & Son 150 ms Sınır Testleri]`:**
   - **GIVEN** `PostCombatWindow8s` açıkken (`post_combat_window_sec = 8.0`, `contention_window_ms = 150`), **WHEN** (a) yerel Oyuncu A `arrival_offset_ms = 2050` (`half_rtt_ms = 0`), uzak Oyuncu B `arrival_offset_ms = 2090` (`half_rtt_ms = 60`) ve aşırı gecikmeli Oyuncu C `arrival_offset_ms = 2250` (`half_rtt_ms = 400`, `150` ms tavan uygulanır) istek gönderdiğinde ve (b) son dilimde Host `7950` ms (`0` ms RTT) ile uzak Oyuncu B `8000` ms (`half_rtt_ms = 60` ms) ulaştığında, **THEN** (a) hesaplanan süreler sırasıyla `2050`, `2030` ve `2100` ms olur ve Oyuncu B'nin kartı kabul edilir; (b) `8000 - 60 = 7940 < 7950 < 8000` olduğu için uzak Oyuncu B kazanır, yerel Host'un `8000` ms isteği ise sıkı `< 8000` kuralıyla reddedilir. *(Sınır: `arrival_offset_ms = 20`, `half_rtt_ms = 60` durumunda sonuç `0` ms'ye sabitlenir, negatif olmaz.)*

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

## Test Evidence

- `unity-game/Assets/Tests/EditMode/Match/ReactionFifoArbiterTests.cs`

## Files

- **Code:**
  - `unity-game/Assets/Scripts/Application/Match/ReactionFifoArbiter.cs`
  - `unity-game/Assets/Scripts/Application/Match/CommandQueue.cs`
- **Tests:**
  - `unity-game/Assets/Tests/EditMode/Match/ReactionFifoArbiterTests.cs`

## Completion Notes

- Kapanış tarihi 2026-12-18.
- Story 2-3 için toplu uygulama kapanışı ve QA kayıt paketi kullanıcı tarafından onaylandı.

- AC 1 için 2050/2030/2100 ms telafi sonuçları, 150 ms tavanı, sıfır alt sınırı, sıkı 8000 ms sınırı ve Host için sıfır RTT doğrulandı. MatchServer girişinde monotonik saatle varış anı alındı ve kaybeden kart elde kaldı.
- CommandQueue yeniden giriş ve hata sonrası devam testleri geçti. Kabul edilen kartın bölge olayı sırasında iç içe komut işleme ikinci kartı kabul etmedi. Mevcut PostCombatWindowArbiter kural mantığı yeniden kullanıldı.
- MatchServer.Reactions.cs ile komut girişi ve savaş sonrası pencere bağlandı. Kopma öncesinde kuyrukta bekleyen komutların dönüşte yeniden kabul edilmemesi 3-5 ortak testinde doğrulandı.

- Story test dosyası `unity-game/Assets/Tests/EditMode/Match/ReactionFifoArbiterTests.cs`, sonuç 10/10 PASS.
- Unity 6000.6.11f1 EditMode koşumu 2026-12-18 12.04.47–12.04.49 TRT tarihinde 212/212 başarılı tamamlandı. Önceki 168 test ve yeni 44 test geçti. Başarısız, atlanan ve belirsiz sonuç sayıları 0, Unity çıkış kodu 0.
- Kanıt klasörü `C:/Users/user/AppData/Local/Temp/MunchkinPC-Sprint003-20261218-120441-813/`. NUnit sonuçları `EditMode.xml`, koşum kaydı `Unity.log` dosyasında. Kapanış öncesi kaynak/paket/proje ayarı değişikliği bulunmadığı kontrol edildi.
- Sprint 3 resmî QA sonucu NOT ASSESSED. [QA kapanış raporu](../../qa/qa-signoff-sprint-003-2026-12-18.md) · [Smoke raporu](../../qa/smoke-sprint-003-2026-12-18.md)
