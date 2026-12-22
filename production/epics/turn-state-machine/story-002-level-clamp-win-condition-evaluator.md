# Story 002: Seviye Sınırları (resolved_level), 9→10 Zafer Kapısı & win_outcome (Solo/SharedVictory)

> **Epic**: [Turn State Machine & Win Rules](EPIC.md)
> **Layer**: Core
> **Type**: Logic
> **Status**: Complete
> **Estimate**: M
> **GDD**: design/gdd/turn-state-machine.md
> **Requirement**: TR-turn-002, TR-turn-003
> **ADR Governing Implementation**: ADR-0001
> **ADR Version**: 2026-12-17
> **Manifest Version**: 2026-12-17
> **Engine**: Unity 6000.6.11f1
> **Risk**: MEDIUM
> **Dependencies**: production/epics/turn-state-machine/story-001-turn-phase-machine-seat-order.md

## Context

Munchkin PC'de oyuncu seviyeleri `[1, 10]` aralığında tutulur (`min_level = 1`, *Jabberwock* `9→1`, `level_delta = -9..12`) ve `9.` seviyeden `10.` seviyeye **yalnızca canavar öldürerek** (veya *İlahi Müdahale* / zorla katılan *Cezbedici Dizlikler* Lv-9 Elf istisnasıyla) ulaşılabilir. Bu story, `LevelResolver` (`resolved_level`) ile `WinConditionEvaluator` (`win_outcome`: `Ongoing`, `SoloVictory`, `SharedVictory`) ve Elf/Ork zafer kurallarını uygular.

## ADR Decision Summary

