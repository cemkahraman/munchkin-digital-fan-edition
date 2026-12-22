# Epic: Turn State Machine & Win Rules

> **Layer**: Core
> **GDD**: design/gdd/turn-state-machine.md
> **Architecture Module**: Munchkin.Core.Turn
> **Status**: In Progress
> **Stories**: 6 stories (5 Complete, 1 Ready, 0 Blocked)

## Overview

**Turn State Machine & Win Rules**, Munchkin PC'de her maçın saat yönündeki tur sırasını, klasik 5 fazlı tur akışını (*Tur Başı Düzenleme → Kapıyı Tekmele → Belaya Bulaş / Odayı Yağmala → Takas Teslim Kontrolü → Hayırseverlik / Bağış*; *Hızlı Oyun* varyantı kapalı) ve kesin kazanma koşullarını tarafsız `MatchServer` otoritesi altında yürüten çekirdek kural katmanıdır. `match_seed` ile tarafsız ilk koltuğu belirler, kart zamanlama pencerelerini aktif faza bağlar, önceki turdan kalan gecikmeli takas teslimi (`pending_trade_deliveries > 0`) tamamlanmadan tur geçişini kilitler, bağlantı kopmalarında turu `TurnPaused` ile dondurup kaldığı yerden sürdürür ve her tur sonunda `OnTurnCompleted` ile şifreli otomatik kaydı tetikler. Seviye `1–10` sınırlarını, Seviye 10'a yalnızca canavar öldürerek ulaşılmasını (tek başına `> 10` farkla kazanan Ork'un `orc_overkill_bonus_level = 1`, `is_winning_source = true` ek seviyesi dahil), Elf'in doğrudan `10.` seviyeye çıkacağı savaşa yardım edememesini, *Cezbedici Dizlikler* ile zorla katılan Lv-9 Elf `SoloVictory` istisnasını, çoklu Keşiş + *İlahi Müdahale* ve yasal Lv-8 Elf + eklenen canavar ile Eş Birincilik (`SharedVictory`) kurallarını, klasik ölüm yağmasını (`DeathLooting`, `no_corpse_looting`) ve sonraki turda `4+4` yeniden doğuşu denetler.

Mimari sorumluluk: `Munchkin.Core.Turn` (`noEngineReferences: true`, `useGUIDs: false`, açık `rootNamespace`) `ITurnStateMachine`, `IWinConditionEvaluator` ve `PlayerDiedEvent` sözleşmelerini dışa açar; yalnızca `Munchkin.Foundation.Contracts` ve `Munchkin.Foundation.Cards` tüketir. Hiçbir `Feature.*` derlemesine (Trade, Economy, Combat, AI) referans vermez; takas teslim kilidi `Application.Match` komut kapısında `ITradeObligationQuery` ile uygulanır ve bu arayüz `TurnStateMachine` kurucusuna enjekte edilmez. Tüm durum geçişleri ve uç durumlar Unity sahnesi olmadan NUnit EditMode testleriyle doğrulanabilir.

## Governing ADRs

| ADR | Decision Summary | Engine Risk |
| :--- | :--- | :--- |
| ADR-0001: Saf C# Çekirdek vs Unity Derleme Sınırları (.asmdef) & IDomainEventBus | Saf C# `.asmdef` izolasyonu, katı tek yönlü katmanlama (Core → Feature yasak), per-instance sıfır tahsisli `IDomainEventBus` ve `readonly struct` olaylar | MEDIUM |
| ADR-0004: Şifreli Tur-Sonu Otomatik Kayıt (Encrypted Autosave) & Host Düşmesinde Toparlanma | `TurnEnd` (savaş/sayaç/duraklatma yokken) autosave tetikleyicisi; tur durumu, `match_seed`, `is_dead_awaiting_respawn` ve serileştirilebilir PRNG durumunun snapshot ile tam korunumu | MEDIUM |
| ADR-0007: Gecikmeli Takas Kontratı Olay Ayrıştırması & Altın/Bağış Çözümleme Akışı | `pending_trade_deliveries` teslim kilidi, `StartOfTurnPrep`/`PostActionAndTradeGate` faz kısıtları, *Noel Dayı* altında Trade/Charity serbestliği; `ITradeObligationQuery`'nin `TurnStateMachine`'e enjeksiyonu yasak | HIGH (NGO özel önizleme — bu modülde kullanılmaz) / LOW (saf C# — bu modülün kullandığı kısım) |

## GDD Requirements

| TR-ID | Requirement | ADR Coverage |
| :--- | :--- | :--- |
| TR-turn-001 | Klasik 5 fazlı tur durum makinesi (Quick Game kapalı), deterministik ilk koltuk ve TurnPaused | ADR-0001 ✅ |
| TR-turn-002 | Seviye 1-10 yalnızca canavar keserek zafer kapısı (resolved_level, level_delta = -9..12, Jabberwock -8) | ADR-0001 ✅ |
| TR-turn-003 | win_outcome (SoloVictory, SharedVictory: çoklu Keşiş İlahi Müdahale ve yasal Lv-8 Elf + ek canavar, zorla Lv-9 Elf) | ADR-0001 ✅ |
| TR-turn-004 | Ölüm yağması (DeathLooting, Seviye/Irk/Sınıf korunumu, no_corpse_looting, 4+4 canlanma) ve İlahi Müdahale / YOK OL! | ADR-0001 ✅ |

## Definition of Done

- Every story implemented, reviewed and closed with `/story-done`
- Every acceptance criterion of design/gdd/turn-state-machine.md verified (10 criteria: 9 automated, 1 playtest/visual)
- Logic and Integration stories have passing tests in the test root (`unity-game/Assets/Tests/EditMode/`, Core suite `< 1 s` without PlayMode)
- Visual/Feel and UI stories have retained screenshots in `production/qa/evidence/`
  (a lead sign-off too for Visual/Feel)
- Zero violations of the Core Layer rules in `docs/architecture/control-manifest.md` (Manifest Version 2026-12-17)

## Stories

| # | Story | Type | Status | ADR |
| :--- | :--- | :--- | :--- | :--- |
| 001 | [Klasik 5 Fazlı Tur Durum Makinesi, Tarafsız İlk Koltuk & Saat Yönü Devri](story-001-turn-phase-machine-seat-order.md) | Logic | Complete | ADR-0001 |
| 002 | [Seviye Sınırları (resolved_level), 9→10 Zafer Kapısı & win_outcome (Solo/SharedVictory)](story-002-level-clamp-win-condition-evaluator.md) | Logic | Complete | ADR-0001 |
| 003 | [Gecikmeli Takas Teslim Kilidi Kapısı & Charity El Limiti Kuralları](story-003-trade-delivery-gate-charity-phase.md) | Logic | Complete | ADR-0001, ADR-0007 |
| 004 | [Klasik Ölüm Yağması (DeathLooting), no_corpse_looting, 4+4 Canlanma & YOK OL! Kesintileri](story-004-death-looting-respawn-exile-hooks.md) | Logic | Complete | ADR-0001 |
| 005 | [TurnPaused Kopma Duraklatması & OnTurnCompleted Şifreli Autosave Tetikleyicisi](story-005-turn-paused-autosave-trigger.md) | Integration | Complete | ADR-0001, ADR-0004 |
| 006 | [5 Fazlı Tur Akışı, Takas Kilidi & Zafer Kutlaması Görsel Doğrulaması](story-006-turn-flow-lock-victory-feedback.md) | Visual/Feel | Ready | ADR-0001 |
