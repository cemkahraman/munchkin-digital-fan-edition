# Epic: Character, Equipment & Restrictions

> **Layer**: Core
> **GDD**: design/gdd/character-equipment.md
> **Architecture Module**: Munchkin.Core.Character
> **Status**: In Progress
> **Stories**: 5 stories (4 Complete, 0 In Progress, 1 Ready, 0 Blocked)

## Overview

**Character, Equipment & Restrictions**, Munchkin PC'de her oyuncunun karakter kimliğini ve masadaki eşya düzenini yöneten çekirdek kural katmanıdır. `MatchInit` anında lobide seçilen başlangıç cinsiyetini uygular ve cinsiyet laneti cezasını (`gender_curse_combat_penalty = -5`, `pending_next_combat_penalty`) izler. Irk/Sınıf kartlarını (*Yarım Kan* / *Süper Munchkin*, Ork lanet iptali, Cüce silahlarını kullanmayı ve canavarların oyuncuyu Cüce görmesini sağlayan *Takma Sakal* — `counts_as_dwarf_for_items_and_monsters`, `6` el limiti/sınırsız Büyük eşya hariç) yönetir. Irk/Sınıf değişimi veya terki yalnızca kendi turunda ve savaş dışında yapılabilir; eski kart doğrudan `InDiscard`'a gider. Ekipman yuvalarını (`1` baş + `over_head` *Şövalye Feneri*, `1` zırh + `over_armor` *Yağmurluk*, `1` ayakkabı, `2` el + `extra_hand_slots_bonus` + `hand_0` *Elsiz(!)*, sınırsız yuvasız) atomik `SwapEquippedItem` ile, aktif *Büyük* eşya limitini `base_big_item_limit = 1` ile (Cüce sınırsız, *İnek Atar 3000* `counts_toward_big_limit = false` muaf; Cüce kaybında fazla Büyük eşyalar ıskartaya gitmeden `90°` döndürülüp pasif `InBackpack`'e alınır) ve el limitini (`5` / Cüce `6`) denetler. Hamal (`ActiveEmpty` / `ActiveCarryingLocked`) kilitli eşya kuralları, Hile (`CheatEquipped`) kısıt atlatması, `item_enhancer` ekleme/transferi, *Lanetli Zamazingo* kilidi ve çalınma/ölümle temizlenmesi, *Bumerançer* ve `120` sn zorunlu seçim duraklatması da bu katmandadır.

Mimari sorumluluk: `Munchkin.Core.Character` (`noEngineReferences: true`, `useGUIDs: false`, açık `rootNamespace`) `ICharacterEquipmentService`, `GetHandLimit`, `SwapEquippedItem` ve `total_gear_bonus` sözleşmelerini dışa açar; yalnızca `Munchkin.Foundation.Contracts`, `Munchkin.Foundation.Cards` ve `Munchkin.Core.Turn` tüketir. Hiçbir `Feature.*` derlemesine referans vermez ve `ITradeObligationQuery` `CharacterEquipmentService` kurucusuna enjekte edilmez. *Lanetli Zamazingo* çalınma temizliğinden sonra mekanik bir `cleansed_from_owner_id` geri takas/bağış engeli uygulanmaz (kullanıcı kararı, `ADR-0007`). Tüm kurallar Unity sahnesi olmadan NUnit EditMode testleriyle doğrulanabilir.

## Governing ADRs

| ADR | Decision Summary | Engine Risk |
| :--- | :--- | :--- |
| ADR-0001: Saf C# Çekirdek vs Unity Derleme Sınırları (.asmdef) & IDomainEventBus | Saf C# `.asmdef` izolasyonu, `Contracts`/`Cards`/`Turn` dışında bağımlılık yasağı (Core → Feature yasak), per-instance sıfır tahsisli `IDomainEventBus` | MEDIUM |
| ADR-0004: Şifreli Tur-Sonu Otomatik Kayıt (Encrypted Autosave) & Host Düşmesinde Toparlanma | `pending_next_combat_penalty`, ekipman/Hamal/Hile/`item_enhancer`, *Lanetli Zamazingo* ve `is_dead_awaiting_respawn` alanlarının snapshot ile tam korunumu ve geri yüklemede kart korunumu denetimi | MEDIUM |
| ADR-0007: Gecikmeli Takas Kontratı Olay Ayrıştırması & Altın/Bağış Çözümleme Akışı | `item_enhancer` transferi, *Hile* ıskartası, `GetHandLimit` üzerinden Charity/satış yönlendirmesi, *Lanetli Zamazingo* `VoidedByCurseLock` ve mekanik `cleansed_from_owner_id` engelinin kaldırılması; `ITradeObligationQuery` enjeksiyonu yasak | HIGH (NGO özel önizleme — bu modülde kullanılmaz) / LOW (saf C# — bu modülün kullandığı kısım) |

## GDD Requirements

| TR-ID | Requirement | ADR Coverage |
| :--- | :--- | :--- |
| TR-char-001 | Lobi başlangıç cinsiyeti (MatchInit) ve gender_curse_combat_penalty = -5 (pending_next_combat_penalty) | ADR-0001 ✅ |
| TR-char-002 | Doğrudan InDiscard Irk/Sınıf değişimi/terki, Yarım Kan/Süper Munchkin, Ork lanet iptali ve Takma Sakal | ADR-0001 ✅ |
| TR-char-003 | Yuvalar + extra_hand_slots_bonus, atomik SwapEquippedItem, aktif base_big_item_limit = 1 ve sınırsız 90° InBackpack | ADR-0001 ✅ |
| TR-char-004 | Hamal (ActiveEmpty/ActiveCarryingLocked) ve Hile (CheatEquipped) yaşam döngüsü ve kısıt kuralları | ADR-0001 ✅ |
| TR-char-005 | item_enhancer transferi, Lanetli Zamazingo kilit/temizliği (mekanik geri-takas engeli yok), Bumerançer ve 120s seçim duraklatması | ADR-0001, ADR-0007 ✅ |

## Definition of Done

- Every story implemented, reviewed and closed with `/story-done`
- Every acceptance criterion of design/gdd/character-equipment.md verified (10 criteria: 9 automated NUnit, 1 visual)
- Logic and Integration stories have passing tests in the test root (`unity-game/Assets/Tests/EditMode/`, Core suite `< 1 s` without PlayMode)
- Visual/Feel and UI stories have retained screenshots in `production/qa/evidence/`
  (a lead sign-off too for Visual/Feel)
- Zero violations of the Core Layer rules in `docs/architecture/control-manifest.md` (Manifest Version 2026-12-17)

## Stories

| # | Story | Type | Status | ADR |
| :--- | :--- | :--- | :--- | :--- |
| 001 | [Karakter Kimliği (Cinsiyet, Irk/Sınıf, Yarım Kan/Süper Munchkin, Ork & Takma Sakal)](story-001-character-identity-race-class.md) | Logic | Complete | ADR-0001 |
| 002 | [Ekipman Yuvaları, Atomik SwapEquippedItem, Üst-Yuvalar & Sınırsız 90° InBackpack](story-002-equipment-slots-big-limit-backpack.md) | Logic | Complete | ADR-0001 |
| 003 | [Hamal (Hireling), Hile (Cheat!) Yaşam Döngüsü & total_gear_bonus Hesabı](story-003-hireling-cheat-total-gear-bonus.md) | Logic | Complete | ADR-0001 |
| 004 | [item_enhancer Transferi, Lanetli Zamazingo Kilidi/Temizliği, Bumerançer & Ölüm Yağması / 120s AFK Entegrasyonu](story-004-cursed-thingy-boomerang-death-afk.md) | Integration | Complete | ADR-0001, ADR-0004, ADR-0007 |
| 005 | [Dik Equipped vs 90° Yatay InBackpack, Hamal/Hile Rozetleri & HUD Bonus Senkronu](story-005-equipment-orientation-badges-hud-sync.md) | Visual/Feel | Ready | ADR-0001 |