- **ADR-0001 (`Munchkin.Core.Turn` Saf C#):** `LevelResolver` ve `WinConditionEvaluator` saf C# olarak `Munchkin.Core.Turn` içinde yaşar; `ITurnStateMachine` ve `IWinConditionEvaluator` sözleşmelerini uygular.

## Control Manifest Rules

- **Pure C# Core Assemblies:** `"noEngineReferences": true`, `"useGUIDs": false`; `Core → Feature` bağımlılığı yasaktır.
- **Headless EditMode Verification:** Tüm seviye sınırları ve zafer dalları Unity sahnesi olmadan EditMode testlerinde `< 1 s` içinde doğrulanır.
- **Performans doğrulaması:** Seviye ve zafer hesabı ilgili kural olayı geldiğinde çalışır. Aynı senaryoda olay yokken seviye ve zafer durumunun değişmediğini, geçerli olay işlendiğinde beklenen sonucun bir kez üretildiğini EditMode’da doğrula.

## Engine Notes

- Saf C# (`noEngineReferences: true`), `.NET Standard 2.1` uyumlu.

## Acceptance Criteria

1. **`[GDD AC #3 — Formül 2: Seviye Sınırları, 1000+ Altın Tek Seferde Satış, 9→10 Kilidi & Elf Seviye-10 Yasağı]`:**
   - **GIVEN** (a) `1.` seviyedeki bir oyuncu `-3` seviye lanetine uğradığında, (b) `9.` seviyedeki bir oyuncu `go_up_level` kartı veya `1000` Altınlık eşya satışı denediğinde, (c) `4.` seviyedeki bir oyuncu `400` Altın + ayrı turda `600` Altın satmayı vs tek seferde `1200` Altın satmayı denediğinde ve (d) `9.` seviyedeki bir **Elf** başka oyuncunun savaşına açık hazine teklifi verdiğinde (`level + |active_monsters| >= 10`), **WHEN** `MatchServer` istekleri işlediğinde, **THEN** (a) `resolved_level = 1` (`min_level`) olarak sabitlenir, (b) `is_winning_source = false` olduğu için `9→10` isteği reddedilip seviye `9` kalır, (c) `< 1000` satış reddedilirken tek seferde `1200` Altın satışı `+1` seviye verir ve artan `200` Altın birikmez, (d) Elf'in yardım teklifi reddedilir; buna karşılık `8.` veya `9.` seviyedeki oyuncu `2` seviye veren bir canavarı öldürdüğünde (`is_winning_source = true`) `resolved_level = 10` olur (asla `11` olmaz).
2. **`[GDD AC #4 — Formül 4: İlahi Müdahale, Tekil Zafer & Eş Birincilik]`:**
   - **GIVEN** `KickOpenTheDoor` sırasında `special_handler_id = divine_intervention` açıldığında, **WHEN** oyunda (a) hiç Keşiş yoksa, (b) tek bir `9.` seviye Keşiş varsa ve (c) iki adet `9.` seviye Keşiş varsa, **THEN** (a) `win_outcome = Ongoing` kalır ve tur `LookForTroubleOrLootTheRoom` fazına devam eder; (b) `|win_candidates| = 1` ile `SoloVictory` ilan edilip maç `MatchWon` durumuna geçer; (c) `|win_candidates| = 2` ve `trigger = divine_intervention` ile `SharedVictory` ilan edilip maç `MatchWon` durumuna geçer *(ayrıca `1` canavarlı savaşa yasal giren `8.` seviye Elf'e sonradan eklenen `2.` canavarla eşzamanlı `10` olmada `trigger = monster_kill` ile `SharedVictory` oluşur)*.
3. **`[GDD AC #9(a, c, d) — Ork >10 Fark Zaferi, Jabberwock 9→1 & Cezbedici Dizlikler]`:**
   - **GIVEN** (a) `9.` seviye **Ork** tek başına `5.` seviye bir canavarı toplam `16` güçle (`16 - 5 = 11 > 10`), (c) **`9.` seviye** bir oyuncu *Jabberwock* Kötü Şeyinde seviye kaybını seçtiğinde (`level_delta = -8`) ve (d) `8.` seviye sahip *Cezbedici Dizlikler* ile `9.` seviye **Elf**'i zorla yardıma çekip canavarı yendiğinde, **WHEN** olaylar çözüldüğünde, **THEN** (a) `orc_overkill_bonus_level = 1` canavar zaferi kaynağıyla (`is_winning_source = true`) Ork'u `10.` seviyeye çıkarır; (c) *Jabberwock* seçiminde oyuncunun seviyesi `1`'e düşer (`resolved_level = 1`); (d) zorlanan `9.` seviye Elf `10.` seviyeye çıkıp **`SoloVictory` kazanır**, *Cezbedici Dizlikler* kullanan sahip ise `9.` seviyede kalır (`is_winning_source = false`).

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

## Test Evidence

- `unity-game/Assets/Tests/EditMode/Core/WinConditionEvaluatorTests.cs`

## Files

- **Code:**
  - `unity-game/Assets/Scripts/Core/Turn/LevelResolver.cs`
  - `unity-game/Assets/Scripts/Core/Turn/WinConditionEvaluator.cs`
- **Tests:**
  - `unity-game/Assets/Tests/EditMode/Core/WinConditionEvaluatorTests.cs`

## Completion Notes

- Kapanış tarihi 2026-12-18.
- Story 3-2 için toplu kapanış kullanıcı tarafından onaylandı.
- Kabul ölçütleri aşağıdaki test kanıtlarıyla eşleştirildi.

- AC 1 kapsamında seviye alt/üst sınırları, kazandırmayan kaynakla 9→10 reddi, işlem başına 1000 altın eşiği ve Elf gönüllü yardım sınırı doğrulandı.
- AC 2 kapsamında sıfır, bir ve iki Keşiş için İlahi Müdahale, tekil/ortak zafer ve sonradan eklenen canavarla Elf ortak zaferi doğrulandı.
- AC 3 kapsamında Ork için tek başına >10 güç farkı, Jabberwock 9→1 ve Cezbedici Dizlikler ile zorlanan Elf’in tekil zaferi doğrulandı. Olay öncesi durum ile olay sonucunun ayrımı testte denetlendi.

- Story testleri `unity-game/Assets/Tests/EditMode/Core/WinConditionEvaluatorTests.cs` içinde 15/15 başarılı.
- Unity 6000.6.11f1 EditMode koşumu 2026-12-18 01.16.48–01.16.49 TRT tarihinde 168/168 başarılı tamamlandı. Sprint 1 regresyonu 95/95, Sprint 2 kapsamı 73/73 başarılı. Başarısız, atlanan veya belirsiz test yok. Unity çıkış kodu 0.
- NUnit kanıtı `C:/Users/user/AppData/Local/Temp/MunchkinPC-Sprint002-20261218-011635-630/EditMode.xml`, koşum logu aynı klasörde `Unity.log` dosyasıdır.
- Kapanış öncesi kaynak, paket ve proje ayarlarının koşumdan sonra değişmediği doğrulandı ve mevcut koşum kanıtı kullanıldı.
