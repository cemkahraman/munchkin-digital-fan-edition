# Munchkin PC — Master Architecture (Ana Mimari Belgesi)

## Document Status
- **Version:** `2.1`
- **Last Updated:** `2026-12-17`
- **Engine:** `Unity 6000.6.11f1` (`6000.6.11f1 (34837772f4f8)`, `C#`, `URP`, Min GPU: `GTX 1650 / GTX 1660 / RTX 2060`)
- **Workflow & Depth:** `Full Architecture` *(kullanıcı tercihi; `project.yaml` `workflow: standard` yerine tam kapsamlı mimari derinlik seçildi)*
- **GDDs Covered:** `card-deck-engine.md`, `multiplayer-lobby-sync.md`, `turn-state-machine.md`, `character-equipment.md`, `combat-bribery.md` (`5` onaylı MVP GDD'si) + `systems-index.md` içindeki `#6–#10` `[Provisional]` sistemler (`game-brief.md` & `game-pillars.md` pusulasıyla; *Noel Dayı* & *Lanetli Zamazingo* `2026-12-17` kural hizalaması dahil)
- **ADRs Referenced:** **`8` Accepted ADR** ([ADR-0001](adr-0001-pure-csharp-core-asmdef-event-bus.md)..[ADR-0008](adr-0008-ai-bot-utility-2ms-budget.md) — `54` `active` mimari duruş [architecture.yaml](../registry/architecture.yaml) içinde); `ADR-0009` (Ses/SFX) uygulamaya ertelenebilir
- **TD-ARCHITECTURE:** `2026-12-16 — skipped — Solo/Lean mode`
- **LP-FEASIBILITY:** `2026-12-16 — skipped — Solo/Lean mode`

---

## Engine Knowledge Gap Summary

Doğrulama kaynağı: [VERSION.md](../engine-reference/unity/VERSION.md), [breaking-changes.md](../engine-reference/unity/breaking-changes.md), [deprecated-apis.md](../engine-reference/unity/deprecated-apis.md), [current-best-practices.md](../engine-reference/unity/current-best-practices.md), [modules/networking.md](../engine-reference/unity/modules/networking.md) ve [modules/rendering-ui-input.md](../engine-reference/unity/modules/rendering-ui-input.md).
- **Motor & Kesim Noktası:** Unity **`6000.6.11f1`** (`LLM` eğitim kesimi: Unity 6.0 / erken 6.x; `.11f1` tekil yama fark notları `NOT SOURCEABLE` olarak işaretlendi ve paket kurulumundan sonra Unity **Project Auditor** ile doğrulanacaktır).
- **HIGH RISK Alanları:**
  - **Networking (`NGO 2.x` + Birleşik `com.unity.services.multiplayer`):** Eski `[ServerRpc]`/`[ClientRpc]` yerine **`[Rpc(SendTo.*)]`** + `RpcInvokePermission`; standalone Relay yerine birleşik `RelayService` + `RelayServerData(allocation, "dtls")` + `UnityTransport` (artı Direct IP yedeği). Etkilenenler: `#2`, `#3`, `#5`, `#6`.
  - **Rendering (`URP RenderGraph` + `Effekseer` + Sculta Zar — `ADR-0006` Accepted):** Varsayılan RenderGraph (`RecordRenderGraph`, Compatibility Mode kapalı); `EffekseerSettings` üzerinde `RendererType = Unity`, `enableURPRasterPass = true`, `enableDistortion = false`, `enableDepth = false`, `DoStartNetworkAutomatically = false` ve `Preloaded Assets` kilitli; `Linear` Renk Uzayı, HDR kapalı, MSAA `2x`, `GTX 1650/1660/RTX 2060` (`1080p 60+ FPS`) bütçesi; Sculta 3D zar `.obj`/`.fbx` `60 Hz` pre-baked (`serverResultFace -> naturalTopFace`) ve masa kartları `SH_Tabletop_Card.shader` GPU Instancing ile çizilir. Etkilenenler: `#8`, `#5`.
  - **UI & Input (`UI Toolkit` + `InputSystemUIInputModule` — `ADR-0005` Accepted):** Tüm 2B ekranlar ve yerel `InHand` alt paneli **yalnızca UI Toolkit** (`[UxmlElement]` `partial`, `[GeneratePropertyBag]`, `link.xml`, TextCore SDF) kullanır; çalışma zamanı uGUI bileşenleri yasaktır (`com.unity.ugui` yalnızca `EventSystem`/`InputSystemUIInputModule` için); `activeInputHandler: 1`, `IPanel.Pick` + Y-çevrimi (`IPointerUiGate`), `TextField` odak koruması, hafif `ILocalizationService` (`ui_tr.json`) ve kullanıcı onaylı **v1 PC Klavye/Fare muafiyeti** kilitlendi. Etkilenenler: `#8`, `#1–#5` HUD/Menüler.
- **MEDIUM RISK Alanları:** `Rigidbody.linearVelocity` (`velocity` kaldırıldı), havuzlanmış `Awaitable` (aynı örnek iki kez `await` edilemez), `Unity.Hierarchy` derleme hataları, döngüsel değer serileştirme (`[SerializeReference]`), `#pragma enable_debug_symbols`. Etkilenenler: `#8` 3D Zar Fiziği, `#1–#5` Zamanlayıcılar.
- **LOW RISK Alanları:** Saf C# simülasyon motoru (`.asmdef` + NUnit), `snake_case` JSON (`Newtonsoft.Json` DTO sınırı), `#10` Audio. Etkilenenler: `#1`, `#3`, `#4`, `#5`, `#9`, `#10`.

---

## Technical Requirements Baseline

> `5 onaylı MVP GDD (#1–#5) + 5 [Provisional] sistem (#6–#10) | Kalıcı TR Kayıt Defteri: docs/architecture/tr-registry.yaml (30 kalıcı TR kimliği; 29/30 kapsandı, 1 ertelenebilir TR-audio-001 -> ADR-0009)`

| Req ID | GDD | Sistem | Gereksinim | Motor Alanı |
| :--- | :--- | :--- | :--- | :--- |
| `TR-card-001` | `card-deck-engine.md` | `#1 Card & Deck` | `276` kartlık (`168` Base + `108` Deli Balta, modüler ek paket) `snake_case` JSON şema & DTO yükleyicisi | Core / Data |
| `TR-card-002` | `card-deck-engine.md` | `#1 Card & Deck` | Deterministik tohumlu RNG (`match_seed`) & deste/ıskarta/`ExiledFromMatch` bölge makinesi | Core |
| `TR-card-003` | `card-deck-engine.md` | `#1 Card & Deck` | `9` `timing_window` değeri (`anytime_exile_cancel` dahil), `5` `ResolutionWindow` & ölü oyuncu tüm pencere engeli | Core |
| `TR-card-004` | `card-deck-engine.md` | `#1 Card & Deck` | `effective_card_bonus` (`-10..+26`, `attached_enhancer_bonus`, `has_cursed_thingy` sıfırlaması, `ignore_restrictions`) | Core |
| `TR-card-005` | `card-deck-engine.md` | `#1 Card & Deck` | `Munchkin_AllAssets` görsel anahtar eşleme sözleşmesi | Presentation / Data |
| `TR-net-001` | `multiplayer-lobby-sync.md` | `#2 Multiplayer` | Tarafsız `MatchServer` (Host-Client) yetkisi & istemci başına gizli el filtresi (`InDeck` / rakip `InHand` sıfır sızıntı) | Networking |
| `TR-net-002` | `multiplayer-lobby-sync.md` | `#2 Multiplayer` | `NGO 2.x` + `com.unity.services.multiplayer` Relay Join Code (`dtls`) + LAN/Direct IP yedek bağlantısı | Networking |
| `TR-net-003` | `multiplayer-lobby-sync.md` | `#2 Multiplayer` | `150 ms` RTT telafili (`compensated_reaction_ms`) eşzamanlı reaksiyon FIFO hakemliği | Networking |
| `TR-net-004` | `multiplayer-lobby-sync.md` | `#2 Multiplayer` | Sunucu saatiyle tarih/takvim bazlı kart kuralı doğrulaması | Networking / Core |
| `TR-net-005` | `multiplayer-lobby-sync.md` | `#2 Multiplayer` | Bağlantı kopması + `mandatory_choice_afk_sec = 120` sn salt çoğunluk oylaması (`vote_bot_takeover_passed`) | Networking / Core |
| `TR-net-006` | `multiplayer-lobby-sync.md` | `#2 Multiplayer` | Şifreli tur-sonu otomatik kayıt (`Encrypted Autosave`) & Host düşmesinde toparlanma | Save/Load / Networking |
| `TR-turn-001` | `turn-state-machine.md` | `#3 Turn State` | Klasik `5` fazlı tur durum makinesi (*Quick Game* kapalı) | Core |
| `TR-turn-002` | `turn-state-machine.md` | `#3 Turn State` | Seviye `1–10` yalnızca canavar keserek zafer kapısı (`level_delta = -9..12`, *Jabberwock* `-8`) | Core |
| `TR-turn-003` | `turn-state-machine.md` | `#3 Turn State` | Paylaşımlı Zafer (çoklu Keşiş *İlahi Müdahale*, yasal Lv-8 Elf + sonradan canavar) & zorla Lv-9 Elf `SoloVictory` | Core |
| `TR-turn-004` | `turn-state-machine.md` | `#3 Turn State` | Ölüm yağması (`DeathLooting`, `Seviye/Irk/Sınıf` korunumu, `no_corpse_looting`) & kapıdan *İlahi Müdahale* / *YOK OL!* akışı | Core |
| `TR-char-001` | `character-equipment.md` | `#4 Character` | Lobi başlangıç cinsiyeti (`MatchInit`) + `gender_curse_combat_penalty = -5` (`pending_next_combat_penalty`) | Core |
| `TR-char-002` | `character-equipment.md` | `#4 Character` | Irk/Sınıf doğrudan `InDiscard` değişimi/terk etmesi & *Yarım Kan*/*Süper Munchkin* ön-koşulları | Core |
| `TR-char-003` | `character-equipment.md` | `#4 Character` | Yuva + `extra_hand_slots_bonus` doğrulaması, atomik `SwapEquippedItem`, aktif `base_big_item_limit = 1` vs sınırsız pasif `90° InBackpack` | Core |
| `TR-char-004` | `character-equipment.md` | `#4 Character` | *Hamal* (`ActiveEmpty`/`ActiveCarryingLocked`) & *Hile* (`CheatEquipped`) kural ve kayıp akışları | Core |
| `TR-char-005` | `character-equipment.md` | `#4 Character` | `item_enhancer` transferi, *Lanetli Zamazingo* kilit/çalınma-ölüm arındırması (mekanik geri-takas engeli yok — `ADR-0007`) & `120` sn savaş içi zorunlu seçim duraklatması | Core |
| `TR-combat-001` | `combat-bribery.md` | `#5 Combat` | Oyuncu/canavar güç formülleri, Savaşçı beraberlik kırıcı & *Ork* `+1` aşırı öldürme | Core |
| `TR-combat-002` | `combat-bribery.md` | `#5 Combat` | Açık rüşvet teklifleri (`BriberyOfferState`), *Cezbedici Dizlikler* `0`-hazine kilidi & `allow_helper_bailout_escape == true` ikame yardımcısı yeniden açılımı | Core / Networking |
| `TR-combat-003` | `combat-bribery.md` | `#5 Combat` | `PostCombatWindow8s` (`8.0` sn, bağlantı kopmasında sıfırlanır) & `PostCombatLockedSingle` (sadece `anytime_curse_cancel` / `anytime_exile_cancel`) | Core / Networking |
| `TR-combat-004` | `combat-bribery.md` | `#5 Combat` | *Truva Atı* `2` modu (elden canavarla 2. savaş vs canavarsız `0` hazine seviye ödülü) | Core |
| `TR-combat-005` | `combat-bribery.md` | `#5 Combat` | `EscapeRollWindow` (`10.0` sn FIFO), yalnızca kaybederken gönüllü kaçış (`not is_player_side_winning`), sunucu yetkili zar & *Bad Stuff* çözümlemesi | Core / Networking |
| `TR-trade-001` | `[Provisional]` | `#6 Delayed Trade` | Tur sırası bağımlı gecikmeli takas (`Munchkin.Feature.Trade`), özel el önizleme (`PrivacyGate`), çalınma/lanet/alacaklı-ölümünde otomatik iptal & *Noel Dayı* takas serbestliği (`ADR-0007`) | Core / Networking |
| `TR-econ-001` | `[Provisional]` | `#7 Gold & Charity` | `1000` Altın = `1` Seviye (`9 → 10` ve `8 + 2000g` engelli), *Buçukluk* 2x kancası & atomik `Charity` + paylaşılan en düşük seviye takdiri (`Munchkin.Feature.Economy`, `ADR-0007`) | Core |
| `TR-ui-001` | `[Provisional]` | `#8 2.5D Tabletop` | Yalnızca UI Toolkit (`QQ-01` çözüldü) + 2B `InHand`, v1 Klavye/Fare (`activeInputHandler: 1`), `IPanel.Pick` kapısı, `ILocalizationFileProvider`, `GTX 1650` native URP RenderGraph + `Effekseer` (`Munchkin.Presentation.Vfx`), GPU-instanced kartlar ve `Pre-Baked` Sculta 3D zar (`ADR-0005`, `ADR-0006`) | Rendering / UI / Physics |
| `TR-ai-001` | `[Provisional]` | `#9 AI Bot Engine` | Yalnızca `Contracts` referanslı (`BotObservationView`) utility AI bot motoru (`1.5 ms` yumuşak / `<= 2.0 ms/frame` sert tavan, durumsuz `SplitMix64`, `GuaranteedLegalFallback`, atomik `TempBotControlled` devri — `ADR-0008`) | Feature / AI |
| `TR-audio-001` | `[Provisional]` | `#10 Tabletop Audio` | Kart, zar, savaş, lanet ve arayüz olaylarını salt okur dinleyen ses/SFX katmanı | Audio |

---

## System Layer Map

```text
┌──────────────────────────────────────────────────────────────────────┐
│  PRESENTATION LAYER  ← UI, HUD, 2.5D kartlar, Sculta 3D zar, VFX/SFX │
├──────────────────────────────────────────────────────────────────────┤
│  FEATURE LAYER       ← Savaş/Rüşvet, Gecikmeli Takas, Altın/Bağış, AI│
├──────────────────────────────────────────────────────────────────────┤
│  CORE LAYER          ← Tur Durum Makinesi, Karakter/Ekipman Kısıtları │
├──────────────────────────────────────────────────────────────────────┤
│  FOUNDATION LAYER    ← Kart/Deste Veri Motoru, Çok Oyunculu & Ağ Sync│
├──────────────────────────────────────────────────────────────────────┤
│  PLATFORM LAYER      ← Unity 6000.6.11f1, OS, URP, NGO 2.x, InputSys │
└──────────────────────────────────────────────────────────────────────┘
*(Platform katmanına hiçbir GDD sistemi atanmaz; motor/ağ sarmalayıcıları Foundation'da yaşar.)*
```

| **Foundation** | `1` | Card & Deck Data Engine | `Approved` | Kart kataloğu (`276` kart), bölge geçişleri, karıştırma, `effective_card_bonus`, zamanlama penceresi yasallığı | `Munchkin.Foundation.Cards` + `Data` (`Newtonsoft.Json`) | `MEDIUM RISK` (Saf C# + `link.xml`; `ADR-0001`, `ADR-0003`) |
| **Foundation** | `2` | Multiplayer & Lobby Sync | `Approved` | Lobi ayarları, `MatchServer` tek yetkililiği (`Application.Match`), `PrivacyGate`, RTT FIFO hakemi, sunucu saati, AFK/kopma oylaması, şifreli autosave (`Data`) | `Munchkin.Application.Match` (saf C#) + `Infrastructure.Networking` (`NGO 2.x`) | `HIGH RISK` (`NGO 2.x [Rpc(SendTo.*)]` + `Multiplayer Services`; `ADR-0002`, `ADR-0004`) |
| **Core** | `3` | Turn State Machine & Win Rules | `Approved` | `5` fazlı tur durumu, aktif oyuncu sırası, Lv `10` zafer kapısı, Paylaşımlı Zafer, ölüm durumu | `Munchkin.Core.Turn` (`noEngineReferences: true`) | `LOW RISK` (`ADR-0001`) |
| **Core** | `4` | Character, Equipment & Restrictions | `Approved` | Cinsiyet, Irk/Sınıf, ekipman yuvaları, `90° InBackpack`, Hamal, Hile, `item_enhancer`, *Lanetli Zamazingo* (çalınma/ölüm temizliği — `ADR-0007`) | `Munchkin.Core.Character` (`noEngineReferences: true`) | `LOW RISK` (`ADR-0001`, `ADR-0007`) |
| **Feature** | `5` | Combat, Open Bribery & Reaction | `Approved` | Savaş tarafları, güç/beraberlik/Ork hesabı, açık rüşvet, `PostCombatWindow8s` (`8.0` sn), *Truva Atı*, `EscapeRollWindow` (`10.0` sn) | `Munchkin.Feature.Combat` + `Application.Match` / `ITimerDriver` | `HIGH RISK` (Ağ) / `MEDIUM RISK` (`Awaitable` havuz; `ADR-0001`, `ADR-0002`) |
| **Feature** | `6` | Delayed Trade & Contract Risk | `[Provisional]` | Tur-sıralı takas kontratları, `Soft Obligation Lock`, hedefli özel önizleme, `CardLoss`/`CreditorDeath`/`CurseLock` otomatik iptali | `Munchkin.Feature.Trade` + `#2` `PrivacyGate` hedefli RPC | `HIGH RISK` (Gizli el önizleme/resync; `ADR-0007`) |
| **Feature** | `7` | Gold Selling & Charity | `[Provisional]` | Altın satış kuru (`1000` GP, `8+2000g`/`9→10` engelli), *Buçukluk* 2x, atomik `Charity` & eşit en düşük seviye takdiri | `Munchkin.Feature.Economy` (`noEngineReferences: true`) | `LOW RISK` (`ADR-0007`) |
| **Feature** | `9` | AI Bot Decision Engine | `[Provisional]` | `ai_bot_profiles.json`, zorunlu-öncelikli utility puanlama, `GuaranteedLegalFallback`, `TempBotControlled` atomik devri (`<= 2 ms/frame`) | `Munchkin.Feature.AI` (yalnızca `Contracts`!) | `LOW RISK` (`ai-code.md` `2 ms` bütçe; `ADR-0008`) |
| **Presentation** | `8` | 2.5D Tabletop, 3D Dice & VFX | `[Provisional]` | Yalnızca UI Toolkit (`QQ-01`), 2B `InHand`, `IPanel.Pick`, Klavye/Fare, 2.5D kamera, instanced `SH_Tabletop_Card`, `Pre-Baked` Sculta zar, `Effekseer` VFX (`GTX 1650`) | `Munchkin.Presentation.Tabletop` + kardeş `Presentation.Vfx` + `Editor.Tools` | `HIGH RISK` (`URP RenderGraph`, `Effekseer`, `UI Toolkit` IL2CPP; `ADR-0005`, `ADR-0006`) |
| **Presentation** | `10` | Tabletop Audio & SFX | `[Provisional]` | Salt okur ses olay dinleyicileri (`UiSoundRequestedEvent`, `DiceBounceSfxEvent` dahil), SFX havuzları & mikser grupları | `Munchkin.Presentation.Audio` | `LOW RISK` (`ADR-0009` ertelenebilir) |

> **Motor & Mimari Farkındalık Özeti (`ADR-0001..0008`):** [modules/networking.md](../engine-reference/unity/modules/networking.md) gereği `#2` adaptöründe `[Rpc(SendTo.*)]` ve `com.unity.services.multiplayer` (`RelayServerData(..., "dtls")`) zorunludur. `ADR-0001` ile `MatchServer` orkestrasyonu saf C# **`Munchkin.Application.Match`** içine, ağ taşıması ince **`Munchkin.Infrastructure.Networking`** içine ve paylaşılan arayüz/olaylar **`Munchkin.Foundation.Contracts`** içine ayrılmıştır.

---

## Module Ownership

Unity 6 C# derleme sınırları (`.asmdef`, `"useGUIDs": false`, açık `rootNamespace`) ile saf C# simülasyon katmanı motor API'lerinden kesin olarak ayrılır (`unity-game/Assets/Scripts/` ve `Tests/EditMode/`).

### 1. Foundation & Application Katmanı
| Modül (`.asmdef`) | Sahiplik (`Owns`) | Dışa Açtıkları (`Exposes`) | Tükettikleri (`Consumes`) | Motor API'leri |
| :--- | :--- | :--- | :--- | :--- |
| **`Contracts`** (`Munchkin.Foundation.Contracts`) | Sıfır bağımlılıklı tür güvenli `IDomainEventBus` (`EventSubscription`), temel değer kimlikleri, `EffectValue`, `OrdinalStringSet`, `ITimerDriver`, `ILocalizationFileProvider`, `ILocalizationService`, `IAiProfileFileProvider`, `ITradeObligationQuery`, `BotObservationView` | Tüm modüller arası saf C# arayüzler ve `readonly struct` olaylar | — (sıfır bağımlılık) | Saf C# (`noEngineReferences: true`, `LOW RISK`) |
| **`Data`** (`Munchkin.Foundation.Data`) | `276` kartlık `snake_case` JSON yükleyici + `32 B` `card_catalog_sha256`, `ui_tr.json` yerelleştirme yükleyicisi, `ai_bot_profiles.json` yükleyicisi, `ADR-0004` `GZip`+`AES-256-CBC`+`HMACSHA256` kodek & atomik `AtomicFileSaveRepository`, co-located `link.xml` | `ICardCatalogLoader`, `ILocalizationService` verisi, `IAiProfileLoader`, `ISaveSnapshotCodec`, `ISaveRepository` | `Contracts`, `StreamingAssets/Data/{Cards,Localization,AI}`, `Newtonsoft.Json.dll` (yalnızca burada izole) | Saf C# (`noEngineReferences: true`, `MEDIUM RISK` — `link.xml`) |
| **`#1 Card & Deck Data Engine`** (`Munchkin.Foundation.Cards`) | `CardInstance` bölge makinesi (`InDeck`..`ExiledFromMatch`), serileştirilebilir `Xoshiro256**`/`PCG32` `SeededRng`, `9` zamanlama penceresi, `effective_card_bonus` | `ICardDeckEngine`, bölge değişim olayları | `Contracts` | Saf C# (`noEngineReferences: true`, `LOW RISK`) |
| **`Application.Match`** (`Munchkin.Application.Match`) | Saf C# yetkili `MatchServer` koordinatörü, `PrivacyGate` (istemci gizli el filtresi + maskeli takas resync + `PopulateBotObservation`), `150 ms` RTT FIFO (`Stopwatch` `IMonotonicClock`), komut giriş `ITradeObligationQuery` kilidi & `BotTurnCoordinator` orkestrasyonu | `IMatchServerOrchestrator`, `ClientViewState` projeksiyonları | `Contracts`, `Cards`, `Turn`, `Character`, `Combat`, `Trade`, `Economy`, `AI` | Saf C# (`noEngineReferences: true`, `LOW RISK`) |
| **`#2 Infrastructure.Networking`** (`Munchkin.Infrastructure.Networking`) | İnce `NGO 2.x` (`[Rpc(SendTo.*)]`, `CustomMessagingManager` `<= 32768 B`), `SeatRegistry` (`ngoClientId ↔ SeatId` + `128-bit` token), `ITransportSessionConnector` (Relay `dtls` + Direct IP), `AwaitableTimerDriver` & şifreli autosave eş çoğaltma | `IMatchCommandGateway`, `ITransportSessionConnector`, `ITimerDriver`, `IServerClock` | `Contracts`, `Data`, `Application.Match`, `NGO 2.x`, `Unity.Services.Multiplayer`, `UnityTransport` | `NetworkManager`, `UnityTransport`, `[Rpc(SendTo.*)]`, `RelayService`, `Awaitable` (`HIGH` / `MEDIUM RISK`) |

### 2. Core Katmanı *(Tamamı `noEngineReferences: true`)*
| Modül (`.asmdef`) | Sahiplik (`Owns`) | Dışa Açtıkları (`Exposes`) | Tükettikleri (`Consumes`) | Motor API'leri |
| :--- | :--- | :--- | :--- | :--- |
| **`#3 Turn State Machine & Win Rules`** (`Munchkin.Core.Turn`) | `5` fazlı tur durum makinesi, aktif tur sırası, Seviye (`1–10`) ve zafer kapısı (`SoloVictory`, `SharedVictory`), `is_dead_awaiting_respawn`, `DeathLooting` & `no_corpse_looting` | `ITurnStateMachine`, `IWinConditionEvaluator`, `PlayerDiedEvent` | `Contracts`, `Cards` | Saf C# (`LOW RISK`) |
| **`#4 Character, Equipment & Restrictions`** (`Munchkin.Core.Character`) | Cinsiyet, `pending_next_combat_penalty`, Irk/Sınıf (*Yarım Kan*/*Süper Munchkin*), ekipman yuvaları, `base_big_item_limit = 1` vs sınırsız `90° InBackpack`, Hamal, Hile, `item_enhancer`, *Lanetli Zamazingo* (çalınma/ölüm temizliği) | `ICharacterEquipmentService`, `GetHandLimit`, `SwapEquippedItem`, `total_gear_bonus` | `Contracts`, `Cards`, `Turn` | Saf C# (`LOW RISK`) |

