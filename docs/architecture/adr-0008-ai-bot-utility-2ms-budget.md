# ADR-0008: Sezgisel AI Bot Motoru & `<= 2 ms/frame` Bütçe Mimarisi

## Status
Accepted

## Date
2026-12-17

## Last Verified
2026-12-17

## Decision Makers
Kullanıcı + Antigravity (`unity-specialist` doğrulamalı — 3 bloklayıcı çözüldü; `TD-ADR skipped — Solo/Lean mode`)

## Summary
Boş lobi koltuklarını (`PermanentBot`), AFK/kopma devralmalarını (`TempBotControlled`) ve Kurtarma Lobisi eksik koltuklarını yöneten AI Bot motorunu, **yalnızca `Munchkin.Foundation.Contracts`** referansı alan saf C# `Munchkin.Feature.AI.asmdef` içinde kurarak derleme zamanında gizli bilgi (`InDeck` / rakip `InHand`) erişimini imkânsız kılar. Ayrı `IAiProfileFileProvider` (`Data/AI`) üzerinden yüklenen çok-profilli `ai_bot_profiles.json` ağırlıklarıyla zorunlu-öncelikli `IUtilityActionScorer` hattını kare başına en fazla `1` bot (`1.5 ms` yumuşak / `<= 2.0 ms` sert tavan, `0 B` GC, durumsuz `SplitMix64`, `GuaranteedLegalFallback`) çalıştırır ve özyinelemesiz `ITimerDriver` gecikmeleriyle atomik `TempBotControlled → ConnectedHuman` devrini garanti eder.

---

## Engine Compatibility

