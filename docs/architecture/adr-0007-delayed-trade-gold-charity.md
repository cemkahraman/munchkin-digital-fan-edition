# ADR-0007: Gecikmeli Takas Kontratı Olay Ayrıştırması & Altın/Bağış Çözümleme Akışı

## Status
Accepted

## Date
2026-12-17

## Last Verified
2026-12-17

## Decision Makers
Kullanıcı + Antigravity (`unity-specialist` doğrulamalı — 4 bloklayıcı çözüldü; `TD-ADR skipped — Solo/Lean mode`)

## Summary
Munchkin PC'nin tur-sırası bağımlı gecikmeli takaslarını (`#6 Delayed Trade`) ve altın satışı / tur sonu hayırseverliğini (`#7 Gold Selling & Charity`) `Core` veya `Trade ↔ Economy` arasında döngüsel bağımlılık yaratmadan iki saf C# derlemesine (`Munchkin.Feature.Trade` ve `Munchkin.Feature.Economy`, `Contracts.ITradeObligationQuery` üzerinden bağlı) ayırır. Tüm kontrat düşürmeleri (`CardLoss`, `CreditorDeath`, `CurseLock`) ön-transfer `Active → Fulfilled` korumalı `IDomainEventBus` abonelikleriyle kilitlenmeden çözülür, gizli el önizlemesi/resync yalnızca `ADR-0002` `PrivacyGate` üzerinden hedefli/maskeli iletilir ve kullanıcı kararları (*Noel Dayı* takas/bağış serbest, mekanik `cleansed_from_owner_id` kilidi kaldırıldı) `ADR-0004` `MatchSnapshot` şemasıyla hizalanır.

---

## Engine Compatibility