### 3. Feature Katmanı *(Tamamı `noEngineReferences: true`)*
| Modül (`.asmdef`) | Sahiplik (`Owns`) | Dışa Açtıkları (`Exposes`) | Tükettikleri (`Consumes`) | Motor API'leri |
| :--- | :--- | :--- | :--- | :--- |
| **`#5 Combat, Open Bribery & Reaction`** (`Munchkin.Feature.Combat`) | Aktif savaş (`ActiveCombatFIFO`), canavar/oyuncu güç hesabı, Savaşçı/Ork, açık rüşvet, *Cezbedici Dizlikler*, `PostCombatWindow8s` (`8.0` sn) & `PostCombatLockedSingle`, *Truva Atı*, `EscapeRollWindow` (`10.0` sn) | `ICombatBriberyEngine`, savaş/zar/rüşvet olayları | `Contracts`, `Cards`, `Turn`, `Character` | Saf C# (`ITimerDriver` soyutlu — `LOW RISK`) |
| **`#6 Delayed Trade & Contract Risk`** `[Provisional]` (`Munchkin.Feature.Trade`) | Tur-sıralı takas kontratları, `TradeProposalSession` (sabit zamanaşımı yok), `Soft Obligation Lock`, `3` kilitlenme-önleyici olay iptali (`CardLoss`, `CreditorDeath`, `CurseLock`), ön-transfer `Active → Fulfilled` koruması | `IDelayedTradeService`, `ITradeObligationQuery` uygulaması | `Contracts`, `Cards`, `Turn`, `Character` (`Economy` referansı YOK) | Saf C# + `Application.Match`/`#2` üzerinden hedefli RPC (`HIGH RISK` gizlilik) |
| **`#7 Gold Selling & Charity`** `[Provisional]` (`Munchkin.Feature.Economy`) | `1000` Altın = `1` Seviye (`9→10` & `8+2000g` engelli), `IGoldValueModifier` (*Buçukluk* 2x), *Bumerançer* iadesi, atomik `Charity` çözümü & *Noel Dayı* uyumu | `IGoldSellingService`, `ICharityResolver` | `Contracts`, `Cards`, `Turn`, `Character` (`Trade` referansı YOK) | Saf C# (`LOW RISK`) |
| **`#9 AI Bot Decision Engine`** `[Provisional]` (`Munchkin.Feature.AI`) | `BotTurnCoordinator` FSM, `5` tetikleme bağlamı, zorunlu-öncelikli `IUtilityActionScorer` (`1.5 ms` yumuşak / `<= 2.0 ms` sert), `GuaranteedLegalFallback`, salınım koruması, durumsuz `SplitMix64`, `BotDiagnosticEntry[256]` | `IBotDecisionService`, `IBotDiagnosticsSink` (yalnızca komut üretir) | **YALNIZCA `Contracts`** (`BotObservationView` üzerinden) | Saf C# (`LOW RISK`, `ai-code.md` `2 ms` bütçe) |

