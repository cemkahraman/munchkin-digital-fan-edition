# Story 006: 8 sn Savaş Sonu Tek-Kart Kilidi, 150 ms RTT Yarış Hakemi & YOK OL! Kalıcı Kutu İptali

> **Epic**: [Card & Deck Data Engine](EPIC.md)
> **Layer**: Foundation
> **Type**: Logic
> **Status**: Complete
> **Last Updated**: 2026-12-18
> **Estimate**: L
> **GDD**: design/gdd/card-deck-engine.md
> **Requirement**: TR-card-003
> **ADR Governing Implementation**: ADR-0001, ADR-0003
> **ADR Version**: 2026-12-17
> **Manifest Version**: 2026-12-17
> **Engine**: Unity 6000.6.11f1
> **Risk**: MEDIUM
> **Dependencies**: production/epics/card-deck-engine/story-003-seeded-rng-deck-zone-machine.md, production/epics/card-deck-engine/story-005-timing-windows-dead-level10-guards.md

## Context

Savaşta tüm oyuncular pas dedikten sonra açılan `PostCombatWindow8s` (`8.0` sn + `150 ms` sunucu son uçuş tamponu = `8.150` sn), Host dahil tüm oyunculara `compensated_reaction_ms` üzerinden eşit şans tanıyan tek-kart kilitli penceredir. Bu story, Formül 4 (`window_remaining_sec`) ve `150 ms` RTT yarış hakemini, geçersiz kartta kilidin kapanmamasını, öz-kilitleme yasağını, `PostCombatLockedSingle` içindeki *Dilek Yüzüğü*/*YOK OL!* istisnalarını ve her canlı pencerede oynanabilen `YOK OL!` (`anytime_exile_cancel` → `ExiledFromMatch`) çözümleyicisini uygular.

## ADR Decision Summary

- **ADR-0001 (`Munchkin.Foundation.Cards` & `IDomainEventBus`):** `PostCombatWindowArbiter` ve `ExileCancelResolver` saf C# zaman damgası (`long` ms) ve enjekte edilen `SeededRng` ile deterministik çalışır (`UnityEngine` bağımsız). *(Not: Ağ üzerinden gelen gerçek `Stopwatch` RTT ölçümü `#2 multiplayer-lobby-sync` / `ADR-0002` katmanından bu hakeme `compensated_reaction_ms` olarak aktarılır.)*
- **ADR-0003 (`timing_window` & `ExiledFromMatch`):** `post_combat_window`, `anytime_curse_cancel` ve `anytime_exile_cancel` kuralları veri etiketleri üzerinden yönetilir.

## Control Manifest Rules

- **Monotonic Time & `150 ms` RTT Contention:** Sunucu tarafsız hakemi yerel `0 ms` istemciye ayrıcalık tanımaz; tam eşitlikte `match_seed` tabanlı kura uygulanır.
- **Pure C# `.asmdef` Isolation:** `Munchkin.Foundation.Cards` içinde `"noEngineReferences": true`, sıfır `static` sayaç.

- **Performans doğrulaması:** Hakem, adayları kart isteği ve sunucu saati girdileriyle değerlendirir. EditMode sınır testlerinde aynı aday grubunun yalnızca bir kartı çözdüğünü ve kilitten sonra reddedilen normal kartların yeni çözümleme başlatmadığını doğrula.

## Engine Notes

- Saf C# (`noEngineReferences: true`), `.NET Standard 2.1` uyumlu; tüm zaman sınırları (`8000 ms` sıkı `<`, `8150 ms` son uçuş tamponu) milisaniye tamsayı/çift duyarlıklı sınır testleriyle `EditMode` içinde doğrulanır.

## Acceptance Criteria

1. **`[GDD AC #8 — Formül 4: 8 sn Pencere, Son 150 ms Tarafsız Kural Motoru & t=8.000 Sınırı]`:**
   - **GIVEN** tüm oyuncuların pas geçtiği ve `t = 120.00` sn'de `PostCombatWindow8s` (`post_combat_window_sec = 8.0`) açıldığı savaşta tüm oyuncular eşit statüdeyken (a) yerel bağlantılı Oyuncu A'nın isteği `t = 122.05` sn'de (`0 ms` RTT, tepki `2.05` sn) ve uzak bağlantılı Oyuncu B'nin isteği `t = 122.09` sn'de (`120 ms` RTT / `60 ms` yarı-gecikme, tepki `2.03` sn) ulaştığında, (b) son dilimde Host `t = 127.95` sn'de (`0 ms` RTT) ve uzak Oyuncu B `t = 128.00` sn'de (`120 ms` RTT, `compensated = 7940 ms < 7950 ms`) ulaştığında, **WHEN** **Tarafsız Kural Motoru (`MatchServer`)** `150 ms` adil karşılaştırma penceresini tamamladığında, **THEN** (a) ve (b) senaryolarında gerçekte daha erken tepki veren uzak Oyuncu B'nin kartı kabul edilip `PostCombatLockedSingle` kilidi kapanır, Host'un kartı reddedilip `InHand` içinde kalır; buna karşılık yerel (`0 ms` RTT) oyuncunun tam `t = 128.00` sn'de (`compensated_reaction_ms == 8000`) gönderdiği istek reddedilir; ayrıca (c) `accepted_card_count == 0` iken `t = 128.04` sn'de ulaşan uzak oyuncu paketi (`half_rtt = 60 ms`, `compensated = 7980 < 8000`) `t = 128.15` sn'deki sunucu son uçuş tamponu kapanmadan kabul edilip `VictoryResolution` önlenir (paket gelmezse `VictoryResolution` `t = 128.15` sn'de kesinleşir).
2. **`[GDD AC #9 — 8 sn Pencerede Geçersiz Kart Kilidi Kapatmaz]`:**
   - **GIVEN** `PostCombatWindow8s` açıkken (`accepted_card_count = 0`), **WHEN** bir oyuncu geçersiz (`timing_window = own_turn`) bir kart gönderir ve `1` saniye sonra başka bir oyuncu yasal bir `post_combat_window` kartı oynarsa, **THEN** ilk geçersiz istek reddedilir (`accepted_card_count` `0` kalır) ve ikinci oyuncunun yasal kartı kabul edilip çözülür.
3. **`[GDD AC #11 — B2: 8 sn Pencerede any_combat/anytime Reddi, Öz-Kilitleme Yasağı & Dilek Yüzüğü / YOK OL! İstisnaları]`:**
   - **GIVEN** `PostCombatWindow8s` açıkken savaşı kazanmakta olan sahip, aktif yardımcı ve canlı rakipler varken, **WHEN** (a) rakip `any_combat` canavar güçlendiricisi veya `anytime` lanet gönderdiğinde, (b) savaş sahibi veya yardımcı `post_combat_window` kartı gönderdiğinde, (c) ardından rakip geçerli bir `post_combat_window` Laneti oynayıp `PostCombatLockedSingle` kilidini kapattığında başka bir canlı oyuncu buna `anytime_curse_cancel` (*Dilek Yüzüğü*) + üçüncü bir oyuncu normal kart gönderdiğinde ve (d) ayrı bir senaryoda `PostCombatLockedSingle` içindeki *Beklenmedik Duvar*'a `anytime_exile_cancel` (*YOK OL!*) oynandığında, **THEN** (a) ve (b) istekleri reddedilip `accepted_card_count` `0` kalır; (c) aşamasında Lanet + *Dilek Yüzüğü* etkisiz `InDiscard`'a giderken üçüncü normal kart reddedilir; (d) *Beklenmedik Duvar* `ExiledFromMatch` olur ve kilit harcanmış hâlde savaş `VictoryResolution`'a geçer.
4. **`[GDD AC #15(b) — Deli Balta: YOK OL! (Her An & ExiledFromMatch)]`:**
   - **GIVEN** *İlahi Müdahale* açan `9.` seviye Keşiş ve hedefinde *YOK OL!* (`anytime_exile_cancel`), ayrıca `ActiveCombatFIFO` canavarını hedefleyen *YOK OL!* (ve `EscapeRollWindow` içinde oynanan *YOK OL!*) varken, **WHEN** *YOK OL!* uygulandığında, **THEN** *İlahi Müdahale*'yi veya canavarı iptal edip `ExiledFromMatch` bölgesine kalıcı çıkarır (deste yenilemede veya *Su Bulma Değneği* ile dönmez; canavar kutuya gidince savaş yapılmış sayılır ve *Odayı Yağmala* açılmaz; `EscapeRollWindow` içindeyse `10.0` sn sayacı sıfırlanır).

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

## Test Evidence

- `unity-game/Assets/Tests/EditMode/Cards/PostCombatWindow8sTests.cs`

## Files

- **Code:**
  - `unity-game/Assets/Scripts/Foundation/Cards/PostCombatWindowArbiter.cs`
  - `unity-game/Assets/Scripts/Foundation/Cards/ExileCancelResolver.cs`
- **Tests:**
  - `unity-game/Assets/Tests/EditMode/Cards/PostCombatWindow8sTests.cs`

## Completion Notes

- **Completed**: 2026-12-18
- **Verification**: 8.000/8.150 ms sınırları, 150 ms RTT telafisi, deterministik kura, tek kart kilidi ve kalıcı iptal doğrulandı.
- **Test Evidence**: Unity `6000.6.11f1` EditMode, bu story için 11/11, Sprint 1 toplamında 95/95 başarılı. NUnit XML ve Unity logu `%TEMP%/MunchkinPC-Sprint001-20261218-004345-778/` dizininde kaydedildi.
- **Closure**: Sprint 1 paketinin toplu kapanışı kullanıcı tarafından onaylandı.
