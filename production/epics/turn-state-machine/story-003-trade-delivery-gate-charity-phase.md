# Story 003: Gecikmeli Takas Teslim Kilidi Kapısı & Charity El Limiti Kuralları

> **Epic**: [Turn State Machine & Win Rules](EPIC.md)
> **Layer**: Core
> **Type**: Logic
> **Status**: Complete
> **Estimate**: M
> **GDD**: design/gdd/turn-state-machine.md
> **Requirement**: TR-turn-001
> **ADR Governing Implementation**: ADR-0001, ADR-0007
> **ADR Version**: 2026-12-17
> **Manifest Version**: 2026-12-17
> **Engine**: Unity 6000.6.11f1
> **Risk**: MEDIUM
> **Dependencies**: production/epics/turn-state-machine/story-001-turn-phase-machine-seat-order.md

## Context

`PostActionAndTradeGate` fazında oyuncunun önceki bir turdan kalan gecikmeli takas teslim borcu (`pending_trade_deliveries > 0`) varsa `Charity` fazına geçiş kilitlenir (ancak borç kartı ara turda hırsızlık/lanetle kaybolursa `OnCardOwnershipOrZoneChanged` kilidi açar). `Charity` fazında el limiti (`5` / Cüce `6`, `90° InBackpack` hariç) denetlenir; bu fazda satış veya masaya indirme kapalıdır ve eşit en düşük seviyede aktif oyuncu dağıtımda tam inisiyatife sahiptir.

## ADR Decision Summary

- **ADR-0001 & ADR-0007 (Döngüsüz Core → Feature Sınırı):** **`ITradeObligationQuery` veya `Munchkin.Feature.Trade` kesinlikle `TurnStateMachine` kurucusuna enjekte edilmez** — bu döngüsel DI'ya yol açar. Bunun yerine `pending_trade_deliveries` değeri `Application.Match` komut kapısında `ITradeObligationQuery` üzerinden okunup `TradeDeliveryGate`'e parametre olarak geçilir. Ayrıca *Noel Dayı* (`has_santa_treasure_block`) altında Trade (`#6`) ve `Charity` (`#7`) serbesttir.

## Control Manifest Rules

- **Strict Acyclic Layering & Forbidden Approaches:** **Asla** `ITradeObligationQuery` veya `Munchkin.Feature.Trade`'i `TurnStateMachine` kurucusuna enjekte etmeyin.
- **Pure C# Core Assemblies:** `"noEngineReferences": true`, sıfır `static` durum.
- **Performans doğrulaması:** Teslim kilidi turu bitirme isteğinde değerlendirilir. Borç varken reddedilen isteğin Charity dağıtımını başlatmadığını ve kartları değiştirmediğini EditMode’da doğrula.

## Engine Notes

- Saf C# (`noEngineReferences: true`), `.NET Standard 2.1` uyumlu; `EditMode` testlerinde doğrudan doğrulanır.

## Acceptance Criteria

1. **`[GDD AC #5 — Gecikmeli Takas Teslim Kilidi & Ara Tur Kaybında Kilit Açılması]`:**
   - **GIVEN** aktif oyuncu C'nin önceki bir turdan kalan `pending_trade_deliveries = 1` borcu varken `PostActionAndTradeGate` fazına ulaştığında, **WHEN** (a) C borçlu kartı teslim etmeden "Turu Bitir" istediğinde ve (b) borçlu kart ara turda hırsızlık/lanet ile kaybolup `OnCardOwnershipOrZoneChanged` yayınlandığında (`pending_trade_deliveries = 0` geçildiğinde), **THEN** (a) faz geçişi reddedilir, borçlu kart vurgulanır ve `Charity` açılmaz; (b) `pending_trade_deliveries = 0` olunca C sorunsuzca `Charity` fazına geçer.