### 4. Presentation, Bootstrap, Editor & Test Katmanları
| Modül (`.asmdef`) | Sahiplik (`Owns`) | Dışa Açtıkları (`Exposes`) | Tükettikleri (`Consumes`) | Motor API'leri |
| :--- | :--- | :--- | :--- | :--- |
| **`#8 2.5D Tabletop & UI`** (`Munchkin.Presentation.Tabletop`) | Yalnızca **UI Toolkit** ekranları/2B `InHand` yelpazesi (`link.xml`, `CardDragManipulator`), `IPointerUiGate` (`IPanel.Pick`), 2.5D kamera, GPU-instanced `SH_Tabletop_Card` havuzu, `CardTweenSlot[64]`, `Pre-Baked` `60 Hz` Sculta 3D zar oynatımı | `IPointerUiGate`, `ICardArtProvider`, `IUiScreenCoordinator`, `IDicePresentationService`, `ITabletopCameraController` → `#2 IMatchCommandGateway` | `Contracts`, `InputSystem`, `URP` (`UnityEngine.UI` kesinlikle YOK) | `UIDocument`, `PanelSettings`, `InputSystemUIInputModule`, `Physics.RaycastNonAlloc` (`HIGH`/`MEDIUM RISK`) |
| **`#8 VFX Kardeş Modülü`** (`Munchkin.Presentation.Vfx`) | `EffekseerSystem` sarmalayıcısı (`<= 8` eşzamanlı efekt, `<= 600` parçacık, gömülü ses yok, `StopAllEffects` temizliği) | `ITabletopVfxService` | `Contracts`, `Effekseer` (`allowUnsafeCode: false`) | `EffekseerURPRenderPassFeature` (`AddRasterRenderPass` — `HIGH RISK`) |
| **`#10 Tabletop Audio & SFX`** (`Munchkin.Presentation.Audio`) | SFX havuzları, ses mikseri grupları, kart/zar/UI/savaş/lanet ses geri bildirimleri | — (salt tüketici) | `Contracts` (`IDomainEventBus`: `UiSoundRequestedEvent`, `DiceBounceSfxEvent` vb.) | `AudioSource`, `AudioMixer` (`LOW RISK`, `ADR-0009`) |
| **`Bootstrap` / `Editor.Tools` / `Tests.EditMode`** | Tek Composition Root (`Munchkin.Bootstrap`); Editör `60 Hz` zar kaydedicisi (`Munchkin.Editor.Tools`, `Editor`-only); saf C# NUnit testleri (`Munchkin.Tests.EditMode`, `UNITY_INCLUDE_TESTS`) | Bağımlılık bağlama, `DiceTrajectoryLibrary` üretimi, otomatik testler | Tüm katmanları `Bootstrap` bağlar; `Editor.Tools` → `Tabletop`; `Tests` → saf C# katmanlar | `Awaitable`, `PhysicsScene.Simulate`, `Rigidbody.linearVelocity` |

