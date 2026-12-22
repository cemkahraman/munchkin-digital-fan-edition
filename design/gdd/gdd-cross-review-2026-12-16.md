# Holistic Cross-GDD Review — 2026-12-16

> **Initial Verdict**: `FAIL` (`10` Tutarlılık Engelleyicisi + `3` Bütünsel Tasarım Engelleyicisi)
> **Post-Resolution Verdict**: `CONCERNS` (`0` Blocking · `5` MVP GDD'si `Approved` · yalnızca `Provisional` `#6–#10` GDD'leri ve tavsiye uyarıları kaldı)
> **Scope**: `design/game-brief.md`, `design/gdd/game-pillars.md`, `design/gdd/systems-index.md`, `design/registry/entities.yaml`, ve `#1–#5` MVP GDD'leri (`card-deck-engine.md`, `multiplayer-lobby-sync.md`, `turn-state-machine.md`, `character-equipment.md`, `combat-bribery.md`). *Not: `#6–#10` (`Not Started`) hariç tutulmuştur.*
> **Method & Tool Gaps**: `.claude/scripts/registry.sh` ve `.claude/scripts/review-scope.sh` mevcut olmadığından `entities.yaml` ve çapraz referans doğrulaması doğrudan `python` (`yaml.safe_load` + regex taraması) ile yürütüldü. `docs/engine-reference/unity/VERSION.md` henüz oluşturulmadığından motor-spesifik Unity 6 API doğrulaması `NOT SOURCEABLE` olarak işaretlenmiştir.

---

## 1. İncelenen Belgeler

| Belge | İlk Durum | Çözüm Sonrası Durum | Not |
| :--- | :--- | :--- | :--- |
| [game-pillars.md](game-pillars.md) | Eksik | `Approved` (Yeni) | `4` Çekirdek Sütun, `4` Anti-Sütun, `5` kasıtlı masa/PC kuralı |
| [systems-index.md](systems-index.md) | Sürüm/Statü kayması | `Approved` (`#1–#5`) | `#1, #3, #4, #5` UX detayları `#8`'e ertelendi |
| [entities.yaml](../registry/entities.yaml) | `effective_card_bonus` & sabit eksikleri | Güncellendi (`21` formül, `38` sabit) | `mandatory_choice_afk_sec = 120` eklendi |
| [card-deck-engine.md](card-deck-engine.md) | `In Review` | `Approved` | `anytime_exile_cancel`, `item_enhancer`, *Lanetli Zamazingo*, Tuning Knobs |
| [multiplayer-lobby-sync.md](multiplayer-lobby-sync.md) | `In Review` | `Approved` | Bailout ikame yardımcısı, `120` sn AFK oylama kancası |
| [turn-state-machine.md](turn-state-machine.md) | `Draft Complete` | `Approved` | *İlahi Müdahale* + *YOK OL!*, `level_delta = -9–12`, zorla Elf `SoloVictory` |
| [character-equipment.md](character-equipment.md) | `Approved` (Bayat bağlantılar) | `Approved` | `item_enhancer` transferi, *Lanetli Zamazingo* anti-collusion, `120` sn AFK |
| [combat-bribery.md](combat-bribery.md) | `Approved` (Eksik kural senkronu) | `Approved` | Kaybederken kaçış, *Truva Atı* `2` mod, *Cezbedici Dizlikler*, *YOK OL!* |

---

## 2. İlk İncelemede Tespit Edilen Engelleyiciler (`FAIL` — Tamamı Çözüldü)