| Field | Value |
| :--- | :--- |
| **Engine** | `Unity 6000.6.11f1` (`C#`, `.NET Standard 2.1` / `C# 9.0`, `PC`) |
| **Domain** | `AI` |
| **Layer** | `Feature` |
| **Knowledge Risk** | `LOW` *(saf C# karar motoru ve JSON DTO yükleyicisi; sunucu düşünme zamanlayıcıları `ADR-0002` `ITimerDriver` arkasında izoledir; `ai-code.md` `<= 2 ms/frame` bütçesi ve `.11f1` Project Auditor kapısı uygulanır)* |
| **References Consulted** | `docs/engine-reference/unity/VERSION.md`, `docs/engine-reference/unity/breaking-changes.md`, `docs/engine-reference/unity/deprecated-apis.md`, `docs/engine-reference/unity/current-best-practices.md`, `docs/registry/architecture.yaml`, `ADR-0001..0004`, `ADR-0007` |
| **Post-Cutoff APIs Used** | `Munchkin.Feature.AI` içinde doğrudan motor API'si yok (`noEngineReferences: true`); zamanlayıcılar `ADR-0002` `AwaitableTimerDriver : ITimerDriver` arkasında izoledir |
| **Verification Required** | Paket kurulumu sonrası Unity `6000.6.11f1` **Project Auditor** çalıştırılması; EditMode'da `FakeTimerDriver` ile `3–6` tam-botlu `50` deterministik tohumlu soak testi (sıfır deadlock, `<= 2.0 ms` max değerlendirme); `BotObservationView` gizlilik/anti-cheat testi (`InDeck`, rakip `InHand` ve maskelenmiş katılmayan-oyuncu `InHand` takas kontratları); `IBotDecisionService.Evaluate` + `IBotDiagnosticsSink.Record` için `0 B` GC Alloc profillemesi; `TempBotControlled → ConnectedHuman` (`Thinking` iptali vs `150 ms` `ReactionFifoArbiter` içindeki `ActionCommitted`) ve `PausedReconnectWait` iptal testleri; `Munchkin.Foundation.Data/link.xml` IL2CPP koruması |

---

## ADR Dependencies

| Field | Value |
| :--- | :--- |
| **Depends On** | `ADR-0001`, `ADR-0002`, `ADR-0003`, `ADR-0004`, `ADR-0007` *(tümü `Accepted`)* |
| **Enables** | `#9 AI Bot Decision Engine` GDD ve uygulama hikayeleri *(henüz epic/story oluşturulmadı)* |
| **Blocks** | `#9 AI Bot Decision Engine` ve `TempBotControlled` AFK/kopma devralma hikayeleri *(henüz epic/story oluşturulmadı)* |
| **Ordering Note** | `ADR-0001`, `ADR-0002`, `ADR-0003`, `ADR-0004` ve `ADR-0007` kabul edilmiştir. Bu belge `architecture.md` içindeki **`8/8` zorunlu ADR'yi** tamamlar (`ADR-0009` uygulama aşamasına ertelenebilir). |

---

## Context

### Problem Statement
Munchkin PC'de `3–6` kişilik arkadaş grupları eksik koltukları botlarla (`PermanentBot`), maç ortasında kopan/AFK kalan oyuncuları `vote_bot_takeover_passed` ile geçici botlarla (`TempBotControlled`) ve Kurtarma Lobisinde dönmeyen koltukları botlarla doldurur. Bu AI katmanı dört zorlu koşulu aynı anda karşılamak zorundadır:
1. **Sıfır Gizli Bilgi Hilesi (`game-pillars.md`, `ADR-0002`):** Bot yalnızca `MatchServer` üzerinde yaşar; ancak kapalı desteye (`InDeck`), rakiplerin eline (`InHand`) veya başka iki oyuncu arasındaki kapalı el takas kontratına asla erişemez.
2. **İnsan Önceliği & Canlı Masa Hissi:** Sunucuda çalışan bot `0 ms`'de kart oynayıp `8.0` sn (`PostCombatWindow8s`) tek-kart kilidini veya `10.0` sn (`EscapeRollWindow`) penceresini insanlardan önce kapmamalı; doğal gecikme ve telegrafla oynamalıdır.
3. **Sıfır Kilitlenme & Sonsuz Döngü Koruması (`unity-specialist` Bulguları):** Tam-botlu veya karma maçlarda erken pas kuralı zorunlu aksiyonları (Kapı Tekmeleme, Takas Teslimi, `Charity`, `MandatoryChoice`, `DeathLooting`, `EscapeRoll`) atlayıp `120` sn AFK kilidine düşmemeli; ekipman/rüşvet/ret döngüleri yaşanmamalı ve gelen takas teklifleri (zaman aşımı olmadığı için `ADR-0007`) mutlaka cevaplanmalıdır.
4. **`<= 2 ms/frame` Bütçesi & Re-Entrancy Güvenliği (`ai-code.md`, `engine-code.md`):** Veri odaklı Utility mimarisi kare başına `2 ms` bütçeyi ve `0 B` GC kuralını korumalı; timer geri çağrıları özyinelemeli çalışmamalı ve `PausedReconnectWait` tüm bot sayaçlarını temizlemelidir.

### Constraints
- **`ai-code.md`:** AI güncelleme bütçesi kare başına **`<= 2 ms`** (profil ile doğrulanır); tüm parametreler dış veri dosyasından gelir; sert `if/else` zincirleri yerine **Utility-based** yaklaşım kullanılır; niyetler telegraf edilir; tüm durum geçişleri ve kararlar debug/görselleştirme kancalarıyla loglanır; ağdan gelen hiçbir AI komutu doğrulamasız kabul edilmez.
- **`ADR-0001`..`ADR-0004`, `ADR-0007`:** Saf C# (`noEngineReferences: true`), sıfır `static` durum/tampon, `.NET Standard 2.1` / `C# 9.0` uyumlu (`IReadOnlySet<T>`, `PriorityQueue<T>`, `Random.Shared`, `BitOperations`, `record struct`, `required`, `init` yasak), `ADR-0003` `ICatalogFileProvider` yalnızca `Data/Cards` köküne kilitli kalır.

### Requirements
- **`TR-ai-001 (provisional)`:** `<= 2 ms/frame` bütçeli sezgisel AI bot karar motoru & AFK devralma simülasyonu.
- **Onaylı `#1–#5` & `ADR-0007` Kuralları:** `PermanentBot` ve `TempBotControlled` tam otomasyonu (`5` tur fazı, Açık Pazarlık, `PostCombatWindow8s`, `EscapeRollWindow`, `MandatoryChoice`, `DeathLooting`, Gecikmeli Takas pasif değerlendirme + borç teslimi, Altın Satışı, Atomik `Charity`), `PausedReconnectWait` dondurma ve `TempBotControlled → ConnectedHuman` atomik devri.

---

## Decision

### 1. Derleme Zamanı Gizlilik Sınırı (`Munchkin.Feature.AI.asmdef`) & Yeniden Kullanılabilir `BotObservationView`
- **`Munchkin.Feature.AI.asmdef`:** `"noEngineReferences": true`, `"useGUIDs": false`, `"rootNamespace": "Munchkin.Feature.AI"`, `[assembly: InternalsVisibleTo("Munchkin.Tests.EditMode")]` ile kurulur ve **YALNIZCA `Munchkin.Foundation.Contracts`** derlemesine referans verir. Böylece `Feature.AI` kodlarının `Cards` (`InDeck`), `Character`, `Application.Match`, `Newtonsoft.Json` veya `UnityEngine` sınıflarına erişmesi **derleyici tarafından engellenir**.
- **Sıfır-Tahsisli `BotObservationView` (`PrivacyGate`):** `MatchServer` (`Munchkin.Application.Match`) her kare yeni nesne grafiği üretmek yerine ön-tahsisli karalama görünümünü **`PrivacyGate.PopulateBotObservation(SeatId, reusableView)`** ile doldurur. Bu görünüm yalnızca botun kendi `InHand` kartlarını, açık masa durumunu, ıskarta üstünü/sayılarını, açık rüşvet tekliflerini ve botun taraf olduğu takas teklif/kontratlarını içerir; **diğer oyuncular arasındaki `InHand` gecikmeli takas kontratları `ADR-0007` ile aynı şekilde maskelenir (`card_definition_id = null, is_hidden_card = true`)**.
- **Tek Komut Kapısı:** Botlar asla oyun durumunu doğrudan değiştirmez ve asla NGO ağ RPC'si üretmez/almaz; çıktıları yalnızca insan oyuncularla birebir aynı `MatchServer` doğrulamasından geçen standart `PlayerActionCommandDto` komutlarıdır.

### 2. Ayrı `IAiProfileFileProvider` & Veri Odaklı `ai_bot_profiles.json` (`ADR-0003` Uyumu)
- **`ADR-0003` Kök Çakışmasının Önlenmesi:** `ADR-0003` içindeki `ICatalogFileProvider` kesinlikle `StreamingAssets/Data/Cards` köküne sabitli olduğundan `Data/AI` için yeniden kullanılmaz. Bunun yerine `Munchkin.Foundation.Contracts` içinde ayrı **`IAiProfileFileProvider`** tanımlanır ve `Munchkin.Bootstrap` tarafından `StreamingAssets/Data/AI` köküne (mutlak yol ve `..` traversal reddiyle) kilitlenir.
- **Sıkı `Newtonsoft.Json` Yükleyici (`Munchkin.Foundation.Data`):** `JsonAiProfileLoader`, `ADR-0003` ayarlarını birebir uygular (`Required.Always`/`AllowNull`, `MissingMemberHandling.Error`, `DateParseHandling.None`, `FloatParseHandling.Double`, `MaxDepth = 32`, `CultureInfo.InvariantCulture`, `StringComparer.Ordinal`, `Munchkin.Foundation.Data/link.xml`).
- **Çoklu Profil & Fail-Fast Doğrulama:**
  - Şema birden fazla profili (`"balanced"`, ileride kodsuz eklenebilen `"aggressive"` / `"cautious"`) destekler; **`"balanced"`** zorunlu varsayılandır ve `TempBotControlled` koltukları her zaman `"balanced"` kullanır.
  - Yüklemede şu kontroller başarısız olursa anında hata fırlatılır: `schema_version == 1`, `"balanced"` mevcut, `0 <= min_delay_sec <= max_delay_sec`, **`post_combat_min_delay_sec > 0.15`** (`150 ms` çekişme tamponunun kesinlikle üzerinde!), tüm ağırlıklar sonlu (`!NaN && !Infinity`), `max_actions_per_phase >= 1` ve isteğe bağlı `reaction_pass_delay_min_sec..max_sec` (varsayılan `0.0`, soak testlerinde hızlı akış ve insan maçlarında istenirse tell-önleme gecikmesi için).
  - `ai_bot_profiles.json` yalnızca Host/Sunucu tarafından okunur ve `ADR-0002` `card_catalog_sha256` el sıkışmasından hariç tutulur.

### 3. Zorunlu-Öncelikli Utility Motoru (`<= 2 ms/frame`), `GuaranteedLegalFallback` & Salınım Korumaları
- **İki Aşamalı Modüler `IUtilityActionScorer` Hattı (Sıfır Sert `if/else` Zinciri):**
  1. **Aşama 1 — Zorunlu Puanlayıcılar (Her Zaman İlk Çalışır):** `MandatoryChoice`, `DebtDelivery` (`pending_trade_deliveries > 0`), `Charity` (`SubmitCharityDistributionCommand` — `GetHandLimit` okur, `IsCardSoftLocked` filtreler, eşit en düşük rakipleri beslemektense ıskartayı tercih eder), `KickDoor/PhaseAdvance`, `DeathLooting`, `EscapeRoll`. **Bu aşamada erken pas (`best_utility < pass_threshold`) kesinlikle yasaktır;** tüm adaylar negatif puanlı olsa bile en az kötü yasal hamle (`argmax`) + **`GuaranteedLegalFallback`** seçilir, böylece bot asla kilitlenmez ve `120` sn AFK sayacını tetiklemez.
  2. **Aşama 2 — İsteğe Bağlı / Taktik Puanlayıcılar:** `Combat/Bribery` (`PostCombatWindow8s`/`EscapeRollWindow` lider durdurma), `Equipment/Swap/Backpack`, `GoldSelling` (`IsCardSoftLocked` ve `gold_value == null` filtreler, *Buçukluk* `2x` `IGoldValueModifier` hesaplar, `level == 9` ve `level == 8 && gained >= 2` satışlarını engeller) ve **Pasif Takas Değerlendiricisi** (insanların açtığı `TradeProposalSession`'ı net fayda puanıyla kabul/reddeder; kendi başına insanlara yeni takas teklifi pop-up'ı açmaz).
- **`5` Tetikleme Bağlamı & Round-Robin Seçici:** `BotTurnCoordinator` yalnızca aktif turda değil tüm **`5` bağlamda** değerlendirme yapar: `(1)` Aktif Tur, `(2)` `PostCombatWindow8s` / `EscapeRollWindow`, `(3)` Açık Rüşvet hedefi, `(4)` Gelen `TradeProposalSession` karşı tarafı *(`ADR-0007`'de zaman aşımı olmadığı için zorunlu!)*, `(5)` Tur dışı `MandatoryChoice` / `DeathLooting`. Round-robin koltuk imleci ve `last_evaluated_state_version` önbelleği sayesinde bekleyen botlar `O(1)` atlanır.
- **Sıcak Yolda `0 B` GC & `<= 2.0 ms/frame` Sert Tavanı:**
  - Ön-tahsisli `BotCandidateAction[64]` kompakt `readonly struct` havuzu (çoklu kart komutları için ön-tahsisli kart-ID karalama alanı / `ulong` el bitmask'i + kesin dizi sınır kontrolü; `PlayerActionCommandDto` yalnızca kazanan tek aksiyon için üretilir; sıcak yolda sıfır LINQ / `List<T>`).
  - Kare başına en fazla **`1` `Idle` bot** değerlendirilir. `IMonotonicClock` **`1.5 ms` yumuşak bütçe koruması**, yalnızca Aşama 2 (isteğe bağlı) puanlayıcılarını kesip `BudgetTruncated = true` işaretler (zorunlu Aşama 1 asla kesilmez) ve sert **`<= 2.0 ms/frame`** tavanını garanti eder.
- **Salınım (Ping-Pong) & Tekrarlı Ret Korumaları:**
  - Kuşanma/değiştirme histerezisi (`utility_delta > min_equip_improvement_epsilon`), tur-içi taşınan kart takibi + `max_actions_per_phase` (varsayılan `16`), savaş içi reddedilen rüşvet belleği `(targetSeat, offerTier)` ve `MatchServer` tarafından reddedilen komutların mevcut `state_version` boyunca bastırılması (`>= 3` rette güvenli pas/faz ilerletme + diagnostic hata kaydı).
- **Durumsuz `SplitMix64` RNG:** Bağ kopması/kurtarma sırasında ekstra RNG akışı taşımamak için eşitlik kırma ve gecikme dağılımı saf `ulong` **`SplitMix64(match_seed, turn_number, action_seq, seat_id)`** ile hesaplanır (`action_seq` her `StartOfTurnPrep`'te `0`'a sıfırlanır; `ADR-0004` `MatchSnapshot` içine ekstra RNG durumu gerekmez. *Not: Kurtarma Lobisinde kalıcı bot kişiliği korunmak istenirse `MatchSnapshot` koltuk kaydına `Required.AllowNull` varsayılan `"balanced"` `ai_profile_id` alanı eklenebilir*).

### 4. Özyinelemesiz `ITimerDriver` Gecikmesi, Telegraf, `PausedReconnectWait` & Atomik İnsan Devri
- **Doğal Gecikme & İnsan Önceliği:** Normal tur hamleleri `0.6–1.4` sn; `PostCombatWindow8s` / `EscapeRollWindow` tepkileri `1.2–2.5` sn gecikmeyle oynar (erken pas puan eşiği altında hızlıca geçebilir). Böylece `150 ms` çekişme tamponu insan oyunculara her zaman açık kalır.
- **Timer Geri Çağrısında Özyineleme Yasağı:** `ITimerDriver` süresi dolduğunda geri çağrı içinde **asla** senkron değerlendirme veya komut işleme yapılmaz; yalnızca hazır bayrağını işaretler. `MatchServer.Tick()` kare başında hazır bot komutlarını sırayla işler, **ardından** en fazla `1` `Idle` botu değerlendirir (EditMode testlerinde `FakeTimerDriver` ile deterministik adımlanır).
- **Bayat Karar Koruması & `PausedReconnectWait` İptali:** Gecikme sonunda komut gönderilmeden önce `state_version` / `turn_phase` / `resolution_window` ve bot kontrol durumu doğrulanır; değişmişse `BotThinkingEndedEvent(CancelledStale)` ile iptal edilir. **`PausedReconnectWait` (`60` sn) başladığı anda tüm aktif bot `Thinking` sayaçları derhâl iptal edilir (`Thinking → Idle`, `BotThinkingEndedEvent(MatchPaused)`)** ve oyun devam edene kadar bot tick'leri durur.
- **`TempBotControlled → ConnectedHuman` Atomik Devri (`ADR-0002` §5):** İnsan `Thinking` aşamasında dönerse sayaç anında iptal edilip `BotThinkingEndedEvent(YieldedToHuman)` yayınlanır. Bot zaten `ActionCommitted` aşamasına geçtiyse (uçuş hâlindeki `150 ms` `ReactionFifoArbiter` beklemesi dahil), yalnızca o tek atomik hamle tamamlanır, geri dönen koltuğa açık `TradeProposalSession` varsa kapatılır, `YieldingToHuman → Idle` geçilir ve filtrelenmiş `FullMatchResyncDto` gönderilir.

### 5. Durum Makinesi Loglama & Sıfır-Tahsisli `IBotDiagnosticsSink` (`ai-code.md` & `Disable Domain Reload`)
- `BotControlState` (`Idle`, `Thinking`, `ActionCommitted`, `YieldingToHuman`) tüm geçişleri, satır içi ilk-3 `(ActionKind, CardInstanceId, Score)` yapısını, geçen mikrosaniyeyi ve `BudgetTruncated` bayrağını ön-tahsisli **`BotDiagnosticEntry[256]`** struct halka tamponuna kaydeder (sıcak yolda string biçimlendirme veya kutulama yoktur; okuma anında tembel biçimlendirilir; Release'de hız sınırlıdır).
- **Gizlilik / Hile Koruması:** `BotDiagnosticEntry` **asla** NGO ağı üzerinden istemcilere gönderilmez; botun elindeki kart puanlarını gösteren tüm görselleştirme/inceleme araçları `#if UNITY_EDITOR || DEVELOPMENT_BUILD` ile kapatılır.
- **Yaşam Döngüsü:** `Feature.AI` ve `BotTurnCoordinator` içinde `static` alan/tampon bulunmaz; idempotent `Dispose()` tüm `ITimerDriver` tutamaçlarını iptal edip `EventSubscription` alanlarını temizler (*Disable Domain Reload* güvenli).

### Architecture Diagram

```text
[MatchServer.Tick() (Application.Match)]
   │ 1. Süresi dolan hazır bot komutunu uygula (Stale/Version Guard)
   │ 2. Round-Robin 1 Idle Bot Seç (5 Tetikleme Bağlamı)
   ▼
[PrivacyGate.PopulateBotObservation(seatId, reusableView)] ──(InDeck ✗ / Rakip InHand ✗ / Maskeli Takas ✓)
   │
   ▼
[Munchkin.Feature.AI (yalnızca Contracts; noEngineReferences: true)]
   ├── Aşama 1 (Zorunlu): MandatoryChoice | DebtDelivery | Charity | KickDoor | DeathLooting | EscapeRoll
   ├── Aşama 2 (1.5 ms yumuşak / <=2.0 ms sert): Combat/Bribe | Equip | Gold | Pasif Takas
   └── [BotDiagnosticEntry[256]] + [BotThinkingStartedEvent] ──► [ITimerDriver (Gecikme)]
                                                                         │ (Süre dolunca yalnızca bayrak)
                                                                         ▼
                                                    [MatchServer.SubmitCommand(PlayerActionCommandDto)]
```

### Key Interfaces

```csharp
namespace Munchkin.Foundation.Contracts
{
    public enum BotControlState
    {
        Idle,
        Thinking,
        ActionCommitted,
        YieldingToHuman
    }

    public enum BotThinkingEndReason
    {
        Committed,
        CancelledStale,
        YieldedToHuman,
        MatchPaused
    }

    public enum BotActionKind
    {
        None,
        PassReaction,
        KickOpenDoor,
        LookForTrouble,
        LootTheRoom,
        PlayCard,
        EquipOrMoveBackpack,
        SubmitBribeOffer,
        RespondBribeOffer,
        DeliverTradeContract,
        RespondTradeProposal,
        SellItemsForGold,
        SubmitCharity,
        ResolveMandatoryChoice,
        LootDeadPlayerCard,
        StartEscape,
        AdvancePhase
    }

    public readonly struct BotThinkingStartedEvent
    {
        public PlayerId BotSeatId { get; }
        public BotActionKind IntendedKind { get; }
        public int DelayMs { get; }

        public BotThinkingStartedEvent(PlayerId botSeatId, BotActionKind intendedKind, int delayMs)
        {
            BotSeatId = botSeatId;
            IntendedKind = intendedKind;
            DelayMs = delayMs;
        }
    }

    public readonly struct BotThinkingEndedEvent
    {
        public PlayerId BotSeatId { get; }
        public BotThinkingEndReason Reason { get; }

        public BotThinkingEndedEvent(PlayerId botSeatId, BotThinkingEndReason reason)
        {
            BotSeatId = botSeatId;
            Reason = reason;
        }
    }

    public readonly struct BotScoredCandidateSummary
    {
        public BotActionKind Kind { get; }
        public CardInstanceId TargetCardId { get; }
        public float Score { get; }

        public BotScoredCandidateSummary(BotActionKind kind, CardInstanceId targetCardId, float score)
        {
            Kind = kind;
            TargetCardId = targetCardId;
            Score = score;
        }
    }

    public readonly struct BotDiagnosticEntry
    {
        public PlayerId SeatId { get; }
        public BotControlState PreviousState { get; }
        public BotControlState NewState { get; }
        public int ElapsedMicroseconds { get; }
        public bool BudgetTruncated { get; }
        public BotScoredCandidateSummary Top0 { get; }
        public BotScoredCandidateSummary Top1 { get; }
        public BotScoredCandidateSummary Top2 { get; }

        public BotDiagnosticEntry(
            PlayerId seatId,
            BotControlState previousState,
            BotControlState newState,
            int elapsedMicroseconds,
            bool budgetTruncated,
            BotScoredCandidateSummary top0,
            BotScoredCandidateSummary top1,
            BotScoredCandidateSummary top2)
        {
            SeatId = seatId;
            PreviousState = previousState;
            NewState = newState;
            ElapsedMicroseconds = elapsedMicroseconds;
            BudgetTruncated = budgetTruncated;
            Top0 = top0;
            Top1 = top1;
            Top2 = top2;
        }
    }

    /// <summary>
    /// ADR-0003 ICatalogFileProvider'dan (Data/Cards) ayrı, Data/AI köküne sabitli sağlayıcı.
    /// </summary>
    public interface IAiProfileFileProvider
    {
        byte[] ReadAllBytes(string relativePath);
    }

    public interface IBotDiagnosticsSink
    {
        void Record(in BotDiagnosticEntry entry);
    }

    public interface IBotDecisionService : System.IDisposable
    {
        BotScoredCandidateSummary EvaluateBestAction(
            BotObservationView reusableView,
            string profileId,
            uint matchSeed,
            int turnNumber,
            int actionSeq,
            out PlayerActionCommandDto preparedCommand,
            out int recommendedDelayMs);
    }
}
```

### Implementation Guidelines
1. `Munchkin.Feature.AI.asmdef` **yalnızca** `Munchkin.Foundation.Contracts` referansı almalı (`noEngineReferences: true`); `InDeck`, rakip `InHand` ve diğer oyuncular arası maskelenmemiş `InHand` takas kontratları `BotObservationView`'a **asla** verilmemelidir.
2. `ai_bot_profiles.json` **asla** `ADR-0003` `ICatalogFileProvider` (`Data/Cards`) üzerinden yüklenmemeli, ayrı `IAiProfileFileProvider` (`Data/AI`) ve sıkı `Newtonsoft.Json` + `link.xml` kullanmalı ve `post_combat_min_delay_sec > 0.15` doğrulamalıdır.
3. Zorunlu durumlarda (`MandatoryChoice`, `DebtDelivery`, `Charity`, `KickDoor`, `DeathLooting`, `EscapeRoll`) erken pas **asla** yapılmamalı, önce Aşama 1 zorunlu puanlayıcılar koşmalı ve `GuaranteedLegalFallback` her zaman bulunmalıdır.
4. Sıcak yolda `List<T>`, `LINQ`, `new BotObservationView()` veya string biçimlendirme **asla** yapılmamalı; karede en fazla `1` `Idle` bot (`1.5 ms` yumuşak / `<= 2.0 ms` sert tavan) değerlendirilmelidir.
5. `ITimerDriver` süresi dolduğunda geri çağrı içinde **asla** özyinelemeli değerlendirme/komut yürütülmemeli; yalnızca bayrak işaretlenip `MatchServer.Tick()` içinde boşaltılmalıdır.
6. `PausedReconnectWait` tüm aktif bot sayaçlarını anında iptal etmeli; `TempBotControlled → ConnectedHuman` devrinde yalnızca `ActionCommitted` tek atomik hamle (`150 ms` FIFO beklemesi dahil) tamamlanıp `FullMatchResyncDto` gönderilmelidir.
7. `BotDiagnosticEntry` **asla** ağ üzerinden çoğaltılmamalı, gizli el puan görünümü yalnızca `#if UNITY_EDITOR || DEVELOPMENT_BUILD` içinde açık olmalıdır.

---

## Alternatives Considered

### Alternative 1: Sabit Kodlu `if/else` Kurallı Bot
- **Description:** Tüm tur, savaş, rüşvet ve kart seçimleri C# içi sabit `if/else` karar ağacıyla yazılır.
- **Pros:** Başlangıçta tek dosyada hızlı prototip.
- **Cons:** `ai-code.md` ("Utility veya Behavior Tree tercih et") kuralıyla çelişir; `276` kart ve çoklu pencere kombinasyonunda bakımı bozar.
- **Rejection Reason:** `ai-code.md` uyumu ve veri odaklı genişletilebilirlik için reddedildi.

### Alternative 2: Monte Carlo Tree Search (MCTS) / Çok Turlu İleriye Bakış
- **Description:** Gelecek `2–3` turu dallandırarak simülasyonla hamle seçer.
- **Pros:** Teoride derin stratejik planlama.
- **Cons:** Munchkin'deki kapalı deste, gizli el, rüşvet ve 4 rakibin `8.0` sn tepkisi yüzünden dal patlaması yaratır ve `<= 2 ms/frame` bütçesini kırar.
- **Rejection Reason:** `<= 2 ms/frame` CPU bütçesi ve gizli bilgi doğası nedeniyle reddedildi.

---

## Consequences

### Positive
- `Munchkin.Feature.AI` yalnızca `Contracts`'a bağımlı olduğu için hem sıfır gizli-kart sızıntısı derleme zamanında garanti edilir hem de `50` tohumlu tam-botlu EditMode soak testleri saniyeler içinde koşar.
- Zorunlu-öncelikli puanlama + salınım korumaları + `GuaranteedLegalFallback` sayesinde botlar `120` sn AFK kilidine düşmez.
- `1.5 ms` / `<= 2.0 ms` bütçesi ve `0 B` GC disiplini düşük/orta seviye bilgisayarlarda dahi sıfır kare takılması sağlar.

### Negative
- `PrivacyGate.PopulateBotObservation` içinde yeniden kullanılabilir karalama tamponunun bakımını gerektirir.
- Yeni bir kart özel işleyicisi eklendiğinde ilgili `IUtilityActionScorer` fayda ağırlığının `ai_bot_profiles.json`'a eklenmesi gerekir.

---

## Risks
1. **Tam-Botlu veya Karma Maçta Görünmeyen Kilitlenme / Salınım:** Yeni bir kart penceresi bot aksiyonunu tekrar tekrar reddettirtirse tur durabilir → **Azaltma:** `50` tohumlu `3–6` tam-botlu EditMode soak testi + `>= 3` rette güvenli pas/faz yedeği.
2. **Aşırı Hızlı Bot Tepkisinin İnsan Oyuncuyu Ezmesi:** Yanlış yapılandırılmış profil `post_combat_min_delay_sec <= 0.15` ile `8.0` sn kilidini insandan önce alabilir → **Azaltma:** Yüklemede sert `> 0.15` doğrulama kapısı.
3. **`Disable Domain Reload` Altında Sızan Timer Handle:** Eski maçtan kalan `ITimerDriver` tetiklenebilir → **Azaltma:** `Dispose()` içinde tüm tutamaç iptali ve EditMode Domain Reload testi.

---

## GDD Requirements Addressed

| GDD System | Requirement | How This ADR Addresses It |
| :--- | :--- | :--- |
| `#9 AI Bot Engine` (`[Provisional]`) | `TR-ai-001 (provisional)`: `<= 2 ms/frame` sezgisel AI bot motoru & AFK devralma | `Munchkin.Feature.AI`, `IUtilityActionScorer` (`1.5 ms` / `<= 2.0 ms`), `BotDiagnosticEntry[256]` |
| `multiplayer-lobby-sync.md` | `PermanentBot`, `TempBotControlled` (`vote_bot_takeover_passed`), `PausedReconnectWait` & atomik insan devri | `BotTurnCoordinator` FSM, `PausedReconnectWait` iptali ve `ActionCommitted` → `FullMatchResyncDto` |
| `combat-bribery.md` & `card-deck-engine.md` | Açık Pazarlık, `PostCombatWindow8s`, `EscapeRollWindow`, `mandatory_choice_afk_sec` | `> 0.15` sn tepki gecikmesi, reddedilen rüşvet belleği, zorunlu seçim `GuaranteedLegalFallback` |
| `ADR-0007` (`#6` & `#7`) | Pasif Gecikmeli Takas, borç teslimi, Altın satışı & Atomik `Charity` | `DebtDelivery`, `Charity` öncelikli Aşama 1 + Pasif Takas Değerlendirici + `IsCardSoftLocked` filtresi |

---

## Performance Implications
- **CPU:** Karede en fazla `1` bot, `1.5 ms` yumuşak kesme (yalnızca Aşama 2), sert **`<= 2.0 ms/frame`** tavanı; bekleyen botlar `last_evaluated_state_version` ile `O(1)` atlanır.
- **Memory:** `0 B/frame` GC tahsisi (`BotObservationView` yeniden kullanımı, `BotCandidateAction[64]`, `BotDiagnosticEntry[256]` struct tamponu, DTO yalnızca kazanan hamlede).
- **Load Time:** `ai_bot_profiles.json` açılışta bir kez yüklenir (`< 5 ms`).
- **Network:** Sıfır bot RPC'si; insan devrinde yalnızca `ADR-0002` `FullMatchResyncDto`.

---

## Migration Plan
Yeşil alan aşamasında `Munchkin.Feature.AI.asmdef`, `StreamingAssets/Data/AI/ai_bot_profiles.json` ve `Contracts` içindeki `IAiProfileFileProvider`/`IBotDecisionService` sözleşmeleri oluşturulacak; `#9 AI Bot Decision Engine` GDD'si yazıldığında tüm kişilik ağırlıkları doğrudan bu JSON şemasına bağlanacaktır.

---

## Validation Criteria
1. **Tam-Botlu Soak Testi (`FakeTimerDriver`):** `3–6` oyunculu `50` deterministik tohumlu tam-botlu maç deadlock, sonsuz faz döngüsü ve `<= 2.0 ms` bütçe aşımı olmadan Level `10` zaferine ulaşır.
2. **Gizlilik & Anti-Cheat Testi:** `BotObservationView` içinde sıfır `InDeck`, sıfır rakip `InHand` ve katılmayan koltuklar arası `InHand` takas kontratlarında `card_definition_id == null` doğrulanır.
3. **`0 B` GC & `Disable Domain Reload`:** `EvaluateBestAction` + `IBotDiagnosticsSink.Record` kararlı durumda `0 B` GC Alloc üretir ve `Dispose()` sonrası sızan timer/abonelik kalmaz.
4. **Atomik Devir & Duraklatma:** `Thinking` sırasında insan dönüşünde anlık iptal + `BotThinkingEndedEvent(YieldedToHuman)`, `150 ms` `ReactionFifoArbiter` içindeki `ActionCommitted` sırasında tek hamle tamamlama + `FullMatchResyncDto` ve `PausedReconnectWait` tüm bot sayaçlarının iptali doğrulanır.

---

## Related
- [Master Architecture v1](architecture.md) · [Architecture Stances Registry](../registry/architecture.yaml)
- [ADR-0001](adr-0001-pure-csharp-core-asmdef-event-bus.md) · [ADR-0002](adr-0002-ngo2-authority-privacy-relay-rtt-fifo.md) · [ADR-0003](adr-0003-card-catalog-json-newtonsoft-dto-loader.md) · [ADR-0004](adr-0004-encrypted-turn-end-autosave-recovery.md) · [ADR-0007](adr-0007-delayed-trade-gold-charity.md)
- [Unity 6000.6.11f1 Version Reference](../engine-reference/unity/VERSION.md) · [Current Best Practices](../engine-reference/unity/current-best-practices.md)
- [Multiplayer GDD](../../design/gdd/multiplayer-lobby-sync.md) · [Combat & Bribery GDD](../../design/gdd/combat-bribery.md)