### ASCII Bağımlılık Diyagramı (Tek Yönlü — Döngü Yok)

```text
                    [Munchkin.Bootstrap (Tek Composition Root)]
                      │                    │                  │
        ┌─────────────┼───────────┐        │                  │
        ▼             ▼           ▼        ▼                  ▼
  [Pres.Tabletop] [Pres.Vfx] [Pres.Audio] [Infra.Net (NGO2)] [Application.Match]
        │             │           │               │            │  (MatchServer +
        └─────────────┴───────┐   │               │            │   PrivacyGate)
                              ▼   ▼               ▼            ▼
             ┌─────────► [Munchkin.Foundation.Contracts] ◄────┬──────────────┐
             │                        ▲                       │              │
   [Feature.AI] (yalnızca Contracts!) │                       ▼              ▼
                                      │              [Feature.Combat] [Feature.Trade] [Feature.Economy]
                                      │                       │              │              │
                                      │                       └──────┬───────┴──────────────┘
                                      │                              ▼
                                      │              [Core.Character] ──► [Core.Turn]
                                      │                      │                 │
                                      │                      └────────┬────────┘
                                      │                               ▼
                             [Foundation.Data] ◄─────────── [Foundation.Cards]
                             (Newtonsoft.Json)
```

### Motor Farkındalık Kontrolü (`Unity 6000.6.11f1` Kesim Sonrası API Bayrakları)