### A. Çapraz Sistem Tutarlılık Engelleyicileri (Faz 2 — `10/10` Çözüldü)
1. ***YOK OL!* (`anytime_exile_cancel`) Kapsam & Ölüm Kilidi Uyuşmazlığı:** İlk taslaklarda yalnızca `ActiveCombatFIFO` veya tekil noktalar anılıyordu; ölü oyuncuların oynama engeli, kapıdan açılan *İlahi Müdahale* iptali, `PostCombatLockedSingle` içindeki kilit davranış ve `EscapeRollWindow` (`10.0` sn FIFO sıfırlaması) uyumsuzdu.
2. ***Truva Atı* (*Trojan Horse*) İki Modlu Kural Eksikliği:** `combat-bribery.md` kartın sadece tek modunu ele alıyordu; elden canavar ekleyerek 2. savaşa geçme ile canavarsız yalnızca hazineyi iptal edip `VictoryResolution`'a gitme ayrımı belirsizdi.
3. **Gönüllü Kaçış (`Kaçışa Geç`) Kazanırken Açık Kalıyordu:** Eski metinde oyuncunun kazanırken bile gönüllü kaçış seçebileceği izlenimi doğuyordu (*Korkaklık İksiri* gibi kart istisnası olmadan).
4. ***Cezbedici Dizlikler* Hazine Kilidi & Zorla Elf `SoloVictory` Eksikliği:** Zorla katılan yardımcı 2. canavar geldiğinde `RenegotiationOpen`'a açılıyor gibi görünüyordu; ayrıca Seviye 9 Elf zorla yardıma çekilirse (`is_winning_source = false`) tek başına zafer kapısı `turn-state-machine.md` ve `combat-bribery.md`'de eksikti.
5. **`item_enhancer` (*Kıyametin...*) & *Lanetli Zamazingo* Formül/Transfer Çelişkisi:** `effective_card_bonus` `-10–20` aralığında `attached_enhancer_bonus` ve `has_cursed_thingy` sıfırlamasını kapsamıyordu; çalınma/takas/ölüm durumunda geliştiricinin ve lanetin davranışı GDD'ler arasında ayrışıyordu.
6. **`allow_helper_bailout_escape = true` Sonrası Yardımcı Slotu:** Yardımcı gönüllü kaçışla hayatta kaldığında `BriberyOfferState`'in yeniden `OpenForBids`'e açılıp açılmayacağı belirsizdi.
7. **Savaş İçi Lanet Zorunlu Seçiminde Sonsuz Bekleme (Stall) Riski:** Cüce/*Yarım Kan*/*Süper Munchkin* kaybında insan oyuncunun süresiz bekletmesi için AFK güvenlik kilidi yoktu.
8. **Formül Aralıkları & HUD Yuva Gösterimi Kayması:** `turn-state-machine.md` `level_delta` alt sınırı `-5–12` olarak yazılmıştı (*Jabberwock* `-8` sığmıyordu); `character-equipment.md` el yuvalarını `used_hand_slots / 2` olarak sabit gösteriyordu (*Kolluk Kuvvetleri* `+2` ek el uyumsuzdu).
9. **Belge Statüleri, Mutlak Windows Yolları & Kayıt Sayıları:** `card-deck-engine.md`, `multiplayer-lobby-sync.md`, `turn-state-machine.md` henüz `Approved` değildi; `file:///c:/Users/...` bağlantıları taşınabilir değildi ve `entities.yaml` referans/sabit sayıları güncel değildi.
10. **`game-pillars.md` Eksikliği:** `Implements Pillar:` başlıklarının bağlandığı kanonik tasarım pusulası belgesi yoktu ve Cüce-olmayan oyuncular için sınırsız `90° InBackpack` Büyük eşya kuralı kasıtlı istisna olarak belgelenmemişti.

### B. Bütünsel Tasarım Engelleyicileri (Faz 3 — `3/3` Çözüldü)
1. **`PostCombatWindow8s` + *YOK OL!* + *Truva Atı* Yarış & Kilitleme Riski:** Kazanma tarafının kendini kilitleme ihtimali, çift kart etkileşimleri ve kilit tüketimi kuralları netleştirildi.
2. **Sonsuz Geciktirme & Gizli Anlaşma (Collusion) Açıkları:** AFK zorunlu seçim kilidi (`mandatory_choice_afk_sec`) ve *Lanetli Zamazingo* çalınarak temizlenen eşyanın eski sahibine geri verilme açığı kapatıldı.
3. **Kural Netliği / Sütun Çatışması:** Sınırsız `90° InBackpack` Büyük eşya kuralı ile `base_big_item_limit = 1` arasındaki tasarım gerekçesi `game-pillars.md` içinde resmileştirildi.

---

## 3. Yeniden İnceleme & Çözüm Özeti (2026-12-16 — `0` Blocking · Verdict: `CONCERNS`)

Kullanıcı tarafından onaylanan tüm tasarım kararları `8` dosyada uygulandı ve doğrulandı:

