# Turn State Machine & Win Rules

> **Status**: Approved
> **Author**: User + Antigravity
> **Last Updated**: 2026-12-17
> **Last Verified**: 2026-12-17
> **Implements Pillar**: Classic Tabletop Munchkin Fidelity & Fair Peer-Equal Online Tabletop

## Summary

**Turn State Machine & Win Rules**, Munchkin PC'de `3–6` oyunculu maçların saat yönündeki tur sırasını, klasik 5 fazlı tur akışını (*Tur Başı Düzenleme → Kapıyı Tekmele → Belaya Bulaş / Odayı Yağmala → Savaş Sonrası Düzenleme & Takas Teslim Kilidi → Hayırseverlik*) ve kesin zafer kurallarını tarafsız `MatchServer` otoritesiyle yöneten çekirdek sistemdir. Seviye 10 zaferinin yalnızca canavar öldürerek kazanılmasını, Elf seviye-10 yardım giriş yasağını (`level + |active_monsters| >= 10`), *İlahi Müdahale* veya `1` canavarlı savaşa yasal katılan `8.` seviye Elf + ek canavar zaferi ile Eş Birinciliği ve klasik Ölüm Yağması + sonraki turda `4+4` kartla canlanma akışını güvence altına alır. Kopma anlarında mevcut fazı bozulmadan dondurur ve her turun sonunda şifreli otomatik kayıt (*encrypted autosave*) tetikler.

> **Quick reference** — Layer: `Core` · Priority: `MVP` · Key deps: `Card & Deck Data Engine, Multiplayer & Lobby Sync`

## Overview

**Turn State Machine & Win Rules**, Munchkin PC'de her maçın saat yönündeki tur sırasını, klasik 5 fazlı tur akışını (*Tur Başı Düzenleme → Kapıyı Tekmele → Belaya Bulaş / Odayı Yağmala → Takas Teslim Kontrolü → Hayırseverlik / Bağış*) ve kesin kazanma koşullarını tarafsız `MatchServer` otoritesi altında yürüten çekirdek kural katmanıdır (*Hızlı Oyun varyantı kapalıdır*). Kart oynama zamanlama pencerelerini (`Card & Deck Data Engine`) aktif faza bağlar, önceki turdan kalan gecikmeli takas teslimi tamamlanmadan tur geçişini kilitler, bağlantı kopmalarında turu güvenle duraklatıp sürdürür ve her turun sonunda şifreli otomatik kayıt (*encrypted autosave*) tetikler (`Multiplayer & Lobby Sync`); ayrıca Seviye 10 zaferinin yalnızca canavar öldürerek kazanılması, Elf'in doğrudan `10.` seviyeye çıkacağı savaşa yardıma gidememesi ve çoklu Keşiş + *İlahi Müdahale* ya da `1` canavarlı savaşa yasal katılan `8.` seviye Elf + sonradan eklenen canavar zaferi ile gerçekleşen Eş Birincilik kurallarını denetler. Uygulama düzeyindeki durum makinesi deseni ve sunucu senkron kancaları mimari aşamada oluşturulacak ADR ile kesinleştirilecektir (`[Provisional — ADR hedefli: /create-architecture]`). Oyuncu açısından bu sistem, masadaki herkesin sırasını, ne zaman hamle yapabileceğini ve 9. seviyeden 10. seviyeye giden o son gerilimli zafer adımının adil kurallarını net, akıcı ve hatasız biçimde hissetmesini sağlar.

## Detailed Design

> *Review note: `Solo/Lean` modu nedeniyle uzman incelemesi (`systems-designer`, `gameplay-programmer`, `engine-programmer`) atlandı; üretime geçmeden manuel gözden geçirilmesi gerekir.*

### Core Rules

1. **Maç Başlangıcı, Başlangıç Koltuğu ve Saat Yönünde Tur Sırası:**
   - `Multiplayer & Lobby Sync` oturumu `InMatch` durumuna geçirdiğinde tüm `3–6` oyuncu `level = 1` ile başlar; `Card & Deck Data Engine` her oyuncuya `4` Kapı + `4` Hazine kartı (`initial_hand_per_deck = 4`) dağıtır.
   - İlk turu başlatacak koltuk (`starting_seat_index`) `MatchServer` tarafından `match_seed` ile deterministik ve tarafsız biçimde seçilir *(oda kuran oyuncuya hiçbir öncelik tanınmaz)*.
   - Her tur bitiminde sıra saat yönünde bir sonraki koltuğa geçer (`(current_seat_index + 1) % player_count`); *Hızlı Oyun (Quick Game)* varyantı tamamen kapalıdır.