```text
✅  [Rpc(SendTo.*)] & RpcInvokePermission — ADR-0002 Accepted (QQ-02 paket kurulumunda doğrulanacak)
✅  RelayService / Multiplayer Services (dtls) + Direct IP — ADR-0002 Accepted (QQ-02 doğrulaması)
✅  Native URP RenderGraph & EffekseerURPRenderPassFeature (RendererType.Unity + Distortion/Depth OFF) — ADR-0006 Accepted
✅  UI Toolkit Only (Runtime Data Binding, [UxmlElement] partial, InputSystemUIInputModule, IPanel.Pick) — ADR-0005 Accepted
✅  Rigidbody.linearVelocity (Editor-only dice baker) & UnityEngine.Awaitable — ADR-0001 / ADR-0002 / ADR-0006 Accepted
```

---

## Data Flow

### 1. Çerçeve Güncelleme & Ağ Komut Yolu (`Frame & Command Update Path`)
- **Taşınan Veri:** `PlayerActionCommandDto` → `PublicTableDeltaDto` & `PrivateHandDeltaDto`
- **Üretici / Tüketici:** `#8 Presentation` (veya `#9 AI`) → `#2 MatchServer` → `#1/#3/#4/#5` → `#2 Broadcaster` → `#8/#10`
- **İletişim Türü:** Ağ RPC (`[Rpc(SendTo.Server)]`), sunucu içinde senkron saf C# kural işleme, dönüşte hedefli/genel RPC + istemci `IDomainEventBus`
- **İş Parçacığı Sınırı:** Ağ soket alımı `UnityTransport` arka plan G/Ç'sinden Unity Ana İş Parçacığına (`NetworkManager` tick) geçer; kural simülasyonu **Main Thread** üzerinde deterministik yürür.

```text
[İstemci #8 UI] ──(RPC SendTo.Server: PlayCardDto)──► [#2 MatchServer]
                                                            │ 1. compensated_reaction_ms (<=150ms RTT)
                                                            │ 2. FIFO sıralama & ölü oyuncu engeli
                                                            ▼
                                                [#1 Timing + #4/#5 Kural Motoru]
                                                            │ 3. Senkron kural değerlendirme & durum güncelleme
                                                            ▼
                                                [#2 Gizli El Filtresi (Privacy Gate)]
                   ◄──(RPC SendTo.SpecifiedInParams: PrivateHandDeltaDto)──┤ (yalnızca ilgili oyuncuya)
                   ◄──(RPC SendTo.ClientsAndHost: PublicTableDeltaDto)─────┘ (tüm masaya)
       │
       ▼
[İstemci ClientViewState] ──(IDomainEventBus)──► [#8 2.5D Masa/HUD/VFX] & [#10 SFX]
```

### 2. Olay / Sinyal Yolu (`IDomainEventBus Path`)
- **Taşınan Veri:** Değişmez (immutable) olay yapıları (`CardOwnershipOrZoneChangedEvent` + `CardZoneChangeReason`, `PlayerDiedEvent`, `CardCurseStateChangedEvent`, `TradeContractVoidedEvent`, `CombatPowerUpdatedEvent`, `EscapeDieRolledEvent`, `MandatoryChoicePausedEvent`)
- **Üretici / Tüketici:** `#1, #3, #4, #5` üretici → `#6` (çalınma/lanet/ölümde takas iptali), `#8` (animasyon/HUD/VFX), `#10` (SFX) dinleyici
- **İletişim Türü:** Senkron bellek içi C# olay yayını (`IDomainEventBus`), sıfır tahsisli ön-kayıtlı dinleyici listesi
- **İş Parçacığı Sınırı:** Yok (tamamen Ana İş Parçacığında).

```text
[#4 Character / #1 Card] ──(CardOwnershipOrZoneChangedEvent / CardCurseStateChangedEvent)──► [IDomainEventBus]
                                                            ├──► [#6 DelayedTrade] (kontratı otomatik iptal eder)
                                                            ├──► [#8 Tabletop VFX] (kart uçuşu + Effekseer)
                                                            └──► [#10 Audio SFX]   (hırsızlık/lanet sesi)
```