1. **`game-pillars.md` Oluşturuldu:** `4` Çekirdek Sütun, `4` Anti-Sütun ve `5` kasıtlı masa/PC istisnası (sınırsız `90° InBackpack` Büyük eşya kısayolu dahil) yazıldı; tüm `#1–#5` GDD başlıkları `Status: Approved` ve `Implements Pillar` ile hizalandı.
2. ***YOK OL!* (`anytime_exile_cancel`):** Tüm canlı pencerelerde (`NormalTurnFIFO`, `ActiveCombatFIFO`, `PostCombatWindow8s`, `PostCombatLockedSingle`, `EscapeRollWindow` — `10.0` sn sıfırlaması — ve kapıdan çekilen *İlahi Müdahale*) oynanabilir; ölü oyuncular (`is_dead_awaiting_respawn == true`) tüm pencerelerden engellenir. Aktif savaştaki canavar(lar)ı sürgün etmek savaşı yaşanmış sayar (`PostActionAndTradeGate`); `PostCombatLockedSingle` içinde iptal edildiğinde kilit tüketilmiş kalır ve `VictoryResolution`'a geçer.
3. ***Truva Atı* (*Trojan Horse*):** `PostCombatWindow8s` penceresinde hazine çekilmeden önce iki modda oynanır: (a) Elden canavarla 1. canavarın hazinesini iptal (`0`), seviye ödülünü koruma ve aktif yardımcı + `-5` ceza korunarak yeni canavara karşı doğrudan `ActiveCombatFIFO` başlatma; (b) Canavarsız olarak 1. canavarın hazinesini iptal (`0`) edip yalnızca seviyelerini kazanma (`VictoryResolution`).
4. **Gönüllü Kaçış & *Cezbedici Dizlikler*:** Gönüllü *"Kaçışa Geç"* yalnızca kaybedilirken (`not is_player_side_winning`) açıktır (kazanırken kaçış sadece kart efektiyle, ör. *Korkaklık İksiri*). *Cezbedici Dizlikler* ile zorla katılan yardımcı `0` hazine (`base_helper_share = 0`) kilidinde kalır (`RenegotiationOpen` açılmaz) ve zorunlu Lv-9 Elf yardımcısı için sahip `is_winning_source = false` / Lv `9` tavanıyla `SoloVictory` açıkça tanınır.
5. **Eşya Geliştirici & *Lanetli Zamazingo*:** `item_enhancer` (*Kıyametin...* `+2`) bağlı eşyayla çalınma/takas/`DeathLooting`'de yeni sahibe geçer, satış/yok olmada birlikte `InDiscard` olur. *Lanetli Zamazingo* (`has_cursed_thingy`) eşya + geliştiriciyi `0`'a indirir (`effective_card_bonus` güncellendi: `-10–26`), çıkarmayı/ele almayı/sırt çantasını/ıskartayı/takası engeller; ölümde veya **çalınmada** otomatik temizlenir ve hırsızın eski sahibine geri takas/hediye etmesini engelleyen `cleansed_from_owner_id` anti-collusion kilidini taşır.
6. **AFK Koruması & Yardımcı Kaçışı İkamesi:** Orta-savaş zorunlu seçimde insan oyuncu `mandatory_choice_afk_sec` (`120` sn) hareketsiz kalırsa diğer bağlı oyunculara salt çoğunluk oylaması (`vote_bot_takeover_passed`) açılır. `allow_helper_bailout_escape == true` iken yardımcı gönüllü kaçışla hayatta kalırsa `BriberyOfferState` yeni bir ikame yardımcı için `OpenForBids` olur (aynı anda hâlâ en fazla `1` yardımcı).
7. **Kayıt & Formül Doğrulamaları:** `entities.yaml` güncellendi (`21` formül, `38` sabit = `59` girdi; `level_delta = -9–12`, `compensated_reaction_ms` tavanı, `mandatory_choice_afk_sec = 120`, `referenced_by` senkronu); `character-equipment.md` içinde `used_hand_slots / (max_hand_slots + extra_hand_slots_bonus)` düzeltildi; tüm çapraz referans bağlantıları taşınabilir göreli yollara çevrildi.

---

## 4. Kalan Engelleyici Olmayan Uyarılar (`CONCERNS`)

- **`#6–#10` Henüz Tasarlanmadı (`[Provisional]`):** `delayed-trade` (`#6`), `gold-selling-charity` (`#7`), `tabletop-presentation-vfx` (`#8`), `ai-bot-players` (`#9`) ve `tabletop-audio-sfx` (`#10`) henüz `Not Started` olduğundan bu sistemlerin downstream kontratları `[Provisional]` etiketlidir (`#9` ileride `#1` ve `#4` ile çift yönlü kontrat kuracaktır).
- **UX Detaylarının `#8`'e Ertelenmesi (`standard` Workflow Tier):** `#1, #3, #4, #5` içindeki masaüstü HUD düzeni, `<= 4–6` token görünüm sınırı, 3 oyunculu kaynak seyrelme denge gözlemi, *Kral Tut* telafi maliyeti okunabilirliği ve *Ork* Lv-8 `+11` aşırı öldürme HUD uyarısı `#8` (`2.5D Tabletop, 3D Dice & VFX`) aşamasına ve `/ux-design` + `/ux-review` akışına devredilmiştir.
- **Kart Kataloğu Bilgi Notu (Kapsam Dışı — Dokunulmadı):**
  - `db_boomdagger` JSON dosyasında `gold_value: 100` (`< 500`) olduğu doğrulandı; sonsuz Altın-Seviye döngüsü riski düşüktür.
  - `cards_base_treasure.json` içindeki `base_kneepads_of_allure` kaydında önemsiz bir tekrar (`forbidden_classes: ['cleric', 'cleric']`) gözlemlendi (yalnızca bilgi notu; kart JSON dosyalarına dokunulmadı).
- **Motor Referansı (`NOT SOURCEABLE`):** `docs/engine-reference/unity/VERSION.md` henüz yazılmadığı için mimari aşama (`/create-architecture`) öncesinde veya sırasında Unity 6 API doğrulaması için `/setup-engine` / referans dokümantasyonu tamamlanmalıdır.