| Field | Value |
| :--- | :--- |
| **Engine** | `Unity 6000.6.11f1` (`C#`, `.NET Standard 2.1` / `C# 9.0`, `PC`) |
| **Domain** | `Core / Networking` |
| **Layer** | `Feature` |
| **Knowledge Risk** | `HIGH` (`NGO 2.x` `SendTo.SpecifiedInParams` özel el önizleme gizlilik sınırı) / `LOW` (saf C# `Feature.Trade` & `Feature.Economy` çekirdeği) |
| **References Consulted** | `docs/engine-reference/unity/VERSION.md`, `docs/engine-reference/unity/breaking-changes.md`, `docs/engine-reference/unity/modules/networking.md`, `docs/registry/architecture.yaml`, `ADR-0001..0004`, `design/game-brief.md`, `design/gdd/turn-state-machine.md`, `design/gdd/character-equipment.md` |
| **Post-Cutoff APIs Used** | Saf C# `Munchkin.Feature.Trade` ve `Munchkin.Feature.Economy` içinde doğrudan motor API'si yok (`noEngineReferences: true`); `Munchkin.Infrastructure.Networking` adaptöründe `ADR-0002` `NGO 2.x` `[Rpc(SendTo.SpecifiedInParams, Delivery = RpcDelivery.Reliable)]` + her alıcı için taze `RpcTarget.Single(..., RpcTargetUse.Temp)` ve `CustomMessagingManager` (`ReliableFragmentedSequenced`, `<= 32768 B`) |
| **Verification Required** | Paket kurulumu sonrası `ADR-0002` `QQ-02` ile birlikte `NGO 2.x` `RpcTarget.Single(Temp)` ayrı alıcı hedefleri, bot koltuk atlama, `FastBufferReader.TryBeginRead` OOM koruması ve **Project Auditor** doğrulanması; EditMode'da `Active → Fulfilled` kendi-teslimatı re-entrancy testi, alacaklı ölümü (`VoidedByCreditorDeath`), ara-tur *Lanetli Zamazingo* (`VoidedByCurseLock`), `no_corpse_looting` ölümü, `MatchSnapshot` gidiş-dönüş testi (`next_trade_contract_id`, `pending_boomerang_returns`, `has_santa_treasure_block`), Seviye `8 + 2000g` reddi, *Buçukluk* 2x ve atomik `Charity` testleri; IL2CPP `Munchkin.Foundation.Data/link.xml` içinde `TradeContractSnapshotDto` koruması |

---

## ADR Dependencies

| Field | Value |
| :--- | :--- |
| **Depends On** | `ADR-0001`, `ADR-0002`, `ADR-0004` *(tümü `Accepted`)* |
| **Enables** | `ADR-0008` *(AI Bot'un takas, altın satışı ve bağış karar değerlendirmesi)* |
| **Blocks** | `#6 Delayed Trade & Contract Risk` ve `#7 Gold Selling & Charity` uygulama hikayeleri *(henüz epic/story oluşturulmadı)* |
| **Ordering Note** | `ADR-0001`, `ADR-0002` ve `ADR-0004` kabul edilmiştir. **Amendment Note (`2026-12-17`):** Kullanıcı kural netleştirmeleri doğrultusunda bu ADR, `ADR-0004` `MatchSnapshot` şemasından mekanik `cleansed_from_owner_id` alanını kaldırıp `next_trade_contract_id`, `pending_boomerang_returns[]` ve `has_santa_treasure_block` alanlarını kesinleştirir; *Noel Dayı* (`db_santa`) Kötü Şeyini yalnızca savaş/yardım Hazine ödülleri ve Hazine destesinden çekimle sınırlar (takas `#6` ve `Charity` `#7` serbesttir). |

---

## Context

### Problem Statement
Munchkin PC'nin iki ekonomi özelliği klasik masa kuralları gereği yüksek doğruluk ve gizlilik gerektirir:
1. **Sıra Bağımlı Gecikmeli Takas (`#6`):** Aktif oyuncu `A`, kendi turunda `C` ile anlaştığında kendi kartını hemen verir; `C` ise söz verdiği kartı kendi turunda `PostActionAndTradeGate` çıkışı öncesi teslim eder. Ara turlarda `C`'nin söz konusu kartı çalınır, lanetlenir, kutuya kaldırılır veya ölürse kontrat düşmelidir.
2. **Özel El Önizlemesi & Gizlilik (`#2` + `#6`):** Eldeki kapalı kartlar takas edilirken yalnızca `A` ve `C` o kartı görebilmeli; diğer oyuncular ve katılmayan Host yerel UI'ı asla görememelidir.
3. **Kilitlenme (Soft-Lock) Riskleri (`unity-specialist` Bulguları):**
   - Alacaklı `A`, borçlu `C`'nin teslim turundan önce ölürse (`is_dead_awaiting_respawn == true`) `C` ölü oyuncuya teslim yapamadığı için `PostActionAndTradeGate` kilitlenir.
   - Ara turda `C`'nin söz verdiği eşyaya *Lanetli Zamazingo* (`has_cursed_thingy = true`) bağlanırsa kart sahip/bölge değiştirmediği için mevcut olay tetiklenmez ama teslim yasaklanır → tur kilitlenir.
   - Teslimat anında `CardOwnershipOrZoneChangedEvent` senkron tetiklenirse kontrat kendini yanlışlıkla "kayıp nedeniyle iptal" sanabilir.
4. **Döngüsel Bağımlılık & Kalıcılık (`#1`, `#3`, `#4`, `#7`):** `Trade` ve `Economy` modülleri `Core` (`Turn`/`Character`) ile döngüye girmeden `Soft Obligation Lock` paylaşmalı, *Noel Dayı* ve `Lanetli Zamazingo` kullanıcı kararlarıyla tam hizalanmalı ve `ADR-0004` `TurnEndAutosave` içinde kayıpsız saklanmalıdır.

### Constraints
- **`ADR-0001` (`docs/registry/architecture.yaml`):** `Munchkin.Feature.Trade` ve `Munchkin.Feature.Economy` tamamen saf C# (`noEngineReferences: true`, `useGUIDs: false`, explicit `rootNamespace`) olmalıdır; statik sayaç/singleton/kutulanmış `IDisposable` abonelik listesi yasaktır; `Munchkin.Bootstrap` içinde döngüsel yapıcı (constructor) DI kurulamaz.
- **`ADR-0002`:** Gizli `InHand` kartları asla `NetworkVariable<T>` ile taşınmaz; hedefli `[Rpc(SendTo.SpecifiedInParams, Delivery = RpcDelivery.Reliable)]` (`<= 1024 B`) ve `FullMatchResyncDto` (`<= 32768 B`) `PrivacyGate` filtresinden geçer.
- **`ADR-0004`:** `ProjectSettings.asset:683` (`apiCompatibilityLevel: 6` = `.NET Standard 2.1` / `C# 9.0`) uyumlu olunmalıdır — `.NET 5+` (`IReadOnlySet<T>`, `PriorityQueue<T>`, `System.Text.Json`) ve C# 10+ (`required`, `file`) yasaktır; `MatchSnapshot` DTO'ları `Munchkin.Foundation.Data` içinde `Required.Always`/`AllowNull`, `MissingMemberHandling.Error` ve `link.xml` ile korunur.
- **`turn-state-machine.md` & `character-equipment.md`:** Takas teslim kilidi (`pending_trade_deliveries > 0`), `Charity` el limiti (`5` / Cüce `6`), altın satışı (`1000` GP, `9→10` hariç) ve `StartOfTurnPrep`/`PostActionAndTradeGate` faz kısıtları korunur.

### Requirements
- **`TR-trade-001 (provisional)`:** Tur sırası bağımlı gecikmeli takas kontratları, hedefli özel el önizleme, çalınma/lanet/ölümde otomatik iptal ve teslim kilidi.
- **`TR-econ-001 (provisional)`:** `1000` Altın = `1` Seviye (`9→10` engelli, tek seferde tam işlem), *Buçukluk* 2x kancası, `Charity` el sınırı ve paylaşılan en düşük seviyede aktif oyuncu takdiri.
- **`game-brief.md` §3 & §5:** Sıra bağımlı takas ve klasik Hayırseverlik kuralları.

---

## Decision

### 1. Döngüsüz Saf C# Derlemeleri & Constructor DI Döngü Önlemi (`ADR-0001`)
- İki bağımsız saf C# `.asmdef` oluşturulur (ikisinde de `"noEngineReferences": true`, `"useGUIDs": false`, açık `rootNamespace`, `[assembly: InternalsVisibleTo("Munchkin.Tests.EditMode")]`):
  - **`Munchkin.Feature.Trade.asmdef`** (refs: `Contracts`, `Cards`, `Turn`, `Character`) — `IDelayedTradeService`, `TradeProposalSession`, `TradeContract`, `Soft Obligation Lock` ve `ITradeObligationQuery` uygulamasının sahibidir.
  - **`Munchkin.Feature.Economy.asmdef`** (refs: `Contracts`, `Cards`, `Turn`, `Character` — **`Munchkin.Feature.Trade` referansı YOKTUR**) — `IGoldSellingService`, `ICharityResolver`, `IGoldValueModifier` (*Buçukluk* 2x ilk eşya satışı kancası) ve *Bumerançer* iade kuyruğunun sahibidir.
- **Constructor DI Döngü Koruması:** `Trade` zaten `Turn` ve `Character` tükettiğinden, `TurnStateMachine` veya `CharacterEquipmentService` yapıcılarına `ITradeObligationQuery` enjekte **edilmez**. Bunun yerine `ITradeObligationQuery` `Munchkin.Foundation.Contracts` içinde tanımlanır; **`MatchServer`** (`Munchkin.Application.Match`) komut girişinde `ITradeObligationQuery.IsCardSoftLocked(...)` ve `GetPendingDeliveryCount(...)` kontrollerini uygular (ve `Economy` yalnızca `Contracts.ITradeObligationQuery` üzerinden okur). Böylece `Munchkin.Bootstrap` tamamen döngüsüz kalır.

### 2. Gecikmeli Takas Yaşam Döngüsü, `Soft Obligation Lock` & 3 Kilitlenme-Önleyici Olay Kanalı
- **İzinli Fazlar:** Takas teklifi ve teslimi yalnızca **`StartOfTurnPrep`** ve **`PostActionAndTradeGate`** fazlarında yapılabilir (`KickOpenTheDoor`, `CombatSubflow`, `DeathLooting`, `Charity`, `TurnPaused` fazlarında reddedilir; ölü oyuncular `is_dead_awaiting_respawn == true` teklif veremez, kabul edemez veya kart alamaz).
- **`TradeProposalSession`:** Maçta aynı anda en fazla **`1`** açık teklif oturumu bulunur; **sabit yanıt zaman aşımı yoktur**. Oturum teklif sahibi `A`'nın iptaliyle, karşı taraf `C`'nin kabul/reddiyle, tur fazı çıkışıyla veya kopma/duraklatmayla kapanır (kapanışta `ClearPrivateTradePreview` gönderilir).
- **Anlık & Gecikmeli Bacak:** Kabul edildiğinde `A → C` bacağı hemen aktarılır; `C → A` bacağı `Active` **`TradeContract`** olur. `C` kendi turunda `PostActionAndTradeGate → Charity` geçişinden önce (`pending_trade_deliveries == 0`) teslim etmek zorundadır.
- **Gönüllü Çifte-Harcama Kilidi (`Soft Obligation Lock`):** `ITradeObligationQuery.IsCardSoftLocked(CardInstanceId)` söz verilen kartı `C` teslim edene kadar şu **tüm gönüllü çıkış yollarında** engeller: altın satışı, başka takasa teklif, `Charity` bağışı ve **tüm gönüllü ıskarta yolları** (*Büyücü* büyü atma, *Hırsız* sırtından bıçaklama/hırsızlık bedeli, *Keşiş* hortlatma bedeli, *Hamal* gönüllü bırakma/kurbanında eşya kaybı). `C` bu kartı masada kuşanıp/sırt çantasında kullanmaya devam edebilir.
- **3 Kilitlenme-Önleyici (`Deadlock-Free`) `IDomainEventBus` Aboneliği:**
  1. **`CardOwnershipOrZoneChangedEvent`** (`CardZoneChangeReason`: `TradeDelivery`, `Stolen`, `Curse`, `Exiled`, `DeathLooting`, `NoCorpseLootingDeath`, `Sold`, `Charity`, `BadStuff`, `VoluntaryDiscard`, `SelfZoneMove`): Sözleşmeli kart borçlu `C`'nin sahipliğinden çıktığında veya `InDiscard`/`ExiledFromMatch`'e gittiğinde (*Bekçi Murtaza* `no_corpse_looting = true` ölümü dahil!) kontrat **`VoidedByCardLoss`** olur.
  2. **`PlayerDiedEvent` (Alacaklı Ölümü):** Alacaklı `A` öldüğünde (`C` ölü `A`'ya teslim edemeyeceği için) ilgili kontrat otomatik **`VoidedByCreditorDeath`** olur; böylece `PostActionAndTradeGate` ve `Charity` asla kilitlenmez.
  3. **`CardCurseStateChangedEvent` (Ara-Tur *Lanetli Zamazingo*):** Sözleşmeli karta ara turda *Lanetli Zamazingo* (`has_cursed_thingy = true`) bağlanırsa kart yer değiştirmese bile teslimi imkânsızlaştığından kontrat otomatik **`VoidedByCurseLock`** olur.
- **Kendi-Teslimatı Re-Entrancy Koruması:** `DeliverTradeContract`, kart transferini (`Cards`/`Character`) çağırmadan **önce** kontrat durumunu `Active → Fulfilled` yapar (yalnızca transfer reddederse geri alır) VE dinleyicide `CardZoneChangeReason.TradeDelivery` ile aynı-sahip yasal hareketlerini (`SelfZoneMove`: `InHand`/`Equipped`/`InBackpack`/`CheatEquipped`/`CarriedByHireling`) yoksayar.
- **Sıfır Tahsis & `Disable Domain Reload` Güvenliği:** `EventSubscription` alanları somut `struct` olarak saklanır (asla `IDisposable` kutulama veya `List<IDisposable>` yok); `DomainEventBus` kanal başına `int _publishDepth` tutar (`0` olunca ertelenmiş listeyi işler); toplu iptallerde ön-tahsisli `readonly TradeContractId[] _voidScratch` kullanılır (koleksiyon döngü sırasında mutasyona uğramaz); `DelayedTradeService` idempotent `IDisposable` uygular; `_nextContractId` asla `static` değildir, örnek alanıdır ve `MatchSnapshot` içinde saklanır.

### 3. Özel El Önizlemesi & Yeniden Bağlanma Gizliliği (`ADR-0002` `NGO 2.x`)
- **Hedefli Önizleme (`<= 1024 B`):** Teklifte `InHand` kart varsa `MatchServer` `PrivacyGate` üzerinden `PrivateTradePreviewDto` (`max_cards_per_trade_side <= 16`, `FastBufferReader.TryBeginRead` sınır doğrulamalı) gönderilir. Adaptör `[Rpc(SendTo.SpecifiedInParams, Delivery = RpcDelivery.Reliable)]` kullanır; **`A` ve `C` için her seferinde ayrı taze `RpcTarget.Single(..., RpcTargetUse.Temp)`** üretilir ve **`PermanentBot`/`TempBotControlled` koltuklar atlanır**. Katılmayan oyuncular (ve katılmayan Host yerel UI'ı) kapalı el kart kimliklerini asla alamaz.
- **Kopma & `FullMatchResyncDto` (`<= 32768 B`):** Kopma/duraklatmada açık `TradeProposalSession` kapanır (`ClearPrivateTradePreview`). Hayatta kalan `Active` kontratlarda `InHand` kartı varsa, `FullMatchResyncDto` `PrivacyGate` tarafından hedef koltuğa göre filtrelenir: `CardDefinitionId` yalnızca `Creditor` ve `Debtor` koltuklarına gönderilir; diğer tüm koltuklara (katılmayan Host dahil) maskelenmiş özet (`card_definition_id = null, is_hidden_card = true`) gönderilir.

### 4. Altın Satışı (`IGoldSellingService`) & Atomik Hayırseverlik (`ICharityResolver`)
- **Altın Satışı:** Yalnızca `StartOfTurnPrep` ve `PostActionAndTradeGate` fazlarında çalışır (`Charity`'de kapalıdır). Tek işlemde toplam değer `>= 1000` Altın olmalıdır (`gold_per_level = 1000`; turlar arası birikmez, küsurat yanar). `gold_value == null` kartlar reddedilir (`0` *Değersiz* bir pakete dahil edilebilir, `0` katkı verir). **`level == 9` iken ve `level == 8` iken `2000+` Altın (`level + gained_levels >= 10`) satışları doğrudan reddedilir** (oyuncunun `1000` Altını yanlışlıkla yakmasını önler; `8 → 9` için `1000g` satılabilir).
- **`IGoldValueModifier` & Bağlı Kartlar:** *Buçukluk* (`Halfling`) ilk eşya satışı `2x` bonusu için oyuncu tarafından işaretlenen (veya çoklu pakette en yüksek `gold_value` değerine sahip) tek eşyaya `2x` uygulanır ve `halfling_double_sell_used_this_turn` yalnızca bonus gerçekten uygulandığında tüketilir. Satış işlemleri `ICharacterEquipmentService` üzerinden yürütülür (`item_enhancer` & `Cheat!` → `InDiscard`; taban `head`/`armor` satılınca bağlı `over_head`/`over_armor` da `InDiscard`; satılan *Bumerançer* `pending_boomerang_returns` ile sonraki `StartOfTurnPrep` başında sahibine döner).
- **Atomik Hayırseverlik (`SubmitCharityDistributionCommand`):** Yalnızca `Charity` fazında çalışır (bu fazda satış ve `InHand → InBackpack` indirme kapalıdır). El limiti `ICharacterEquipmentService.GetHandLimit(PlayerId)` üzerinden okunur (`5` / Cüce `6`; *Takma Sakal* ve `90° InBackpack` hariç). Dağıtım tek atomik `SubmitCharityDistributionCommand` komutuyla gönderilir ve `excess == handCount - handLimit` doğrulanır:
  - Yalnızca hayattaki oyuncular (`!is_dead_awaiting_respawn`) dikkate alınır.
  - Aktif oyuncu tek başına en düşük seviyedeyse (veya diğer herkes ölüyse) fazlalıklar `InDiscard`'a gider.
  - En düşük seviye paylaşılıyorsa (ör. `4, 4, 6, 4`) aktif oyuncu **her kart için tek tek ıskarta veya eşit en düşük seviyedeki hayattaki oyuncular arasında dağıtım** takdirine sahiptir.
  - Kendisinden kesin düşük hayattaki oyuncular varsa fazlalıklar o en düşük seviyedeki oyunculara verilir (tur dışı alıcının eli `5`/`6`'yı geçerse kendi turunun sonunda çözülür — zincirleme Charity tetiklenmez).

### 5. Kullanıcı Kural Netleştirmeleri (`2026-12-17` Amendment Note)
- ***Noel Dayı* (`db_santa`) Kötü Şeyi:** Oyuncu tek başına bir canavar öldürene kadar (`has_santa_treasure_block == true`) yalnızca **savaş/yardım Hazine ödüllerini ve Hazine destesinden çekimi** engeller; **hem Gecikmeli Takas (`#6`) hem `Charity` bağışı (`#7`) serbesttir**.
- **Mekanik `cleansed_from_owner_id` Kilidi Yoktur:** *Lanetli Zamazingo* bağlıyken eşyayı `0` bonusa ve çıkarma/takas/ıskarta yasağına kilitler ve çalınma/ölümde otomatik temizlenir; ancak çalındıktan sonra eski sahibine geri takası veya bağışı mekanik kodla engellenmez (arkadaş grubu masa etiği olarak bırakılmıştır). Bu sayede `Charity` fazında kart-bazlı alıcı kilidi deadlock'u doğmaz.

### 6. `ADR-0004` `MatchSnapshot` Kalıcılığı & `.NET Standard 2.1` DTO Sınırı
- `Munchkin.Foundation.Data` içindeki `MatchSnapshotDto` şemasında `cleansed_from_owner_id` kaldırılır ve şu alanlar kalıcı hâle getirilir: **`active_trade_contracts[]`**, **`next_trade_contract_id`**, **`pending_boomerang_returns[]`** ve koltuk bazlı **`has_santa_treasure_block`** (tümü `Required.Always`/`AllowNull`, `MissingMemberHandling.Error`, parametresiz yapıcı, somut `T[]` diziler ve `Munchkin.Foundation.Data/link.xml` korumalı; `Feature.*` içinde sıfır `Newtonsoft.Json`).
- Geri yüklemede (`ADR-0004` değişmezleri): Her aktif kontratın `promised_card_instance_ids` listesinin `debtor_seat_id` elinde/oyun bölgesinde olduğu, hiçbir kartın `2+` aktif kontratta yer almadığı, `creditor_seat_id != debtor_seat_id` ve `next_trade_contract_id > max(contract_id)` olduğu doğrulanır.

### Architecture Diagram

```text
                       [Munchkin.Bootstrap (Composition Root)]
                                         │
          ┌──────────────────────────────┼──────────────────────────────┐
          ▼                              ▼                              ▼
[Munchkin.Application.Match]   [Munchkin.Feature.Trade]      [Munchkin.Feature.Economy]
(MatchServer + PrivacyGate)    (Contracts, Cards, Turn,       (Contracts, Cards, Turn,
  │  SendTo.SpecifiedInParams    Character — Trade↔Economy ✗)   Character — reads
  │  & FullMatchResync Mask)             │                      ITradeObligationQuery)
  │                                      ▼                              │
  └──────────────────────► [Munchkin.Foundation.Contracts] ◄────────────┘
                           (ITradeObligationQuery, IDomainEventBus,
                            CardOwnershipOrZoneChangedEvent, PlayerDiedEvent,
                            CardCurseStateChangedEvent, TradeContractVoidedEvent)
```

### Key Interfaces

```csharp
namespace Munchkin.Foundation.Contracts
{
    public enum CardZoneChangeReason
    {
        TradeDelivery,
        Stolen,
        Curse,
        Exiled,
        DeathLooting,
        NoCorpseLootingDeath,
        Sold,
        Charity,
        BadStuff,
        VoluntaryDiscard,
        SelfZoneMove
    }

    public enum TradeVoidReason
    {
        CardLost,
        CreditorDied,
        CurseLocked
    }

    public readonly struct TradeContractId
    {
        public int Value { get; }
        public TradeContractId(int value) => Value = value;
    }

    public readonly struct CardOwnershipOrZoneChangedEvent
    {
        public CardInstanceId CardId { get; }
        public PlayerId? PreviousOwnerId { get; }
        public PlayerId? NewOwnerId { get; }
        public CardZone NewZone { get; }
        public CardZoneChangeReason Reason { get; }

        public CardOwnershipOrZoneChangedEvent(
            CardInstanceId cardId,
            PlayerId? previousOwnerId,
            PlayerId? newOwnerId,
            CardZone newZone,
            CardZoneChangeReason reason)
        {
            CardId = cardId;
            PreviousOwnerId = previousOwnerId;
            NewOwnerId = newOwnerId;
            NewZone = newZone;
            Reason = reason;
        }
    }

    public readonly struct PlayerDiedEvent
    {
        public PlayerId VictimId { get; }
        public bool NoCorpseLooting { get; }
        public PlayerDiedEvent(PlayerId victimId, bool noCorpseLooting)
        {
            VictimId = victimId;
            NoCorpseLooting = noCorpseLooting;
        }
    }

    public readonly struct CardCurseStateChangedEvent
    {
        public CardInstanceId CardId { get; }
        public bool HasCursedThingy { get; }
        public CardCurseStateChangedEvent(CardInstanceId cardId, bool hasCursedThingy)
        {
            CardId = cardId;
            HasCursedThingy = hasCursedThingy;
        }
    }

    public readonly struct TradeContractVoidedEvent
    {
        public TradeContractId ContractId { get; }
        public PlayerId DebtorId { get; }
        public TradeVoidReason Reason { get; }
        public TradeContractVoidedEvent(TradeContractId contractId, PlayerId debtorId, TradeVoidReason reason)
        {
            ContractId = contractId;
            DebtorId = debtorId;
            Reason = reason;
        }
    }

    public interface ITradeObligationQuery
    {
        bool IsCardSoftLocked(CardInstanceId cardId);
        int GetPendingDeliveryCount(PlayerId debtorId);
    }

    public interface IDelayedTradeService : System.IDisposable
    {
        bool TryOpenProposal(PlayerId proposerId, PlayerId counterpartyId, System.Collections.Generic.IReadOnlyList<CardInstanceId> offeredIds, System.Collections.Generic.IReadOnlyList<CardInstanceId> requestedIds);
        bool TryRespondProposal(PlayerId responderId, bool accept);
        void CancelOpenProposal(PlayerId requesterId);
        bool TryDeliverContract(PlayerId debtorId, TradeContractId contractId);
    }

    public interface IGoldValueModifier
    {
        int EvaluateEffectiveGoldValue(PlayerId sellerId, CardInstanceId cardId, int baseGoldValue, bool isDesignatedDoubleTarget);
    }

    public sealed class SubmitCharityDistributionCommand
    {
        public PlayerId ActivePlayerId { get; }
        public System.Collections.Generic.IReadOnlyList<CardInstanceId> DiscardCardIds { get; }
        public System.Collections.Generic.IReadOnlyList<System.Collections.Generic.KeyValuePair<CardInstanceId, PlayerId>> GiveAssignments { get; }

        public SubmitCharityDistributionCommand(
            PlayerId activePlayerId,
            System.Collections.Generic.IReadOnlyList<CardInstanceId> discardCardIds,
            System.Collections.Generic.IReadOnlyList<System.Collections.Generic.KeyValuePair<CardInstanceId, PlayerId>> giveAssignments)
        {
            ActivePlayerId = activePlayerId;
            DiscardCardIds = discardCardIds;
            GiveAssignments = giveAssignments;
        }
    }

    public interface IGoldSellingService
    {
        bool TrySellItemsForLevels(PlayerId sellerId, System.Collections.Generic.IReadOnlyList<CardInstanceId> cardIds, CardInstanceId? designatedDoubleCardId, out int gainedLevels);
    }

    public interface ICharityResolver
    {
        bool TryResolveCharity(SubmitCharityDistributionCommand command);
    }
}
```

### Implementation Guidelines
1. `Munchkin.Feature.Trade` ve `Munchkin.Feature.Economy` **kesinlikle** `"noEngineReferences": true` olmalı ve birbirine veya `Core`/`Turn`/`Character` yapıcılarına döngüsel bağımlılık oluşturmamalıdır.
2. `DelayedTradeService` içinde abonelikler somut `EventSubscription` struct alanlarında tutulmalı, `DomainEventBus` kanal başına `int _publishDepth` saymalı, `_nextContractId` asla `static` olmamalı ve toplu iptallerde ön-tahsisli `_voidScratch` dizisi kullanılmalıdır.
3. `DeliverTradeContract` kartı aktarmadan **önce** kontratı `Active → Fulfilled` yapmalı (yalnızca transfer reddederse geri almalı) ve `TradeDelivery` ile aynı-sahip `SelfZoneMove` hareketlerini yoksaymalıdır; `PlayerDiedEvent` (alacaklı ölümü), `CardCurseStateChangedEvent` (*Lanetli Zamazingo*) ve `no_corpse_looting` ölümleri mutlaka kontratı düşürmelidir.
4. `ITradeObligationQuery.IsCardSoftLocked`, yalnızca `Economy` ve `Trade`'de değil, tüm gönüllü ıskarta yollarında (*Büyücü*, *Hırsız*, *Keşiş*, *Hamal* bırakma) zorunlu kontrol edilmelidir.
5. `PrivacyGate`, özel el önizlemesinde `SendTo.SpecifiedInParams` için alıcı başına taze `RpcTarget.Single(..., RpcTargetUse.Temp)` üretmeli, bot koltuklarını atlamalı, `<= 1024 B` (`max_cards_per_trade_side <= 16`) sınırını ve `FullMatchResyncDto` içinde katılmayan koltuklar için `card_definition_id = null` maskesini korumalıdır.
6. `IGoldSellingService` Seviye `8`'de `2000+` Altın satışını ve Seviye `9` satışlarını reddetmeli; `ICharityResolver` tek atomik `SubmitCharityDistributionCommand` ile çalışmalı; *Noel Dayı* takas ve bağışı engellememelidir.

---

## Alternatives Considered

### Alternative 1: Tek Birleşik `Munchkin.Feature.Economy` + `Core` İçinden Doğrudan `Trade` Çağrısı
- **Description:** Takas ve Ekonomi tek derlemede birleşir; `Character`/`Turn` doğrudan `Trade` servisini çağırır.
- **Pros:** Bir `.asmdef` dosyası eksilir.
- **Cons:** `Core ↔ Feature` döngüsel bağımlılığı yaratır (`ADR-0001` ihlali) ve ekonomi testlerini takas durumundan ayırmayı zorlaştırır.
- **Rejection Reason:** `ADR-0001` tek yönlü bağımlılık sınırını bozduğu için reddedildi.

### Alternative 2: `NetworkVariable<T>` Paylaşımlı Takas Masası veya Sabit `30` sn Teklif Zaman Aşımı
- **Description:** Takas teklifi ağ değişkeniyle senkronize edilir ve 30 sn içinde otomatik düşer.
- **Pros:** Kolay görünür durum senkronizasyonu.
- **Cons:** `ADR-0002` `no_network_variable_for_hidden_cards` yasağını doğrudan ihlal eder; arkadaş grubu sohbetli takas pazarlığında 30 sn yapay kesinti yaratır.
- **Rejection Reason:** Gizli el mahremiyeti ve kullanıcı onayı (`zaman aşımı yok`) nedeniyle reddedildi.

---

## Consequences

### Positive
- Sıfır döngüsel bağımlılıkla `Trade` ve `Economy` tamamen PlayMode açılmadan EditMode'da deterministik test edilir.
- Alacaklı ölümü (`VoidedByCreditorDeath`), ara-tur *Lanetli Zamazingo* (`VoidedByCurseLock`), `no_corpse_looting` ve self-delivery re-entrancy korumalarıyla hiçbir tur kilitlenmesi (`soft-lock`) yaşanmaz.
- *Noel Dayı* ve *Lanetli Zamazingo* kullanıcı kararları GDD ve `ADR-0004` ile birebir hizalanır.

### Negative
- `MatchServer` (`Munchkin.Application.Match`) komut girişinde `ITradeObligationQuery` kontrolünü yönlendirmekle sorumludur.
- `TurnEndAutosave` `MatchSnapshotDto` şeması `next_trade_contract_id`, `pending_boomerang_returns[]` ve `has_santa_treasure_block` alanlarını içerir (`cleansed_from_owner_id` kaldırılır).

---

## Risks
1. **Gönüllü Iskarta Yollarında `IsCardSoftLocked` Unutulması:** Yeni sınıf yeteneği veya *Hamal* bırakma komutunda soft-lock atlanabilir → **Azaltma:** `MatchServer` merkezi komut kapısı + sınıf/Hamal EditMode regresyon testleri.
2. **`Disable Domain Reload` Altında `EventSubscription` Sızıntısı:** Tekrarlı Play Mode açılışlarında eski kontrat dinleyicileri kalabilir → **Azaltma:** `DelayedTradeService.Dispose()` + `struct EventSubscription` alanları.
3. **Resync'te `InHand` Kontrat Sızıntısı:** Kopma sonrası yeniden bağlanan 3. oyuncuya `FullMatchResyncDto` içinde kapalı kart ID'si gidebilir → **Azaltma:** Koltuk bazlı `PrivacyGate` maskeleme testi.

---

## GDD Requirements Addressed

| GDD System | Requirement | How This ADR Addresses It |
| :--- | :--- | :--- |
| `#6 Delayed Trade` (`[Provisional]`) | `TR-trade-001 (provisional)`: Sıra bağımlı kontrat, özel el önizleme, çalınma/lanet/ölüm iptali | `Munchkin.Feature.Trade`, `PrivacyGate` `SendTo.SpecifiedInParams` ve `3` kilitlenme-önleyici olay kanalı |
| `#7 Gold & Charity` (`[Provisional]`) | `TR-econ-001 (provisional)`: `1000` Altın = `1` Seviye (`9→10` & `8+2000g` engelli), atomik `Charity` | `Munchkin.Feature.Economy`, `IGoldValueModifier` ve `SubmitCharityDistributionCommand` |
| `turn-state-machine.md` | `pending_trade_deliveries` kilidi, `StartOfTurnPrep`/`PostActionAndTradeGate`, *Bumerançer*, *Noel Dayı* | `ITradeObligationQuery`, `pending_boomerang_returns[]` ve *Noel Dayı* takas/bağış serbestliği |
| `character-equipment.md` | `item_enhancer` transferi, *Hile* ıskartası, `GetHandLimit`, *Lanetli Zamazingo* | `ICharacterEquipmentService` üzerinden teslim/satış yönlendirmesi ve `VoidedByCurseLock` |
| `ADR-0004` (`multiplayer-lobby-sync.md`) | `TurnEndAutosave` kalıcılığı ve yeniden bağlanma gizliliği | `active_trade_contracts[]`, `next_trade_contract_id`, `pending_boomerang_returns[]`, `has_santa_treasure_block` |

---

## Performance Implications
- **CPU:** Sıcak yolda `0 B` tahsis (`_voidScratch`, `struct EventSubscription`), olay başına `< 0.02 ms`.
- **Memory:** Maç başına yalnızca birkaç aktif `TradeContract` ve `1` `TradeProposalSession` (`< 2 KB`).
- **Network:** Özel el önizlemesi `<= 1024 B` (en fazla `16` kart/taraf), yalnızca iki hedef eşe gönderilir; bot koltuklara RPC gitmez.

---

## Migration Plan
Yeşil alan aşamasında `Munchkin.Feature.Trade.asmdef` ve `Munchkin.Feature.Economy.asmdef` oluşturulacak; aynı geçişte `turn-state-machine.md`, `character-equipment.md`, `game-pillars.md` ve `ADR-0004` yeni kullanıcı kurallarına senkronize edilecektir (`#6` ve `#7` GDD'leri yazıldığında bu ADR sözleşmeleri doğrudan referans alınacaktır).

---

## Validation Criteria
1. **EditMode Testleri:** `Active → Fulfilled` self-delivery re-entrancy, alacaklı ölümü (`VoidedByCreditorDeath`), ara-tur *Lanetli Zamazingo* (`VoidedByCurseLock`), `no_corpse_looting` ölümü, tüm gönüllü ıskarta yollarında `IsCardSoftLocked`, Seviye `8 + 2000g` reddi, *Buçukluk* 2x, atomik `Charity`, *Noel Dayı* takas/bağış serbestliği ve `MatchSnapshot` gidiş-dönüş testleri geçer.
2. **Gizlilik Testi:** `PrivateTradePreviewDto` ve `FullMatchResyncDto` içinde katılmayan koltukların (katılmayan Host UI dahil) `InHand` kart kimliklerini almadığı doğrulanır.
3. **Derleme & IL2CPP:** `Trade ↔ Economy` ve `Core ↔ Feature` arasında sıfır döngü, `.NET Standard 2.1` temiz derleme, `link.xml` ve Unity **Project Auditor** hatasız geçer.

---

## Related
- [Master Architecture v1](architecture.md) · [Architecture Stances Registry](../registry/architecture.yaml)
- [ADR-0001](adr-0001-pure-csharp-core-asmdef-event-bus.md) · [ADR-0002](adr-0002-ngo2-authority-privacy-relay-rtt-fifo.md) · [ADR-0004](adr-0004-encrypted-turn-end-autosave-recovery.md)
- [Game Brief](../../design/game-brief.md) · [Game Pillars](../../design/gdd/game-pillars.md) · [Turn State Machine GDD](../../design/gdd/turn-state-machine.md) · [Character & Equipment GDD](../../design/gdd/character-equipment.md)