### 3. Şifreli Tur-Sonu Otomatik Kayıt & Host Toparlama (`Encrypted Turn-End Autosave Path` — `ADR-0004` / `ADR-0007`)
- **Taşınan Veri:** `MatchSnapshot` (`snapshot_schema_version = 1`, `match_seed`, `Xoshiro256**`/`PCG32` `PrngStateSnapshot`, `32 B` `card_catalog_sha256`, deste/ıskarta/sürgün dizileri, oyuncu istatistik/el/ekipman durumu, tur fazı, `active_trade_contracts[]`, `next_trade_contract_id`, `pending_boomerang_returns[]`, `has_santa_treasure_block`; mekanik `cleansed_from_owner_id` kullanıcı kararıyla kaldırıldı).
- **Üretici / Tüketici:** `MatchServer` (`Munchkin.Application.Match`) Main Thread'de `<= 1 ms` değişmez kopya alır; `Munchkin.Foundation.Data` (`GZip <= 512 KB` + `AES-256-CBC` + RFC 5869 `HKDF` + `HMACSHA256`, `70 B` kimlik doğrulamalı başlık) arka planda `.tmp → .sav` atomik yazar ve `ADR-0002` `CustomMessagingManager` (`<= 32768 B`) ile eşlere çoğaltır.
- **İletişim Türü:** `TurnEnd` olayında Ana İş Parçacığında senkron değişmez kopya → şifreleme + atomik disk yazımı arka planda (`Task.Run` + `Awaitable.MainThreadAsync()`).
- **İş Parçacığı Sınırı:** ⚠️ **Thread Boundary:** Değişmez kopya Main Thread'de alınır; AES şifreleme ve `.tmp → .sav` atomik yazımı arka plan iş parçacığında yürür.

```text
[#3 TurnEnd] ──► [#2 MatchSaveService (Main Thread)]
                      │ 1. Immutable MatchSnapshotDto kopyası oluştur (<= 1 ms)
                      ▼ [THREAD BOUNDARY: Background Worker]
                 [JSON Serialize → Encrypt → Atomic Write (.tmp -> .sav)]
                      ▼ [Awaitable.MainThreadAsync()]
                 [#2 Broadcast: AutosaveCommitted (yalnızca özet durum)]
```

### 4. Başlatma Sırası (`Initialization Order`)
- **Taşınan Veri:** `CardCatalog`, `LobbyConfig`, `MatchInitPayload` (`match_seed`, koltuklar, başlangıç cinsiyetleri, seçili paketler)
- **İletişim Türü:** Asenkron başlatma (`Awaitable` — UGS/Relay) + senkron deterministik oyun çekirdeği kurulumu.
- **İş Parçacığı Sınırı:** ⚠️ **Thread Boundary:** UGS Kimlik Doğrulama & Relay tahsis çağrıları ağ G/Ç'sinden `Awaitable` ile Ana İş Parçacığına döner.

```text
1. [Platform & Boot]    Unity 6000.6.11f1, InputSystem, URP RenderGraph, IDomainEventBus
         ▼
2. [#1 Card Catalog]    StreamingAssets/Data/Cards/*.json yükle & şema doğrula (276 kart)
         ▼
3. [#2 Transport/Lobby] UGS Init + Relay Join Code (veya Direct IP) → Lobi ayarları (paketler, cinsiyet, bailout)
         ▼
4. [MatchInit (Server)] match_seed üret → #1 Desteleri kur → #3 Tur=1 → #4 Karakterler → #5/#6/#7 Sıfırla → 4+4 kart dağıt
         ▼
5. [#9 AI Bot Bind]     Boş koltuklara salt-okur bot arayüzünü bağla (yalnızca kendi eli + açık masa)
         ▼
6. [#8 & #10 Present.]  İstemciye filtrelenmiş ilk ClientViewState'i indir → 2.5D masa, Sculta zar & ses sistemini aç
```

---

## API Boundaries

> **Motor Tip Kontrolü (`Unity 6000.6.11f1`):** Foundation `#1` + Events, Core `#3/#4` ve Feature `#5/#6/#7/#9` arayüzleri sıfır `UnityEngine.*` bağımlılığı taşır. Unity 6 motor tipleri (`RpcParams`, `RelayServerData`, `UnityTransport`, `Awaitable`, `UIDocument`, `Rigidbody.linearVelocity`) yalnızca `#2 Networking` ve `#8 Presentation` adaptörlerinde bulunur.

### 1. Foundation: `ICardDeckEngine` & `IDomainEventBus`
```csharp
public interface ICardDeckEngine
{
    CardDefinition GetDefinition(string cardDefId);
    CardInstance DrawFromDeck(DeckType deckType); // Door | Treasure (boşsa deterministik yeniden karıştırır)
    void MoveToZone(CardInstanceId cardId, CardZone targetZone, CardZoneChangeReason reason, PlayerId? newOwnerId = null);
    void ExileFromMatch(CardInstanceId cardId);   // ExiledFromMatch (geri dönmez)
    bool IsTimingLegal(CardInstanceId cardId, TimingWindowContext ctx);
    int CalculateEffectiveCardBonus(CardInstanceId cardId, CharacterContext ctx, bool ignoreRestrictions);
}

public interface IDomainEventBus
{
    void Publish<TEvent>(in TEvent domainEvent) where TEvent : struct;
    EventSubscription Subscribe<TEvent>(DomainEventHandler<TEvent> handler) where TEvent : struct;
    void Unsubscribe(int channelId, int listenerId);
}
```
- **Çağıran Ön-Koşulları (`Invariants`):** `IsTimingLegal` çağrısında `ctx.IsDeadAwaitingRespawn` doğru aktarılmalıdır; `DrawFromDeck` yalnızca `MatchServer` üzerinde çağrılır.
- **Modül Garantileri (`Guarantees`):** Ölü oyuncular (`is_dead_awaiting_respawn == true`) `anytime_exile_cancel` dahil tüm pencerelerde `false` döner; `CalculateEffectiveCardBonus`, `attached_enhancer_bonus` değerini ekler ve `has_cursed_thingy == true` iken `0` döner (`-10..+26`).

