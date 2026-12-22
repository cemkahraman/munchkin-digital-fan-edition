# Card & Deck Data Engine

> **Status**: Approved
> **Author**: User + Antigravity
> **Last Updated**: 2026-12-16
> **Last Verified**: 2026-12-16
> **Implements Pillar**: Classic Tabletop Munchkin Fidelity & Fair Peer-Equal Online Tabletop

## Summary

**Card & Deck Data Engine**, Munchkin PC'deki modüler kart kataloğunun (`Temel Oyun`: `73` Hazine + `95` Kapı = `168` kart; opsiyonel **Munchkin 2: Deli Balta** ek paketi: `44` Hazine + `64` Kapı = `108` kart; toplam **`276`** kart ve gelecek ek paketlere açık) tek yetkili veri kaynağı ve deste yaşam döngüsü motorudur. Tarafsız `MatchServer` otoritesiyle Host dahil tüm oyunculara %100 eşit gizli el mahremiyeti, deterministik karıştırma, kuşanılmayan kalıcı eşyalar için masada `90°` yan çevrilmiş pasif durum (`InBackpack`), `YOK OL!` (*Annihilation*) için kalıcı **`ExiledFromMatch`** kutu bölgesi, aktif savaşta FIFO ve tüm oyuncular pas geçtikten sonra açılan 8 saniyelik müdahale penceresinde `150 ms` gecikme telafili tek-kart kilidi sağlar. Kart bazlı özel kod gerektirmeden gelecek ek paketlere hazır temel altyapı katmanıdır.

> **Quick reference** — Layer: `Foundation` · Priority: `MVP` · Key deps: `None`

## Overview

**Card & Deck Data Engine**, Munchkin PC'deki tüm Kapı (*Door*) ve Hazine (*Treasure*) kartlarının (`base_game` `73` Hazine + `95` Kapı ve lobi üzerinden açılıp kapatılabilen `unnatural_axe` / *Deli Balta* `44` Hazine + `64` Kapı, ileride eklenecek yeni ek paketler dahil) tek yetkili veri kaynağı ve deste yaşam döngüsü yöneticisidir. Kartların kimliklerini, paket aidiyetini (`expansion_id`), görsel varlık anahtarlarını (`art_asset_id`), kategorilerini (`item_enhancer` *Eşya Geliştirici* dahil), ekipman yuvalarını (`hand_0` *Elsiz(!)* ve üst-yuva `overlay_slot` dahil), *Büyük* eşya ve muafiyet bayraklarını (`counts_toward_big_limit`), sınıf/ırk/cinsiyet kısıtlarını, altın değerlerini, çift kademeli koşullu bonuslarını, efekt kurallarını ve oynanma zamanlama pencerelerini (*kendi turu*, *herhangi bir savaş*, *savaş sonu müdahale penceresi*, *kaçış zarı sonrası*, *her an (`anytime`)*, *lanet engelleme*, *kutuya kaldırma/anında iptal (`anytime_exile_cancel`)*, *çekildiğinde anında (`immediate_on_draw` / `immediate_on_draw_or_own_turn`)*) kart bazlı özel kod gerektirmeden yapılandırılmış veri olarak tanımlar; başlangıç dağıtımı, kart çekme, ıskarta, kalıcı kutuya kaldırma (`ExiledFromMatch`) ve deste yenileme akışlarını gizli el mahremiyetini koruyarak deterministik biçimde yönetir. Oyuncu açısından bu sistem, eldeki bir kartın hangi anda ve kime karşı yasal olarak oynanabileceğinin her zaman net, tutarlı ve kurallara sadık biçimde işlemesini sağlar; Temel Oyun ve Deli Balta destelerinin yanı sıra ilerideki ek paketlerin oyun kurallarını bozmadan sisteme katılmasını mümkün kılar.

## Detailed Design

> *Review note: 2026-12-15 `/design-review` (`lean` modu · `team_size: solo_assisted`) incelemesi tamamlandı ve tüm bulgular uygulandı.*

### Core Rules

