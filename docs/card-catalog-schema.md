# Munchkin PC — Kart Kataloğu JSON Şeması (`snake_case`)

> **Yetkili Kaynaklar:** Fiziksel Türkçe baskı kartları ([Munchkin-Hazine-Kart.pdf](file:///c:/Users/user/Desktop/Developer/Munchkin%20PC/Munchkin-Hazine-Kart.pdf), `Munchkin_Kapı_Kart/`, `Munchkin_DeliBalta_Hazine_Kart/`, `Munchkin_DeliBalta_Kapı_Kart/`, [Munchkin_DeliBalta_Kural.pdf](file:///c:/Users/user/Desktop/Developer/Munchkin%20PC/Munchkin_DeliBalta_Kural.pdf)) birincil kaynak; `Munchkin-Digital-Kart-Bilgileri/` CSV dosyaları İngilizce ad / UUID referansı ve kanon kararlar (*Jabberwock*, *Cezbedici Dizlikler*, *Zula!*) için ikincil kaynaktır.

## 1. Dosya Düzeni (`unity-game/Assets/StreamingAssets/Data/Cards/`)

| Dosya | Paket (`expansion_id`) | Deste (`deck_type`) | Kart Tanımı | Fiziksel Kopya (`copy_count` toplamı) |
| :--- | :--- | :--- | :---: | :---: |
| `cards_base_treasure.json` | `base_game` | `treasure` | 72 | **73** |
| `cards_base_door.json` | `base_game` | `door` | 75 | **95** |
| `cards_deli_balta_treasure.json` | `unnatural_axe` | `treasure` | 43 | **44** |
| `cards_deli_balta_door.json` | `unnatural_axe` | `door` | 59 | **64** |
| `catalog_manifest.json` | *(tümü)* | *(meta)* | **249** | **276** |

> **C# DTO Sözleşmesi:** Tüm JSON anahtarları kesinlikle `snake_case` formatındadır (`data_keys: "snake_case"`). Unity C# tarafında doğrudan `JsonUtility` alan adlarını camelCase'e çevirmek yerine **private nested wire-format DTO** veya `Newtonsoft.Json` `SnakeCaseNamingStrategy` kullanılmalıdır. Tüm `card_id` / `art_asset_id` karşılaştırmaları Türkçe `I`/`ı`/`İ` yerelleştirme hatasını önlemek için `StringComparer.Ordinal` ile yapılmalıdır.

---

## 2. Kök Nesne Yapısı (`cards_*.json`)

```json
{
  "schema_version": 1,
  "expansion_id": "base_game",
  "deck_type": "treasure",
  "unique_definitions": 72,
  "total_copies": 73,
  "cards": [ ... ]
}
```

---

## 3. Kart Tanımı (`CardDefinition`) Alan Referansı

| Alan | Tür | Zorunlu | Açıklama / Geçerli Değerler |
| :--- | :--- | :---: | :--- |
| `card_id` | `string` | Evet | Benzersiz `snake_case` kimlik (`base_*` veya `db_*` önekiyle paketler arası çakışmasız) |
| `expansion_id` | `string` | Evet | `"base_game"` \| `"unnatural_axe"` *(ileride yeni paketler için genişletilebilir)* |
| `deck_type` | `string` | Evet | `"treasure"` \| `"door"` |
| `category` | `string` | Evet | `"equipment"` \| `"item_enhancer"` \| `"one_shot"` \| `"go_up_level"` \| `"special"` \| `"monster"` \| `"curse"` \| `"class"` \| `"race"` \| `"enhancer"` |
| `title_tr` | `string` | Evet | Fiziksel Türkçe kart başlığı (`İ` / `ı` tam Türkçe) |
| `english_title` | `string` | Evet | İngilizce orijinal kart adı (görsel/kural eşleme ve `Vorpal Blade` gibi kontroller için) |
| `description_tr` | `string` | Evet | Türkçe kural özeti / açıklama |
| `source_csv_ids` | `string[]` | Evet | Kaynak CSV UUID listesi (`Atıl Kurt İksiri` ve `Yok Ol!` için `[]`) |
| `copy_count` | `int` | Evet | Bu kartın destedeki fiziksel kopya adedi (`>= 1`) |
| `art_asset_id` | `string` | Evet | `Assets/Art/Cards/Illustrations/` altındaki ana PNG adı (uzantısız) |
| `art_asset_variants` | `string[]` | Evet | `copy_count` uzunluğunda dizi; her kopyanın illüstrasyon PNG adı (uzantısız) |
| `timing_window` | `string` | Evet | `"own_turn"` \| `"any_combat"` \| `"post_combat_window"` \| `"after_escape_roll"` \| `"anytime"` \| `"anytime_curse_cancel"` \| `"anytime_exile_cancel"` \| `"immediate_on_draw"` \| `"immediate_on_draw_or_own_turn"` |
| `gold_value` | `int \| null` | Evet | Altın satış değeri (`0` = *Değersiz*, `null` = eşya değil / satılamaz) |
| `slot` | `string` | Evet | `"head"` \| `"armor"` \| `"footwear"` \| `"hand_0"` \| `"hand_1"` \| `"hand_2"` \| `"none"` |
| `overlay_slot` | `string` | Evet | `"none"` \| `"over_head"` (*Şövalye Feneri*) \| `"over_armor"` (*Yağmurluk*) |
| `hand_slot_delta` | `int` | Evet | Varsayılan `0`; *Kolluk Kuvvetleri* için `2` |
| `is_big` | `bool` | Evet | *Büyük* eşya bayrağı (`true` ise Hırsızlık korumalı) |
| `counts_toward_big_limit` | `bool` | Evet | Varsayılan `true`; *İnek Atar 3000* için `false` |
| `usable_from_backpack` | `bool` | Evet | Varsayılan `false`; *Fare Şiş* (`"sadece taşıyor olsan bile"`) için `true` |
| `bonus` | `object` | Evet | `{ "base_bonus": int, "bonus_combine_mode": "sum" \| "max", "conditional_bonuses": [ { "condition_type", "condition_value", "delta", "notes" } ] }` |
| `restrictions` | `object` | Evet | `{ "allowed_classes": [], "forbidden_classes": [], "allowed_races": [], "forbidden_races": [], "required_gender": null \| "male" \| "female" }` |
| `monster_data` | `object \| null` | Evet | Canavar değilse `null`; canavarsa `{ "monster_level", "treasures_reward", "levels_reward", "escape_modifier", "cannot_run_away", "will_not_pursue_level_lte", "bad_stuff_tr", "no_corpse_looting", "transform_to_item" }` |
| `enhancer_data` | `object \| null` | Evet | Geliştirici değilse `null`; `{ "monster_level_delta", "treasure_delta", "item_bonus_delta", "adds_undead_tag", "requires_non_undead", "mutually_exclusive_with" }` |
| `tags` | `object` | Evet | `{ "is_undead": bool, "is_potion": bool, "is_fire": bool, "is_clothing_or_armor": bool, "no_corpse_looting": bool }` |
| `special_handler_id` | `string \| null` | Evet | Özel kural/motor kancası kimliği (yoksa `null`) |
| `effects` | `object[]` | Evet | Atomik efekt kayıtları: `{ "trigger", "target", "action", "value", "notes" }` |