### 2. Foundation & Application: `IMatchCommandGateway`, `ITransportSessionConnector`, `IMonotonicClock`, `IServerClock`, `ISaveSnapshotCodec` & `ISaveRepository`
```csharp
public interface IMatchCommandGateway
{
    // İstemci UI / Bot yalnızca bu kapıdan komut gönderir; NGO 2.x adaptörü [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)] taşır
    void SubmitAction(PlayerActionCommandDto command);
}

public interface ITransportSessionConnector
{
    Task<SessionJoinInfo> StartHostRelayAsync(int maxConnections, CancellationToken ct);
    Task<bool> StartClientRelayAsync(string joinCode, CancellationToken ct);
    bool StartHostDirectIp(string bindIp, ushort port);
    bool StartClientDirectIp(string serverIp, ushort port);
}

public interface IMonotonicClock
{
    long CurrentTicks { get; }
    double ElapsedMillisecondsSince(long startTicks);
}

public interface IServerClock
{
    DateTimeOffset UtcNow { get; } // Takvim/tarih bazlı kart kuralı doğrulaması (Cumartesi -2)
}

public interface ISaveSnapshotCodec
{
    // Saf C# (Foundation.Data) — GZip <= 512 KB + AES-256-CBC + RFC 5869 HKDF + HMAC-SHA256 (70 B başlık)
    byte[] Seal(in MatchSnapshot snapshot, long savedUtcUnixSeconds);
    bool TryVerifyHeader(ReadOnlySpan<byte> envelope, out SaveHeaderMetadata header);
    MatchSnapshot Unseal(ReadOnlySpan<byte> envelope);
}

public interface ISaveRepository
{
    // Saf C# (Foundation.Data) — .NET Standard 2.1 File.Move/File.Replace + Windows kilit tekrarı; Networking Awaitable ile Main Thread'e döner
    void CommitAtomic(string matchHexId, int turnNumber, ReadOnlySpan<byte> envelopeBytes);
    IReadOnlyList<SaveHeaderMetadata> ListMatchesAndTurns();
    byte[] ReadEnvelope(string matchHexId, int turnNumber);
    void CleanupOrphanedTempFiles();
}
```
- **Çağıran Ön-Koşulları:** `PublicTableDeltaDto` içinde asla `InDeck` kart kimlikleri veya başka oyuncuların `InHand` listesi bulunamaz; gönderen kimliği yalnızca `RpcParams.Receive.SenderClientId → SeatRegistry` üzerinden çözülür; `Application.persistentDataPath` yalnızca `Bootstrap` tarafından Main Thread'de bir kez okunur ve aynı `Awaitable` örneği iki kez `await` edilmez.
- **Modül Garantileri:** Eşzamanlı reaksiyonlar `<= 150 ms` RTT telafili (`compensated_reaction_ms`) FIFO sırasıyla `Stopwatch` monotonik saatiyle işlenir; Host yerel istemcisi dahi gizli el verisine erişemez.

### 3. Core: `ITurnStateMachine` & `ICharacterEquipmentService`
```csharp
public interface ITurnStateMachine
{
    TurnPhase CurrentPhase { get; }
    PlayerId ActivePlayerId { get; }
    void AdvancePhase();
    LevelChangeResult ApplyLevelDelta(PlayerId playerId, int delta, bool isWinningSource, bool isMonsterKill);
    WinEvaluationResult EvaluateWinCondition(); // None | SoloVictory | SharedVictory
    void HandlePlayerDeath(PlayerId victimId, bool noCorpseLooting);
}

public interface ICharacterEquipmentService
{
    EquipResult TryEquipItem(PlayerId playerId, CardInstanceId itemId);
    EquipResult TrySwapEquippedItem(PlayerId playerId, CardInstanceId equippedId, CardInstanceId backpackOrHandId);
    EquipResult TryMoveToBackpack(PlayerId playerId, CardInstanceId itemId); // Sınırsız 90° kalıcı Büyük eşya; one_shot/Charity red
    void ReplaceOrAbandonIdentity(PlayerId playerId, CardInstanceId oldCardId, CardInstanceId? replacementId); // Doğrudan InDiscard
    void ApplyCursedThingy(CardInstanceId hostItemId);
    void CleanseCursedThingyOnTransfer(CardInstanceId hostItemId, TransferCause cause); // Çalınma/ölümde temizlenir (mekanik geri-takas engeli yok — ADR-0007)
    int GetTotalGearBonus(PlayerId playerId);
}
```
- **Çağıran Ön-Koşulları:** `ApplyLevelDelta` savaş dışındaki kazançlarda `isWinningSource = false` ile çağrılır (`level <= 9`); `TrySwapEquippedItem` savaş/ölüm kilidi dışında çağrılır.
- **Modül Garantileri:** Değiştirilen/bırakılan Irk/Sınıf doğrudan `InDiscard` olur; *Lanetli Zamazingo* bağlıyken çıkarma/ele alma/backpack/ıskarta/takas reddedilir, çalınma/ölümde temizlenir (mekanik geri-takas/bağış engeli yoktur — `ADR-0007`).

### 4. Feature: `ICombatBriberyEngine`
```csharp
public interface ICombatBriberyEngine
{
    void StartCombat(PlayerId activePlayerId, IReadOnlyList<CardInstanceId> initialMonsters);
    BribeResult SubmitBribeOffer(PlayerId helperCandidateId, BribeOfferDto offer);
    void ForceKneepadsHelper(PlayerId ownerId, PlayerId forcedHelperId); // 0 hazine kilidi + zorla Lv-9 Elf SoloVictory istisnası
    ActionResult TryVoluntaryEscape(PlayerId playerId);                  // Yalnızca !IsPlayerSideWinning
    ActionResult TryHelperBailoutEscape(PlayerId helperId);              // allow_helper_bailout_escape == true; sağ çıkarsa OpenForBids
    ActionResult PlayPostCombatCard(PlayerId playerId, CardInstanceId cardId, CardInstanceId? trojanMonsterId = null);
    ActionResult PlayExileCancel(PlayerId playerId, CardInstanceId exileCardId, CardInstanceId targetCardId); // anytime_exile_cancel
    EscapeRollResult ResolveAuthoritativeEscapeRoll(PlayerId runnerId);  // match_seed sunucu zarı
}
```
- **Çağıran Ön-Koşulları:** Tüm metotlar yalnızca `#2 MatchServer` onaylı komut geçidinden çağrılır; UI doğrudan savaş durumunu değiştiremez.
- **Modül Garantileri:** `PostCombatWindow8s` (`8.0` sn) bağlantı kopmasında `8.0` sn'ye sıfırlanır; `PostCombatLockedSingle` içinde yalnızca `anytime_curse_cancel` (lanetse) ve `anytime_exile_cancel` (*YOK OL!*) kabul edilir; *Truva Atı* her iki modda (`canavarlı` / `canavarsız`) deterministik çözülür.

### 5. Presentation & Feature Sözleşmeleri (`ADR-0005..0008`)
- **UI, Girdi & Yerelleştirme (`ADR-0005`):** `ILocalizationFileProvider` (`Data/Localization` köküne sabitli), `ILocalizationService` (tek geçişli `Format`, `StringComparer.Ordinal`), `IPointerUiGate` (`IPanel.Pick` + Y-çevrimi + `TextField` odak koruması), `ICardArtProvider` (`SpriteAtlas` / `CardArtRegistry`, `Resources.Load()` yasak), `IUiScreenCoordinator`.
- **2.5D Masa, Sculta Zar & VFX (`ADR-0006`):** `IDicePresentationService` (`serverResultFace` + `visualSeed` üzerinde `60 Hz` pre-baked oynatım), `ITabletopCameraController`, `ITabletopVfxService` (`Munchkin.Presentation.Vfx`, `Effekseer` `<= 8` efekt, gömülü ses yok).
- **Gecikmeli Takas & Altın/Bağış (`ADR-0007`):** `IDelayedTradeService`, `ITradeObligationQuery` (`Soft Obligation Lock` & `pending_trade_deliveries`, döngüsüz `MatchServer` komut kilidi), `IGoldValueModifier`, `IGoldSellingService`, `ICharityResolver` (`SubmitCharityDistributionCommand`).
- **AI Bot Motoru (`ADR-0008`):** `IAiProfileFileProvider` (`Data/AI` köküne sabitli), `IBotDecisionService` (yalnızca `Contracts` referanslı, `BotObservationView` + `SplitMix64` + `GuaranteedLegalFallback`), `IBotDiagnosticsSink` (`BotDiagnosticEntry[256]`, `#if UNITY_EDITOR || DEVELOPMENT_BUILD` korumalı).

---

## ADR Audit