2. **`[GDD AC #6 — Formül 3: Hayırseverlik Limiti, Eşit En Düşük Seviye Dağıtımı & Charity İndirme/Satış Kilidi]`:**
   - **GIVEN** `Charity` fazına giren (a) `8` kartlı normal oyuncunun (`base_hand_limit = 5`, `4, 4, 6, 4` seviyesinde eşit en düşük) masasında `90° InBackpack` içinde ayrıca `2` pasif eşya varken, (b) `7.` seviye lider oyuncunun eşit en düşük seviyeli (`3, 3`) iki hayattaki rakibine `2` fazla kart vereceği durumda ve (c) `6` kartlı Cüce oyuncusu (`dwarf_hand_limit = 6`) Cüce ırkını kaybettiğinde, **WHEN** `charity_excess_cards` hesaplandığında (ve `Charity` içinde eşya satışı/`InHand → InBackpack` indirme denendiğinde), **THEN** (a) `InBackpack` el sayısına dahil edilmez, `charity_excess_cards = 3` bulunur ve ölü oyuncular bağış dışı tutulur; `Charity` içi satış ve `InHand → InBackpack` indirme reddedilir; (b) oyuncu hem kendi eşit en düşükteyken hem de eşit en düşük rakiplere verirken fazla kartların tamamını serbestçe (hepsini tek kişiye veya bölüştürerek) verebilir; (c) `hand_limit` `5`'e düşer ve `charity_excess_cards = 1` zorunlu hâle gelir. *(Sınır: `hand_count = 0` veya `5` iken `charity_excess_cards = 0` olur ve `Charity` anında tamamlanır; *Noel Dayı* altında da `Charity` serbestçe işler.)*

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

## Test Evidence

- `unity-game/Assets/Tests/EditMode/Core/TradeGateAndCharityPhaseTests.cs`

## Files

- **Code:**
  - `unity-game/Assets/Scripts/Core/Turn/TradeDeliveryGate.cs`
  - `unity-game/Assets/Scripts/Core/Turn/CharityPhaseResolver.cs`
- **Tests:**
  - `unity-game/Assets/Tests/EditMode/Core/TradeGateAndCharityPhaseTests.cs`

## Completion Notes

- Kapanış tarihi 2026-12-18.
- Story 3-3 için toplu kapanış kullanıcı tarafından onaylandı.
- Kabul ölçütleri aşağıdaki test kanıtlarıyla eşleştirildi.

- AC 1 kapsamında teslim borcu Charity geçişini durdurdu. Reddedilen tur bitirme isteği kartları değiştirmedi. Bekleyen teslim sayısı sıfıra indiğinde geçiş açıldı.
- AC 2 kapsamında yalnızca el kartlarının sayılması, 5/6 el limiti, Cüce kaybında limitin yeniden hesaplanması, eşit en düşük seviyedeki hayattaki alıcılara serbest dağıtım ve sıfır fazla kartla otomatik kapanış doğrulandı. Charity sırasında satış ve indirme reddi ile Noel Dayı altında Charity serbestliği test edildi.

- Story testleri `unity-game/Assets/Tests/EditMode/Core/TradeGateAndCharityPhaseTests.cs` içinde 5/5 başarılı.
- Unity 6000.6.11f1 EditMode koşumu 2026-12-18 01.16.48–01.16.49 TRT tarihinde 168/168 başarılı tamamlandı. Sprint 1 regresyonu 95/95, Sprint 2 kapsamı 73/73 başarılı. Başarısız, atlanan veya belirsiz test yok. Unity çıkış kodu 0.
- NUnit kanıtı `C:/Users/user/AppData/Local/Temp/MunchkinPC-Sprint002-20261218-011635-630/EditMode.xml`, koşum logu aynı klasörde `Unity.log` dosyasıdır.
- Kapanış öncesi kaynak, paket ve proje ayarlarının koşumdan sonra değişmediği doğrulandı ve mevcut koşum kanıtı kullanıldı.
