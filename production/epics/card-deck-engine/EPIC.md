# Epic: Card & Deck Data Engine

> **Layer**: Foundation
> **GDD**: design/gdd/card-deck-engine.md
> **Architecture Module**: Munchkin.Foundation.Contracts, Munchkin.Foundation.Data, Munchkin.Foundation.Cards
> **Status**: In Progress
> **Stories**: 8 stories (7 Complete, 1 Ready, 0 Blocked)

## Overview

**Card & Deck Data Engine**, Munchkin PC'deki tüm Kapı (*Door*) ve Hazine (*Treasure*) kartlarının (`base_game` 73 Hazine + 95 Kapı ve lobi üzerinden açılıp kapatılabilen `unnatural_axe` / *Deli Balta* 44 Hazine + 64 Kapı ile ilerideki modüler ek paketler dahil) tek yetkili veri kaynağı ve deste yaşam döngüsü yöneticisidir. Kart kimliklerini, paket aidiyetini (`expansion_id`), görsel anahtarlarını (`art_asset_id`), kategorilerini (`item_enhancer` dahil), ekipman yuvalarını (`hand_0`, `overlay_slot`), *Büyük* eşya bayraklarını (`counts_toward_big_limit`), sınıf/ırk/cinsiyet kısıtlarını, altın değerlerini, çift kademeli koşullu bonuslarını ve 9 farklı zamanlama penceresini (`anytime_exile_cancel` dahil) kart bazlı özel kod gerektirmeden yapılandırılmış veri olarak tanımlar; başlangıç dağıtımı, çekme, ıskarta, kalıcı kutuya kaldırma (`ExiledFromMatch`) ve deste yenileme akışlarını deterministik biçimde yönetir.

Mimari sorumluluk dağılımı: `Munchkin.Foundation.Contracts` saf C# kart/bölge/olay sözleşmelerini (`IDomainEventBus`, `OrdinalStringSet`, `EffectValue`) sağlar; `Munchkin.Foundation.Data` `Newtonsoft.Json` tabanlı `snake_case` DTO doğrulama yükleyicisini (`Required.Always`, `MissingMemberHandling.Error`) ve manifest `SHA-256` bütünlük kontrolünü yürütür; `Munchkin.Foundation.Cards` ise deterministik deste durumu makinesini, zamanlama penceresi denetimini ve `effective_card_bonus` hesaplamasını uygular.

## Governing ADRs

| ADR | Status | Risk | Constraints / Decisions |
| :--- | :--- | :--- | :--- |
| ADR-0001 | Accepted | MEDIUM | Saf C# `.asmdef` izolasyonu (`noEngineReferences: true`, `useGUIDs: false`) ve per-instance sıfır-tahsisli `IDomainEventBus` (`EventSubscription` struct) |
| ADR-0003 | Accepted | MEDIUM | `Munchkin.Foundation.Data` izole `Newtonsoft.Json` DTO yükleyici (`Required.Always`/`AllowNull`, `MissingMemberHandling.Error`), `OrdinalStringSet`, `EffectValue`, `IncrementalHash` `32 B` `card_catalog_sha256`, `link.xml` ve `Resources.Load()` yasağı |
| ADR-0004 | Accepted | MEDIUM | Serileştirilebilir `Xoshiro256**` / `PCG32` `SeededRng` durumu ile deterministik deste karıştırma ve anlık görüntü uyumu |
| ADR-0005 | Accepted | HIGH | `ICardArtProvider` sözleşmesi (`CardArtRegistry` + `SpriteAtlas` ile `Munchkin_AllAssets` uzantısız görsel anahtar eşlemesi; `Resources.Load()` yasak) |

## GDD Requirements

| Req ID | Requirement Summary | Covered by ADR |
| :--- | :--- | :--- |
| TR-card-001 | 276 kartlık (168 Base + 108 Deli Balta, modüler ek paket) snake_case JSON şema, manifest SHA-256 ve DTO yükleyici | ✅ ADR-0003 |
| TR-card-002 | Deterministik tohumlu RNG (match_seed, serileştirilebilir PRNG) ve InDeck..ExiledFromMatch bölge makinesi | ✅ ADR-0001, ADR-0004 |
| TR-card-003 | 9 timing_window değeri (anytime_exile_cancel dahil), 5 ResolutionWindow ve ölü oyuncu tüm pencere engeli | ✅ ADR-0001, ADR-0003 |
| TR-card-004 | effective_card_bonus (-10..+26, attached_enhancer_bonus, has_cursed_thingy sıfırlaması, ignore_restrictions, curse_origin) | ✅ ADR-0003, ADR-0001 |
| TR-card-005 | Munchkin_AllAssets uzantısız görsel anahtar eşleme sözleşmesi (Resources.Load() yasak) | ✅ ADR-0003, ADR-0005 |

## Definition of Done

- [ ] All stories generated from this epic implemented with passing EditMode/PlayMode unit and integration tests under `unity-game/Assets/Tests/`
- [ ] All 32 GDD acceptance criteria in `design/gdd/card-deck-engine.md` verified (QA evidence recorded under `production/qa/evidence/`)
- [ ] Zero architectural rule violations against governing ADRs and `docs/architecture/control-manifest.md`
- [ ] PR-CODE review passed (`skipped — Solo mode` where applicable; test and manifest verification still required)

## Stories

| # | Story | Type | Status | ADR |
| :--- | :--- | :--- | :--- | :--- |
| 001 | [Saf C# Sözleşmeler, .asmdef Sınırları & Sıfır-Tahsisli DomainEventBus](story-001-contracts-asmdef-event-bus.md) | Logic | Complete | ADR-0001, ADR-0003 |
| 002 | [Modüler JSON Kart Katalog Yükleyici, Manifest SHA-256 & Görsel Anahtar Sözleşmesi](story-002-modular-card-catalog-loader.md) | Logic | Complete | ADR-0003, ADR-0005 |
| 003 | [Deterministik SeededRng, Deste Yaşam Döngüsü & 9 Bölgeli Kart Durum Makinesi](story-003-seeded-rng-deck-zone-machine.md) | Logic | Complete | ADR-0001, ADR-0004 |
| 004 | [Koşullu Kart Bonusu (effective_card_bonus), item_enhancer & curse_origin Kuralları](story-004-effective-bonus-enhancer-curse-origin.md) | Logic | Complete | ADR-0001, ADR-0003 |
| 005 | [Kart Oynama Yasallığı, 9 Zamanlama Penceresi, Ölü Oyuncu & Seviye 9→10 Koruması](story-005-timing-windows-dead-level10-guards.md) | Logic | Complete | ADR-0001, ADR-0003 |
| 006 | [8 sn Savaş Sonu Tek-Kart Kilidi, 150 ms RTT Yarış Hakemi & YOK OL! Kalıcı Kutu İptali](story-006-post-combat-8s-lock-exile-cancel.md) | Logic | Complete | ADR-0001, ADR-0003 |
| 007 | [Gizli El / Deste Mahremiyet Projeksiyonu & T.C. Zindan Yolları Haritası Özel Önizlemesi](story-007-hidden-hand-privacy-map-peek.md) | Integration | Complete | ADR-0001 |
| 008 | [8 sn Sayaç & Tek-Kart Kilidi Görsel/Geri Bildirim Doğrulaması](story-008-8s-window-lock-feedback.md) | Visual/Feel | Ready | ADR-0001, ADR-0005 |