2. **Klasik 5 Fazlı Tur Akışı:**
   1. **Tur Başı Düzenleme (`StartOfTurnPrep`):** Aktif oyuncu ekipman kuşanabilir/çıkarabilir (`Equipped` ↔ `90° InBackpack`), kalıcı `equipment` kartlarını elinden doğrudan `90° InBackpack`'e indirebilir (`one_shot`, `class`, `race` indirilemez), `InBackpack`'teki pasif eşyayı el limiti dolmamışsa (`hand_count < hand_limit`) eline alabilir, **tek seferde en az `1000` Altın** karşılığı eşya satabilir (turlar arası `400 + 600` birikmez, `1000` katını aşan küsurat yanar, `9→10` hariç), `own_turn` kartlarını (*Seviye Atla*, *Sınıf*, *Irk* — değişen/bırakılan doğrudan `InDiscard`, *Hamal*, *T.C. Zindan Yolları Haritası*, *Kirli Çıkı*, *Bit Pazarı* vb.) oynayabilir, yeni takas teklifi başlatabilir veya önceki turdan kalan gecikmeli takas borcunu teslim edebilir. Ayrıca önceki turda çalınmış, lanetlenmiş veya satılmış *Bumerançer* bu fazın başında eski sahibine geri döner. *(Ölü durumdaki oyuncu bu fazın hemen başında `4` Kapı + `4` Hazine kartı çekerek canlanır.)*
   2. **Kapıyı Tekmele (`KickOpenTheDoor`):** Aktif oyuncu Kapı destesinden `1` açık kart (`RevealedOnTable`) çeker:
      - **Canavar:** `CombatSubflow` alt fazına geçilir (`ResolutionWindow = ActiveCombatFIFO` → `PostCombatWindow8s` / `EscapeRollWindow`).
      - **Lanet:** Derhâl çözülür (`anytime_curse_cancel` — *Dilek Yüzüğü* — veya `kick_open_door` korumalı *Muskalı Takunya*, *Ork* `-1` seviye ödemesi ile engellenebilir; *Folyo Şapka* yalnızca oyuncuların oynadığı lanetleri engeller, Kapıdan açılanları engellemez).
      - **İlahi Müdahale (`special_handler_id = divine_intervention`):** Oyundaki tüm *Keşiş (Cleric)* oyuncular `+1` seviye kazanır; Seviye 10 / Eş Birincilik kontrolü derhâl çalışır *(ancak elinde `YOK OL!` / `anytime_exile_cancel` bulunan canlı bir oyuncu anında oynayarak *İlahi Müdahale* kartını `ExiledFromMatch`'e kaldırıp etkisini iptal edebilir; aynı şekilde savaş sırasında aktif canavar(lar) *YOK OL!* ile kutuya gönderilirse savaş yapılmış sayılır ve tur `PostActionAndTradeGate`'e ilerler)*.
      - **Diğer (Sınıf, Irk, Özel vb.):** Aktif oyuncunun eline (`InHand`) alınır veya kurallara uygunsa hemen oynanır (*Bit Pazarı* da çekildiğinde anında veya kendi turunda oynanabilir).
   3. **Belaya Bulaş veya Odayı Yağmala (`LookForTroubleOrLootTheRoom`):** Yalnızca Kapıdan canavar **çıkmadıysa** bu faza girilir. Aktif oyuncu ya elinden bir Canavar oynayıp savaş başlatır (*Belaya Bulaş* → `CombatSubflow`), ya da Kapı destesinden `1` kapalı kart çeker (*Odayı Yağmala*).
   4. **Savaş Sonrası Düzenleme & Takas Teslim Kontrolü (`PostActionAndTradeGate`):** Savaş veya Odayı Yağmala bittikten sonra aktif oyuncu, Hayırseverlik fazına geçmeden önce yeniden ekipman düzenleme, kalıcı `equipment` kartlarını `90° InBackpack`'e indirme (`one_shot`, `class`, `race` hariç), **tek seferde en az `1000` Altın** karşılığı eşya satma (küsurat birikmez, `9→10` hariç) ve `own_turn` kart oynama yapabilir. Ancak oyuncunun önceki bir turdan kalan aktif gecikmeli takas teslim borcu (`pending_trade_deliveries > 0`) varsa, **`MatchServer` tur bitişini kilitler** ve net uyarı gösterir *(sözleşmedeki kart ara turda hırsızlık/lanet ile kaybedildiyse `OnCardOwnershipOrZoneChanged` borcu otomatik düşürdüğü için kilit kalkar; ayrıca *Noel Dayı* Kötü Şeyi altındaki oyuncu tek başına canavar öldürene kadar savaş/yardım Hazine ödülleri ve Hazine destesinden çekim yapamaz, ancak takas (`#6`) ve `Charity` bağışı (`#7`) serbesttir — `ADR-0007`)*.
   5. **Hayırseverlik / Bağış (`Charity`):** El limiti **`5` karttır** (*Cüce* için **`6`**). **`Charity` fazında eşya satışı ve `InHand → 90° InBackpack` indirme kapalıdır** (oyuncu düzenleme/indirme/satış işlemlerini `StartOfTurnPrep` veya `PostActionAndTradeGate` fazlarında tamamlar; `Charity`'de yalnızca el limiti üzerindeki fazla kartlar dağıtılır/ıskartaya atılır). El sayısı `hand_limit` üzerindeyse aktif oyuncu fazla kartları en düşük seviyeli oyuncuya verir; aktif oyuncu tek başına en düşük seviyedeyse fazlalıkları ıskartaya (`InDiscard`) atar; en düşük seviyeyi diğer oyuncularla paylaşıyorsa (ör. `4, 4, 6, 4`), **ister `1` ister `2+` fazla kart olsun tamamını kendi istediği gibi** (ıskartaya atarak veya eşit en düşük seviyeli hayattaki oyuncular arasında dilediği gibi dağıtarak — ör. hepsini tek kişiye vererek) seçer. `Charity` tamamlandığında tur biter (`TurnEndAutosave`).

3. **Kazanma Koşulları (`Win Rules`) ve Seviye Sınırları:**
   - Oyuncu seviyesi `[1, 10]` aralığında tutulur; hiçbir lanet veya *Kötü Şeyler* etkisi bir oyuncuyu `1.` seviyenin altına düşüremez (`min_level = 1`; *Jabberwock* Kötü Şey etkisi kanon kural gereği oyuncunun seçimiyle ya **`resolved_level = 1` seviyesine düşürür** ya da tüm eşyalarını kaybettirir).
   - **Seviye 10 Kuralı & Ork Ek Seviyesi:** `9.` seviyeden `10.` seviyeye **yalnızca canavar öldürerek** (savaş zaferiyle) ulaşılabilir. `go_up_level` kartları ve `1000` Altın karşılığı eşya satışı `9.` seviyede reddedilir. **Ork (`Orc`)** oyuncu bir savaşı **tek başına** `player_combat_power - monster_combat_power > orc_overkill_margin` (`> 10`, yani en az `11` fark) ile kazanırsa canavar ödüllerine ek olarak **`+1` bonus seviye (`orc_overkill_bonus_level = 1`, `is_winning_source = true`)** kazanır.
   - **Elf Yardım Kısıtı & *Cezbedici Dizlikler* İstisnası:** Bir **Elf** oyuncu mevcut savaşta öldürülünce doğrudan `10.` seviyeye çıkacağı bir savaşa (`level + |active_monsters| >= 10`; ör. `9.` seviye Elf `1+` canavarda, `8.` seviye Elf hâlihazırda `2+` canavar varken) **gönüllü** yardım teklifi sunamaz ve katılamaz. *(Tek istisna: başka bir oyuncu **Cezbedici Dizlikler** (*Kneepads of Allure*) ile daha yüksek seviyeli bir Elf'i **zorla** savaşa dahil ederse bu Elf hazine alamaz (`0`), ancak kesilen canavar başına `+1` seviye alır ve `10.` seviyeye ulaşırsa oyunu kazanabilir (`SoloVictory`); buna karşılık *Cezbedici Dizlikler* kullanan savaş sahibi o savaşta `10.` zafer seviyesini alamaz — `is_winning_source = false`.)*
   - **İlahi Müdahale & Eş Birincilik:** Kapıdan *İlahi Müdahale* (`divine_intervention`) açıldığında oyundaki tüm *Keşiş* oyuncular `+1` seviye alır. Bu etkiyle `9.` seviyedeki **tek bir Keşiş** `10.` seviyeye çıkarsa **tek başına kazanır (`SoloVictory`)**; `9.` seviyedeki **iki veya daha fazla Keşiş** aynı anda `10.` seviyeye çıkarsa **Eş Birincilik (`SharedVictory`)** ilan edilir. Ayrıca `1` canavarlı bir savaşa yasal biçimde katılan `8.` seviye bir **Elf** yardımcı varken rakipler sonradan `2.` bir canavar ekleyip savaş kazanıldığında hem `9.` seviye sahip hem `8.` seviye Elf eşzamanlı `10.` seviyeye ulaşırsa (`trigger = monster_kill`) yine **Eş Birincilik (`SharedVictory`)** gerçekleşir. *(Başka hiçbir kural Eş Birincilik üretemez.)*
   - Zafer koşulu sağlandığı anda aktif faz derhâl kesilir ve maç `MatchWon` durumuna geçer (`Multiplayer & Lobby Sync` → `MatchEnded`).

4. **Ölüm (`Death`) ve Yeniden Doğuş Akışı (Klasik Munchkin):**
   - Canavarın *Kötü Şeyler (Bad Stuff)* etkisiyle ölen oyuncunun **Seviyesi, Irk(lar)ı (*Yarım Kan* dahil) ve Sınıf(lar)ı (*Süper Munchkin* dahil) korunur** (`is_dead_awaiting_respawn = true`).
   - Ölen oyuncunun elindeki ve masadaki tüm eşya/özel kartları (`InHand`, `Equipped`, `InBackpack`, `CheatEquipped` — yeni sahibe *Hile*siz geçer, *Hile* `InDiscard` olur — ve `Hamal` + taşıdığı eşya) açık biçimde **Ölüm Yağması (`DeathLooting`)** havuzuna konur (`Lanetli Zamazingo` bağlı eşya ölümde otomatik temizlenip yağmaya temiz gider); en yüksek seviyeli oyuncudan başlayarak (eşitlikte `match_seed` tabanlı zar sırasıyla) diğer hayattaki oyuncular sırayla `1`'er kart seçer, kalan tüm kartlar `InDiscard` yığınına gider. **Yağmasız Ölüm İstisnası (`no_corpse_looting = true`):** *Bekçi Murtaza* (*Judge Fredd*) gibi yağmasız öldüren bir canavarın Kötü Şeyi tetiklenirse `DeathLooting` açılmaz — eldeki ve masadaki tüm eşya/kartlar doğrudan `InDiscard` yığınına atılır (Seviye, Irk ve Sınıf yine korunur; *Bumerançer* de ölümle kalıcı kaybedilir).
   - Ölen kişi **aktif turun sahibiyse**, `DeathLooting` bitiminde aktif tur derhâl sona erer (`PostActionAndTradeGate` ve `Charity` atlanır, `TurnEndAutosave` tetiklenip sıra bir sonraki oyuncuya geçer); bekleyen takas teslim borçları kartlar kaybedildiği için otomatik düşer. *(Savaşta yalnızca yardımcı oyuncu öldüyse, `DeathLooting` sonrası aktif oyuncunun turu `PostActionAndTradeGate` fazından devam eder.)*
   - Ölen oyuncu kendi bir sonraki turunun başına kadar yeni kart çekemez ve bağış/takas alamaz; kendi bir sonraki turunun `StartOfTurnPrep` fazı başında `4` Kapı + `4` Hazine kartı çekerek canlanır (`is_dead_awaiting_respawn = false`) ve normal turunu oynar.

5. **Kopma Duraklatması (`TurnPaused`) ve Şifreli Tur Sonu Kaydı:**
   - `Multiplayer & Lobby Sync` kopma duraklatması (`PausedReconnectWait`, `heartbeat_timeout_sec = 10.0`) bildirdiğinde Tur Durum Makinesi mevcut fazı ve alt durumları değiştirmeden dondurur (`TurnPaused`); kopma `150 ms` çekişme tamponu içindeyken olduysa tamamlanmamış kıyaslama iptal edilir. Oyuncu döndüğünde veya oylama sonucu `TempBotControlled` devraldığında normal fazlarda tam kaldığı noktadan devam eder *(ancak kopma `PostCombatWindow8s` (`8.0` sn) veya `after_escape_roll` (`10.0` sn) sayaçları sırasında olduysa bu tepki sayaçları dönüşte sıfırdan yeniden başlar; savaş içi lanet kaynaklı zorunlu seçim duraklatmasında ise kimse kopmadığı için sayaç kaldığı ms'de donup kaldığı yerden devam eder)*.
   - Her tur bitiminde (`TurnEndAutosave`), bir sonraki oyuncunun `StartOfTurnPrep` fazı başlamadan önce `OnTurnCompleted` olayı yayınlanır ve `Multiplayer & Lobby Sync` şifreli tur sonu otomatik kaydını tüm bağlı istemcilere dağıtır.

6. **Yasaklanan İşlemler (Kısıtlar):**
   - Kapıdan canavar çıktıysa aynı turda *Belaya Bulaş* veya *Odayı Yağmala* fazına girilemez.
   - Ödenmemiş gecikmeli takas teslim borcu (`pending_trade_deliveries > 0`) varken tur bitirilemez (kart ara turda hırsızlık/lanet/ölümle kaybolup borç düşmedikçe).
   - `hand_count > hand_limit` (`5` / Cüce `6`) iken `Charity` tamamlanmadan tur sıradaki oyuncuya geçemez.
   - `9.` seviyedeki bir oyuncu canavar öldürmeden (`divine_intervention` hariç) `10.` seviyeye çıkamaz; Elf oyuncu `level + |active_monsters| >= 10` iken başka oyuncunun savaşına yardım teklifi veremez.

### States and Transitions

**Tablo 1 — Tur Durum Makinesi (`TurnPhase`):**

| Durum | Açıklama | Geçerli Çıkış Geçişleri | Tetikleyici / Koşul |
| :--- | :--- | :--- | :--- |
| `MatchInit` | Başlangıç dağıtımı (`4+4`) ve `match_seed` ile ilk koltuk seçimi | `StartOfTurnPrep` | Tüm oyuncular `level = 1` ve başlangıç elleri dağıtıldı |
| `StartOfTurnPrep` | Tur başı düzenleme (ölü oyuncuysa başta `4+4` çekip canlanma) | `KickOpenTheDoor`, `TurnPaused` | Aktif oyuncu "Kapıyı Tekmele" aksiyonunu seçer |
| `KickOpenTheDoor` | Kapıdan `1` açık kart çekimi ve anlık kart türü yönlendirmesi | `CombatSubflow`, `LookForTroubleOrLootTheRoom`, `MatchWon`, `TurnPaused` | Canavar → `CombatSubflow`; *İlahi Müdahale* zaferi → `MatchWon`; Lanet/Diğer çözüldü → `LookForTroubleOrLootTheRoom` |
| `LookForTroubleOrLootTheRoom` | Kapıdan canavar çıkmadığında *Belaya Bulaş* veya *Odayı Yağmala* seçimi | `CombatSubflow`, `PostActionAndTradeGate`, `TurnPaused` | Elden canavar oynandı → `CombatSubflow`; `1` kapalı Kapı çekildi → `PostActionAndTradeGate` |
| `CombatSubflow` | Savaş, açık pazarlık, 8 sn pencere ve kaçış alt akışı (`Combat` sistemi yönetir) | `PostActionAndTradeGate`, `DeathLooting`, `MatchWon`, `TurnPaused` | Canavar öldü + Seviye `10` → `MatchWon`; normal zafer/kaçış → `PostActionAndTradeGate`; *Bad Stuff* ölüm → `DeathLooting` |
| `DeathLooting` | Ölen oyuncunun kartlarının en yüksek seviyeden başlayarak yağmalanması | `TurnEndAutosave`, `PostActionAndTradeGate`, `TurnPaused` | Aktif oyuncu öldüyse yağma bitince → `TurnEndAutosave`; yalnızca yardımcı öldüyse → `PostActionAndTradeGate` |
| `PostActionAndTradeGate` | Savaş/yağma sonrası serbest düzenleme ve gecikmeli takas teslim kilidi | `Charity`, `TurnPaused` | Oyuncu "Turu Bitir" ister VE `pending_trade_deliveries == 0` |
| `Charity` | El limiti (`5` / Cüce `6`) fazlası kartların bağışı veya ıskartası | `TurnEndAutosave`, `TurnPaused` | `hand_count <= hand_limit` sağlandı |
| `TurnEndAutosave` | Şifreli tur sonu kaydı tetiklemesi ve saat yönünde sıra devri | `StartOfTurnPrep` | Autosave dağıtıldı → `current_seat_index = (current_seat_index + 1) % player_count`, `turn_number += 1` |
| `TurnPaused` | Oyuncu kopmasında (veya savaş içi zorunlu lanet seçiminde) faz ve sayaçların dondurulduğu bekleme durumu | *Dondurulmuş önceki `TurnPhase`* | Kopan oyuncu geri bağlandı / `TempBotControlled` devraldı (`8.0` sn & `10.0` sn sıfırdan başlar) veya lanet seçimi tamamlandı (kaldığı ms'ten devam eder) |
| `MatchWon` | Maç zaferi ilan edildi (`SoloVictory` veya `SharedVictory`) | *(Uç durum)* | `Multiplayer & Lobby Sync` oturumu `MatchEnded` ekranına geçirir |

**Tablo 2 — Zafer Sonucu Durumları (`WinConditionOutcome`):**

| Durum | Koşul |
| :--- | :--- |
| `Ongoing` | Hiçbir oyuncu `level == 10` değil |
| `SoloVictory` | Tek bir oyuncu canavar öldürerek (veya tek `9.` seviye Keşiş *İlahi Müdahale* ile) `level == 10` oldu |
| `SharedVictory` | `2+` `9.` seviye Keşiş *İlahi Müdahale* ile VEYA `1` canavarlı savaşa yasal katılan `8.` seviye Elf + `9.` seviye sahip sonradan eklenen `2.` canavarla eşzamanlı `level == 10` oldu |

### Interactions with Other Systems

| Sistem | Yön & Arayüz Sahibi | Akan Veri / Olaylar |
| :--- | :--- | :--- |
| **Card & Deck Data Engine** (`card-deck-engine.md`) | Çift yönlü · `Turn` faz sahibi, `Card & Deck` deste/pencere otoritesi | **Dışarı:** Başlangıç/canlanma dağıtımı (`4+4`), Kapı çekim komutları, aktif `TurnPhase` → `timing_window` eşlemesi (`anytime_exile_cancel` dahil). **İçeri:** Çekilen kart kategorisi (*Canavar/Lanet/Diğer*), `special_handler_id = divine_intervention` / `ExiledFromMatch` olayları ve `InHand` kart sayısı. *(Çift yönlü doğrulandı.)* |
| **Multiplayer & Lobby Sync** (`multiplayer-lobby-sync.md`) | Çift yönlü · `Multiplayer` oturum/ağ sahibi, `Turn` faz/kayıt tetikleyici | **İçeri:** `InMatch` başlangıç / kayıttan yükleme sinyali, `PausedReconnectWait` duraklatma/devam kancası. **Dışarı:** `OnTurnCompleted` (şifreli tur sonu autosave tetikleyici) ve `MatchWon` (`MatchEnded` geçişi). *(Çift yönlü doğrulandı.)* |
| **Character, Equipment & Restrictions** (`character-equipment.md`) | Çift yönlü · `Character` stat/sınıf/ırk sahibi, `Turn` zafer/limit denetleyici | **İçeri:** Oyuncu seviyesi, ırkı (Elf/Cüce kontrolü), sınıfı (Keşiş kontrolü) ve `is_dead_awaiting_respawn` durumu. **Dışarı:** Seviye güncelleme komutu (`[1, 10]` clamp + 9→10 kural kilidi). |
| **Combat, Open Bribery & Reaction Window** (`design/gdd/combat-bribery.md`) | Çift yönlü · `Turn` üst akış sahibi, `Combat` alt faz yürütücü | **Dışarı:** `CombatSubflow` başlatma sinyali ve Elf seviye-10 yardım giriş yasağı (`level + |active_monsters| >= 10`) bayrağı. **İçeri:** Savaş sonucu (canavar öldürüldü + kazanılan seviye / kaçış / *Bad Stuff* ölüm kimlikleri; `MatchWon > DeathLooting` önceliği). |
| **Delayed Trade & Contract Risk** `[Provisional]` | Çift yönlü · `Trade` sözleşme sahibi, `Turn` teslim kapısı denetleyici | **İçeri:** Aktif oyuncunun `pending_trade_deliveries` sayısı ve takas tamamlandı/düştü olayları. **Dışarı:** `PostActionAndTradeGate` kilit durumu ve ölümde borç düşürme sinyali. |
| **Gold Selling & Charity** `[Provisional]` | Çift yönlü · `Economy` satış/bağış kuralları sahibi, `Turn` faz yöneticisi | **Dışarı:** Satışa izinli fazlar (`StartOfTurnPrep`, `PostActionAndTradeGate`; `Charity`'de satış/indirme kapalı), `Charity` fazı başlangıcı ve en düşük seviye listesi. **İçeri:** Satıştan kazanılan seviye (tek seferde `1000+` Altın, 9→10 engelli) ve `Charity` tamamlandı onayı (`hand_count <= hand_limit`). |
| **AI Bot Decision Engine** `[Provisional]` | Çift yönlü · `Turn` aktif koltuk/faz yayıncı, `AI Bot` karar üretici | **Dışarı:** Aktif bot koltuğunun mevcut `TurnPhase` ve yasal aksiyon listesi. **İçeri:** Botun faz geçişi, Belaya Bulaş/Odayı Yağmala ve Ölüm Yağması seçimleri. |
| **2.5D Tabletop, 3D Dice & VFX** `[Provisional]` | Tek yönlü (salt okunur) · `Turn` olay yayıncı | **Dışarı:** Aktif koltuk vurgusu, faz çubuğu, takas teslim kilidi uyarısı, Ölüm Yağması sırası ve `SoloVictory`/`SharedVictory` kutlama olayları. |
| **Tabletop Audio & SFX** `[Provisional]` | Tek yönlü (salt okunur) · `Turn` olay yayıncı | **Dışarı:** Tur geçişi, *Kapıyı Tekmele* açılışı, takas kilidi uyarısı, `DeathLooting` ve `SoloVictory`/`SharedVictory` ses olayları. |

## Formulas

> *Review note: `systems-designer` sınır kontrolü (min, maks, 0 ve geri bildirim döngüsü analizi) uygulandı; `entities.yaml` sabitleriyle çakışma yok.*

### 1. Saat Yönünde Sonraki Aktif Koltuk (`next_seat_index`)

The `next_seat_index` formula is defined as:

`next_seat_index = (current_seat_index + 1) % player_count`

*(İlk tur başlangıç koltuğu: `starting_seat_index = hash64(match_seed, 0x5455524E) % player_count` — Host önceliği olmadan deterministik seçim.)*

**Variables:**
| Variable | Type | Range | Source | Description |
|----------|------|-------|--------|-------------|
| current_seat_index | int | 0–5 | calculated | Mevcut turun sahibi olan koltuğun sıfır tabanlı indeksi |
| player_count | int | 3–6 | calculated | Maçtaki toplam koltuk sayısı (insan + AI bot; `MatchInit`'te `>= 3` zorunlu) |

**Output Range:** `0` ila `player_count - 1`. `player_count = 0` durumunda sıfıra bölme (`% 0`) oluşacağı için lobi giriş doğrulaması `player_count ∈ [3, 6]` sınırını zorunlu kılar. Ölü durumdaki oyuncunun koltuğu atlanmaz; kendi turunun `StartOfTurnPrep` başında `4+4` kart çekerek canlanır.
**Example:** `4` oyunculu maçta `current_seat_index = 3` (4. koltuk) turunu tamamladığında `(3 + 1) % 4 = 0` (1. koltuk) sırayı alır.

### 2. Kural Kısıtlı Yeni Seviye (`resolved_level`)

The `resolved_level` formula is defined as:

`resolved_level = clamp(current_level + level_delta, min_level, max_allowed_level)`

*(Burada `max_allowed_level = win_level` yalnızca `is_winning_source == true` iken; aksi hâlde `max_allowed_level = win_level - 1 = 9`.)*

**Variables:**
| Variable | Type | Range | Source | Description |
|----------|------|-------|--------|-------------|
| current_level | int | 1–9 | calculated | Oyuncunun işlem öncesi mevcut seviyesi (`10` olunca maç zaten biter) |
| level_delta | int | -9–12 | calculated | Canavar öldürme (`+1` ila `+12` çoklu canavarda), `go_up_level`/`1000+` Altın satışı/`divine_intervention` (`+1`), lanet/*Bad Stuff* (`-1` ila `-5`) veya *Jabberwock* `Seviye 1`'e düşüş (`min_level - current_level`, `9.` seviyede `-8` — alt sınır `-9`) seviye farkı |
| min_level | int | 1–1 | constant | Bir oyuncunun düşebileceği en düşük seviye (`1`) |
| win_level | int | 10–10 | constant | Maç zaferi için gereken seviye (`10`) |
| is_winning_source | bool | 0–1 | calculated | Artışın yasal 10. seviye kaynağı (canavar öldürme veya Keşiş için `divine_intervention`) olup olmadığı |

**Output Range:** `1` ila `10` (yasal zafer kaynağı yoksa tavan `9`). Sınır testleri: `current_level = 1, level_delta = -3` → `1` (asla `0` veya negatif olmaz); `current_level = 9, level_delta = +1, is_winning_source = false` → `9` (9→10 kilitli); `current_level = 9, level_delta = +2, is_winning_source = true` → `10` (asla `11` olmaz); `level_delta = 0` → `current_level` değişmez. *(Geri bildirim döngüsü: yükselen seviye savaş gücünü artırır; bu pozitif döngü diğer oyuncuların lidere odaklanması, Elf seviye-10 yardım giriş yasağı (`level + |active_monsters| >= 10`) ve yalnızca canavar öldürerek 10 olma kapısı ile dengelenir.)*
**Example:** `8.` seviyedeki oyuncu `2` seviye veren bir canavarı öldürdüğünde (`is_winning_source = true`): `clamp(8 + 2, 1, 10) = 10` (zafer). `9.` seviyedeki oyuncu `go_up_level` oynamaya çalışırsa (`is_winning_source = false`) istek reddedilir ve tavan `9` kalır.

### 3. Hayırseverlik Fazla Kart Sayısı (`charity_excess_cards`)

The `charity_excess_cards` formula is defined as:

`charity_excess_cards = max(0, hand_count - hand_limit)`

*(Burada `hand_limit = dwarf_hand_limit` (`6`) eğer `is_dwarf == true`, aksi hâlde `base_hand_limit` (`5`). Masadaki `90° InBackpack` eşyaları `hand_count` içine dahil edilmez.)*

**Variables:**
| Variable | Type | Range | Source | Description |
|----------|------|-------|--------|-------------|
| hand_count | int | 0–25 | calculated | Aktif oyuncunun `Charity` fazındaki `InHand` kart adedi |
| base_hand_limit | int | 5–5 | data file | Standart tur sonu el limiti (`5` kart) |
| dwarf_hand_limit | int | 6–6 | data file | Cüce (*Dwarf*) ırkı tur sonu el limiti (`6` kart) |
| is_dwarf | bool | 0–1 | calculated | Aktif oyuncunun geçerli ırkları arasında Cüce bulunup bulunmadığı (*Yarım Kan* dahil) |

**Output Range:** `0` ila `20` kart. `hand_count = 0` veya `hand_count <= hand_limit` iken sonuç `0` olur (negatif çıkmaz ve `Charity` anında tamamlanır). Oyuncu `Charity` sırasında Cüce ırkını kaybederse `hand_limit` `6`'dan `5`'e düşer ve `charity_excess_cards` anlık olarak yeniden hesaplanır.
**Example:** Cüce olmayan bir oyuncunun elinde `8` kart varken: `max(0, 8 - 5) = 3` fazla kart en düşük seviyeli oyuncuya verilir (aktif oyuncu en düşük seviyeyi paylaşıyorsa `1` ya da `2+` fazla kartın tamamını ıskartaya atmak, bir kısmını/tamamını eşit en düşük seviyeli hayattaki oyunculara vermek kendi inisiyatifindedir; `Charity` içinde yeni satış veya `InHand → InBackpack` indirme yapılamaz).

### 4. Zafer ve Eş Birincilik Değerlendirmesi (`win_outcome`)

The `win_outcome` formula is defined as:

`win_outcome = SoloVictory if |win_candidates| == 1 else (SharedVictory if |win_candidates| >= 2 and trigger in {divine_intervention, monster_kill} else Ongoing)`

*(Burada `win_candidates = { p ∈ players | p.level == win_level }`.)*

**Variables:**
| Variable | Type | Range | Source | Description |
|----------|------|-------|--------|-------------|
| win_candidates | set<player_id> | 0–6 | calculated | `resolved_level` sonrası `level == win_level` (`10`) olan oyuncular kümesi |
| win_level | int | 10–10 | constant | Zafer seviyesi (`10`) |
| trigger | enum | monster_kill \| divine_intervention \| none | calculated | Zafer değerlendirmesini tetikleyen kural kaynağı |

**Output Range:** `Ongoing` | `SoloVictory` | `SharedVictory`. `|win_candidates| == 0` → `Ongoing`; `|win_candidates| == 1` → `SoloVictory`; `|win_candidates| >= 2` ve (`trigger == divine_intervention` VEYA `1` canavarlı savaşa yasal giren `8.` seviye Elf'e sonradan eklenen canavarla eşzamanlı `monster_kill` zaferi) → `SharedVictory`.
**Example:** Oyunda iki `9.` seviye Keşiş varken Kapıdan *İlahi Müdahale* açıldığında (`|win_candidates| = 2`, `trigger = divine_intervention`) → `SharedVictory`. `1` canavarlı savaşa katılan `8.` seviye Elf ile `9.` seviye sahip sonradan eklenen `2.` canavarı da kesip eşzamanlı `10` olduğunda (`trigger = monster_kill`) → `SharedVictory`.

## Edge Cases

> *Review note: `Solo/Lean` modu nedeniyle Bölüm E için ayrıca `systems-designer` uzman incelemesi atlandı (yalnızca D ve H bölümlerinde çalışır); üretime geçmeden manuel gözden geçirilmesi gerekir.*

- **Eğer 1. seviyedeki bir oyuncu seviye kaybettiren bir lanet veya *Kötü Şeyler* etkisine maruz kalırsa:** `resolved_level` alt sınırı gereği seviye `min_level = 1` değerinde sabitlenir; hiçbir oyuncu `0.` veya negatif seviyeye düşmez.
- **Eğer 9. seviyedeki bir oyuncu `go_up_level` kartı oynamaya veya `1000` Altınlık eşya satıp seviye kazanmaya çalışırsa:** `MatchServer` isteği reddeder, kart elde/masada kalır, seviye `9` olarak korunur ve *"Seviye 10 yalnızca canavar öldürerek kazanılabilir"* uyarısı gösterilir.
- **Eğer bir Elf oyuncu doğrudan `10.` seviyeye çıkacağı bir savaşa (`level + |active_monsters| >= 10`) gönüllü yardım teklifi vermeye çalışırsa:** `MatchServer` teklifi reddeder (`9.` seviye Elf `1+` canavarda, `8.` seviye Elf hâlihazırda `2+` canavar varken gönüllü giremez); yalnızca *(a)* `1` canavarlı savaşa yasal katılan `8.` seviye Elf'e sonradan eklenen `2.` canavarın kesilmesiyle eşzamanlı `SharedVictory` oluşabilir veya *(b)* başka bir oyuncu **Cezbedici Dizlikler** (*Kneepads of Allure*) ile daha yüksek seviyeli bir Elf'i **zorla** yardıma sokarsa zorlanan Elf `0` hazine alır, kesilen canavar başına `+1` seviye kazanır ve `10.` seviyeye ulaşırsa oyunu kazanabilir (`SoloVictory`; *Cezbedici Dizlikler* kullanan savaş sahibi o savaşta `is_winning_source = false` ile `9.` seviyede kalır, bu yüzden `SharedVictory` oluşmaz).
- **Eğer Kapıdan *İlahi Müdahale* (`divine_intervention`) açıldığında oyunda (a) hiç Keşiş yoksa, (b) tek bir 9. seviye Keşiş varsa, (c) iki veya daha fazla 9. seviye Keşiş varsa veya (d) elinde `YOK OL!` (`anytime_exile_cancel`) bulunan bir oyuncu müdahale ederse:** (a) Hiçbir oyuncu seviye almaz, kart ıskartaya gider ve tur normal biçimde `LookForTroubleOrLootTheRoom` fazına devam eder; (b) o Keşiş `10.` seviyeye çıkar ve `SoloVictory` ilan edilir; (c) tüm 9. seviye Keşişler eşzamanlı `10.` seviyeye çıkar ve `SharedVictory` (Eş Birincilik) ilan edilerek maç derhâl `MatchWon` durumuna geçer; (d) *YOK OL!* kartı *İlahi Müdahale*'yi kalıcı `ExiledFromMatch`'e kaldırır, hiçbir Keşiş seviye almaz ve tur `LookForTroubleOrLootTheRoom` fazına sürer.
- **Eğer bir savaşta hem aktif oyuncu hem de yardımcı oyuncu aynı anda *Kötü Şeyler (Bad Stuff)* etkisiyle ölürse:** Önce aktif oyuncunun, ardından yardımcı oyuncunun kartları `DeathLooting` havuzunda en yüksek seviyeli **hayattaki** oyunculardan başlanarak yağmalanır (ölü oyuncular yağmaya katılamaz); her iki oyuncunun bekleyen gecikmeli takas borçları düşer, aktif oyuncunun turu `Charity` atlanarak `TurnEndAutosave` ile biter ve her iki oyuncu kendi bir sonraki turlarının `StartOfTurnPrep` fazında `4` Kapı + `4` Hazine çekerek canlanır.
- **Eğer ölü durumdaki bir oyuncunun (`is_dead_awaiting_respawn = true`) sırası geldiğinde Kapı veya Hazine destesi (+ ıskartası) tamamen boşsa:** `Card & Deck Data Engine` yalnızca kalan mevcut kartları dağıtır (boşsa `0` kart), oyuncu buna rağmen canlanır (`is_dead_awaiting_respawn = false`), oyun kilitlenmez ve tur normal biçimde `StartOfTurnPrep` fazından devam eder.
- **Eğer aktif oyuncunun önceki bir turdan kalan gecikmeli takas teslim borcu (`pending_trade_deliveries > 0`) varken `PostActionAndTradeGate` fazında "Turu Bitir" istenirse:** `MatchServer` faz geçişini reddeder, borçlu kartı vurgular ve teslim yapılana kadar `Charity` fazına geçilmez *(ancak borç kartı ara turda hırsızlık, lanet veya ölümle kaybedildiyse `OnCardOwnershipOrZoneChanged` borcu otomatik düşürdüğü için kilit kalkar)*.
- **Eğer `Charity` fazında aktif oyuncu en düşük seviyeyi diğer oyuncularla paylaşıyorsa (ör. `4, 4, 6, 4`), kendisi en düşük seviyede değilken birden fazla eşit en düşük seviyeli rakip varsa veya bu eşitlikte ölü bir oyuncu varsa:** Ölü durumdaki oyuncular (`is_dead_awaiting_respawn = true`) bağış alamaz; `Charity` fazında eşya satışı veya `InHand → 90° InBackpack` indirme yapılamaz. Aktif oyuncu en düşük seviyeyi paylaşıyorsa ıskartaya atma veya hayattaki eşit en düşük seviyeli oyunculara verme kararını; kendisi en düşük seviyede değilken birden fazla eşit en düşük seviyeli hayattaki rakip varsa da (`1` veya `2+` fazla kartın tamamını, ör. hepsini tek kişiye vererek) nasıl dağıtacağını serbestçe seçer. Ayrıca `Charity` sırasında Cüce ırkı kaybedilirse `hand_limit` anında `6`'dan `5`'e düşer ve fazla kart yeniden denetlenir.
- **Eğer bir oyuncu *Bekçi Murtaza* gibi `no_corpse_looting = true` bir canavarla ölürse veya *Noel Dayı* Kötü Şey etkisine yakalanırsa:** (a) `no_corpse_looting` ölümünde `DeathLooting` havuzu açılmaz; oyuncunun el ve masa kartları doğrudan `InDiscard`'a gider, Seviye/Irk/Sınıf kartları korunur ve aktif oyuncuysa tur hemen `TurnEndAutosave` ile biter. (b) *Noel Dayı* cezası altındaki oyuncu tek başına bir canavarı yenene kadar yalnızca savaş/yardım Hazine ödüllerini ve Hazine destesinden çekimi alamaz; ancak Gecikmeli Takas (`#6`) ve `Charity` bağışı (`#7`) serbesttir (`ADR-0007`).
- **Eğer *YOK OL!* (*Annihilation*) kartıyla oyundaki bir kart hedeflenirse:** Kart `InDiscard` yerine `ExiledFromMatch` bölgesine gider ve maç boyunca hiçbir yeniden karıştırma veya çöpten alma mekaniğiyle oyuna geri dönmez.
- **Eğer bir oyuncunun bağlantısı `DeathLooting`, `PostActionAndTradeGate`, `Charity` veya kaçış penceresinin (`after_escape_roll` `10.0` sn) ortasında koparsa:** `Multiplayer & Lobby Sync` `PausedReconnectWait` (`heartbeat_timeout_sec = 10.0`) sinyaliyle Tur Durum Makinesi mevcut fazı ve alt seçimleri değiştirmeden `TurnPaused` durumuna dondurur (`150 ms` çekişme tamponu içindeyse iptal edilir); oyuncu geri döndüğünde veya oylama sonucu `TempBotControlled` devraldığında normal fazlarda tam kaldığı noktadan devam edilirken `PostCombatWindow8s` (`8.0` sn) ve `after_escape_roll` (`10.0` sn) tepki sayaçları sıfırdan yeniden başlar (`CombatPaused` zorunlu lanet seçimi duraklatmasında ise kaldığı ms'ten devam eder). Şifreli autosave yalnızca tur eksiksiz bittiğinde (`TurnEndAutosave`) alınır.

## Dependencies

### Upstream Dependencies (Bu Sistemin Bağımlı Olduğu Sistemler — Çift Yönlü Doğrulandı)
- **`Card & Deck Data Engine`** (`design/gdd/card-deck-engine.md`) · **Hard:**
  - Maç başlangıcı ve ölüm sonrası canlanma dağıtımı (`initial_hand_per_deck = 4`), Kapıyı Tekmele açık kart çekimi, Odayı Yağmala kapalı kart çekimi, aktif `TurnPhase` → `timing_window` eşlemesi (`anytime_exile_cancel` / `ExiledFromMatch` dahil), `special_handler_id = divine_intervention` olayı ve `InHand` el sayısı sorgusu için zorunlu bağımlıdır.
  - *(Çift yönlü tutarlılık doğrulandı: `card-deck-engine.md` bu sistemi Hard Downstream olarak listeler.)*
- **`Multiplayer & Lobby Sync`** (`design/gdd/multiplayer-lobby-sync.md`) · **Hard:**
  - `InMatch` başlangıç / şifreli kayıttan yükleme sinyali, kopma duraklatması (`PausedReconnectWait` → `TurnPaused`) ve her tur sonunda `OnTurnCompleted` olayıyla şifreli otomatik kayıt (*encrypted autosave*) dağıtımı ile `MatchWon` → `MatchEnded` geçişi için zorunlu bağımlıdır.
  - *(Çift yönlü tutarlılık doğrulandı: `multiplayer-lobby-sync.md` bu sistemi Hard Downstream olarak listeler.)*

### Downstream Dependents (Bu Sisteme Bağımlı Sistemler)
> *Not: `#6–#10` sistemleri henüz tasarlanmadığı için `[Provisional]` durumundadır; `#4` ve `#5` çift yönlü bağımlılıkları doğrulanmıştır.*

- **`Character, Equipment & Restrictions`** (`design/gdd/character-equipment.md`) · **Hard** — Oyuncu seviyesi (`[1, 10]`), ırk (Elf/Cüce), sınıf (Keşiş) ve `is_dead_awaiting_respawn` durumunun tur fazları ve 9→10 kuralıyla senkronizasyonu için zorunlu bağımlıdır.
- **`Combat, Open Bribery & Reaction Window`** (`design/gdd/combat-bribery.md`) · **Hard** — `KickOpenTheDoor` veya `LookForTroubleOrLootTheRoom` içinden `CombatSubflow` başlatılması, Elf seviye-10 yardım giriş yasağı (`level + |active_monsters| >= 10`), canavar zaferi seviye artışı (`is_winning_source = true`) ve *Bad Stuff* ölümünün `DeathLooting`'e aktarılması (`MatchWon` önceliği korunarak) için zorunlu bağımlıdır.
- **`Delayed Trade & Contract Risk`** (`design/gdd/delayed-trade.md` `[Provisional]`) · **Hard** — Aktif oyuncunun sırası geldiğinde `PostActionAndTradeGate` teslim kilidi (`pending_trade_deliveries > 0`) ve ölüm hâlinde borcun otomatik düşürülmesi için zorunlu bağımlıdır.
- **`Gold Selling & Charity`** (`design/gdd/gold-selling-charity.md` `[Provisional]`) · **Hard** — Satışa izinli fazların (`StartOfTurnPrep`, `PostActionAndTradeGate`; `Charity`'de satış/indirme kapalı) denetlenmesi, tek seferde `1000+` Altın (küsurat birikmez, 9→10 engelli) kuralı ve `Charity` fazının (`charity_excess_cards`, en düşük seviye paylaşımı) yürütülmesi için zorunlu bağımlıdır.
- **`AI Bot Decision Engine`** (`design/gdd/ai-bot-engine.md` `[Provisional]`) · **Soft** — Bot koltuğunun sırası geldiğinde aktif `TurnPhase`, yasal aksiyon listesi ve `DeathLooting` seçim kancaları için bağlanır.
- **`2.5D Tabletop, 3D Dice & VFX`** (`design/gdd/tabletop-presentation-vfx.md` `[Provisional]`) · **Soft (Sunum)** — Aktif koltuk vurgusu, 5 fazlı tur göstergesi, takas teslim kilidi uyarısı, Ölüm Yağması sırası ve `SoloVictory` / `SharedVictory` kutlama olaylarını salt okunur dinler.
- **`Tabletop Audio & SFX`** (`design/gdd/tabletop-audio-sfx.md` `[Provisional]`) · **Soft (Sunum)** — Tur geçişi, *Kapıyı Tekmele*, takas kilidi, Ölüm Yağması ve `SoloVictory` / `SharedVictory` ses olaylarını salt okunur dinler.

## Visual/Audio Requirements

- Bu sistem doğrudan görsel veya ses oynatmaz; aktif koltuk vurgusu, 5 faz geçişi, *Kapıyı Tekmele* açılışı, gecikmeli takas teslim kilidi uyarısı, `DeathLooting` yağma sırası, yeniden doğuş (`4+4`) ve `SoloVictory` / `SharedVictory` kutlama olaylarını `2.5D Tabletop, 3D Dice & VFX` (#8) ve `Tabletop Audio & SFX` (#10) sistemlerine yayınlar.

## Game Feel

- Aktif tur geçişi ve 5 faz çubuğu `<= 150 ms` içinde net görsel/işitsel vurguyla sıranın kimde olduğunu hissettirir; `9.` seviyedeki bir oyuncu savaşa girdiğinde veya *İlahi Müdahale* açıldığında masa gerilimi artırılarak son zafer adımı belirginleştirilir.

## UI Requirements

- **5 Fazlı Tur Çubuğu & Aktif Koltuk Vurgusu:** Mevcut fazı, tur numarasını, aktif oyuncunun portresini ve o fazda yasal birincil aksiyon butonlarını (*Kapıyı Tekmele*, *Belaya Bulaş*, *Odayı Yağmala*, *Turu Bitir*) gösterir.
- **Takas Teslim Kilidi & Hayırseverlik Paneli:** `pending_trade_deliveries > 0` iken "Turu Bitir" butonunu kilitleyip borçlu kartı işaretler; `Charity` fazında fazla kart sayacını (`charity_excess_cards`) ve en düşük seviye paylaşımında *"Iskartaya At / Bağışla"* seçimlerini sunar.
- **Ölüm Yağması & Zafer Ekranı:** `DeathLooting` sırasında açık kart havuzu ve yağma sırası göstergesi; `MatchWon` anında `SoloVictory` veya `SharedVictory` (kazanan oyuncular) özet banner'ı.

## Cross-References

| Hedef Belge | Referans Türü | Bağlanan Kural / Değer |
| :--- | :--- | :--- |
| [game-brief.md](../game-brief.md) | Temel Tasarım | Klasik 5 fazlı tur akışı (*Hızlı Oyun* kapalı), Seviye 10 canavar kuralı, Elf seviye-10 yardım giriş yasağı (`level + |active_monsters| >= 10`), çoklu Keşiş *İlahi Müdahale* Eş Birinciliği, gecikmeli takas teslim kilidi, Hayırseverlik paylaşım inisiyatifi |
| [game-pillars.md](game-pillars.md) | Tasarım Sütunları | Klasik tur akışı, Seviye 10 canavar kilidi, `PostCombatWindow8s` ve *YOK OL!* kuralları |
| [systems-index.md](systems-index.md) | Sistem Haritası | `Core` katmanı (`MVP`), `Card & Deck` ve `Multiplayer` üst bağımlılıkları, 7 alt sistem |
| [card-deck-engine.md](card-deck-engine.md) | Üst Bağımlılık (Hard) | Başlangıç/canlanma `4+4` dağıtımı, Kapı çekimi, `timing_window` eşlemesi (`anytime_exile_cancel` / `ExiledFromMatch` dahil), `divine_intervention` özel olayı, `90° InBackpack` el limiti hariçliği |
| [multiplayer-lobby-sync.md](multiplayer-lobby-sync.md) | Üst Bağımlılık (Hard) | `InMatch` başlangıcı, `PausedReconnectWait` → `TurnPaused` duraklatma kancası (`8.0` sn & `10.0` sn sıfırlama), `OnTurnCompleted` şifreli tur sonu autosave ve `MatchWon` → `MatchEnded` |
| [entities.yaml](../registry/entities.yaml) | Kayıt Defteri | `initial_hand_per_deck = 4`, `post_combat_window_sec = 8.0`, `heartbeat_timeout_sec = 10.0` + bu GDD'ye ait 4 formül ve 4 sabit |
| [character-equipment.md](character-equipment.md) | Aşağı Yönlü (Hard) | Oyuncu seviyesi (`[1, 10]`), Elf/Cüce/Keşiş/Ork bayrakları ve `is_dead_awaiting_respawn` durumu |
| [combat-bribery.md](combat-bribery.md) | Aşağı Yönlü (Hard) | `CombatSubflow` geçişi, Elf seviye-10 yardım giriş yasağı (`level + |active_monsters| >= 10`) ve *Cezbedici Dizlikler* istisnası, canavar öldürme zaferi (`is_winning_source = true`) ve *Bad Stuff* ölümü (`MatchWon > DeathLooting`) |
| `delayed-trade.md` `[Provisional]` | Aşağı Yönlü (Hard) | `PostActionAndTradeGate` teslim kilidi (`pending_trade_deliveries > 0`) ve ölüm/ara tur kaybında borç düşmesi |
| `gold-selling-charity.md` `[Provisional]` | Aşağı Yönlü (Hard) | İzinli satış fazları, tek seferde `1000+` Altın / 9→10 satış yasağı ve `Charity` (`charity_excess_cards`) çözümü |
| `ai-bot-engine.md` `[Provisional]` | Aşağı Yönlü (Soft) | Bot koltuğunun aktif `TurnPhase`, yasal aksiyon ve `DeathLooting` seçimleri |
| `tabletop-presentation-vfx.md` & `tabletop-audio-sfx.md` `[Provisional]` | Aşağı Yönlü (Soft) | Aktif koltuk, 5 faz çubuğu, takas kilidi, Ölüm Yağması ve `SoloVictory`/`SharedVictory` görsel/ses olayları |

## Acceptance Criteria

> *Review note: `qa-lead` incelemesi uygulandı — Bölüm C'deki tüm 6 çekirdek kural, Bölüm D'deki 4 formül + sınır değerleri (`0`, `min_level = 1`, `9→10` tavanı, `player_count` döngüsü), Bölüm E'deki kritik uç durumlar ve `Card & Deck` / `Multiplayer` çapraz sistem etkileşimleri bağımsız test edilebilir `GIVEN / WHEN / THEN` kriterleriyle kapsandı (#1–#9 otomatik NUnit testi, #10 canlı ağ playtesti).*

1. **`[Otomatik Test — Formül 1: Maç Başlangıcı, Tarafsız İlk Koltuk & Saat Yönü Devri]`**
   - **GIVEN** `4` oyunculu maçta `match_seed = 918273645` ile `MatchInit` başlatıldığında, **WHEN** tüm oyuncular `4` Kapı + `4` Hazine (`initial_hand_per_deck = 4`) ve `level = 1` ile başlayıp `3.` koltuk (`current_seat_index = 3`) turunu tamamladığında, **THEN** iki özdeş kurulumda `starting_seat_index` deterministik olarak aynı seçilir (Host koltuğuna öncelik verilmez) ve `3.` koltuk bitiminde `next_seat_index = (3 + 1) % 4 = 0` koltuğu `StartOfTurnPrep` fazına geçer. *(Sınır: `player_count < 3` ile `MatchInit` reddedilir.)*
2. **`[Otomatik Test — Klasik 5 Fazlı Tur Akışı & Canavar Sonrası Faz Yasağı]`**
   - **GIVEN** aktif oyuncu `StartOfTurnPrep` fazında "Kapıyı Tekmele" aksiyonunu seçtiğinde, **WHEN** (a) Kapıdan **Canavar** çıktığında ve (b) Kapıdan **Lanet/Diğer** çıktığında, **THEN** (a) doğrudan `CombatSubflow` başlar ve savaş bittiğinde `LookForTroubleOrLootTheRoom` atlanarak `PostActionAndTradeGate` fazına geçilir (oyuncu *Odayı Yağmala* veya *Belaya Bulaş* isterse reddedilir); (b) `LookForTroubleOrLootTheRoom` fazı açılır, oyuncu ya *Belaya Bulaş* ya da `1` kapalı Kapı ile *Odayı Yağmala* seçerek `PostActionAndTradeGate` fazına ilerler.
3. **`[Otomatik Test — Formül 2: Seviye Sınırları, 1000+ Altın Tek Seferde Satış, 9→10 Kilidi & Elf Seviye-10 Yasağı]`**
   - **GIVEN** (a) `1.` seviyedeki bir oyuncu `-3` seviye lanetine uğradığında, (b) `9.` seviyedeki bir oyuncu `go_up_level` kartı veya `1000` Altınlık eşya satışı denediğinde, (c) `4.` seviyedeki bir oyuncu `400` Altın + ayrı turda `600` Altın satmayı vs tek seferde `1200` Altın satmayı denediğinde ve (d) `9.` seviyedeki bir **Elf** başka oyuncunun savaşına açık hazine teklifi verdiğinde (`level + |active_monsters| >= 10`), **WHEN** `MatchServer` istekleri işlediğinde, **THEN** (a) `resolved_level = 1` (`min_level`) olarak sabitlenir, (b) `is_winning_source = false` olduğu için `9→10` isteği reddedilip seviye `9` kalır, (c) `< 1000` satış reddedilirken tek seferde `1200` Altın satışı `+1` seviye verir ve artan `200` Altın birikmez, (d) Elf'in yardım teklifi reddedilir; buna karşılık `8.` veya `9.` seviyedeki oyuncu `2` seviye veren bir canavarı öldürdüğünde (`is_winning_source = true`) `resolved_level = 10` olur (asla `11` olmaz).
4. **`[Otomatik Test — Formül 4: İlahi Müdahale, Tekil Zafer & Eş Birincilik]`**
   - **GIVEN** `KickOpenTheDoor` sırasında `special_handler_id = divine_intervention` açıldığında, **WHEN** oyunda (a) hiç Keşiş yoksa, (b) tek bir `9.` seviye Keşiş varsa ve (c) iki adet `9.` seviye Keşiş varsa, **THEN** (a) `win_outcome = Ongoing` kalır ve tur `LookForTroubleOrLootTheRoom` fazına devam eder; (b) `|win_candidates| = 1` ile `SoloVictory` ilan edilip maç `MatchWon` durumuna geçer; (c) `|win_candidates| = 2` ve `trigger = divine_intervention` ile `SharedVictory` ilan edilip maç `MatchWon` durumuna geçer.
5. **`[Otomatik Test — Gecikmeli Takas Teslim Kilidi & Ara Tur Kaybında Kilit Açılması]`**
   - **GIVEN** aktif oyuncu C'nin önceki bir turdan kalan `pending_trade_deliveries = 1` borcu varken `PostActionAndTradeGate` fazına ulaştığında, **WHEN** (a) C borçlu kartı teslim etmeden "Turu Bitir" istediğinde ve (b) borçlu kart ara turda hırsızlık/lanet ile kaybolup `OnCardOwnershipOrZoneChanged` yayınlandığında, **THEN** (a) `MatchServer` faz geçişini reddeder, borçlu kartı vurgular ve `Charity` açılmaz; (b) `pending_trade_deliveries = 0` olur ve C sorunsuzca `Charity` fazına geçer.
6. **`[Otomatik Test — Formül 3: Hayırseverlik Limiti, Eşit En Düşük Seviye Dağıtımı & Charity İndirme/Satış Kilidi]`**
   - **GIVEN** `Charity` fazına giren (a) `8` kartlı normal oyuncunun (`base_hand_limit = 5`, `4, 4, 6, 4` seviyesinde eşit en düşük) masasında `90° InBackpack` içinde ayrıca `2` pasif eşya varken, (b) `7.` seviye lider oyuncunun eşit en düşük seviyeli (`3, 3`) iki hayattaki rakibine `2` fazla kart vereceği durumda ve (c) `6` kartlı Cüce oyuncusu (`dwarf_hand_limit = 6`) Cüce ırkını kaybettiğinde, **WHEN** `charity_excess_cards` hesaplandığında (ve `Charity` içinde eşya satışı/`InHand → InBackpack` indirme denendiğinde), **THEN** (a) `InBackpack` el sayısına dahil edilmez, `charity_excess_cards = 3` bulunur ve ölü oyuncular bağış dışı tutulur; `Charity` içi satış ve `InHand → InBackpack` indirme reddedilir; (b) oyuncu hem kendi eşit en düşükteyken hem de eşit en düşük rakiplere verirken fazla kartların tamamını serbestçe (hepsini tek kişiye veya bölüştürerek) verebilir; (c) `hand_limit` `5`'e düşer ve `charity_excess_cards = 1` zorunlu hâle gelir. *(Sınır: `hand_count = 0` veya `5` iken `charity_excess_cards = 0` olur ve `Charity` anında tamamlanır.)*
7. **`[Otomatik Test — Klasik Ölüm Yağması, Tur Sonu & Sonraki Turda Yeniden Doğuş]`**
   - **GIVEN** aktif oyuncu A savaşta *Bad Stuff* ile öldüğünde (`is_dead_awaiting_respawn = true`, seviye `6`, *Yarım Kan* + `Elf`, `Savaşçı`) ve elinde/masasında toplam `5` kart (`CheatEquipped` + `Hamal` dahil) + `1` bekleyen takas borcu varken, **WHEN** `DeathLooting` çalıştırıldığında ve sıra bir tur dönüp tekrar A'ya geldiğinde, **THEN** A'nın seviyesi (`6`), ırk(lar)ı (*Yarım Kan* dahil) ve sınıf(lar)ı (*Süper Munchkin* dahil) korunur, hayattaki oyuncular en yüksek seviyeden başlayarak `1`'er kart yağmalar (`CheatEquipped` yeni sahibe *Hile*siz geçer ve *Hile* `InDiscard` olur; *Hamal* + eşyası yağma havuzundadır; kalanlar `InDiscard` olur), takas borcu otomatik düşer, A'nın turu `Charity` atlanarak `TurnEndAutosave` ile biter ve A kendi bir sonraki `StartOfTurnPrep` fazı başında `4` Kapı + `4` Hazine çekerek (`is_dead_awaiting_respawn = false`) canlanır. *(Sınır: Deste + ıskarta boşsa `0` kartla da kilitlenmeden canlanır.)*
8. **`[Otomatik Test — Çapraz Sistem: Kopma Duraklatması (TurnPaused) & Şifreli Autosave]`**
   - **GIVEN** (a) aktif oyuncu `Charity` fazındayken ve (b) savaş sırasında `PostCombatWindow8s` (`8.0` sn) veya `after_escape_roll` (`10.0` sn) sayacı akarken `Multiplayer & Lobby Sync` `PausedReconnectWait` (`heartbeat_timeout_sec = 10.0`) tetiklediğinde, **WHEN** kopan oyuncu geri bağlanıp (veya geçici bot devralıp) aksiyonu tamamladığında, **THEN** (a) `Charity` `TurnPaused` durumunda bozulmadan dondurulup dönüşte kaldığı yerden devam eder ve `OnTurnCompleted` / şifreli autosave paketi yalnızca `TurnEndAutosave` adımında üretilir; (b) `8.0` sn ve `10.0` sn tepki sayaçları dönüşte sıfırdan yeniden başlar (`CombatPaused` zorunlu lanet seçimi ise kaldığı ms'ten devam eder).
9. **`[Otomatik Test — Deli Balta & İstisnalar: Ork >10 Fark Zaferi, Bekçi Murtaza, Jabberwock 9→1, Cezbedici Dizlikler & YOK OL!]`**
   - **GIVEN** (a) `9.` seviye **Ork** tek başına `5.` seviye bir canavarı toplam `16` güçle (`16 - 5 = 11 > 10`), (b) aktif oyuncu *Bekçi Murtaza* (`no_corpse_looting = true`) Kötü Şeyiyle öldüğünde, (c) **`9.` seviye** bir oyuncu *Jabberwock* Kötü Şeyinde seviye kaybını seçtiğinde (`level_delta = -8`), (d) `8.` seviye sahip *Cezbedici Dizlikler* ile `9.` seviye **Elf**'i zorla yardıma çekip canavarı yendiğinde ve (e) `9.` seviye Keşişin açtığı *İlahi Müdahale*'ye veya aktif savaş canavarına `YOK OL!` (`anytime_exile_cancel`) oynandığında, **WHEN** olaylar `MatchServer` tarafından çözüldüğünde, **THEN** (a) `orc_overkill_bonus_level = 1` canavar zaferi kaynağıyla (`is_winning_source = true`) Ork'u `10.` seviyeye çıkarır; (b) `DeathLooting` atlanıp oyuncunun tüm eşya/el kartları doğrudan `InDiscard`'a gider ve Seviye/Irk/Sınıf korunur; (c) *Jabberwock* seçiminde oyuncunun seviyesi `1`'e düşer (`resolved_level = 1`); (d) zorlanan `9.` seviye Elf `10.` seviyeye çıkıp **`SoloVictory` kazanır**, *Cezbedici Dizlikler* kullanan sahip ise `9.` seviyede kalır (`is_winning_source = false`); (e) *YOK OL!* hedeflenen *İlahi Müdahale*'yi veya canavarı `ExiledFromMatch`'e alıp etkisini iptal eder ve canavar eksilen savaş yapılmış sayılarak tur `PostActionAndTradeGate`'e geçer.
10. **`[Playtest / Görsel — 5 Fazlı Tur Akışı, Kilit Uyarısı & Zafer Kutlaması]`**
    - **GIVEN** `3–6` oyunculu canlı ağ maçında tam bir tur akışı ve Seviye `10` zafer anı oynandığında, **WHEN** aktif fazlar ilerlediğinde, takas teslim kilidi tetiklendiğinde veya `SoloVictory` / `SharedVictory` oluştuğunda, **THEN** tüm oyuncuların ekranında aktif koltuk vurgusu, mevcut tur fazı, takas teslim kilidi uyarısı ve zafer banner'ı eşzamanlı ve net biçimde görünür.

## Open Questions

1. **Tur Durum Makinesi Mimari Deseni (ADR):** `TurnPhase` makinesinin C# uygulama deseni (açık geçiş tablosu + `MatchServer` doğrulama boru hattı) mimari fazda `/create-architecture` + ADR ile kesinleştirilecek. *(Sahip: Teknik Tasarım · Hedef: Mimari fazı)*
2. **Ölüm Yağması Seçim Süresi:** `DeathLooting` sırasında oyuncu başına isteğe bağlı zaman aşımı (ör. `30` sn, dolunca en yüksek altın değerinden otomatik seçim) eklensin mi yoksa arkadaş grubunda sınırsız mı bırakılsın? *(Sahip: Kullanıcı · Hedef: Vertical Slice / UI tasarımı öncesi)*