- **Mevcut ADR Tarama Sonucu (`docs/architecture/adr-*.md`):** **`8` mevcut ADR** (`ADR-0001..ADR-0008`) — tamamı **`Accepted`**; [architecture.yaml](../registry/architecture.yaml) içinde `54` `active` mimari duruş kayıtlıdır.
- **TR İzlenebilirlik Kontrolü:** `docs/architecture/tr-registry.yaml` içinde **`30` kalıcı TR kimliği** kaydedilmiştir: **`29 / 30` kapsandı**, **`1 / 30` ertelenebilir eksiklik (`TR-audio-001` → `ADR-0009`)**; `2026-12-17` `/architecture-review` bulgularındaki `2` bloklayıcı çelişki (`ADR-0003` `OrdinalStringSet` & `ADR-0005` `ILocalizationFileProvider`) bu sürümle (`v2.1`) giderilmiştir:

| Planlanan / Mevcut ADR | Kapsadığı Kalıcı TR Kimlikleri | Durum |
| :--- | :--- | :--- |
| [**`ADR-0001`**](adr-0001-pure-csharp-core-asmdef-event-bus.md) | `TR-card-002`, `TR-card-003`, `TR-turn-001..004`, `TR-char-001..005`, `TR-combat-001` (`12` TR) | ✅ Accepted |
| [**`ADR-0002`**](adr-0002-ngo2-authority-privacy-relay-rtt-fifo.md) | `TR-net-001..005`, `TR-combat-002..005` (`9` TR) | ✅ Accepted |
| [**`ADR-0003`**](adr-0003-card-catalog-json-newtonsoft-dto-loader.md) | `TR-card-001`, `TR-card-004`, `TR-card-005` (`3` TR) | ✅ Accepted |
| [**`ADR-0004`**](adr-0004-encrypted-turn-end-autosave-recovery.md) | `TR-net-006` (`1` TR) | ✅ Accepted |
| [**`ADR-0005`**](adr-0005-ui-toolkit-input-system-localization.md) | `TR-ui-001` (UI/Input & Yerelleştirme bölümü) | ✅ Accepted |
| [**`ADR-0006`**](adr-0006-urp-rendergraph-effekseer-sculta-3d-dice.md) | `TR-ui-001` (URP/Effekseer/Sculta 3D Zar bölümü), `TR-combat-005` (zar sunumu) | ✅ Accepted |
| [**`ADR-0007`**](adr-0007-delayed-trade-gold-charity.md) | `TR-trade-001`, `TR-econ-001` (`2` TR) | ✅ Accepted |
| [**`ADR-0008`**](adr-0008-ai-bot-utility-2ms-budget.md) | `TR-ai-001` (`1` TR) | ✅ Accepted |
| **`ADR-0009`** | `TR-audio-001` (`1` TR) | Ertelenebilir (`Implementation`) |

---

## Required ADRs

1. **Kodlama Başlamadan Önce Zorunlu (`Foundation & Core` — `4/4 Accepted`):**
   - [**`ADR-0001`**](adr-0001-pure-csharp-core-asmdef-event-bus.md): Saf C# Çekirdek vs Unity Derleme Sınırları (`.asmdef`) & `IDomainEventBus` ✅
   - [**`ADR-0002`**](adr-0002-ngo2-authority-privacy-relay-rtt-fifo.md): `NGO 2.x` Ağ Yetkisi, Gizli El Filtresi, Unified Relay/Direct IP & RTT FIFO Hakemliği ✅
   - [**`ADR-0003`**](adr-0003-card-catalog-json-newtonsoft-dto-loader.md): Veri Odaklı Kart Kataloğu (`snake_case` JSON), `Newtonsoft.Json` DTO Sınırı & Ek Paket Yükleyici ✅
   - [**`ADR-0004`**](adr-0004-encrypted-turn-end-autosave-recovery.md): Şifreli Tur-Sonu Otomatik Kayıt & Host Düşmesinde Toparlanma ✅
2. **İlgili Sistem İnşa Edilmeden Önce Gerekli (`Feature & Presentation` — `4/4 Accepted`):**
   - [**`ADR-0005`**](adr-0005-ui-toolkit-input-system-localization.md): Arayüz Yığını (Yalnızca UI Toolkit), `InputSystemUIInputModule`, Klavye/Fare Girdisi & Hafif Yerelleştirme ✅
   - [**`ADR-0006`**](adr-0006-urp-rendergraph-effekseer-sculta-3d-dice.md): 2.5D Masaüstü URP RenderGraph, Hafif Effekseer VFX & Pre-Baked Sunucu-Güdümlü Sculta 3D Zar ✅
   - [**`ADR-0007`**](adr-0007-delayed-trade-gold-charity.md): Gecikmeli Takas Kontratı Olay Ayrıştırması & Altın/Bağış Çözümleme Akışı ✅
   - [**`ADR-0008`**](adr-0008-ai-bot-utility-2ms-budget.md): Sezgisel AI Bot Motoru & `<= 2 ms/frame` Bütçe Mimarisi ✅
3. **Uygulamaya Ertelenebilir (`Can defer to implementation`):**
   - `ADR-0009`: Masaüstü Ses Mikseri Hiyerarşisi, SFX Havuzlama (`TR-audio-001`) & özel 2.5D kart dış hat/parlama shader detayları.

---

## Architecture Principles

1. **Saf C# Determinizm, İnce Motor Adaptörü:** Tüm oyun kuralları `UnityEngine` bağımlılığı olmadan deterministik (`match_seed`) ve anlık NUnit EditMode testleriyle doğrulanabilir olmalıdır.
2. **Sıfır Host Ayrıcalığı & Gizli El Koruması:** `MatchServer` tek yetkilidir; istemcilere yalnızca kendi eli (`SendTo.SpecifiedInParams`) ve açık masa deltaları iletilir.
3. **Tek Yönlü Katman & Olay Tabanlı Sunum:** Presentation (`#8`, `#10`) oyun durumuna asla sahip olmaz; `IDomainEventBus` üzerinden dinler ve yalnızca `IMatchCommandGateway` komutları gönderir.
4. **Veri Odaklı Genişletilebilirlik (`snake_case` JSON):** Yeni ek paketler ve denge değerleri sabit kod yerine `snake_case` JSON + DTO sınırından yüklenir.

---

## Open Questions

| ID | Özet | Öncelik | Çözüm Yolu |
| :--- | :--- | :--- | :--- |
| **`QQ-01`** | Lobby, HUD ve Rüşvet/Reaksiyon pencereleri için Unity 6 runtime data binding destekli **UI Toolkit** mi yoksa izole **uGUI** mi seçilecek? | `Resolved` | [**`ADR-0005`**](adr-0005-ui-toolkit-input-system-localization.md) (`Accepted`: Yalnızca UI Toolkit, 2B `InHand`, v1 Klavye/Fare, `ILocalizationService`) |
| **`QQ-02`** | `6000.6.11f1` Package Manager'dan kurulacak paketlerin (`URP`, `NGO 2.x`, `Multiplayer Services`, `InputSystem`, `uGUI`, `Newtonsoft.Json`, `Test Framework`) sabitlenmesi, `ProjectSettings` kilitleri (`Linear`, `runInBackground=1`, `activeInputHandler=1`) ve **Project Auditor** `.11f1` doğrulaması | `High` | Paket kurulumu + Unity Editör & **Project Auditor** |
| **`QQ-03`** | `#6–#10` `[Provisional]` GDD'leri yazıldığında geçici TR kimliklerinin ve `/architecture-review` kalıcı `tr-registry.yaml` izlenebilirliğinin kesinleştirilmesi | `Medium` | Taze oturumda `/architecture-review` + `/design-system` (`#6–#10`) |
