# Architecture Traceability Index
Last Updated: 2026-12-17
Engine: Unity 6000.6.11f1

## Coverage Summary
- Total requirements: 30
- Covered: 29 (96.7%)
- Partial: 0
- Gaps: 1 (3.3%)

## Full Matrix

| Requirement ID | GDD | System | Requirement | ADR Coverage | Status |
| :--- | :--- | :--- | :--- | :--- | :---: |
| `TR-card-001` | `design/gdd/card-deck-engine.md` | `#1 Card & Deck` | `276` kartlık (`168` Base + `108` Deli Balta, modüler ek paket) `snake_case` JSON şema, manifest SHA-256 & DTO yükleyici | `ADR-0003` | ✅ |
| `TR-card-002` | `design/gdd/card-deck-engine.md` | `#1 Card & Deck` | Deterministik tohumlu RNG (`match_seed`, serileştirilebilir PRNG) & `InDeck..ExiledFromMatch` bölge makinesi | `ADR-0001`, `ADR-0004` | ✅ |
| `TR-card-003` | `design/gdd/card-deck-engine.md` | `#1 Card & Deck` | `9` `timing_window` değeri (`anytime_exile_cancel` dahil), `5` `ResolutionWindow` & ölü oyuncu engeli | `ADR-0001`, `ADR-0003` | ✅ |
| `TR-card-004` | `design/gdd/card-deck-engine.md` | `#1 Card & Deck` | `effective_card_bonus` (`-10..+26`, `attached_enhancer_bonus`, `has_cursed_thingy` sıfırlaması, `ignore_restrictions`, `curse_origin`) | `ADR-0003`, `ADR-0001` | ✅ |
| `TR-card-005` | `design/gdd/card-deck-engine.md` | `#1 Card & Deck` | `Munchkin_AllAssets` uzantısız görsel anahtar eşleme sözleşmesi (`Resources.Load()` yasak) | `ADR-0003`, `ADR-0005` | ✅ |
| `TR-net-001` | `design/gdd/multiplayer-lobby-sync.md` | `#2 Multiplayer` | Tarafsız `MatchServer` yetkisi, sıfır Host ayrıcalığı & istemci başına gizli el/deste filtresi (`PrivacyGate`) | `ADR-0001`, `ADR-0002` | ✅ |
| `TR-net-002` | `design/gdd/multiplayer-lobby-sync.md` | `#2 Multiplayer` | `NGO 2.x` + `com.unity.services.multiplayer` Relay (`dtls`) + Direct IP yedeği, sürümlü el sıkışma, spam/boyut sınırları | `ADR-0002` | ✅ |
| `TR-net-003` | `design/gdd/multiplayer-lobby-sync.md` | `#2 Multiplayer` | `150 ms` RTT telafili (`compensated_reaction_ms`) eşzamanlı reaksiyon FIFO hakemliği (`Stopwatch`) | `ADR-0002` | ✅ |
| `TR-net-004` | `design/gdd/multiplayer-lobby-sync.md` | `#2 Multiplayer` | Sunucu saatiyle takvim/tarih bazlı kart kuralı doğrulaması (`IServerClock.UtcNow`) | `ADR-0002` | ✅ |
| `TR-net-005` | `design/gdd/multiplayer-lobby-sync.md` | `#2 Multiplayer` | `10s+60s` kopma duraklatması, `120s` AFK salt çoğunluk oylaması (`vote_bot_takeover_passed`), bot devri & resync | `ADR-0002`, `ADR-0008` | ✅ |
| `TR-net-006` | `design/gdd/multiplayer-lobby-sync.md` | `#2 Multiplayer` | Şifreli tur-sonu otomatik kayıt (`AES-256-CBC` + `HMAC-SHA256`), eş çoğaltma & Host düşmesinde Kurtarma Lobisi | `ADR-0004` | ✅ |
| `TR-turn-001` | `design/gdd/turn-state-machine.md` | `#3 Turn State` | Klasik `5` fazlı tur durum makinesi (*Quick Game* kapalı), deterministik ilk koltuk & `TurnPaused` | `ADR-0001` | ✅ |
| `TR-turn-002` | `design/gdd/turn-state-machine.md` | `#3 Turn State` | Seviye `1–10` yalnızca canavar keserek zafer kapısı (`resolved_level`, `level_delta = -9..12`, *Jabberwock* `-8`) | `ADR-0001` | ✅ |
| `TR-turn-003` | `design/gdd/turn-state-machine.md` | `#3 Turn State` | `win_outcome` (`SoloVictory`, `SharedVictory`: çoklu Keşiş *İlahi Müdahale* & yasal Lv-8 Elf + ek canavar, zorla Lv-9 Elf) | `ADR-0001` | ✅ |
| `TR-turn-004` | `design/gdd/turn-state-machine.md` | `#3 Turn State` | Ölüm yağması (`DeathLooting`, `Seviye/Irk/Sınıf` korunumu, `no_corpse_looting`, `4+4` canlanma) & *İlahi Müdahale* / *YOK OL!* | `ADR-0001` | ✅ |
| `TR-char-001` | `design/gdd/character-equipment.md` | `#4 Character` | Lobi başlangıç cinsiyeti (`MatchInit`) + `gender_curse_combat_penalty = -5` (`pending_next_combat_penalty`) | `ADR-0001` | ✅ |
| `TR-char-002` | `design/gdd/character-equipment.md` | `#4 Character` | Doğrudan `InDiscard` Irk/Sınıf değişimi/terki, *Yarım Kan*/*Süper Munchkin*, *Ork* lanet iptali, *Takma Sakal* | `ADR-0001` | ✅ |
| `TR-char-003` | `design/gdd/character-equipment.md` | `#4 Character` | Yuvalar + `extra_hand_slots_bonus`, atomik `SwapEquippedItem`, aktif `base_big_item_limit = 1` vs sınırsız `90° InBackpack` | `ADR-0001` | ✅ |
| `TR-char-004` | `design/gdd/character-equipment.md` | `#4 Character` | *Hamal* (`ActiveEmpty`/`ActiveCarryingLocked`) & *Hile* (`CheatEquipped`) yaşam döngüsü ve kısıt kuralları | `ADR-0001` | ✅ |
| `TR-char-005` | `design/gdd/character-equipment.md` | `#4 Character` | `item_enhancer` transferi, *Lanetli Zamazingo* kilit/temizliği (mekanik geri-takas engeli yok), *Bumerançer* & `120s` seçim duraklatması | `ADR-0001`, `ADR-0007` | ✅ |
| `TR-combat-001` | `design/gdd/combat-bribery.md` | `#5 Combat` | `player_combat_power`, canavar başı taban `1` `monster_combat_power`, Savaşçı beraberlik kırıcı, *Ork* `>10` & `CombatAbilityHook` | `ADR-0001` | ✅ |
| `TR-combat-002` | `design/gdd/combat-bribery.md` | `#5 Combat` | Açık rüşvet (`BriberyOfferState`, `resolved_treasure_split`), *Cezbedici Dizlikler* `0`-hazine kilidi & `allow_helper_bailout_escape` ikamesi | `ADR-0002`, `ADR-0001` | ✅ |
| `TR-combat-003` | `design/gdd/combat-bribery.md` | `#5 Combat` | `PostCombatWindow8s` (`8.0s`, kopmada sıfırlama, öz-kilitleme yasağı) & `PostCombatLockedSingle` (`Dilek Yüzüğü`/`YOK OL!`) | `ADR-0002`, `ADR-0001` | ✅ |
| `TR-combat-004` | `design/gdd/combat-bribery.md` | `#5 Combat` | *Truva Atı* `2` modu (canavarlı 2. savaş vs canavarsız `0` hazine zafer) & üçlü canavar sonuç kovası | `ADR-0002`, `ADR-0001` | ✅ |
| `TR-combat-005` | `design/gdd/combat-bribery.md` | `#5 Combat` | `EscapeRollWindow` (`10.0s` FIFO), yalnızca yenilirken gönüllü kaçış, sunucu yetkili `1d6` zar, `is_auto_escape` & *Bad Stuff* | `ADR-0002`, `ADR-0006` | ✅ |
| `TR-trade-001` | `[Provisional]` (`design/gdd/systems-index.md`) | `#6 Delayed Trade` | Tur-sıralı takas kontratları, `Soft Obligation Lock`, özel el önizleme/maskeli resync, `3` olay iptali & *Noel Dayı* uyumu | `ADR-0007`, `ADR-0002` | ✅ |
| `TR-econ-001` | `[Provisional]` (`design/gdd/systems-index.md`) | `#7 Gold & Charity` | `1000` Altın = `1` Seviye (`9→10` & `8+2000g` engelli), *Buçukluk* 2x, atomik `Charity` & eşit en düşük seviye takdiri | `ADR-0007` | ✅ |
| `TR-ui-001` | `[Provisional]` (`design/gdd/systems-index.md`) | `#8 2.5D Tabletop` | Yalnızca UI Toolkit (`QQ-01`), `InputSystemUIInputModule`, `IPanel.Pick`, `ILocalizationFileProvider` & `ILocalizationService`, URP RenderGraph, `Effekseer`, GPU-instanced kart & Sculta 3D zar | `ADR-0005`, `ADR-0006` | ✅ |
| `TR-ai-001` | `[Provisional]` (`design/gdd/systems-index.md`) | `#9 AI Bot Engine` | Yalnızca `Contracts` referanslı (`BotObservationView`) utility AI bot (`1.5 ms` yumuşak / `<= 2.0 ms` sert, `SplitMix64`, `GuaranteedLegalFallback`) | `ADR-0008` | ✅ |
| `TR-audio-001` | `[Provisional]` (`design/gdd/systems-index.md`) | `#10 Tabletop Audio` | Kart, zar, savaş, lanet ve UI olaylarını (`UiSoundRequestedEvent`, `DiceBounceSfxEvent`) salt okur dinleyen ses/SFX katmanı | — | ❌ **GAP** |

## Known Gaps
- ❌ `TR-audio-001`: `[Provisional]` (`design/gdd/systems-index.md`) → `#10 Tabletop Audio & SFX` → Kart, zar, savaş, lanet ve arayüz olaylarını salt okur dinleyen ses mikseri ve SFX havuzu
  - **Suggested ADR:** `/architecture-decision tabletop-audio-mixer-sfx-pooling` (`ADR-0009` — uygulamaya ertelenebilir; Foundation/Core bloklayıcısı değildir)
  - **Domain:** `Audio` · **Engine Risk:** `LOW`

## Superseded Requirements
Yok — tüm 30 kalıcı TR-ID aktiftir (`TR-ui-001` metni `2026-12-17` yeniden incelemesinde `ILocalizationFileProvider` eklenecek biçimde güncellendi; önceki `ADR-0007` kaynaklı 2 GDD revizyon bayrağı — `turn-state-machine.md` L194 ve `systems-index.md` L11 — kapatılmıştır).