1. **Veri Güdümlü Modüler Kart Kataloğu (`CardDefinition`):**
   - Tüm Kapı (*Door*) ve Hazine (*Treasure*) kartları harici `snake_case` JSON veri dosyalarından yüklenir; kart bazlı istatistik, kısıt veya bonus değerleri kod içine sabitlenmez. Maç başlatılırken yalnızca lobide seçili `enabled_expansions` paketlerindeki (`base_game` zorunlu; opsiyonel `unnatural_axe` *Deli Balta* ve ilerideki ek paketler) kartlar aktif destelere dahil edilir ve tüm istemciler seçili paketlerin katalog SHA-256 hash'i ile doğrulanır.
   - **Ortak zorunlu alanlar:** `card_id` (benzersiz kimlik), `expansion_id` (`base_game` | `unnatural_axe` | ...), `title_tr`, `english_title`, `description_tr`, `art_asset_id` (`Munchkin_AllAssets` görsel eşleme anahtarı), `deck_type` (`door` | `treasure`), `category` (`equipment` | `item_enhancer` | `one_shot` | `go_up_level` | `special` | `monster` | `curse` | `class` | `race` | `enhancer`), `copy_count` (destedeki kopya adedi), `timing_window` (tekil `enum`).
   - **Hazine / Eşya ve Eşya Geliştirici alanları:** `bonus` (`base_bonus` + `conditional_bonuses[]` + `bonus_combine_mode`: `sum | max`, varsayılan `sum`), `slot` (`head` | `armor` | `footwear` | `hand_0` *(Elsiz(!), ör. Bumerançer)* | `hand_1` | `hand_2` | `none`), `overlay_slot` (`none` | `over_head` *(Şövalye Feneri)* | `over_armor` *(Yağmurluk)*), `hand_slot_delta` (varsayılan `0`; *Kolluk Kuvvetleri* için `+2`), `is_big` (*Büyük* eşya bayrağı), `counts_toward_big_limit` (varsayılan `true`; *İnek Atar 3000* için `false`), `gold_value` (`0` = *Değersiz*, `null` = eşya değil / satılamaz), `restrictions` (`allowed_classes`, `forbidden_classes`, `allowed_races`, `forbidden_races`, `required_gender`). **`item_enhancer` (*Eşya Geliştirici*, ör. *Kıyametin...*)** yalnızca masada aktif bonus veren bir kalıcı eşyaya kalıcı olarak bağlanır; tek başına oynanamaz, sonradan başka eşyaya taşınamaz; bağlı olduğu eşya **çalınır, takas edilir veya Ölüm Yağması ile başka oyuncuya geçerse geliştirici de eşyayla birlikte yeni sahibine taşınır**; eşya satılır, lanetle yok edilir veya ıskartaya çıkarsa onunla birlikte `InDiscard` olur (*Lanetli Zamazingo* bağlı eşyanın geliştiricisi de dâhil tüm bonusunu `0`'a indirir).
   - **Kapı / Canavar & Etiket alt blokları:** `monster_level`, `treasures_reward`, `levels_reward`, `escape_modifier`, `tags` (`is_undead` *Yaşayan Ölü* — Temel `4` + Deli Balta `4` canavar + çalışma zamanı *Yaşayan Ölü* güçlendiricisi, `is_potion` *İksir*, `is_fire` *Ateş*, `is_clothing_or_armor` *Giysi/Zırh*, `no_corpse_looting` *Bekçi Murtaza*), `bad_stuff_effects[]`.
   - **Lanet Kaynağı Takibi (`curse_origin`):** Uygulanan her lanet `curse_origin` (`kick_open_door` | `player_played` | `card_effect`) etiketi taşır; böylece *Muskalı Takunya* yalnızca `kick_open_door` lanetlerini, *Folyo Şapka* yalnızca `player_played` lanetlerini otomatik engeller.
   - **Efekt modeli (Atomik + İstisna Kancası):** Kart davranışları `{ trigger, conditions[], target, action, value }` atomik veri bloklarıyla tanımlanır. Özel akışlar (ör. *İlahi Müdahale* eş birinciliği, *Hamal*, *Papağana Dönüştür*, *YOK OL!* `ExiledFromMatch` kutuya kaldırma/anlık iptal, *T.C. Zindan Yolları Haritası* yalnızca oynayan oyuncuya üst `3` Kapı kartını gizli gösterme/sıralama, *Kirli Çıkı* çift desteden karma çekim, *Gelmiş Gelmiş* canavarının *Dilek Yüzüğü* ile `+3` Küçük Eşyaya dönüşümü, *Bit Pazarı* anında/kendi turunda oynama ve *Truva Atı* zafer sonrası hazine öncesi müdahale) adlandırılmış bir `special_handler_id` taşır.

2. **Kart Örneği (`CardInstance`), Tarafsız Otorite ve Gizli El Mahremiyeti:**
   - Desteye giren her fiziksel kopya benzersiz bir `instance_id` alır ve herhangi bir anda **yalnızca tek bir bölgede** bulunur. *(İstisna: `Gelmiş Gelmiş` (*Crawling Hand*) gibi dönüşen bir kartın `instance_id`'si korunarak rolü Canavardan Küçük Eşyaya güncellenir.)*
   - Kart konumları ve sahiplik yetkisi yalnızca arka planda çalışan tarafsız kural motorundadır (**`MatchServer`**). **Oyunu başlatan (Host) oyuncu diğer tüm oyuncularla %100 eşittir:** kendi yerel istemcisi de tıpkı uzak oyuncular gibi aynı gizlilik filtresinden geçer; kapalı desteleri, *T.C. Zindan Yolları Haritası* ile yalnızca aktif oyuncunun baktığı üst 3 Kapı kartını veya diğer oyuncuların elindeki kartları göremez ve hiçbir oynanış/öncelik ayrıcalığına sahip değildir.
   - Tüm oyuncu istemcileri (Host oyuncu dahil) diğer oyuncuların elindeki kartların yalnızca **sayısını** görür; `card_id` ve içerik bilgisi yalnızca kartın sahibine (ve aktif takas sırasında takas yapılan tek karşı oyuncuya) iletilir.

3. **Deterministik Deste Yaşam Döngüsü (Sıralı Akış):**
   1. Maç başında tarafsız kural motoru (`MatchServer`) bir `match_seed` oluşturur; `door_deck` ve `treasure_deck` bu seed'den türetilen deterministik karıştırma ile hazırlanır.
   2. Başlangıç dağıtımında her oyuncuya (3–6 kişi) sırayla **4 Kapı** ve **4 Hazine** kartı kapalı olarak (`InHand`) verilir.
   3. Kart çekildiğinde ilgili destenin en üstündeki örnek, çekim kuralına göre açık (`RevealedOnTable`) veya kapalı (`InHand`) bölgeye taşınır.
   4. Çekim anında ilgili deste boşsa, aynı `deck_type` ıskarta yığını (`InDiscard`) `MatchServer` tarafından bir sonraki deterministik `shuffle_counter` adımıyla karıştırılıp yeni deste yapılır. **Kısıt:** Hâlen `InCombat` veya `Resolving` durumunda olan kartlar ıskartaya düşmeden yeniden karıştırmaya dahil edilmez.

4. **Kart Oynama Yasallığı ve İkili Çözüm Sırası:**
   1. Bir oyuncu kart oynama isteği gönderdiğinde `MatchServer` şu 5 kontrolü sırayla doğrular:
      - Oyuncu canlı mı (`not is_dead_awaiting_respawn`)? *(Ölü oyuncu bir sonraki turunun `StartOfTurnPrep` başlangıcına kadar hiçbir kart oynayamaz.)*
      - Kart oyuncunun oynanabilir bölgesinde mi (`InHand` veya masada etkinleştirilebilir eşya)?
      - Mevcut oyun fazı kartın `timing_window` (`own_turn`, `any_combat`, `post_combat_window`, `after_escape_roll`, `anytime`, `anytime_curse_cancel`, `anytime_exile_cancel`, `immediate_on_draw`, `immediate_on_draw_or_own_turn`) değerine izin veriyor mu? *(`immediate_on_draw` yalnızca `KickOpenTheDoor` çekiminde `MatchServer` tarafından otomatik tetiklenir; `immediate_on_draw_or_own_turn` — ör. *Bit Pazarı* — çekildiği anda veya oyuncunun kendi turunda savaş dışında oynanabilir.)*
      - Hedef ve kural kısıtları geçerli mi (sınıf/ırk/cinsiyet, 9. seviyeden 10'a *Seviye Atla* yasağı vb.)?
      - Kart üzerinde engelleyici bir durum veya kilit yok mu?
   2. **Aktif Savaş ve Normal Fazlar (Tarafsız Zaman Damgalı FIFO):** Onaylanan kartlar `MatchServer` üzerinde geliş sırasıyla `Resolving` kuyruğundan çözülür; savaş boyunca oynanan tüm güçlendirmeler, iksirler ve lanetler sırayla uygulanıp etkileri toplanır. *Dilek Yüzüğü* (`anytime_curse_cancel`) hedeflenen laneti iptal eder; **`YOK OL!` (`anytime_exile_cancel`) ise oyunun istenilen her anında** (`NormalTurnFIFO`, Kapıdan yeni açılan *İlahi Müdahale*, `ActiveCombatFIFO`, `PostCombatWindow8s`, `PostCombatLockedSingle` ve `EscapeRollWindow` dâhil — ölü oyuncular hariç) oynanabilir, hedef kartı kalıcı olarak `ExiledFromMatch` (kutu) bölgesine gönderir ve etkisini tamamen iptal eder *(aktif savaştaki canavar(lar)ı kutuya gönderirse savaş yapılmış sayılır — tekrar *Belaya Bulaş*/*Odayı Yağmala* açılmaz, tur `PostActionAndTradeGate`'e geçer)*.
   3. **Son 8 Saniyelik Müdahale Penceresi (`PostCombatWindow8s` — Adil Tek Kart Kilidi):** Savaşta tüm oyuncular *"yapacak bir şeyim kalmadı (pas)"* onayını verdiğinde **8 saniyelik** son müdahale sayacı başlar (**yalnızca `post_combat_window` kartları** kabul edilir — *Öğle Arası*, *Beklenmedik Duvar*, *Arkadaşlık İksiri*, *Papağana Dönüştür / Pollymorph Potion*, *Anlamsız Şiddet*, *Truva Atı* vb.; **canavar güçlendiriciler, iksirler, *Gezgin Canavar* gibi `any_combat` kartları ve genel `anytime` lanetler bu 8 sn pencerede oynanamaz**, bunlar pas öncesi `ActiveCombatFIFO` içinde oynanır; ayrıca **öz-kilitleme koruması:** savaşı kazanmakta olan savaş sahibi ve aktif yardımcı bu pencerede pencereyi kilitleyecek hamle yapamaz). `MatchServer`, ilk yasal istek ulaştıktan sonra kısa bir adil karşılaştırma penceresi (`150 ms` *contention window*) içinde gelen eşzamanlı istekleri gecikme telafili tepki süresine göre kıyaslayarak (Host oyuncuya 0 ms önceliği vermeden) **en erken tek yasal `post_combat_window` kartını** kabul eder, pencereyi **anında kilitler** (`PostCombatLockedSingle`) ve yalnızca o **tek kart** etkisini gösterir. Diğer tüm istekler reddedilir ve sahiplerinin elinde kalır (**istisnalar:** kabul edilen tek kart bir Lanet niteliğindeyse hayattaki bir oyuncu *Dilek Yüzüğü* `anytime_curse_cancel` ile onu iptal edebilir; *YOK OL!* `anytime_exile_cancel` ise yeni oynanan kartın etkisini iptal edip `ExiledFromMatch`'e kaldırabilir). İstemci sayacı `8.0` sn'den `0.0`'a indiğinde yeni yerel/uzak tıklama girişi kapanır; `MatchServer` ise `accepted_card_count == 0` iken `VictoryResolution` kararını kesinleştirmeden önce `contention_window_ms` (`150 ms`, toplam `8.150` sn) son ağ uçuş tamponunu bekler *(bu `150 ms` kuyruğunda yalnızca `compensated_reaction_ms < post_combat_window_sec * 1000` koşulunu sağlayan uçuş hâlindeki uzak paketler yarışa girer; yerel `0 ms` istemcinin `>= 8000 ms` istekleri reddedilir)*.

5. **Yasaklanan İşlemler (Kısıtlar):**
   - Hiçbir oyuncu istemcisi (Host oyuncu dahil) kapalı destedeki veya başka bir oyuncunun `InHand` kart içeriğini (onaylı takas önizlemesi hariç) okuyamaz.
   - Host oyuncuya kart görünürlüğü, kuyruk sırası veya zamanlama konusunda hiçbir ayrıcalık tanınamaz.
   - `timing_window` dışındaki hiçbir kart (oyuncu zorlasa bile) `MatchServer` tarafından kabul edilmez.
   - `post_combat_window` kilidi ilk kabul edilen kartla kapandıktan sonra aynı pencerede ikinci bir kart oynanamaz *(iki istisna: kabul edilen tek kart Lanet ise hayattaki bir oyuncu *Dilek Yüzüğü* / `anytime_curse_cancel` ile onu iptal edebilir; ayrıca `YOK OL!` / `anytime_exile_cancel` kabul edilen kartı iptal edip `ExiledFromMatch`'e kaldırabilir — her iki durumda da kilit harcanmış kalır ve savaş `VictoryResolution`'a geçer)*.
   - `is_dead_awaiting_respawn == true` durumundaki ölü oyuncu, bir sonraki turunun `StartOfTurnPrep` başlangıcında canlanana kadar **hiçbir zamanlama penceresinden** (`own_turn`, `any_combat`, `post_combat_window`, `after_escape_roll`, `anytime`, `anytime_curse_cancel`, `anytime_exile_cancel`) kart oynayamaz.

### States and Transitions

**Tablo 1 — Kart Örneği (`CardInstance`) Yaşam Döngüsü:**

| Durum | Görünürlük | Geçerli Çıkış Geçişleri | Tetikleyici / Koşul |
| :--- | :--- | :--- | :--- |
| `InDeck` | Kimse (tüm oyunculara — Host dahil — kapalı; yalnızca tarafsız `MatchServer`) | `InHand`, `RevealedOnTable` | Başlangıç dağıtımı, Odayı Yağmala, Hazine çekimi (`InHand`); Kapıyı Tekmele (`RevealedOnTable`) |
| `InHand` | Yalnızca Sahip *(+ takasta karşı taraf)* | `Equipped`, `InBackpack`, `Resolving`, `InCombat`, `InHand` (yeni sahip), `InDiscard` | Kuşanma, sırt çantasına indirme, tek kullanımlık/özel/eşya geliştirici kart oynama, *Belaya Bulaş* / *Gezgin Canavar* ile canavar veya savaş güçlendiricisi oynama (`InCombat`), takas/bağış transferi, satış veya bağış ıskartası |
| `RevealedOnTable` | Herkes | `InCombat`, `Resolving`, `Equipped`, `InHand`, `InDiscard`, `ExiledFromMatch` | Kapıdan Canavar çıkması (`InCombat`), Lanet çıkması (`Resolving`), `KickOpenTheDoor` anında Sınıf/Irk oynanması (`Resolving → Equipped`), Sınıf/Irk/Diğer ele alma (`InHand`), *YOK OL!* (`ExiledFromMatch`) |
| `Equipped` | Herkes | `InBackpack`, `InHand` (yeni sahip), `InDiscard`, `ExiledFromMatch` | Ekipman çıkarma, takas/hırsızlık transferi, **Irk/Sınıf değişimi/bırakma (doğrudan `InDiscard`, ele/sırt çantasına dönmez)**, lanet veya ölümle kayıp (`InDiscard`), *YOK OL!* (`ExiledFromMatch`) |
| `InBackpack` *(Masada 90° Yan Çevrilmiş / Pasif — Yalnızca Kalıcı `equipment`)* | Herkes | `Equipped`, `InHand` (aynı sahip: `can_pickup_backpack_item == true` iken; veya takas/hırsızlık/yağma ile yeni sahip), `InBackpack` (yeni sahip), `InDiscard`, `ExiledFromMatch` | Kuşanma; kendi turunda savaş dışında (`StartOfTurnPrep`/`PostActionAndTradeGate`), canlıyken ve el limiti (`< 5` / Cüce `< 6`) dolmamışsa isteğe bağlı ele alma (`one_shot`, `class`, `race` indirilemez); takas/hırsızlık/`DeathLooting`, 1000+ Altın satışı, lanet/kayıp, *YOK OL!* (`ExiledFromMatch`) |
| `InCombat` | Herkes | `InDiscard`, `Equipped` (`Gelmiş Gelmiş` dönüşümü), `ExiledFromMatch` | Savaşın zafer, kaçış veya özel kartla sonuçlanması (`InDiscard`), *Gelmiş Gelmiş* + *Dilek Yüzüğü* ile `+3` eşyaya dönüşüm, *YOK OL!* (`ExiledFromMatch`) |
| `Resolving` | Herkes | `InDiscard`, `Equipped`, `InCombat`, `ExiledFromMatch` | Efekt çözümünün tamamlanması (tek kullanımlık/lanet/değişen Irk-Sınıf → `InDiscard`; kalıcı kart → ilgili masa alanı; canavar güçlendiricisi / *Gezgin Canavar* → `InCombat`; *YOK OL!* ile anlık iptal → `ExiledFromMatch`) |
| `InDiscard` | Herkes (en üstteki açık; kronolojik LIFO yığın sırası korunur ve tüm oyuncular yığını sorgulayabilir) | `InDeck`, `InHand`, `Equipped` (`Herkese Uyar`) | Deste boşalınca yeniden karıştırma (`InDeck`); çöpten kart alma efekti (`InHand`, ör. *Keşiş* diriltme, *Su Bulma Değneği*, *Bit Pazarı*) |
| `ExiledFromMatch` *(Kutu — Oyundan Kalıcı Çıkarıldı)* | Herkes | **Yok** *(kalıcı — maç boyunca asla `InDeck`'e karıştırılmaz veya `InDiscard` üzerinden geri alınamaz)* | *YOK OL!* (*Annihilation*) ile oyundaki bir kartın kutuya kaldırılması veya rakibin yeni oynadığı kartın etkisinin iptal edilmesi |

**Tablo 2 — Kart Çözümleme Penceresi (`ResolutionWindow`) Durumları:**

| Durum | Kabul Edilen Kartlar | Geçiş |
| :--- | :--- | :--- |
| `NormalTurnFIFO` | `own_turn`, `anytime`, `anytime_curse_cancel`, `anytime_exile_cancel` (*YOK OL!*), `immediate_on_draw_or_own_turn` (*Bit Pazarı*); `immediate_on_draw` *(yalnızca `KickOpenTheDoor` çekiminde `MatchServer` tarafından otomatik `Resolving`'e alınır; elden manuel oynanamaz)* | Savaş başlar → `ActiveCombatFIFO` |
| `ActiveCombatFIFO` | `any_combat`, `anytime`, `anytime_curse_cancel`, `anytime_exile_cancel` (*YOK OL!*) (sırayla FIFO; etkiler toplanır) | Tüm oyuncular "pas" der → `PostCombatWindow8s` *(veya kaçışa geçilir → `EscapeRollWindow`)* |
| `PostCombatWindow8s` | Yalnızca `post_combat_window` (*Öğle Arası*, *Beklenmedik Duvar*, *Arkadaşlık İksiri*, *Papağana Dönüştür*, *Truva Atı* vb. — `any_combat` canavar güçlendiriciler/iksirler ve `anytime` lanetler oynanamaz; 8 sn sayaç, `150 ms` adil yarış; kazanan sahip/yardımcı öz-kilitleme yapamaz) | İlk yasal kart kabul edilir → `PostCombatLockedSingle`; `8.0` sn istemci sayacı `0`'a inip ardından `150 ms` sunucu son uçuş tamponu (toplam `8.150` sn) kabul edilen kart olmadan biter → `NormalTurnFIFO` (`VictoryResolution` / hazine dağıtımı) |
| `PostCombatLockedSingle` | **Hiçbiri** *(iki istisna: kabul edilen tek kart Lanet ise hayattaki oyuncu `anytime_curse_cancel` / Dilek Yüzüğü oynayabilir; yeni oynanan kartın etkisini iptal etmek için `anytime_exile_cancel` / YOK OL! oynanabilir; diğer tüm istekler reddedilir, kartlar elde kalır)* | Kabul edilen tek kartın efekti çözülür (veya *YOK OL!* / *Dilek Yüzüğü* ile iptal edilir) → yenilgiye düştü/kısmi uzaklaştırma/Truva Atı yeni canavarla savaş → `ActiveCombatFIFO`; tüm canavarlar kalktı/kazanılıyor/iptal edildi → `NormalTurnFIFO` (`VictoryResolution` veya `CombatCleanup`) |
| `EscapeRollWindow` | `after_escape_roll` (`10.0` sn FIFO çoklu kart — her yasal kartta veya *Tutkal* tekrar zarında sayaç sıfırlanır), `anytime_curse_cancel`, `anytime_exile_cancel` (*YOK OL!* oynanınca hedef kart iptal olur ve `10.0` sn sayaç sıfırlanır) | `is_auto_escape` (Hamal/Görünmezlik/*Bebe Yağı*) veya tüm hayattakilerin pasıyla kaçış ve anlık *Kötü Şeyler* tamamlanır → `NormalTurnFIFO` |

### Interactions with Other Systems

> *Not: `#6–#10` sistemleri henüz tasarlanmadığı için `[Provisional]` durumundadır; `#2–#5` sistemleriyle arayüz sözleşmeleri karşılıklı doğrulanmıştır.*

| Sistem | Yön & Arayüz Sahibi | Akan Veri / Olaylar |
| :--- | :--- | :--- |
| **Multiplayer & Lobby Sync** (`multiplayer-lobby-sync.md`) | Çift yönlü · `Card & Deck` otorite, `Multiplayer` taşıyıcı | **İçeri:** İstemci kart oynama/çekme/transfer istekleri. **Dışarı:** Oyuncu bazlı gizlilik filtresinden geçmiş kart bölge güncellemeleri ve reddedilme gerekçeleri. |
| **Turn State Machine & Win Rules** (`turn-state-machine.md`) | Çift yönlü · `Turn` faz sahibi, `Card & Deck` deste sahibi | **İçeri:** Aktif faz, aktif oyuncu, başlangıç dağıtım ve kapı çekim komutları. **Dışarı:** Çekilen kart kategorisi (*Canavar/Lanet/Diğer*), *İlahi Müdahale* özel olayı, deste yenileme olayı. |
| **Character, Equipment & Restrictions** (`character-equipment.md`) | Çift yönlü · `Character` stat sahibi, `Card & Deck` kural kaynağı | **İçeri:** Oyuncunun cinsiyet, ırk, sınıf, seviye, aktif slot, *Büyük* eşya sayısı ve `pending_next_combat_penalty` lanet kancası. **Dışarı:** Kart kısıt doğrulama sonucu ve hesaplanmış koşullu bonuslar. |
| **Combat, Open Bribery & Reaction Window** (`design/gdd/combat-bribery.md`) | Çift yönlü · `Combat` savaş sahibi, `Card & Deck` efekt çözücü | **İçeri:** Savaş katılımı, tüm oyuncuların "pas" onayı, 8 sn pencere başlangıcı (`post_combat_window` — *Truva Atı* canavarlı/canavarsız iptal kancası dahil; `any_combat` canavar güçlendiriciler yasak, öz-kilitleme yasağı), kaçış zarı sonucu (`10.0` sn FIFO `after_escape_roll`). **Dışarı:** FIFO efekt çıktıları, tek kart kilidi sonucu (*Dilek Yüzüğü* `anytime_curse_cancel` ve *YOK OL!* `anytime_exile_cancel` / `ExiledFromMatch` dahil) ve savaş sonu temizliği (`InCombat` → `InDiscard`). |
| **Delayed Trade & Contract Risk** `[Provisional]` | Çift yönlü · `Trade` sözleşme sahibi, `Card & Deck` sahiplik otoritesi | **İçeri:** Onaylı takas transferi ve gizli kart önizleme yetkisi. **Dışarı:** `OnCardOwnershipOrZoneChanged` olayı (ara turda hırsızlık/lanet olursa bekleyen takas sözleşmesi otomatik düşer). |
| **Gold Selling & Charity** `[Provisional]` | Çift yönlü · `Economy` kural sahibi, `Card & Deck` transfer yürütücüsü | **İçeri:** Satış/bağış/ıskarta kart listesi. **Dışarı:** Kart `gold_value` değerleri ve güncel el kart sayısı (`InHand` toplamı). |
| **2.5D Tabletop, 3D Dice & VFX** & **Tabletop Audio & SFX** `[Provisional]` | Tek yönlü (salt okunur) · `Card & Deck` yayıncı | **Dışarı:** Kart metin/görsel kimlikleri, bölge değişim olayları, efekt/iptal tetikleyicileri ve 8 sn pencere kilidi sinyali (UI/Ses hiçbir kart durumunu doğrudan değiştirmez). |

## Formulas

> *Review note: `systems-designer` sınır kontrolü uygulandı ve tüm sınır kararları kullanıcı tarafından onaylandı.*

### 1. Başlangıç Dağıtımı Sonrası Kalan Deste (`remaining_deck_after_deal`)

The `remaining_deck_after_deal` formula is defined as:

`remaining_deck_after_deal = total_deck_cards - (player_count * initial_hand_per_deck)`

**Variables:**
| Variable | Type | Range | Source | Description |
|----------|------|-------|--------|-------------|
| total_deck_cards | int | 73–117 (Hazine) · 95–159 (Kapı) | data file | Seçili `enabled_expansions` toplamı (`Temel`: 73/95; `Temel + Deli Balta`: 117/159) |
| player_count | int | 3–6 | calculated | Maçtaki toplam oyuncu sayısı (insan + AI bot) |
| initial_hand_per_deck | int | 4–4 | data file | Başlangıçta her oyuncuya her desteden dağıtılan kart adedi |

**Output Range:** Temel Oyun'da (`73` Hazine, `95` Kapı) `3–6` oyuncu aralığında ortada **49–61 Hazine / 71–83 Kapı**; **Temel + Deli Balta** (`117` Hazine, `159` Kapı) açıldığında **93–105 Hazine / 135–147 Kapı** kalır; hiçbir oyuncu sayısında maçın başlamasına engel oluşmaz.
**Example:**
- **Temel (5 oyuncu):** Hazine `73 - (5 * 4) = 53` kart, Kapı `95 - (5 * 4) = 75` kart ortada kalır.
- **Temel + Deli Balta (6 oyuncu):** Hazine `117 - (6 * 4) = 93` kart, Kapı `159 - (6 * 4) = 135` kart ortada kalır.
- **Temel (3 oyuncu):** Hazine `73 - (3 * 4) = 61` kart, Kapı `95 - (3 * 4) = 83` kart ortada kalır.

### 2. Koşullu Kart Bonusu (`effective_card_bonus`)

The `effective_card_bonus` formula is defined as:

`effective_card_bonus = 0 if (not restrictions_met and not ignore_restrictions) or has_cursed_thingy else (base_bonus + combine(bonus_combine_mode, [cond.delta for cond in conditional_bonuses if cond.is_met]) + attached_enhancer_bonus)`

**Variables:**
| Variable | Type | Range | Source | Description |
|----------|------|-------|--------|-------------|
| base_bonus | int | -5–10 | data file | Kartın koşulsuz taban savaş/etki bonusu |
| cond.delta | int | -5–10 | data file | İlgili koşul sağlandığında uygulanacak bonus/ceza farkı |
| cond.is_met | bool | 0–1 | calculated | Koşulun (`class`, `race`, `gender` vb.) taşıyıcıda sağlanıp sağlanmadığı (*Takma Sakal* taşıyanlar `counts_as_dwarf_for_items_and_monsters = true` ile Cüce silah kısıtını sağlar; `conditional_bonuses` yine gerçek kimlikle değerlendirilir) |
| bonus_combine_mode | enum | sum \| max | data file | Birden fazla koşul eşleştiğinde (ör. *Yarım Kan* / *Süper Munchkin*) birleştirme kuralı; varsayılan `sum`, özel kartlarda `max` |
| restrictions_met | bool | 0–1 | calculated | Oyuncunun sınıf/ırk/cinsiyet kısıtlarını sağlayıp sağlamadığı (*Takma Sakal* yalnızca Cüce silah kısıtlarını karşılar) |
| ignore_restrictions | bool | 0–1 | calculated | `CheatEquipped` veya `CarriedByHireling` durumunda `true` |
| has_cursed_thingy | bool | 0–1 | calculated | Eşya üzerinde *Lanetli Zamazingo* bulunup bulunmadığı (`true` iken geliştirici dahil tüm bonus `0`) |
| attached_enhancer_bonus | int | 0–6 | calculated | Eşyaya kalıcı bağlanmış `item_enhancer` (*Kıyametin...* `+2` vb.) bonusları toplamı |

**Output Range:** `-10` ila `+26` tipik oyunda (yapay tavan yok; çoklu `item_enhancer` bağlanabilir). Hiçbir koşul ve geliştirici yokken sonuç `base_bonus` olur; genel `restrictions` koşulu (`ignore_restrictions == false` iken) sağlanmıyorsa veya *Lanetli Zamazingo* (`has_cursed_thingy == true`) takılıysa eşya `0` bonus verir. `Character` sistemi `CheatEquipped` veya `CarriedByHireling` eşyalarını değerlendirirken (`ignore_restrictions = true`) yalnızca `restrictions` kapısını atlar; `conditional_bonuses` (`cond.is_met`) yine oyuncunun gerçek ırk/sınıf/cinsiyet kimliğine göre hesaplanır.
**Example:** *Viking Kaskı* (`base_bonus = 1`, Elf için `cond.delta = +2`, `bonus_combine_mode = sum`): Elf taşıyıcıda `1 + 2 = +3`; İnsan taşıyıcıda `+1`. İki ırklı *Yarım Kan* taşıyıcıda her iki koşul eşleşirse `sum` modunda toplanır, `max` işaretli istisna kartlarda yalnızca en yüksek koşul bonusu alınır.

### 3. Deterministik Karıştırma Akış Tohumu (`shuffle_stream_seed`)

The `shuffle_stream_seed` formula is defined as:

`shuffle_stream_seed = hash64(match_seed, deck_type_id, shuffle_counter)`

**Variables:**
| Variable | Type | Range | Source | Description |
|----------|------|-------|--------|-------------|
| match_seed | uint64 | 1–(2^64-1) | calculated | Maç başında tarafsız kural motoru (`MatchServer`) tarafından üretilen sıfır olmayan temel tohum (`>= 1` zorunlu) |
| deck_type_id | int | 0–1 | constant | Deste ayrıştırıcı sabit (`0 = door`, `1 = treasure`) |
| shuffle_counter | int | 0–999 | calculated | İlgili destenin kaçıncı kez karıştırıldığı (`0` = maç başı, her yenilemede `+1`) |

**Output Range:** 64-bit deterministik PRNG başlangıç değeri (`uint64`). `match_seed >= 1` kısıtı sıfır tohum kilidini önler; `deck_type_id` Kapı ve Hazine destelerinin aynı permütasyonu üretmesini engeller.
**Example:** `match_seed = 918273645`, `deck_type_id = 1` (Hazine), maç başında `shuffle_counter = 0` ile ilk dizi üretilir; Hazine destesi tükenip ıskartadan yenilendiğinde `shuffle_counter = 1` ile yeni deterministik karıştırma elde edilir.

### 4. Son 8 Saniyelik Müdahale Penceresi Kalan Süresi (`window_remaining_sec`)

The `window_remaining_sec` formula is defined as:

`window_remaining_sec = max(0.0, post_combat_window_sec - (server_now_sec - window_start_sec))`

*(Kabul kuralı: `arrival_offset_ms <= post_combat_window_sec * 1000 + contention_window_ms` içinde ulaşıp `compensated_reaction_ms < post_combat_window_sec * 1000` (sıkı `<`) sağlayan istekler yarışa girer VE `accepted_card_count < post_combat_max_cards`. `MatchServer`, `accepted_card_count == 0` iken kesin `VictoryResolution` kararını `post_combat_window_sec * 1000 + contention_window_ms` (`8150 ms`) son uçuş tamponu tamamlanana kadar bekletir; yerel `0 ms` istemci için `compensated_reaction_ms < 8000` doğrudan `window_remaining_sec > 0.0` anlamına gelirken uzak istemciler son `150 ms` içindeki uçuş paketleriyle geri alma olmadan yarışır.)*

**Variables:**
| Variable | Type | Range | Source | Description |
|----------|------|-------|--------|-------------|
| post_combat_window_sec | float | 5.0–15.0 | data file | Tüm oyuncular pas dedikten sonraki son müdahale süresi (varsayılan `8.0` sn) |
| server_now_sec | float | 0.0–∞ | calculated | Tarafsız kural motorunun (`MatchServer`) tekdüze (monotonic) sunucu saati |
| window_start_sec | float | 0.0–∞ | calculated | Pencerenin `MatchServer` tarafından başlatıldığı zaman damgası |
| contention_window_ms | int | 150–150 | data file | Eşzamanlı isteklerde Host oyuncunun 0 ms avantajını önlemek için RTT telafili adil karşılaştırma penceresi (ms) |
| post_combat_max_cards | int | 1–1 | constant | Bu pencerede kabul edilen azami kart sayısı (`1` — ilk kart tek karttır) |
| accepted_card_count | int | 0–1 | calculated | Pencerede o ana kadar kabul edilmiş yasal kart adedi |

**Output Range:** `0.0` ila `15.0` saniye (varsayılan üst sınır `8.0` sn + sunucu son uçuş bekleme kuyruğu `+0.150` sn = `8.150` sn). Yerel `0 ms` istemcinin tam `t = 8.000` anındaki isteği (`compensated_reaction_ms = 8000`) sıkı `<` kuralıyla reddedilir; buna karşılık `7.980` sn'de basıp `60 ms` yarı-gecikmeyle `8.040` sn'de ulaşan tekil uzak oyuncu paketi (veya `7.95` sn'deki yerel istekle yarışan `7.94` sn'lik uzak oyuncu) `8.150` sn son uçuş tamponu kapanmadan önce adil biçimde kabul edilir.
**Example:** Pencere `t = 120.00` sn'de açılır (`post_combat_window_sec = 8.0`). A oyuncusu `123.40` sn'de yasal kart gönderir (`window_remaining_sec = 4.60 > 0`, `accepted_card_count = 0 < 1`); `150 ms` adil karşılaştırma penceresinde daha erken gecikme-telafili tepki gelmezse A'nın kartı kabul edilir (`accepted_card_count = 1`). B oyuncusu `123.80` sn'de kart gönderir → `accepted_card_count = 1` olduğu için reddedilir ve kart B'nin elinde kalır.

## Edge Cases

> *Review note: 2026-12-15 `/design-review` (`lean` modu) ile tüm uç durumlar çapraz sistem kurallarıyla doğrulandı.*

- **Eğer deste ve ıskarta aynı anda boşsa:** Çekim 0 kartla sonlanır, yeni kart üretilmez, oyun kilitlenmeden sonraki faza geçer ve aksiyon loguna *"Deste ve ıskarta boş — kart çekilemedi"* yazılır. *(Sonsuz döngü veya yumuşak kilitlenmeyi önler.)*
- **Eğer çoklu kart çekiminde (`N > 1`) deste yarıda biterse:** Önce destedeki kalan kartlar çekilir, ardından `InDiscard` bir sonraki `shuffle_counter` adımıyla deterministik karıştırılıp yeni deste yapılır ve kalan kartlar çekilmeye devam edilir (`InCombat` ve `Resolving` kartları karıştırmaya dahil edilmez). *(Aktif savaştaki kartların yeniden desteye karışmasını önler.)*
- **Eğer 8 saniyelik son müdahale penceresinde iki veya daha fazla oyuncu aynı anda yasal kart gönderirse:** Tarafsız kural motoru (`MatchServer`), ilk yasal istek ulaştıktan sonra kısa bir adil karşılaştırma penceresi (`150 ms` *contention window*) içinde gelen eşzamanlı istekleri gecikme telafili tepki süresine (sunucunun ölçtüğü RTT üst sınırıyla doğrulanmış) göre kıyaslar; böylece Host oyuncunun 0 ms yerel bağlantı avantajı ortadan kalkar. En erken tepki veren tek yasal kart kabul edilip pencere `PostCombatLockedSingle` durumuna kilitlenir; tam eşitlik hâlinde **Host oyuncuya öncelik verilmez**, `match_seed` tabanlı tarafsız kura tek kartı seçer. Diğer tüm istekler reddedilir, kartlar sahiplerinin elinde (`InHand`) kalır ve *"Pencere kilitlendi — ilk kart kabul edildi"* bildirimi gönderilir.
- **Eğer 8 saniyelik pencerede bir oyuncu geçersiz/yasadışı bir kart oynarsa:** `MatchServer` isteği reddeder, pencere kilidi **kapanmaz** (`accepted_card_count` `0` kalır) ve kalan süre boyunca yasal bir ilk kart kabul edilmeye devam edilir. *(Hatalı bir denemenin tek-kart hakkını yakmasını önler.)*
- **Eğer aktif bir lanet `anytime_curse_cancel` (*Dilek Yüzüğü*) ile kesilirse:** Hem hedeflenen lanet hem de *Dilek Yüzüğü* etkisiz olarak `InDiscard` bölgesine gönderilir; lanetin hiçbir yan etkisi uygulanmaz. *(İptal mekaniğinin net çözülmesini sağlar.)*
- **Eğer gecikmeli takas sözleşmesindeki bir kart ara turda çalınır veya lanetle ıskartaya giderse:** Kart motoru `OnCardOwnershipOrZoneChanged` olayını yayınlar; eski sahibin teslim borcu otomatik düşer ve kart yeni konumunda normal yaşam döngüsüne devam eder. *(Teslim edilemeyen kart yüzünden tur sonunun kilitlenmesini önler.)*
- **Eğer oyuncu kuşanılı bir eşyayı çıkardığında veya cinsiyet/ırk/sınıf değiştirmesiyle eşyanın `restrictions` kuralı bozulduğunda:** Eşya oyuncunun eline geri dönmez; masada oyuncunun önünde **90° yan çevrilerek (`InBackpack`, pasif, `effective_card_bonus = 0`)** durur ve el limitinden sayılmaz (yalnızca kalıcı `equipment` kartları `InBackpack` olabilir; **tek kullanımlık `one_shot` kartlar masaya indirilemez**; *Büyük* eşya sınırı `base_big_item_limit = 1` yalnızca aktif `Equipped` eşyalar için geçerlidir; masadaki `90° InBackpack` pasif Büyük eşyalar sınırsızdır). Oyuncu isterse masadaki bu yan çevrilmiş (giymediği/giyemediği) eşyayı yalnızca **kendi turunda, savaş dışında (`StartOfTurnPrep` veya `PostActionAndTradeGate`; `Charity` kapalı), canlıyken (`not is_dead_awaiting_respawn`) ve el kart sınırına (`< 5` / Cüce `< 6`) takılmadan** eline (`InHand`) alabilir.
- **Eğer 9. seviyedeki bir oyuncuya `go_up_level` kartı oynanmaya çalışılırsa:** `MatchServer` isteği reddeder, kart `InHand` içinde kalır ve *"Seviye 10 yalnızca canavar öldürerek kazanılabilir"* uyarısı gösterilir. *(İstisna: Kapıdan açılan `special_handler_id = divine_intervention` tüm Keşişleri seviye atlatır ve çoklu Keşiş eş birinciliğini tetikler.)*
- **Eğer bir kart `YOK OL!` (*Annihilation*, `anytime_exile_cancel`) ile hedeflenirse:** Oyunun her anında (normal tur, *İlahi Müdahale* açılışı, `ActiveCombatFIFO`, `PostCombatWindow8s`, `PostCombatLockedSingle` — iptalde kilit harcanıp `VictoryResolution` olur — ve `EscapeRollWindow` — `10.0` sn sayacı sıfırlar) oynanabilir; yalnızca ölü oyuncular oynayamaz. Hedeflenen kart `InDiscard` yerine kalıcı olarak **`ExiledFromMatch` (kutu)** bölgesine gönderilir, etkisi tamamen iptal edilir ve kart maç sonuna kadar hiçbir deste yenilemesi veya *Su Bulma Değneği* / *Keşiş Dirilişi* ile geri getirilemez; aktif savaş canavar(lar)ı hedeflendiyse savaş yapılmış sayılır ve tur `PostActionAndTradeGate`'e geçer.
- **Eğer *T.C. Zindan Yolları Haritası* (*Find a Map*) oynanırsa:** `MatchServer` yalnızca oynayan oyuncunun istemcisine `door_deck`'in en üstündeki `3` kartı gizli önizleme olarak iletir; Host dahil diğer hiçbir oyuncunun istemcisi bu `3` kartı göremez ve yalnızca oynayan oyuncunun yeni sırası sunucu destesine uygulanır.
- **Eğer bir `item_enhancer` (*Eşya Geliştirici*, ör. *Kıyametin...* `+2`) oynanırsa:** Yalnızca oyunda halihazırda savaş bonusu veren bir kalıcı eşyaya kalıcı olarak bağlanabilir (`base_bonus > 0` veya pozitif bonuslu eşya); tek başına oynanamaz ve sonradan başka eşyaya taşınamaz. Bağlı olduğu eşya **çalınır, takas edilir veya Ölüm Yağması ile el değiştirirse geliştirici de eşyayla birlikte yeni sahibine geçer**; satıldığında, lanetle yok edildiğinde veya ıskartaya çıktığında ise onunla birlikte `InDiscard` olur (*Lanetli Zamazingo* bağlı eşyadaki geliştiriciyi de `0`'a indirir).
- **Eğer kart kataloğunda bozuk JSON, mükerrer `card_id`, eksik zorunlu alan veya lobide uyumsuz `enabled_expansions` katalog hash'i tespit edilirse:** Maç başlangıcı engellenir ve hatalı dosya/`card_id` doğrulama günlüğüne raporlanır; bozuk veriyle maç başlatılmaz. *(Geçerli `73`/`95` Temel ve `117`/`159` Temel + Deli Balta setleriyle `3–6` oyuncu arasında dağıtım her zaman geçerlidir.)*

## Dependencies

### Upstream Dependencies (Bağımlı Olduğu Sistemler)
- **Yok (`None`):** Sıfır bağımlılıklı `Foundation` katmanıdır; yalnızca harici kart JSON veri dosyalarından beslenir.

### Peer Transport (Eş Katman Taşıyıcı — Soft)
- **`Multiplayer & Lobby Sync`** (`design/gdd/multiplayer-lobby-sync.md`) · **Soft (Peer Foundation):**
  - Çevrimdışı / unit test / yerel bot senaryolarında ağ olmadan çalışabilir.
  - Çevrimiçi maçlarda `MatchServer` kart bölge güncellemelerini oyuncu bazlı gizlilik filtresiyle (Host oyuncu dahil tüm oyunculara %100 eşit) istemcilere taşır ve oyuncu kart oynama/transfer isteklerini içeri iletir.

### Downstream Dependents (Bu Sisteme Bağımlı Sistemler — 7 Sistem)
> *Not: `#6–#10` sistemleri henüz tasarlanmadığı için `[Provisional]` durumundadır; `#3–#5` çift yönlü bağımlılıkları doğrulanmıştır.*

- **`Turn State Machine & Win Rules`** (`design/gdd/turn-state-machine.md`) · **Hard** — Başlangıç dağıtımı, Kapı çekimi, aktif faz/`timing_window` eşleştirmesi, *İlahi Müdahale* olayı ve 9→10 *Seviye Atla* engeli için zorunlu bağımlıdır.
- **`Character, Equipment & Restrictions`** (`design/gdd/character-equipment.md`) · **Hard** — Ekipman yuvaları, *Büyük* eşya bayrağı, cinsiyet/ırk/sınıf kısıt doğrulaması, `pending_next_combat_penalty` lanet kancası ve `effective_card_bonus` için zorunlu bağımlıdır.
- **`Combat, Open Bribery & Reaction Window`** (`design/gdd/combat-bribery.md`) · **Hard** — Savaş içi FIFO efekt çözümü, tüm oyuncular pas geçtiğinde başlayan 8 sn tek-kart penceresi (`post_combat_window` — *Öğle Arası*, *Beklenmedik Duvar*, *Arkadaşlık İksiri*, *Papağana Dönüştür*, *Truva Atı* canavarlı/canavarsız vb.; canavar güçlendirici/`any_combat` yasak, `150 ms` adil karşılaştırma, öz-kilitleme yasağı; Lanette `anytime_curse_cancel` ve her anda `anytime_exile_cancel` / `ExiledFromMatch` istisnaları) ve `10.0` sn FIFO kaçış zarı müdahaleleri için zorunlu bağımlıdır.
- **`Delayed Trade & Contract Risk`** (`design/gdd/delayed-trade.md`) · **Hard** — Takas önizleme gizliliği, onaylı kart transferi ve ara tur hırsızlık/lanet kaybında sözleşmeyi düşüren `OnCardOwnershipOrZoneChanged` olayı için zorunlu bağımlıdır.
- **`Gold Selling & Charity`** (`design/gdd/gold-selling-charity.md`) · **Hard** — Kart `gold_value` değerleri, el kart sayısı (`InHand` toplamı) ve satış/bağış ıskarta transferleri için zorunlu bağımlıdır.
- **`2.5D Tabletop, 3D Dice & VFX`** (`design/gdd/tabletop-presentation-vfx.md`) · **Soft (Sunum)** — Salt okunur kart kimliklerini, bölge değişimlerini ve efekt/pencere kilidi tetikleyicilerini dinler (kart durumunu değiştirmez).
- **`Tabletop Audio & SFX`** (`design/gdd/tabletop-audio-sfx.md`) · **Soft (Sunum)** — Salt okunur kart çekim/oynama/iptal/kilit olaylarını dinler.

## Tuning Knobs

| Parametre (`entities.yaml`) | Varsayılan | Güvenli Aralık | Kaynak | Etkilediği Oynanış Yönü |
| :--- | :--- | :--- | :--- | :--- |
| `post_combat_window_sec` | `8.0` sn | `5.0–15.0` sn | Veri dosyası | Tüm oyuncular pas geçtikten sonraki son müdahale penceresi süresi |
| `post_combat_max_cards` | `1` kart | `1–1` *(kilitli)* | Veri dosyası | `PostCombatWindow8s` içinde kabul edilen azami müdahale kartı sayısı (`1` — ilk yasal kart kilitler) |
| `contention_window_ms` | `150` ms | `150` ms *(kilitli)* | Veri dosyası | Host `0 ms` avantajını dengeleyen azami RTT telafisi ve son uçuş karşılaştırma penceresi |
| `initial_hand_per_deck` | `4` kart | `4–4` *(klasik)* | Veri dosyası | Maç başı her oyuncuya Kapı ve Hazine destelerinden dağıtılan kart sayısı |
| `total_treasure_cards` | `73` kart | `73+` | Veri dosyası | Temel Oyun Hazine destesi büyüklüğü (`base_game`) |
| `total_door_cards` | `95` kart | `95+` | Veri dosyası | Temel Oyun Kapı destesi büyüklüğü (`base_game`) |
| `deli_balta_treasure_cards` | `44` kart | `0` veya `44+` | Veri dosyası | Deli Balta ek paketi (`unnatural_axe`) Hazine kartı sayısı |
| `deli_balta_door_cards` | `64` kart | `0` veya `64+` | Veri dosyası | Deli Balta ek paketi (`unnatural_axe`) Kapı kartı sayısı (`YOK OL!` dahil) |

> *Not: Kartlara özgü sayısal değerler (ör. Cumartesi `-2` cezası, *Ana Yüreği* `+10`, *T.C. Zindan Yolları Haritası* üst `3` kart, *Gelmiş Gelmiş* `+3`) küresel tuning dosyasında değil, doğrudan JSON kart kataloğunda (`unity-game/Assets/StreamingAssets/Data/Cards/`) tanımlanır.*

## Visual/Audio Requirements

> *Review note: Görsel/işitsel sunum detayları `2.5D Tabletop, 3D Dice & VFX` (#8), `Tabletop Audio & SFX` (#10) GDD'lerinde ve Art Bible'da derinleştirilecektir.*

- Bu sistem doğrudan görsel veya ses oynatmaz; sunum katmanındaki `2.5D Tabletop, 3D Dice & VFX` (#8) ve `Tabletop Audio & SFX` (#10) sistemlerine yalnızca aşağıdaki deterministik olay sinyallerini yayınlar:
  - **Deste & Dağıtım (`OnCardDrawn`, `OnDeckReshuffled`):** Kapalı el çekişi, Kapıyı Tekmele açık kart açılışı ve ıskartadan yeniden karıştırma animasyonu/sesi tetikleyicileri.
  - **90° Yan Çevrilmiş Pasif Eşya (`InBackpack`):** Kuşanılmayan veya kısıtı bozulan ekipmanın masa önünde `90°` yatay dönük, soluk kenar vurgulu ve bonus değerinin üzeri çizili/pasif gösterimi.
  - **Aktif Savaş & İptal (`OnCardQueuedFIFO`, `OnCurseCanceled`):** Savaşta FIFO sırayla masaya inen kartların net giriş vurgusu; *Dilek Yüzüğü* gibi iptal anlarında hedef lanet + yüzük üzerinde Effekseer iptal parlaması ve ses sinyali.
  - **8 sn Müdahale Penceresi (`OnPostCombatWindowOpened`, `OnPostCombatWindowLocked`):** `8.0` sn sayacın başlangıç sinyali ve ilk yasal kart kabul edildiği anda anlık kilitleme (mühür/vurgulu çerçeve) + ses tetikleyicisi.

## Game Feel

- **Anlık Yerel Geri Bildirim & Reddetme Netliği:** Oyuncu kart oynadığında yerel arayüz `<= 50 ms` içinde kartı elden yükseltip hedefi vurgular; `MatchServer` isteği reddederse kart sarsılma + akıcı geri dönüşle ele oturur ve tek satırlık net kural gerekçesi gösterilir.
- **Okunabilir Ekipman Durumu:** Aktif (`Equipped` — dik) ve pasif (`InBackpack` — `90°` yan çevrilmiş) eşyalar masa üzerinde tek bakışta ayırt edilir; el limiti doluysa yan çevrilmiş eşyayı ele alma butonu kilit ikonu ve açıklamayla pasif kalır.
- **8 Saniyelik Son Müdahale Gerilimi:** Tüm oyuncular pas geçtiğinde başlayan `8` saniyelik sayaç net bir ritimle akar; ilk yasal kart geldiğinde kilidin kapanışı `<= 250 ms` içinde tüm masada net biçimde hissedilir.

## UI Requirements

- **Kart Önizleme & Tooltip Paneli:** `title_tr`, `description_tr`, taban ve hesaplanmış `effective_card_bonus`, `gold_value` (*Değersiz* dahil), `is_big` (*Büyük* rozeti), `slot` ve sınıf/ırk/cinsiyet kısıtlarını gösterir.
- **Oynanabilirlik Göstergesi:** Eldeki kartlar mevcut `ResolutionWindow` durumuna göre oynanabilir (aktif çerçeve) veya kilitli (kısa tooltip nedeni) görünür.
- **Masadaki Pasif Eşya Etkileşimi:** `90°` yan çevrilmiş `InBackpack` kartında sağ tık / buton ile "Kuşan" (savaş dışı kendi turunda kısıt sağlanıyorsa) veya "Eline Al" (yalnızca kendi turu `StartOfTurnPrep`/`PostActionAndTradeGate`, savaş dışı, canlı ve el sayısı `< 5` / Cüce `< 6` ise aktif) seçenekleri sunulur.
- **8 sn Geri Sayım Çubuğu & Aksiyon Logu:** Kalan süreyi, pas durumunu ve tüm kart çekme/oynama/iptal/kilit olaylarını otomatik aksiyon logu satırları olarak listeler.

## Cross-References

| Hedef Belge | Referans Türü | Bağlanan Kural / Değer |
| :--- | :--- | :--- |
| [game-brief.md](../game-brief.md) | Temel Tasarım | Klasik tur akışı, `168` Temel + `108` Deli Balta (`276`) kart şeması, 8 sn tek-kart penceresi, el limiti (`5` / Cüce `6`), Seviye 10 ve *İlahi Müdahale* kuralları |
| [game-pillars.md](game-pillars.md) | Tasarım Sütunları | Çekirdek sütunlar, Anti-Sütunlar ve sınırsız `InBackpack` Büyük eşya ile *YOK OL!* kural istisnaları |
| [systems-index.md](systems-index.md) | Sistem Haritası | `Foundation` katmanı, sıfır bağımlılık, 7 aşağı yönlü + `Multiplayer` eş katman bağlantıları |
| [multiplayer-lobby-sync.md](multiplayer-lobby-sync.md) | Eş Katman (Soft) | Tarafsız `MatchServer` otoritesi, Host oyuncu dahil %100 eşit gizlilik filtresi ve `150 ms` adil karşılaştırma |
| [turn-state-machine.md](turn-state-machine.md) | Aşağı Yönlü (Hard) | Başlangıç dağıtımı (`4+4`), Kapı çekimi, `timing_window` faz eşleşmesi, 9→10 yasağı, *İlahi Müdahale* |
| [character-equipment.md](character-equipment.md) | Aşağı Yönlü (Hard) | `Equipped` / `90° InBackpack` (kalıcı `equipment`), *Büyük* eşya sınırı, cinsiyet/ırk/sınıf kısıtları, `pending_next_combat_penalty`, `can_pickup_backpack_item` |
| [combat-bribery.md](combat-bribery.md) | Aşağı Yönlü (Hard) | `ActiveCombatFIFO`, `PostCombatWindow8s` (`8.0` sn + `150 ms` *contention window*, öz-kilitleme yasağı, yalnızca `post_combat_window`, *Truva Atı* ve Lanette `anytime_curse_cancel` / `anytime_exile_cancel`), `EscapeRollWindow` (`10.0` sn FIFO) |
| `delayed-trade.md` `[Provisional]` | Aşağı Yönlü (Hard) | Takas önizleme gizliliği ve ara tur kaybında `OnCardOwnershipOrZoneChanged` sözleşme iptali |
| `gold-selling-charity.md` `[Provisional]` | Aşağı Yönlü (Hard) | `gold_value`, `InHand` el limiti kontrolü ve satış/bağış ıskarta akışı |
| `tabletop-presentation-vfx.md` & `tabletop-audio-sfx.md` `[Provisional]` | Aşağı Yönlü (Soft) | Salt okunur kart bölge, `90°` yönelim, iptal VFX ve pencere kilidi olayları |

## Acceptance Criteria

> *Review note: `qa-lead` incelemesi uygulandı — tüm çekirdek kurallar, formüller, sınır değerleri, uç durumlar ve çapraz sistem olayları bağımsız test edilebilir `GIVEN / WHEN / THEN` kriterleriyle kapsandı (#1–#15 otomatik NUnit testi, #16 canlı playtest).*

1. **`[Otomatik Test — Modüler Katalog Doğrulaması (Temel + Deli Balta)]`**
   - **GIVEN** `73` Hazine + `95` Kapı (`168` Temel Oyun kartı) ile `44` Hazine + `64` Kapı (`108` Deli Balta kartı — toplam `276` kart) içeren geçerli `snake_case` JSON kataloğu, **WHEN** **Tarafsız Kural Motoru (`MatchServer`)** kataloğu yalnızca `base_game` ve `base_game + unnatural_axe` seçimleriyle yüklediğinde, **THEN** her iki paket konfigürasyonu da sıfır hata ile yüklenir (`168` ve `276` kart kopyası, her kartta `expansion_id` ve `art_asset_id` dolu); bozuk JSON, mükerrer `card_id` veya eksik alan varsa maç başlatılmaz.
2. **`[Otomatik Test — Gizli El Mahremiyeti & Tam Oyuncu Eşitliği]`**
   - **GIVEN** 4 oyunculu (yerel istemcili Oyuncu A + 3 uzak oyuncu, tüm oyuncular eşit statüde) maçta her oyuncunun `InHand` bölgesinde `4` Kapı + `4` Hazine kartı varken, **WHEN** Oyuncu A'nın istemcisi durum güncellemesini aldığında, **THEN** yalnızca kendi `InHand` kartlarının `card_id` değerlerini ve diğer `3` oyuncunun yalnızca el kart sayısını (`8`) görür; kapalı destedeki (`InDeck`) veya başkalarının elindeki hiçbir `card_id` Oyuncu A'nın istemcisine iletilmez.
3. **`[Otomatik Test — Formül 1: Başlangıç Dağıtımı & Gerçek Deste Aralıkları]`**
   - **GIVEN** yalnızca Temel Oyun (`73` Hazine, `95` Kapı) ile Temel + Deli Balta (`117` Hazine, `159` Kapı) tam desteleri, **WHEN** `3`, `4`, `5` veya `6` oyuncuya her desteden `4`'er kart dağıtıldığında, **THEN** her oyuncunun `InHand` bölgesinde `4` Kapı + `4` Hazine bulunur ve ortadaki destelerde Temel'de sırasıyla `61/57/53/49` Hazine · `83/79/75/71` Kapı, Temel + Deli Balta'da ise `105/101/97/93` Hazine · `147/143/139/135` Kapı kalır; hiçbir oyuncu sayısında maçın başlamasına engel yoktur.
4. **`[Otomatik Test — Formül 3: Deterministik Karıştırma & Aktif Kart Hariç Yenileme]`**
   - **GIVEN** aynı `match_seed = 918273645` ile başlatılan iki maçta `treasure_deck` içinde `1`, `InDiscard` içinde `5`, `InCombat` içinde `2` kart varken bir oyuncu `3` Hazine kartı çektiğinde, **WHEN** çekim çalıştırıldığında, **THEN** iki maçta da birebir aynı kart sırası çekilir, `shuffle_counter` `0`'dan `1`'e çıkar, `InCombat` içindeki `2` kart yeniden karıştırmaya alınmaz ve oyuncuya toplam `3` kart verilir.
5. **`[Otomatik Test — Boş Deste + Boş Iskarta]`**
   - **GIVEN** `door_deck` (`0` kart) ve `door_discard` (`0` kart) aynı anda boşken, **WHEN** aktif oyuncu `1` Kapı kartı çekmeye çalıştığında, **THEN** işlem `0` kart döndürür, yeni kart üretilmez, maç kilitlenmeden sonraki faza geçer ve aksiyon loguna *"Deste ve ıskarta boş — kart çekilemedi"* olayı yazılır.
6. **`[Otomatik Test — Formül 2: Koşullu Bonus & Birleştirme Modu]`**
   - **GIVEN** *Viking Kaskı* (`base_bonus = 1`, Elf `+2` → Elf için toplam `+3`) ve iki koşulu eşleşen özel bir eşya (`base_bonus = 1`, Elf `+2`, Cüce `+3`), **WHEN** taşıyıcı İnsan, Elf ve *Yarım Kan* (Elf+Cüce) durumlarında hesaplandığında, **THEN** Viking Kaskı İnsan için `+1`, Elf için `+3` verir; özel eşya `bonus_combine_mode = sum` iken `+6`, `max` iken `+4` verir; hiçbir koşul eşleşmediğinde sonuç tam `base_bonus` döner.
7. **`[Otomatik Test — Aktif Savaş FIFO & Dilek Yüzüğü İptali]`**
   - **GIVEN** `ActiveCombatFIFO` penceresinde A canavara `+5` iksiri, B oyuncusu A'ya bir lanet ve C oyuncusu o lanete *Dilek Yüzüğü* (`anytime_curse_cancel`) oynadığında, **WHEN** `MatchServer` kuyruğu çözdüğünde, **THEN** `+5` iksiri uygulanır, hedeflenen lanet ve *Dilek Yüzüğü* etkisiz olarak `InDiscard` bölgesine gönderilir ve lanetin hiçbir yan etkisi uygulanmaz.
8. **`[Otomatik Test — Formül 4: 8 sn Pencere, Son 150 ms Tarafsız Kural Motoru & t=8.000 Sınırı]`**
   - **GIVEN** tüm oyuncuların pas geçtiği ve `t = 120.00` sn'de `PostCombatWindow8s` (`post_combat_window_sec = 8.0`) açıldığı savaşta tüm oyuncular eşit statüdeyken (a) yerel bağlantılı Oyuncu A'nın isteği `t = 122.05` sn'de (`0 ms` RTT, tepki `2.05` sn) ve uzak bağlantılı Oyuncu B'nin isteği `t = 122.09` sn'de (`120 ms` RTT / `60 ms` yarı-gecikme, tepki `2.03` sn) ulaştığında, (b) son dilimde Host `t = 127.95` sn'de (`0 ms` RTT) ve uzak Oyuncu B `t = 128.00` sn'de (`120 ms` RTT, `compensated = 7940 ms < 7950 ms`) ulaştığında, **WHEN** **Tarafsız Kural Motoru (`MatchServer`)** `150 ms` adil karşılaştırma penceresini tamamladığında, **THEN** (a) ve (b) senaryolarında gerçekte daha erken tepki veren uzak Oyuncu B'nin kartı kabul edilip `PostCombatLockedSingle` kilidi kapanır, Host'un kartı reddedilip `InHand` içinde kalır; buna karşılık yerel (`0 ms` RTT) oyuncunun tam `t = 128.00` sn'de (`compensated_reaction_ms == 8000`) gönderdiği istek reddedilir; ayrıca (c) `accepted_card_count == 0` iken `t = 128.04` sn'de ulaşan uzak oyuncu paketi (`half_rtt = 60 ms`, `compensated = 7980 < 8000`) `t = 128.15` sn'deki sunucu son uçuş tamponu kapanmadan kabul edilip `VictoryResolution` önlenir (paket gelmezse `VictoryResolution` `t = 128.15` sn'de kesinleşir).
9. **`[Otomatik Test — 8 sn Pencerede Geçersiz Kart Kilidi Kapatmaz]`**
   - **GIVEN** `PostCombatWindow8s` açıkken (`accepted_card_count = 0`), **WHEN** bir oyuncu geçersiz (`timing_window = own_turn`) bir kart gönderir ve `1` saniye sonra başka bir oyuncu yasal bir `post_combat_window` kartı oynarsa, **THEN** ilk geçersiz istek reddedilir (`accepted_card_count` `0` kalır) ve ikinci oyuncunun yasal kartı kabul edilip çözülür.
10. **`[Otomatik Test — B1: anytime Lanet & immediate_on_draw Kilidi]`**
    - **GIVEN** `NormalTurnFIFO` fazında (rakibin savaş dışı turu) canlı bir oyuncunun elinde `anytime` bir Lanet ve `immediate_on_draw` etiketli bir kart varken, **WHEN** bu oyuncu önce `anytime` laneti oynayıp ardından elden `immediate_on_draw` kartını manuel oynamaya çalıştığında, **THEN** `anytime` lanet kabul edilip FIFO sırayla çözülür; elden manuel `immediate_on_draw` isteği `MatchServer` tarafından reddedilir.
11. **`[Otomatik Test — B2: 8 sn Pencerede any_combat/anytime Reddi, Öz-Kilitleme Yasağı & Dilek Yüzüğü / YOK OL! İstisnaları]`**
    - **GIVEN** `PostCombatWindow8s` açıkken savaşı kazanmakta olan sahip, aktif yardımcı ve canlı rakipler varken, **WHEN** (a) rakip `any_combat` canavar güçlendiricisi veya `anytime` lanet gönderdiğinde, (b) savaş sahibi veya yardımcı `post_combat_window` kartı gönderdiğinde, (c) ardından rakip geçerli bir `post_combat_window` Laneti oynayıp `PostCombatLockedSingle` kilidini kapattığında başka bir canlı oyuncu buna `anytime_curse_cancel` (*Dilek Yüzüğü*) + üçüncü bir oyuncu normal kart gönderdiğinde ve (d) ayrı bir senaryoda `PostCombatLockedSingle` içindeki *Beklenmedik Duvar*'a `anytime_exile_cancel` (*YOK OL!*) oynandığında, **THEN** (a) ve (b) istekleri reddedilip `accepted_card_count` `0` kalır; (c) aşamasında Lanet + *Dilek Yüzüğü* etkisiz `InDiscard`'a giderken üçüncü normal kart reddedilir; (d) *Beklenmedik Duvar* `ExiledFromMatch` olur ve kilit harcanmış hâlde savaş `VictoryResolution`'a geçer.
12. **`[Otomatik Test — Ölü Oyuncu Kart Oynama Yasağı & InHand/Resolving → InCombat Geçişi]`**
    - **GIVEN** `is_dead_awaiting_respawn == true` olan ölü Oyuncu D ve canlı aktif Oyuncu A varken, **WHEN** Oyuncu D sırasıyla `anytime`, `any_combat`, `post_combat_window`, `anytime_curse_cancel`, `anytime_exile_cancel` ve `after_escape_roll` kartı oynamayı dener, Oyuncu A ise *Belaya Bulaş* ile elden canavar ve `ActiveCombatFIFO` içinde canavar güçlendiricisi oynadığında, **THEN** Oyuncu D'nin tüm `6` kart isteği reddedilir (kartlar elinde kalır); Oyuncu A'nın canavarı ve güçlendiricisi `InCombat` bölgesine taşınır.
13. **`[Otomatik Test — Seviye 9→10 Yasağı & İlahi Müdahale İstisnası]`**
    - **GIVEN** 9. seviyedeki bir oyuncu, **WHEN** `go_up_level` kartı oynamaya çalıştığında, **THEN** `MatchServer` isteği reddeder, kart `InHand` içinde kalır ve seviye `9` kalır; buna karşılık iki 9. seviye Keşiş oyundayken Kapıdan `special_handler_id = divine_intervention` açıldığında iki Keşişin de seviye artış olayı tetiklenir.
14. **`[Otomatik Test — Çapraz Sistem: Takas Kaybı, Yan Çevrilmiş Pasif Eşya & El Sınırı]`**
    - **GIVEN** (a) C oyuncusunun gecikmeli takas borcu olan kartı ara turda lanetle ıskartaya gittiğinde ve (b) bir oyuncu kuşanılı bir eşyasını çıkardığında ya da cinsiyet/ırk/sınıf değişimiyle eşyanın `restrictions` kısıtı bozulduğunda, **WHEN** durum değişimi işlendiğinde, **THEN** (a) `OnCardOwnershipOrZoneChanged` olayı yayınlanır ve (b) eşya ele geri dönmez — masada oyuncunun önünde **90° yan çevrilerek (`InBackpack`, pasif, `effective_card_bonus = 0`)** durur ve el limitinden sayılmaz (yalnızca kalıcı `equipment` kartları `InBackpack` olabilir, `one_shot` indirilemez); oyuncu bu yan çevrilmiş eşyayı yalnızca kendi turunda `StartOfTurnPrep`/`PostActionAndTradeGate` fazlarında, savaş dışındayken, canlıyken ve el limiti (`< 5` / Cüce `< 6`) dolmamışsa eline (`InHand`) geri alabilir.
15. **`[Otomatik Test — Deli Balta: YOK OL! (Her An & ExiledFromMatch), Eşya Geliştirici, Lanet Kaynağı & Harita Gizliliği]`**
    - **GIVEN** (a) oyunda `item_enhancer` (*Kıyametin...* `+2`) bağlı bir eşya, (b) *İlahi Müdahale* açan `9.` seviye Keşiş ve hedefinde *YOK OL!* (`anytime_exile_cancel`), ayrıca `ActiveCombatFIFO` canavarını hedefleyen *YOK OL!*, (c) `curse_origin = player_played` vs `kick_open_door` lanetleri (*Folyo Şapka* vs *Muskalı Takunya*) ve (d) Host dışındaki bir oyuncunun oynadığı *T.C. Zindan Yolları Haritası* varken, **WHEN** işlemler sırayla uygulandığında, **THEN** (a) bağlı eşya satılınca/yok olunca geliştirici `InDiscard`'a giderken **çalınır, takas edilir veya yağmalanırsa eşyayla birlikte yeni sahibine taşınır** (tek başına/başka eşyaya taşınarak oynanamaz; *Lanetli Zamazingo* altında geliştirici de `0` verir); (b) *YOK OL!* *İlahi Müdahale*'yi veya canavarı iptal edip `ExiledFromMatch` bölgesine kalıcı çıkarır (deste yenilemede veya *Su Bulma Değneği* ile dönmez; canavar kutuya gidince savaş yapılmış sayılır ve *Odayı Yağmala* açılmaz); (c) *Folyo Şapka* yalnızca `player_played` laneti, *Muskalı Takunya* yalnızca `kick_open_door` lanetini engeller; (d) *Harita* önizlemesindeki üst `3` Kapı kartı yalnızca oynayan oyuncuya gösterilir (Host dahil diğer istemciler görmez).
16. **`[Playtest / Görsel — 8 sn Sayaç & Kilit Geri Bildirimi]`**
    - **GIVEN** 3+ oyunculu canlı ağ maçında tüm oyuncular pas dediğinde, **WHEN** bir oyuncu 8 sn penceresinde ilk yasal kartı oynadığında, **THEN** tüm ekranlarda sayaç `<= 250 ms` içinde kilitli duruma geçer, kabul edilen aynı `instance_id` tüm istemcilerin merkezinde vurgulanır, reddedilen oyuncuların `InHand` sayısı değişmez ve aksiyon logunda reddetme gerekçesi görünür.

## Open Questions

1. **Gelecek Ek Paketler (*Keşiş Hataları* vb.) & Veri Kataloğu:** Temel Oyun (`168`) + Deli Balta (`108` = `276` kart) kataloğu `unity-game/Assets/StreamingAssets/Data/Cards/` altında tamamlandı; ileride eklenebilecek *Keşiş Hataları* (`Ozan`, `Gnom`) gibi ek paketler aynı modüler `expansion_id` şeması üzerinden sıfır kod değişikliğiyle sisteme dahil edilecektir. *(Sahip: Kullanıcı + Tasarım · Hedef: İleriki Ek Paketler)*

