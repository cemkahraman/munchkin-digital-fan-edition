# Çapraz GDD İnceleme Raporu — Munchkin PC

- **Date:** 2026-12-15
- **GDDs Reviewed:** 5 of 5 present
- **Not read:** none
- **Focus:** full (Phase 2 Consistency + Phase 3 Design Holism + Phase 4 Cross-System Scenarios)
- **Systems Covered:** `card-deck-engine.md`, `multiplayer-lobby-sync.md`, `turn-state-machine.md`, `character-equipment.md`, `combat-bribery.md`
- **Verdict:** FAIL

> **Kapsam & Kaynak Şeffaflığı Notu:** [game-brief.md](file:///c:/Users/user/Desktop/Developer/Munchkin%20PC/design/game-brief.md), [systems-index.md](file:///c:/Users/user/Desktop/Developer/Munchkin%20PC/design/gdd/systems-index.md) ve [entities.yaml](file:///c:/Users/user/Desktop/Developer/Munchkin%20PC/design/registry/entities.yaml) (`48` kayıt) doğrulandı. Bağımsız `design/gdd/game-pillars.md` henüz mevcut olmadığından sütun kontrolü `game-brief.md` ve GDD başlıklarındaki `Implements Pillar` satırlarına göre yapıldı; `docs/engine-reference/` mevcut olmadığından Unity `6000.6.11f1` SDK API'leri doğrulanamadı (`NOT SOURCEABLE`).

---

## 1. Tutarlılık Sorunları (Consistency Issues — Faz 2)

### Blocking (Mimari Öncesi Çözülmeli)

1. 🔴 **Kopma Duraklatmasında `after_escape_roll` (`10.0 sn`) Sıfırlaması & Savaş İçi Lanet Duraklatması Çelişkisi**
   - `combat-bribery.md` (`L80`, `Edge Cases` `L259`, `Tuning Knobs` `L298`, `AC #8(b)` `L370`): Bağlantı kopmasında (`TurnPaused` / `PausedReconnectWait`) tamamlanmamış `150 ms` çekişme tamponu iptal edilir ve dönüşte **hem `PostCombatWindow8s` (`8.0 sn`) hem de `after_escape_roll` (`10.0 sn`) sıfırdan yeniden başlar**; savaş içi lanet zorunlu seçiminde ise (`character-equipment.md` `L199`, `L204`) sayaçlar kaldığı milisaniyede donup kaldığı yerden devam eder.
   - `turn-state-machine.md` (`Detailed Rules #5` `L55`, `States Table` `L79`): Yalnızca `PostCombatWindow8s` (`8.0 sn`) sıfırlanır; diğer tüm faz ve alt durumlar kaldığı yerden devam eder (`after_escape_roll` istisnası ve savaş içi lanet duraklatması tanımlı değildir). `multiplayer-lobby-sync.md` (`Edge Cases` `L162`, `AC #6` `L234`) de yalnızca `8.0 sn` sıfırlamasını doğrular (kendi `Dependencies` `L186` ve `Cross-References` `L214` satırlarıyla iç çelişki oluşturur).
   - **Gereken değişiklik:** Üç belgede (`combat-bribery.md`, `turn-state-machine.md`, `multiplayer-lobby-sync.md`) kopma sonrası `8.0 sn` / `10.0 sn` sayaç davranışı ve savaş içi lanet duraklatması tek tutarlı kuralda eşitlenmelidir.

2. 🔴 **`PostCombatWindow8s` `t = 8.000` / `150 ms` Sınır Çelişkisi & `post_combat_window_sec` Aralık Uyuşmazlığı**
   - `card-deck-engine.md` (`Formula 4` `L157–L171`, `AC #8` `L265`): `post_combat_window_sec ∈ [5.0, 15.0]` sn (`0.0–15.0` sn çıktı); kabul şartı ham sunucu saatinde sıkı `window_remaining_sec > 0.0` şeklindedir (`t = 8.000` sn / `t = 128.00` sn doğrudan reddedilir).
   - `multiplayer-lobby-sync.md` (`Formula 1` `L95–L105`, `AC #4` `L230`): `post_combat_window_sec` aralığını `8.0–8.0` ve `compensated_reaction_ms` çıktısını `[0, 8000]` ms'ye kilitler.
   - **Çelişki:** Yerel Host (`0 ms` RTT) `t = 7.95 sn`'de (`127.95 sn`) bastığında, gerçekte daha erken (`7.94 sn`) basan uzak oyuncunun (`half_rtt = 60 ms`) paketi `t = 8.00`–`8.01 sn`'de ulaşırsa `card-deck-engine.md` `window_remaining_sec > 0.0` şartıyla reddederken `compensated_reaction_ms = 7940 ms < 7950 ms` uzak oyuncuyu kazanan sayar — son `150 ms` içinde Host eşitliği bozulur.
   - **Gereken değişiklik:** `multiplayer-lobby-sync.md` `Formula 1` aralığını `5.0–15.0` sn (`0–post_combat_window_sec * 1000`) yapın; iki GDD'de `150 ms` çekişme tamponunun `t = 8.000` sınırına taşan paketleri (`compensated_reaction_ms < post_combat_window_sec * 1000` koşuluyla) kabul edip etmeyeceğini kesinleştirin.

3. 🔴 **Savaş İçi Cinsiyet Lanetinde `pending_next_combat_penalty = -5` Zamanlaması Çelişkisi**
   - `character-equipment.md` (`Edge Cases` `L203`, `AC #6(b)` `L280`): Savaş ortasında oynanan cinsiyet lanetinden doğan `-5` cezasını **"sonraki savaş cezası"** olarak `pending_next_combat_penalty` bayrağına kaydeder ve *"sonraki savaş sonuna kadar saklar"*.
   - `combat-bribery.md` (`L38`, `L70`, `Formula 1` `L138`/`L145`/`L149`, `AC #1(c)` `L349`): `player_combat_power` bu bayrağı anlık olarak okur ve `CombatCleanup` **mevcut savaşın her çıkış yolunda** `0`'a sıfırlar.
   - **Gereken değişiklik:** Savaş ortasında oynanan cinsiyet lanetinin mevcut savaşa mı etki edip bu savaşta tüketileceği, yoksa bir sonraki savaşa mı erteleneceği (`pending_next_combat_penalty` vs `active_combat_penalty`) iki GDD'de eşitlenmelidir.

4. 🔴 **`total_gear_bonus` → `player_combat_power` Aralık Uyumsuzluğu & Aritmetik Hata**
   - `character-equipment.md` (`Formula 1` `L133`, `AC #6` `L280`): `total_gear_bonus` yapay üst sınır olmadan (**unclamped**, teorik `-150..+301`) hesaplanır ve AC #6 yapay `+45` tavanının uygulanmamasını test eder.
   - `combat-bribery.md` (`Formula 1` `L144–L152` & `Formula 3` `L183`) ve `entities.yaml` (`L143`): Girdiyi `-10–45` ile sınırlar ve kendi tablosundaki tipik sayılarla bile aritmetik hata taşır — yardımcıyla min `(1 - 10 - 5) + (1 - 10 - 5) - 20 = -48` (`-39` değil), maks `(9 + 45) + (9 + 45) + 30 = +138` (`+110` değil); unclamped ile teorik aralık `-328..+650` olur.
   - **Gereken değişiklik:** `combat-bribery.md` Formül 1/3 ve `entities.yaml` çıktı aralıklarını unclamped + doğru tipik aritmetik (`-48..+138` tipik, yapay clamp yok) olarak düzeltin.

5. 🔴 **`max_rtt_compensation_ms` Kayıt Defterinde Yok & `contention_window_ms` Yanlış Sahiplik**
   - `multiplayer-lobby-sync.md` (`Formula 1` `L95`, `L102`) ve `combat-bribery.md` (`Tuning Knobs` `L302`) `max_rtt_compensation_ms` sabitine referans verir, ancak bu sabit `design/registry/entities.yaml` içinde tanımlı değildir.
   - Ayrıca `combat-bribery.md` (`L302`), `card-deck-engine.md` (`Formula 4` `L167`) ve `entities.yaml` (`L219–L225`) sahipliğindeki `contention_window_ms = 150` sabitini `multiplayer-lobby-sync.md`'ye atfeder.
   - **Gereken değişiklik:** İki sabiti tek kaynak (`contention_window_ms = 150`) olarak birleştirin veya `max_rtt_compensation_ms` sabitini `entities.yaml`'a ekleyip `combat-bribery.md` `L302` sahipliğini düzeltin.

### Warnings (Çözülmeli, Engelleyici Değil)

- ⚠️ **Bağımlılık Asimetrileri (2a):**
  - `character-equipment.md` (`L105`, `L219–L220`, `L257`) `multiplayer-lobby-sync.md`'yi Soft Upstream (`MatchInit` cinsiyeti) listeler; `multiplayer-lobby-sync.md` ve `systems-index.md` `#4` satırı bunu listelemez (`#4` satırı `1, 3` yerine `1, 2, 3` olmalı; ayrıca `character-equipment.md` `L254` "4 alt sistem" yerine `5` alt sistem demelidir).
  - `multiplayer-lobby-sync.md` (`L187–L189`, `L215–L217`) `#6 delayed-trade.md`, `#8 tabletop-presentation-vfx.md`, `#9 ai-bot-engine.md` ve `#10 tabletop-audio-sfx.md`'yi Downstream listeler; `systems-index.md` bu 4 sistemin hiçbirinde `#2`'yi göstermez.
  - `turn-state-machine.md` (`Visual/Audio` `L217`, `Cross-References` `L243`) `tabletop-audio-sfx.md` (#10) yayınını yazar ama kendi `Interactions`/`Dependencies` listesinde ve `systems-index.md` `#10` satırında yer almaz (`character-equipment.md` `L229`'daki `#10` bağımlılığı da `systems-index.md` `#10` satırında eksiktir).
- ⚠️ **`turn-state-machine.md` İçi `Charity` Eşya Satışı Çelişkisi:** `L39` `Charity` fazında eşya satışına izin verirken `L99` ve `L211` satışı yalnızca `StartOfTurnPrep` ve `PostActionAndTradeGate` fazlarıyla sınırlar.
- ⚠️ **`InBackpack → InHand` Ele Alma Kısıt Farkı:** `card-deck-engine.md` (`L68`, `L184`, `L229`, `AC #11` `L271`) yalnızca el sınırını (`< 5` / Cüce `< 6`) kontrol eder; `character-equipment.md` (`Formula 4` `L176`, `L207`, `AC #7` `L282`) ise ayrıca `is_own_turn`, izinli faz (`StartOfTurnPrep`/`PostActionAndTradeGate`, `Charity` hariç), `not in_combat` ve `not is_dead_awaiting_respawn` şartlarını zorunlu kılar.
- ⚠️ **Çapraz Sistem Olay Adı Çatışması:** `card-deck-engine.md` (`L217`) `OnPostCombatWindowOpened` adını kullanırken `combat-bribery.md` (`L311`) aynı olay için `OnPostCombatWindowStarted` adını kullanır.
- ⚠️ **Bayat Durum Etiketleri, Kısa İfadeler ve Tuning Aralık Farkları:**
  - 5 GDD'nin tamamında bayat `[Provisional]` / `In Review` etiketleri kalmıştır (ör. `#4` ve `#5` dahil); `card-deck-engine.md` `L277` `Open Questions` hedefi hâlâ *"MVP #3/#5 tasarımından önce"* yazar.
  - `turn-state-machine.md` (`L97`, `L141`, `L233`, `L239`, `L253–254`), `character-equipment.md` (`L106`, `L270`) ve `combat-bribery.md` (`L147`, `L274`, `L297`) içinde yer yer eski "`9.` seviye Elf yasağı" kısa ifadesi kalmıştır (`level + |active_monsters| >= 10` ile hizalanmalı).
  - `turn-state-machine.md` (`L49–L50`, `AC #7` `L262`) `DeathLooting` tanımı `Half-Breed`/`Super Munchkin` korunumu, `Cheat!` ıskartası ve `Hireling` yağmasını içermez (`character-equipment.md` `L208`, `AC #8` `L284` daha kapsamlıdır).
  - `combat-bribery.md` içinde `Formula` değişken aralıkları ile `Tuning Knobs` güvenli aralıkları arasında farklar vardır (`min_monster_combat_power`: `1–1` vs `1–3`; `base_escape_target`: `5–5` vs `4–6`; `gender_curse_combat_penalty`: `-5–0` vs `-7` ila `-3`; `monster_combat_power` teorik `+385` vs `140`; `resolved_treasure_split` üst sınırı `0–15` vs `60`), ayrıca `turn-state-machine.md` `Formula 2` `level_delta` üst sınırı `+3` iken çoklu canavar savaşında `+4..+12` olabilir; `multiplayer-lobby-sync.md` (`L151–L153`) bant genişliği sabitleri ve `player_count` sınırları `entities.yaml`'da kayıtlı değildir; `card-deck-engine.md` `#1–#4` GDD'lerde `## Tuning Knobs` bölümü yoktur (`standard` seviyede advisory).

---

## 2. Oyun Tasarımı Bütünselliği Sorunları (Game Design Issues — Faz 3)

### Blocking (Sömürü / Çekirdek Döngü Kırılmaları)

1. 🔴 **`PostCombatWindow8s` Öz-Kilitleme Sömürüsü ("Self-Buff Lockout")**
   - **İlgili GDD'ler:** `card-deck-engine.md` (`L50`, `Table 2` `L79–L80`), `combat-bribery.md` (`L59–L63`)
   - **Sorun:** `PostCombatWindow8s` (`8.0 sn`) `timing_window ∈ {post_combat_window, any_combat}` olan tüm kartlara açıktır ve ilk kabul edilen yasal kartla pencereyi tek karta kilitler (`PostCombatLockedSingle`). `combat-bribery.md` `L63` kural 3 gereği *"oyuncular hâlâ kazanıyorsa yeni `8.0 sn` açılmadan doğrudan `VictoryResolution`'a geçilir."* Bu yüzden **savaşı kazanmakta olan savaş sahibi veya yardımcısı**, `PostCombatWindow8s` açılır açılmaz (`t = 0.01 sn`) kendi tarafına önemsiz bir `+2` `any_combat` iksiri oynayıp global tek-kart kilidini tüketebilir ve rakiplerin *Wandering Monster* / canavar güçlendirici oynamasını %100 engelleyerek anında Seviye 10 zaferi alabilir.
   - **Tasarım Seçenekleri:** (A) `PostCombatWindow8s` içinde savaş sahibi ve yardımcının kendi tarafını güçlendiren (sonucu değiştirmeyen) kart oynamasını yasaklayın — yalnızca rakip müdahalesi veya canavarı/savaş sonucunu değiştiren hamleler kabul edilsin; veya (B) tek-kart kilidi yalnızca canavar tarafına / savaşı bozmaya yönelik kartlarda kapansın.

2. 🔴 **"Truva Atı Yardımcı" Sömürüsü (`0` Hazine Teklifi + Anında `HelperBailoutEscape` + `max_active_helpers = 1`)**
   - **İlgili GDD'ler:** `combat-bribery.md` (`L44–L49`, `L74–L75`, `L116`)
   - **Sorun:** Bir savaşta tüm savaş boyunca toplam yalnızca `1` yardımcı kararlaştırılabilir (yardımcı *Bireysel İhanet Kaçışı* ile ayrılsa veya ölse bile yeni yardımcı alınamaz) ve yardımcı `ActiveCombatFIFO` içinde istediği an (kazanırken bile) `HelperBailoutEscape` başlatabilir. Savaş sahibinin kaybetmesini isteyen bir rakip `0` hazine teklifiyle tek yardımcı slotunu kapıp 1 saniye sonra `HelperBailoutEscape` (veya *Hamal* fedası / *Görünmezlik İksiri*) ile savaştan ayrılabilir; savaş sahibi artık yeni yardımcı alamadığı için canavar(lar)la baş başa bırakılır.
   - **Tasarım Seçenekleri:** (A) Yardımcı `HelperBailoutEscape` ile ayrıldığında `max_active_helpers` kilidini yeniden açın (sahip yeni yardımcı alabilsin); veya (B) `HelperBailoutEscape`'i yalnızca oyuncular yenilgiye düştüğünde (veya en az bir rakip müdahalesinden sonra) açın; veya (C) klasik Munchkin'deki gibi yardımcının tek taraflı çekilmesini ve kazanırken gönüllü kaçışı kaldırın.

### Warnings (Tasarım Kararı Gerektirir)

- ⚠️ **Sınırsız `InHand → 90° InBackpack` (Büyük Eşya + `Charity` Kullanımı + Geri Alma) Kaynaklı `Charity` Yakalama Zayıflaması & Ekonomi Şişmesi:** `character-equipment.md` (`L46`, `L109`, `L205`) ve `card-deck-engine.md` (`L68`, `L184`) sınırsız pasif eşya (Büyük dahil) indirmeye, `Charity`'de kullanmaya ve ele geri almaya izin verir. Lider oyuncu `Charity`'de en düşük seviyeliye `0` kart verebilir, küçük altın eşyalarını kayıpsız `1000g` satışı için biriktirebilir ve `5` kartlık elini %100 Door sabotaj kartıyla doldurabilir; `DeathLooting`'in en yüksek seviyeliye ilk seçim vermesiyle birleşince runaway-leader eğilimi güçlenir. *(Not: `90° InBackpack` bilinçli bir PC UX kolaylığı olduğundan `Charity`'de `InHand → InBackpack` indirmeyi kapatmak veya `InBackpack` Büyük eşya sınırı koymak önerilir.)*
- ⚠️ **Zirve Savaşta Bilişsel Aşırı Yüklenme (`6–7` Eşzamanlı Karar Kanalı > `4` Eşiği):** Aktif savaşta güç hesabı + açık artırma/`RenegotiationOpen` + gerçek zamanlı FIFO kartlar + pas/`8.0 sn` `150 ms` refleks yarışı + zorunlu lanet kesintisi + `10.0 sn` kaçış tepkisi + sohbet aynı anda çakışır. `Open Bribery` / `RenegotiationOpen` ve `PostCombatWindow8s` UI akışlarının net ayrıştırılması önerilir.
- ⚠️ **Kopmada `8.0 sn` / `10.0 sn` Sayaç Sıfırlaması ("Taktiksel Fiş Çekme") & Lanet Seçiminde Auto-Timeout Eksikliği:** `character-equipment.md` (`L35`) insan oyuncunun savaş içi lanet seçiminde auto-timeout olmadan beklemesi AFK kilitlenmesine açıktır; `combat-bribery.md` (`L80`) kopmada sayaçların sıfırdan başlaması taktiksel kopma istismarına açıktır (arkadaş grubu için düşük riskli olsa da savaş başına 1 sıfırlama sınırı veya opsiyonel sunucu zaman aşımı değerlendirilebilir).
- ⚠️ **Kazanırken Gönüllü Kaçış ("Bait-and-Flee") & `1`-Hazine Sahip Seçimi ("Yemle ve Aç Bırak"):** Savaş sahibi, yardımcının one-shot kartlarını harcattıktan sonra kazanırken kaçış başlatabilir; `1-1` anlaşmada hazine `1`'e düştüğünde tüm kararın sahibe kalması ve `step_reduce_higher` eşitlik kesintisinin yardımcıdan yapılması yardımcıyı `0` hazineye düşürebilir.
- ⚠️ **Lv-8 `Elf` + Orta Seviye Sahip + Eklenen `2.` Canavar & Zorluk Eğrisi Uçları:** `turn-state-machine.md` Lv-8 Elf + Lv-9 sahip `SharedVictory` kuralını tanımlar; ancak Lv-8 Elf + Lv-5 sahip savaşında rakipler `2.` canavarı eklerse Elf tek başına Lv 10 olup başkasının turunda oyunu kazanır (rakipleri `Wandering Monster` atmaktan caydırır). Orta oyunda (`Lv 4–7`) lider tüm tekil canavarları (`<= 20`) tek başına ezdiği için `Open Bribery` ölü bölgesi oluşur; geç oyunda ise `6` oyuncuda "Yengeç Sepeti", `3` oyuncuda durdurulamaz lider riski artar. Ayrıca `player_combat_power` için alt sınır yoktur (`-48`'e inebilir).
- ⚠️ **Eksik Resmi `game-pillars.md` & 4 GDD'de Eksik `## Player Fantasy`:** Yalnızca `combat-bribery.md` resmi `## Player Fantasy` bölümüne sahiptir (`standard` seviyede advisory); resmi Anti-Sütunlar içeren `game-pillars.md` henüz yazılmamıştır. Ayrıca `TempBotControlled` botlarının `Open Bribery` / `RenegotiationOpen` / `PostCombatWindow8s` karar mantığı MVP kapsamı dışında (`#9 AI Bot`, Alpha) kaldığından geçici bot devrinde bot davranış çerçevesi netleştirilmelidir.

---

## 3. Çapraz Sistem Senaryo Sorunları (Cross-System Scenario Issues — Faz 4)

**Yürütülen 4 Senaryo:**
1. *Seviye 9→10 Zafer Anında `PostCombatWindow8s` Öz-Kilitleme & Son `150 ms` Yarışı* (`Turn`, `Combat`, `Card & Deck`, `Multiplayer`)
2. *`0` Hazine Teklifi + Anında `HelperBailoutEscape` ("Truva Atı Yardımcı")* (`Combat`, `Character`, `Turn`, `Card & Deck`)
3. *Savaş Ortasında Rakip Laneti (Cüce Kaybı + Cinsiyet Laneti) + `10.0 sn` Kaçışta Kopma* (`Card & Deck`, `Character`, `Combat`, `Multiplayer`, `Turn`)
4. *`Charity` Fazında Sınırsız `InHand → 90° InBackpack`, Eşya Satışı ve `1000g` Tırmanışı* (`Turn`, `Character`, `Card & Deck`)

### Blockers
- 🔴 **Senaryo 1 — `Combat` + `Card & Deck` + `Multiplayer`:** Adım 2'de savaş sahibinin `+2` `any_combat` ile `PostCombatLockedSingle` öz-kilitlemesi (`PostCombatWindow8s` sömürüsü) ve `t = 7.95 sn` Host vs `t = 8.00 sn` (`half_rtt = 60 ms`) uzak oyuncu yarışında `window_remaining_sec > 0.0` ile `compensated_reaction_ms` çelişkisi.
- 🔴 **Senaryo 2 — `Combat` + `Character`:** `0` hazine teklifi + anında `HelperBailoutEscape` ile `max_active_helpers = 1` kilidinin tek taraflı yakılması ve savaş sahibinin yeni yardımcı alamaması.
- 🔴 **Senaryo 3 — `Character` + `Combat` + `Turn` + `Multiplayer`:** Savaş ortası cinsiyet lanetinde `pending_next_combat_penalty` mevcut savaşta mı yoksa sonraki savaşta mı tüketileceği çelişkisi; `after_escape_roll` (`10.0 sn`) kopmasında `Combat` (sıfırla) vs `Turn` (kaldığı yerden devam) çelişkisi.

### Warnings
- ⚠️ **Senaryo 3 — `Character` + `Turn`:** Savaş ortası Cüce lanet seçiminde `TurnPaused` durum geçişi eksikliği ve insan auto-timeout olmaması.
- ⚠️ **Senaryo 4 — `Turn` + `Character` + `Card & Deck`:** `Charity`'de satış iç çelişkisi (`L39` vs `L99/L211`) ve `Charity`'de sınırsız `InHand → InBackpack` ile yakalama mekaniğinin zayıflaması.

---

## 4. Revizyon İçin İşaretlenen GDD'ler (GDDs Flagged for Revision)

| GDD | Sebep | Tür | Öncelik |
| :--- | :--- | :--- | :--- |
| `combat-bribery.md` | `PostCombatWindow8s` öz-kilitleme sömürüsü; Truva Atı `HelperBailoutEscape`; cinsiyet laneti zamanlaması; Formül 1/3 aritmetik hatası (`-39..110`) & unclamped; `contention_window_ms` sahipliği | Tutarlılık + Tasarım | **Blocking** |
| `card-deck-engine.md` | `PostCombatWindow8s` öz-kilitleme kuralı; `t = 8.000` / `150 ms` sınır çelişkisi; `InBackpack` ele alma kısıtları; olay adı & bayat etiketler | Tutarlılık + Tasarım | **Blocking** |
| `multiplayer-lobby-sync.md` | `post_combat_window_sec` (`8.0–8.0` vs `5.0–15.0`) & `t = 8.000` sınırı; `max_rtt_compensation_ms` kaydı; `10.0 sn` kopma senkronu; `#4` bağımlılık eksikliği | Tutarlılık | **Blocking** |
| `turn-state-machine.md` | `TurnPaused` `10.0 sn` kopma sıfırlaması ve savaş içi lanet duraklatması çelişkisi; `Charity` satış çelişkisi (`L39` vs `L99/L211`) | Tutarlılık | **Blocking** |
| `character-equipment.md` | Savaş ortası cinsiyet laneti zamanlaması (`L203` vs `Combat`); `Charity` + `InBackpack` yakalama uyarısı; insan auto-timeout uyarısı | Tutarlılık + Tasarım | **Blocking** |

---

## Verdict: FAIL

### Yeniden Çalıştırmadan Önce Gereken Aksiyonlar
1. `PostCombatWindow8s` tek-kart kilidine öz-kilitleme koruması ekleyin (`card-deck-engine.md`, `combat-bribery.md`).
2. `HelperBailoutEscape` + `max_active_helpers = 1` Truva Atı sömürüsünü kapatın (`combat-bribery.md`).
3. `t = 8.000` / `150 ms` sınırını, `post_combat_window_sec` aralığını (`5.0–15.0`) ve `contention_window_ms` / `max_rtt_compensation_ms` sahipliğini eşitleyin (`card-deck-engine.md`, `multiplayer-lobby-sync.md`, `combat-bribery.md`, `entities.yaml`).
4. `after_escape_roll` (`10.0 sn`) kopma kuralını ve savaş içi lanet duraklatmasını `turn-state-machine.md`, `multiplayer-lobby-sync.md` ve `combat-bribery.md` arasında eşitleyin.
5. Savaş ortası cinsiyet lanetinin (`pending_next_combat_penalty = -5`) mevcut savaşa mı sonraki savaşa mı uygulanacağını `character-equipment.md` ve `combat-bribery.md` içinde netleştirin.
6. `player_combat_power` aritmetik/unclamped aralığını düzeltin (`combat-bribery.md`, `entities.yaml`).


---

## Yeniden İnceleme Güncellemesi (2026-12-15 — 0 Blocking · Verdict: CONCERNS)

Tüm 7 önceki engelleyici madde ile yeniden incelemede yakalanan 2 cerrahi engelleyici (`B1`, `B2`) ve `W1–W5` tutarlılık temizlikleri kullanıcı kararlarıyla uygulanıp doğrulandı:

- **B1 Çözüldü (`anytime` zamanlama penceresi):** `card-deck-engine.md` (`L46`, `Tablo 2`), `combat-bribery.md` (`L265`) ve `systems-index.md` (`L75`) içinde genel lanetler/her an oynanabilen kartlar için `anytime` eklendi (`NormalTurnFIFO` ve `ActiveCombatFIFO` içinde yasal; savaş dışı rakip turunda da oynanabilir).
- **B2 Çözüldü (`PostCombatWindow8s` yalnızca `post_combat_window` + öz-kilitleme yasağı):** `card-deck-engine.md` (`L50`, `Tablo 2`, `L92`, `L203`, `L241`, `L278`) ve `combat-bribery.md` (`L11`, `L17`, `L59`, `L61–62`, `L89`, `L101`, `L251`, `AC #3`) içinde `8.0` sn penceresinde yalnızca `post_combat_window` kartları (*Öğle Arası*, *Beklenmedik Duvar*, *Arkadaşlık İksiri*, *Papağana Dönüştür* vb.) kabul edilir; canavar güçlendiriciler/`any_combat` kartları ve genel `anytime` lanetler oynanamaz, kazanan sahip/yardımcı pencereyi kilitleyemez.
- **W1–W5 Temizlikleri Tamamlandı:** `multiplayer-lobby-sync.md` `Interactions` tablosuna `#5 Combat` satırı eklendi (`W1`); `combat-bribery.md` L273 `In Review` etiketi temizlendi (`W2`); `card-deck-engine.md` & `character-equipment.md` `InBackpack` tablolarına yeni sahip çıkışları eklendi (`W3`); `character-equipment.md` `L34` `KickOpenTheDoor` anlık Irk/Sınıf oynanması `turn-state-machine.md` `L36` ile eşitlendi (`W4`); `entities.yaml` `referenced_by`, `has_helper` ve `total_gear_bonus` notları tamamlandı (`W5`).
- **Kalan Uyarılar (Engelleyici Değil — Sonraki Aşamalar):** `#7 Gold Selling & Charity` yazılırken `InHand` içindeki `gold_value > 0` (özellikle `one_shot`) satış kuralı netleştirilecek; `#8 2.5D Tabletop` yazılırken `OnPostCombatWindowOpened`/`Locked` tek yayıncı netliği ve bilişsel yük UX'i düzenlenecek; `95` Kapı kartı PDF'i geldiğinde güç eğrisi ve 6 kişilik Hazine deste çevrimi doğrulanacak; mimari öncesi kısa bir `design/gdd/game-pillars.md` eklenecek.

- **Güncel Karar (Verdict):** **CONCERNS (0 Blocking — Mimari / `#6 delayed-trade` için hazır)**