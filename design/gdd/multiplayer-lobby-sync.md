# Multiplayer & Lobby Sync

> **Status**: Approved
> **Author**: User + Antigravity
> **Last Updated**: 2026-12-16
> **Last Verified**: 2026-12-16
> **Implements Pillar**: Fair Peer-Equal Online Tabletop & Frictionless Friend-Group Play

## Summary

**Multiplayer & Lobby Sync**, Munchkin PC'nin `3–6` oyunculu Listen Server (Unity Relay Join Code + Direct IP yedeği) lobi, cinsiyet seçimi, **modüler ek paket seçimi (`enabled_expansions`)**, **İhanet Kaçışı kural ayarı (`allow_helper_bailout_escape`, varsayılan `false`)**, AI bot koltuk yönetimi ve maç senkronizasyonu altyapısıdır. Tarafsız `MatchServer` üzerinden tüm oyunculara (oda kuran dahil) %100 eşit gizli el mahremiyeti, sunucu saatine bağlı gün kontrolü, `150 ms` RTT telafili adil 8 sn zamanlama, tam metin sohbeti + hızlı emote + otomatik aksiyon logu sağlar. Oyuncu kopmasında `60` sn bekleme sonrası oylamalı geçici AI bot devri, sunucu cihazı düşmesinde ise şifreli tur sonu kayıt kurtarması ile maçın kesintisiz sürmesini garanti eder.

> **Quick reference** — Layer: `Foundation` · Priority: `MVP` · Key deps: `None`

## Overview

**Multiplayer & Lobby Sync**, Munchkin PC'nin `3–6` oyunculu çevrimiçi oturumlarını, lobi kurulumunu ve tüm maç durumu senkronizasyonunu yöneten temel ağ altyapısıdır. Özel arkadaş gruplarının Join Code veya yedek Direct IP bağlantısıyla hızlıca odaya katılmasını, lobide karakter cinsiyetini (*Kadın* / *Erkek*) seçmesini ve boş koltukların AI botlarla doldurulmasını sağlar; maç boyunca arka planda çalışan **Tarafsız Kural Motoru (`MatchServer`)** üzerinden Host dahil tüm oyunculara %100 eşit gizli el mahremiyeti (yalnızca hedefli takas önizlemesi hariç), gecikme telafili adil komut senkronizasyonu, tam metin sohbeti, hızlı emote/tepki iletimi, otomatik aksiyon logu ve bağlantı kopmalarında kesintisiz yeniden bağlanma (*reconnect*) desteği sunar. Bu sayede uzaktaki arkadaş grubuna, sanki aynı fiziksel masa etrafında toplanmış gibi adil, akıcı ve kopmasız bir masaüstü oyun deneyimi yaşatmayı hedefler.

## Detailed Design

> *Review note: `Solo/Lean` modu nedeniyle uzman incelemesi (`systems-designer`, `gameplay-programmer`, `engine-programmer`) atlandı; üretime geçmeden manuel gözden geçirilmesi gerekir.*

### Core Rules

1. **Bağlantı Modelleri, Sürüm Doğrulama ve Oda Kurulumu:**
   - Oturumlar **Listen Server** mimarisinde çalışır; varsayılan erişim **Unity Relay Join Code**, yedek erişim **Direct IP:Port** bağlantısıdır.
   - Bağlantı el sıkışmasında (*handshake*) istemci ve `MatchServer` `protocol_version` ile seçili `enabled_expansions` setine ait kart katalog hash'ini doğrular; uyumsuz istemci net bir sürüm uyarısıyla reddedilir.
   - Oda kapasitesi **`min_players = 3` – `max_players = 6` koltuktur** (insan + AI bot). Oda kuran kişi yalnızca **maç öncesinde** koltuk sayısını ayarlar, boş koltuklara AI bot ekler/çıkarır ve iki maç-öncesi kuralı yapılandırır:
     - **Modüler Ek Paket Seçimi (`enabled_expansions`):** `base_game` (`168` kart) her zaman açıktır; **Deli Balta (`unnatural_axe`, `108` kart)** ve ileride eklenecek ek paketler maç öncesinde açılıp kapatılabilir.
     - **İhanet Kaçışı Kuralı (`allow_helper_bailout_escape`):** Varsayılan **`false` (Kapalı — klasik Munchkin)**; açıldığında aktif yardımcı savaşta istediği an tek başına bireysel kaçış (`HelperBailoutEscape`) başlatabilir ve bu durumda savaş sahibi yerine yeni bir yedek yardımcı çağırabilir; varsayılan `false` iken yalnızca zafer, genel kaçış veya kart etkisiyle (*Yemekte Pastırma Vardı / B.O.*, *Ölü Korkusu*) ayrılır.
   - **Kural Değişikliğinde Hazır Sıfırlama & Eşit Başlangıç:** Oda kuran kişi `enabled_expansions` veya `allow_helper_bailout_escape` ayarını değiştirdiğinde tüm insan oyuncuların **"Hazır"** bayrağı otomatik sıfırlanır (`Ready → false`), böylece hiçbir oyuncu görmediği kural ayarıyla maça sokulmaz. Tüm insan oyuncular takma ad + cinsiyet (*Kadın* / *Erkek*) seçip **"Hazır"** dediğinde maç başlar ve ayarlar `MatchInit` ile kilitlenir. **Maç başladığı anda oda kuran kişinin hiçbir ayrıcalığı kalmaz.**

2. **Tarafsız Kural Motoru (`MatchServer`), Saat Otoritesi ve Tam Oyuncu Eşitliği:**
   - Oynanış açısından kritik tüm durumlar (kart bölgeleri, tur sırası, savaş, takas, seviye) ve takvim günü kontrolleri (ör. *Oyun Yöneticisinin Bir Yerinden Uydurduğu Yaratık* kartının **Cumartesi `-2`** kuralı için **`MatchServer` sistem tarihi**) yalnızca arka planda çalışan tarafsız `MatchServer` otoritesinde tutulur; istemcilerden gelen hiçbir ham durum veya yerel saat beyanına güvenilmez.
   - Her oyuncu (odayı barındıran makinedeki yerel istemci dahil) aynı **Oyuncu Bazlı Gizlilik Filtresi**nden geçer:
     - `InDeck` kartları kimseye gönderilmez.
     - `InHand` kart kimlikleri (`card_id`) yalnızca sahibine gönderilir; diğer oyuncular yalnızca el kart sayısını alır *(onaylı gecikmeli takas sırasında seçili tek kart yalnızca takas yapılan karşı oyuncuya gösterilir)*.
   - Eşzamanlı 8 sn müdahale penceresinde (`post_combat_window_sec = 8.0`, `post_combat_max_cards = 1`), `MatchServer` her bağlantının ölçülen RTT değerini izleyerek `contention_window_ms = 150` adil gecikme telafisini tüm oyunculara eşit uygular.

3. **Mesaj Doğrulama, Replikasyon Stratejisi ve İletişim Kanalları:**
   - Her gelen ağ mesajı işlenmeden önce paket boyutu, gönderen kimliği, `protocol_version` ve alan aralığı doğrulamasından geçer; geçersiz paketler sessizce düşürülür ve hız sınırlı (*rate-limited*) güvenlik günlüğüne yazılır.
   - **Güvenilir Sıralı Kanal (*Reliable Ordered*):** Lobi güncellemeleri, oyuncu aksiyon komutları, gizlilik filtreli maç durumu deltaları, tam metin sohbeti (azami `240` karakter), otomatik aksiyon logu satırları ve tur sonu şifreli kayıt noktaları.
   - **Güvenilmez Sıralı Kanal (*Unreliable Sequenced*):** RTT kalp atışı (`ping/pong`, `1 Hz`) ve geçici hızlı emote/tepki sinyalleri (spam koruması: oyuncu başına cooldown).

4. **Bağlantı Kopması, Oylamalı AI Bot Devri ve Yeniden Bağlanma (*Reconnect*):**
   1. Bir oyuncunun kalp atışı belirlenen eşik boyunca yanıt vermezse koltuk `DisconnectedWaiting` durumuna geçer ve oyun **`60` saniye** duraklatılarak geri dönüş beklenir.
   2. Oyuncu `60` saniye içinde aynı Join Code / Direct IP ve oturum kimliği (`session_token`) ile bağlanırsa koltuğunu anında geri alır ve tam gizlilik filtreli durum anlık görüntüsü (*full state resync*) ile oyun kaldığı yerden devam eder.
   3. `60` saniye dolduğunda oyuncu hâlâ dönmemişse, `MatchServer` bağlı kalan oyunculara iki seçenekli oylama ekranı açar: **"Geçici AI Bot Devralsın"** veya **"60 sn Daha Bekle"** *(çoğunluk oyu; eşitlikte beklemeye devam edilir)*.
   4. Geçici AI Bot devralsa bile kopan oyuncu maç bitmeden ne zaman geri bağlanırsa, mevcut aksiyon tamamlandığı anda koltuğunu, güncel elini ve ekipmanlarını bottan geri devralır.

5. **Sunucu Cihazı Kopması (Tur Sonu Şifreli Otomatik Kayıt Kurtarması):**
   - Her turun sonunda (Hayırseverlik / Bağış tamamlandığında) `MatchServer`, tüm maç durumunu (seçili `enabled_expansions`, `allow_helper_bailout_escape`, desteler, `match_seed`, `shuffle_counter`, oyuncu elleri ve bekleyen takas sözleşmeleri dahil) **yalnızca oyun motorunun açabileceği şifreli/imzalı bir kayıt paketi (*encrypted autosave snapshot*)** olarak tüm bağlı istemcilere dağıtır *(hiçbir oyuncu bu dosyayı okuyup gizli kartları göremez)*.
   - Listen Server'ı barındıran cihazın bağlantısı koparsa veya oyun kapanırsa, diğer herhangi bir oyuncu en güncel tur sonu kaydını seçerek yeni bir Join Code ile odayı açar; oyuncular eski koltuklarına eşleşip **Hazır** dediğinde maç kaldığı turun başından devam eder.

### States and Transitions

**Tablo 1 — Oturum & Lobi Durum Makinesi (`SessionState`):**

| Durum | Açıklama | Geçerli Geçişler | Tetikleyici / Koşul |
| :--- | :--- | :--- | :--- |
| `OfflineIdle` | Ana menü / bağlantı yok | `HostingLobby`, `JoiningLobby` | Oda Kur / Join Code veya Direct IP ile Katıl / Kayıttan Devam Et |
| `HostingLobby` | Oda açık, koltuk/bot/cinsiyet/ek paket/ihanet kaçışı kurulumu (kural değişince Hazır sıfırlanır) | `InMatch`, `OfflineIdle` | `3–6` koltuk dolu, tüm insan oyuncular cinsiyet + güncel kurallarda Hazır → Başlat (`InMatch`); oda iptal (`OfflineIdle`) |
| `JoiningLobby` | El sıkışma ve katalog/sürüm doğrulaması | `InLobbyClient`, `OfflineIdle` | Sürüm + hash onaylı (`InLobbyClient`); kod geçersiz/sürüm uyumsuz (`OfflineIdle`) |
| `InLobbyClient` | Lobide cinsiyet seçimi ve Hazır onayı | `InMatch`, `OfflineIdle` | Maç başlar (`InMatch`); odadan ayrılma/kopma (`OfflineIdle`) |
| `InMatch` | Aktif maç senkronizasyonu (`MatchServer` yetkili) | `PausedReconnectWait`, `ReconnectVote`, `MatchEnded`, `ServerLostRecovery` | Oyuncu kopması (`PausedReconnectWait`), maç zaferi (`MatchEnded`), sunucu makinesi düşmesi (`ServerLostRecovery`) |
| `PausedReconnectWait` | Kopan oyuncu için `60` sn bekleme sayacı | `InMatch`, `ReconnectVote`, `ServerLostRecovery` | Oyuncu döner (`InMatch`); `60` sn dolar (`ReconnectVote`) |
| `ReconnectVote` | Kalan oyunculara "Geçici AI Bot" vs "60 sn Daha Bekle" oylaması | `InMatch`, `PausedReconnectWait` | "AI Bot" seçilir → koltuk geçici bota geçip `InMatch`; "Bekle" seçilir → `PausedReconnectWait` (`+60` sn) |
| `ServerLostRecovery` | Sunucu cihazı düştü — en son tur sonu şifreli kaydı sunulur | `HostingLobby`, `JoiningLobby`, `OfflineIdle` | Bir oyuncu kayıttan yeni oda kurar (`HostingLobby`), diğerleri yeni kodla katılır (`JoiningLobby`) |
| `MatchEnded` | Oyun sonu özet ekranı | `HostingLobby`, `OfflineIdle` | Tekrar Oyna (`HostingLobby`) veya Ana Menü (`OfflineIdle`) |

**Tablo 2 — Oyuncu Koltuğu Bağlantı Durumu (`SeatConnectionState`):**

| Durum | Kontrol Eden | Geçiş |
| :--- | :--- | :--- |
| `ConnectedHuman` | İnsan oyuncu istemcisi | Bağlantı kopar → `DisconnectedWaiting` |
| `DisconnectedWaiting` | Duraklatılmış (`60` sn) | Geri bağlanır → `ConnectedHuman`; oylamada bot seçilir → `TempBotControlled` |
| `TempBotControlled` | Geçici AI Bot | Asıl oyuncu geri bağlanır (aktif hamle bitince) → `ConnectedHuman` |
| `PermanentBot` | Lobide eklenen AI Bot | Maç boyunca AI Bot (yalnızca lobide insanla değişebilir) |

### Interactions with Other Systems

| Sistem | Yön & Arayüz Sahibi | Akan Veri / Olaylar |
| :--- | :--- | :--- |
| **Card & Deck Data Engine** (`card-deck-engine.md`) | Çift yönlü · `Card & Deck` kural otoritesi, `Multiplayer` taşıyıcı & gizlilik filtresi | **İçeri:** Oyuncu kart oynama/çekme/transfer istekleri + RTT telafili zaman damgası (`150 ms` *contention window*). **Dışarı:** Oyuncu bazlı gizlilik filtresinden geçmiş kart bölge deltaları ve `InHand` maskelemesi. |
| **Turn State Machine & Win Rules** (`turn-state-machine.md`) | Çift yönlü · `Turn` faz sahibi, `Multiplayer` senkron taşıyıcısı | **İçeri:** Tur sonu tamamlandı sinyali (şifreli autosave tetikleyici) ve duraklatma/devam kancası. **Dışarı:** Kopma duraklatma (`PausedReconnectWait`) ve maç başlangıç/kayıttan yükleme sinyali. |
| **Character, Equipment & Restrictions** (`character-equipment.md`) | Çift yönlü · `Multiplayer` lobi & oylama taşıyıcısı, `Character` başlangıç cinsiyeti ve AFK koruması | **Dışarı:** `MatchInit` anında her koltuk için lobide seçilen başlangıç cinsiyeti (`gender`) ve `mandatory_choice_afk_sec = 120` sn sonrası çoğunluk oylaması. **İçeri:** Savaş ortası zorunlu seçim başlatma/tamamlama sinyali. |
| **Combat, Open Bribery & Reaction Window** (`combat-bribery.md`) | Çift yönlü · `Multiplayer` ağ/saat/ayar taşıyıcı, `Combat` kural sahibi | **İçeri:** Herkese açık pazarlık teklif panosu, anlık savaş güç deltaları, `8.0` sn / `10.0` sn geri sayım senkronu ve deterministik zar sonucu. **Dışarı:** `MatchInit` üzerinden `allow_helper_bailout_escape` kural bayrağı, FIFO kart/teklif/pas/kaçış komutları, `MatchServer` tarih/saat otoritesi, `compensated_reaction_ms` (`150 ms` RTT telafisi) ve `PausedReconnectWait` dondurma/sıfırlama sinyali. |
| **AI Bot Decision Engine** `[Provisional]` | Çift yönlü · `Multiplayer` koltuk yöneticisi, `AI Bot` karar üretici | **Dışarı:** `TempBotControlled` devralma/bırakma komutu ve botun yalnızca kendi gizli eline erişimi. **İçeri:** Botun ürettiği standart oyuncu komutları. |
| **Delayed Trade & Contract Risk** `[Provisional]` | Çift yönlü · `Trade` sözleşme sahibi, `Multiplayer` hedefli kanal | **Dışarı:** Gizli el kartı önizlemesini yalnızca takas yapan iki istemciye sınırlı iletim. |
| **2.5D Tabletop, 3D Dice & VFX** & **Tabletop Audio & SFX** `[Provisional]` | Tek yönlü (salt okunur) · `Multiplayer` olay yayıncı | **Dışarı:** Lobi koltuk/cinsiyet/hazır durumu, sohbet mesajları, hızlı emote'lar, otomatik aksiyon logu, RTT göstergesi, kopma sayacı ve oylama penceresi sinyalleri. |

## Formulas

> *Review note: `systems-designer` sınır kontrolü uygulandı; `entities.yaml` içindeki `post_combat_window_sec = 8.0` ve `contention_window_ms = 150` sabitleri referans alındı.*

### 1. Gecikme Telafili Tepki Süresi (`compensated_reaction_ms`)

The `compensated_reaction_ms` formula is defined as:

`compensated_reaction_ms = clamp(arrival_offset_ms - min(half_rtt_ms, contention_window_ms), 0, post_combat_window_sec * 1000)`

**Variables:**
| Variable | Type | Range | Source | Description |
|----------|------|-------|--------|-------------|
| arrival_offset_ms | float | 0–(post_combat_window_sec * 1000 + contention_window_ms) | calculated | İsteğin `MatchServer`'a ulaştığı an ile pencere açılışı arasındaki milisaniye farkı (`8.0` sn varsayılanında `0–8150` ms) |
| half_rtt_ms | float | 0–1000 | calculated | İstemci için ölçülen ortalama gidiş-dönüş gecikmesinin yarısı (`RTT / 2`) |
| contention_window_ms | int | 150–150 | data file | Kötüye kullanımı önleyen azami RTT telafi sınırı ve eşzamanlı karşılaştırma penceresi (`entities.yaml: contention_window_ms = 150`, Sahibi: `card-deck-engine.md`) |
| post_combat_window_sec | float | 5.0–15.0 | data file | Savaş sonu müdahale penceresi süresi (`entities.yaml: 8.0` sn varsayılan) |

**Output Range:** `0` ila `post_combat_window_sec * 1000` ms (`8.0` sn varsayılanında `0`–`8000` ms, güvenli aralık tavanı `15.0` sn ile `0`–`15000` ms; kabul şartı sıkı `< post_combat_window_sec * 1000`). Yerel istemcide `half_rtt_ms = 0` olduğu için ek avantaj almaz (yerel `8000 ms` reddedilir); buna karşılık `t = 7950` ms'de Host bastıktan sonra `150 ms` çekişme tamponu içinde (`<= 8150` ms) ulaşan uzak oyuncunun (`half_rtt_ms = 60` ms) telafili süresi `7940 < 8000` olduğundan yarışa dahil edilip kazanır; `half_rtt_ms > 150` olan bağlantılar `contention_window_ms = 150` ms ile sınırlandırılır.
**Example:** Yerel Oyuncu A `arrival_offset_ms = 2050` ms (`half_rtt_ms = 0`) → `2050` ms. Uzak Oyuncu B `arrival_offset_ms = 2090` ms (`half_rtt_ms = 60` ms) → `2090 - 60 = 2030` ms; Oyuncu B'nin kartı kabul edilir. *(Son `150 ms` sınırı: Host `7950` ms, uzak Oyuncu B `8000` ms (`half_rtt = 60` ms → `7940 < 7950 < 8000`) → Oyuncu B kazanır.)*

### 2. Oylama Öncesi Toplam Bekleme Süresi (`total_wait_before_vote_sec`)

The `total_wait_before_vote_sec` formula is defined as:

`total_wait_before_vote_sec = heartbeat_timeout_sec + reconnect_wait_sec`

**Variables:**
| Variable | Type | Range | Source | Description |
|----------|------|-------|--------|-------------|
| heartbeat_interval_sec | float | 1.0–2.0 | data file | Kalp atışı (`ping/pong`) gönderim aralığı (varsayılan `1.0` sn) |
| heartbeat_timeout_sec | float | 5.0–15.0 | data file | Yanıt gelmediğinde bağlantıyı kopmuş sayma eşiği (varsayılan `10.0` sn) |
| reconnect_wait_sec | int | 30–120 | data file | Oylama ekranı açılmadan önce kopan oyuncuyu bekleme süresi (varsayılan `60` sn) |

**Output Range:** `35.0` ila `135.0` saniye (varsayılan `70.0` sn). En az `5.0` sn kalp atışı eşiği kısa Wi-Fi dalgalanmalarında yanlış kopma algılamasını önler.
**Example:** Varsayılan ayarlarda (`heartbeat_timeout_sec = 10.0`, `reconnect_wait_sec = 60`) oyuncu bağlantısı düştükten `10` sn sonra oyun duraklar, ardından `60` sn boyunca geri dönüş beklenir ve toplam `70` sn sonunda oylama ekranı açılır.

### 3. Geçici AI Bot Devri Oylama Sonucu (`vote_bot_takeover_passed`)

The `vote_bot_takeover_passed` formula is defined as:

`vote_bot_takeover_passed = (votes_for_bot > connected_voters / 2)`

**Variables:**
| Variable | Type | Range | Source | Description |
|----------|------|-------|--------|-------------|
| votes_for_bot | int | 0–5 | calculated | "Geçici AI Bot Devralsın" yönünde oy veren bağlı insan oyuncu sayısı |
| connected_voters | int | 1–5 | calculated | Oylama anında bağlı bulunan (kopan hariç) insan oyuncu sayısı |

**Output Range:** Boolean (`true` | `false`). Eşitlik hâlinde (ör. `2` bağlı seçmenden `1`'i bot, `1`'i bekle derse `1 > 1.0` false olur) sonuç `false` döner ve kopan arkadaş lehine `+60` sn daha beklenir. `connected_voters == 0` ise oylama yapılmaz ve oturum beklemeye/kurtarmaya geçer.
**Example:** 4 insan oyunculu maçta 1 kişi koptuğunda `connected_voters = 3` olur; `2` kişi "AI Bot Devralsın" derse `2 > 1.5` → `true` (geçici bot devralır).

### 4. Sunucu Çıkış Bant Genişliği (`server_out_kbps`)

The `server_out_kbps` formula is defined as:

`server_out_kbps = (player_count - 1) * (heartbeat_kbps + avg_event_kbps + chat_emote_kbps)`

*(Spam & Paket Sınırları: `max_packet_bytes = 32768`, `max_chat_chars = 240`, `chat_cooldown_sec = 1.0`, `emote_cooldown_sec = 2.0` — tümü `data file`)*

**Variables:**
| Variable | Type | Range | Source | Description |
|----------|------|-------|--------|-------------|
| player_count | int | 3–6 | calculated | Maçtaki toplam koltuk sayısı (en kötü senaryoda tümü uzak insan) |
| heartbeat_kbps | float | 0.2–0.5 | data file | Oyuncu başına kalp atışı (`ping/pong`) bant genişliği (varsayılan `0.3` KB/s) |
| avg_event_kbps | float | 2.0–8.0 | data file | Oyuncu başına kart/savaş delta ve tur sonu şifreli kayıt trafiği (varsayılan `4.0` KB/s) |
| chat_emote_kbps | float | 0.5–2.0 | data file | Sohbet, emote ve aksiyon logu trafiği (varsayılan `1.0` KB/s) |

**Output Range:** Ortalama `10.6` KB/s (`3` oyuncu) ila `26.5` KB/s (`6` oyuncu); en kötü yük zirvesinde (`5 * 10.5 = 52.5` KB/s ≈ `420` kbps) ev tipi internet bağlantılarının yükleme sınırının oldukça altında kalır.
**Example:** `6` kişilik tam insan maçında ortalama değerlerle (`0.3 + 4.0 + 1.0 = 5.3` KB/s): `(6 - 1) * 5.3 = 26.5` KB/s (~`212` kbps) çıkış trafiği oluşur.

## Edge Cases

> *Review note: `Solo/Lean` modu nedeniyle Bölüm E için ayrıca `systems-designer` uzman incelemesi atlandı (yalnızca D ve H bölümlerinde çalışır); üretime geçmeden manuel gözden geçirilmesi gerekir.*

- **Eğer bir oyuncu aktif savaşta, `8.0` sn son müdahale penceresinde (`PostCombatWindow8s`) veya `10.0` sn kaçış zarı tepki penceresinde (`after_escape_roll`) koparsa (ya da savaş ortası zorunlu seçimde `120` sn AFK kalırsa):** `MatchServer` kalp atışı eşiği (`10` sn) dolduğunda mevcut durumu dondurup `PausedReconnectWait` (`60` sn) durumuna geçer; kopma `150 ms` çekişme tamponu içindeyken olduysa tamamlanmamış kıyaslama iptal edilip kartlar elde kalır. Oyuncu döndüğünde veya oylama sonucu geçici bot devraldığında normal aktif savaş kaldığı noktadan devam ederken, **`8.0` sn `PostCombatWindow8s` ve `10.0` sn `after_escape_roll` geri sayımları sıfırdan (`8.0` sn / `10.0` sn) yeniden başlar**. *(Savaş ortası lanet zorunlu seçim duraklatmasında kimse kopmadığı için sayaç kaldığı ms'de donar; etkilenen insan oyuncu `mandatory_choice_afk_sec = 120` sn boyunca seçim yapmazsa kalan bağlı oyunculara çoğunluk oylamasıyla (`vote_bot_takeover_passed`) "Otomatik Seç / Geçici Bot Devralsın" seçeneği açılır.)*
- **Eğer 60 sn bekleme sonunda açılan oylamada (`ReconnectVote`) oylar eşit çıkarsa veya bir oyuncu 15 sn içinde oy vermezse:** `vote_bot_takeover_passed` kuralı (`votes_for_bot > connected_voters / 2`) gereği eşitlik veya çekimserlik hâlinde **"60 sn Daha Bekle"** geçerli olur ve kopan arkadaşın yerine acele bot atanmaz.
- **Eğer oyuncu koltuğu geçici AI Bot (`TempBotControlled`) kontrolündeyken geri bağlanırsa:** `MatchServer` botun başlattığı mevcut tek atomik hamlenin tamamlanmasını bekler, hemen ardından koltuğu `ConnectedHuman` durumuna geçirir ve oyuncuya gizlilik filtreli tam durum anlık görüntüsünü (*full state resync*) gönderir. *(Yarım hamle ve çifte komut çakışmasını önler.)*
- **Eğer aynı anda iki veya daha fazla insan oyuncu koparsa:** Her kopan koltuk kendi `60` sn sayacını izler; tüm bekleyen koltuklar dönene veya kalan oyuncular her biri için karar verene kadar oyun duraklatılır. Bağlı hiç insan kalmazsa (`connected_voters == 0`) oylama açılmaz ve oturum kurtarma/bekleme durumuna geçer.
- **Eğer Unity Relay servisine erişilemez veya Join Code süresi dolarsa:** Lobi ekranı açık bir hata mesajı gösterir ve aynı ekrandan **Direct IP:Port** yedek bağlantısına tek tıkla geçiş sunar. *(Harici servis kesintisinde arkadaş grubunun kilitlenmesini engeller.)*
- **Eğer istemci farklı oyun sürümü veya değiştirilmiş kart JSON kataloğuyla odaya girmeye çalışırsa:** El sıkışmada `protocol_version` veya katalog hash'i uyuşmazsa `MatchServer` bağlantıyı reddeder ve uyumsuzluğu net biçimde bildirir. *(Senkron bozulmasını ve kart verisi manipülasyonunu önler.)*
- **Eğer bir istemci sohbet/emote spam'i yapar veya boyut sınırını (`max_packet_bytes = 32768`, `max_chat_chars = 240`) aşan paket gönderirse:** `MatchServer` bekleme süresi (`1.0` sn chat / `2.0` sn emote) veya boyut sınırı ihlalindeki paketleri düşürür, olayı hız sınırlı (*rate-limited*) günlüğe yazar ve diğer oyunculara yayınlamaz.
- **Eğer sunucu cihazı (Listen Server) turun ortasında düşerse:** Diğer oyunculardaki en güncel **şifreli tur sonu kaydı** ile yeni oda açıldığında maç o turun başından temiz biçimde devam eder; kayıt dosyası yalnızca oyun motorunun okuyabileceği şifreli/imzalı biçimde tutulduğu için hiçbir oyuncu kapalı desteleri veya başkalarının elini okuyamaz.

## Dependencies

### Upstream Dependencies (Bu Sistemin Bağımlı Olduğu Sistemler)
- **Yok (`None`):** Sıfır bağımlılıklı `Foundation` katmanıdır.

### Peer Foundation (Eş Katman — Çift Yönlü Doğrulandı)
- **`Card & Deck Data Engine`** (`design/gdd/card-deck-engine.md`) · **Soft (Peer Foundation):**
  - El sıkışmada kart katalog hash doğrulaması yapar.
  - `MatchServer` kart bölge deltalarını oyuncu bazlı gizlilik filtresiyle (`InDeck` kapalı, `InHand` yalnızca sahip + takasta karşı taraf) istemcilere taşır ve `post_combat_window_sec = 8.0` / `contention_window_ms = 150` için `compensated_reaction_ms` zamanlamasını iletir.
  - *(Çift yönlü tutarlılık doğrulandı: `card-deck-engine.md` bu sistemi Peer Transport olarak listeler.)*

### Downstream Dependents (Bu Sisteme Bağımlı Sistemler)
> *Not: `#6`, `#8`, `#9` ve `#10` henüz tasarlanmadığı için `[Provisional]` durumundadır; `#3`, `#4` ve `#5` çift yönlü bağımlılıkları doğrulanmıştır.*

- **`Turn State Machine & Win Rules`** (`design/gdd/turn-state-machine.md`) · **Hard** — Maç başlatma, kopma duraklatması (`PausedReconnectWait`) ve her tur sonunda şifreli otomatik kayıt (*encrypted autosave*) tetiklemesi için zorunlu bağımlıdır.
- **`Character, Equipment & Restrictions`** (`design/gdd/character-equipment.md`) · **Soft (Başlatma & AFK Oylaması)** — `MatchInit` anında her oyuncu koltuğunun lobide seçtiği başlangıç cinsiyetini (`gender`) aktarır ve `mandatory_choice_afk_sec = 120` sn AFK seçim oylamasını taşır.
- **`Combat, Open Bribery & Reaction Window`** (`design/gdd/combat-bribery.md`) · **Hard** — Savaş içi FIFO komut iletimi, açık pazarlık teklif yayını, 8 sn pencere senkronizasyonu (`150 ms` RTT telafisi) ve `8.0` sn / `10.0` sn kopmada sayaç sıfırlama/dondurma için zorunlu bağımlıdır.
- **`Delayed Trade & Contract Risk`** (`design/gdd/delayed-trade.md` `[Provisional]`) · **Hard** — Gizli el kartı önizlemesini yalnızca takas yapan iki istemciye kısıtlı gönderme için zorunlu bağımlıdır.
- **`AI Bot Decision Engine`** (`design/gdd/ai-bot-engine.md` `[Provisional]`) · **Soft** — Lobide eklenen `PermanentBot` koltukları ve oylama sonrası `TempBotControlled` devralma/geri bırakma yaşam döngüsü için bağlanır.
- **`2.5D Tabletop, 3D Dice & VFX`** (`design/gdd/tabletop-presentation-vfx.md` `[Provisional]`) & **`Tabletop Audio & SFX`** (`design/gdd/tabletop-audio-sfx.md` `[Provisional]`) · **Soft (Sunum)** — Lobi UI, sohbet, hızlı emote, otomatik aksiyon logu, RTT göstergesi, 60 sn kopma sayacı ve bot oylama penceresi olaylarını dinler.

## Tuning Knobs

| Parametre (`entities.yaml`) | Varsayılan | Güvenli Aralık | Kaynak | Etkilediği Oynanış Yönü |
| :--- | :---: | :---: | :--- | :--- |
| `min_players` | `3` koltuk | `3–3` *(klasik)* | Veri dosyası | Maç başlatmak için gereken asgari koltuk sayısı (insan + AI bot) |
| `max_players` | `6` koltuk | `4–6` | Veri dosyası | Odadaki azami koltuk kapasitesi ve bant genişliği tavanı |
| `allow_helper_bailout_escape` | `false` *(Kapalı)* | `false` \| `true` | Lobi ayarı (`MatchInit`) | Savaşta aktif yardımcının tek başına bireysel kaçış (`HelperBailoutEscape`) başlatabilip başlatamayacağı (`true` iken kaçarsa sahip yerine yeni yardımcı alabilir) |
| `heartbeat_interval_sec` | `1.0` sn | `1.0–2.0` sn | Veri dosyası | İstemci–`MatchServer` arası RTT ve canlılık yoklama sıklığı |
| `heartbeat_timeout_sec` | `10.0` sn | `5.0–15.0` sn | Veri dosyası | Kopma algılama eşiği (Wi-Fi dalgalanması vs duraklatma tepki hızı) |
| `reconnect_wait_sec` | `60` sn | `30–120` sn | Veri dosyası | Bot oylaması açılmadan önce kopan arkadaş için bekleme süresi |
| `max_packet_bytes` | `32768` bayt | `16384–65536` | Veri dosyası | Tek gelen ağ paketi için güvenlik boyut sınırı |
| `max_chat_chars` | `240` karakter | `120–300` | Veri dosyası | Sohbet mesajı azami karakter uzunluğu |
| `chat_cooldown_sec` | `1.0` sn | `0.5–3.0` sn | Veri dosyası | Sohbet spam koruması bekleme süresi |
| `emote_cooldown_sec` | `2.0` sn | `1.0–5.0` sn | Veri dosyası | Hızlı emote spam koruması bekleme süresi |

## Visual/Audio Requirements

- Bu sistem doğrudan görsel veya ses oynatmaz; lobi hazır/cinsiyet değişimi, sohbet/emote balonu, kopma uyarısı, `60` sn sayaç ve oylama açılışı olaylarını `2.5D Tabletop, 3D Dice & VFX` (#8) ve `Tabletop Audio & SFX` (#10) sistemlerine yayınlar.

## Game Feel

- Lobi katılımı ve hazır geçişi `<= 150 ms` görsel yanıt verir; geçici bot devri ve oyuncunun koltuğa dönüşü masada net ama rahatsız etmeyen bildirimle hissedilir.

## UI Requirements

- **Lobi Ekranı:** Oda Kur (Join Code kopyala + Direct IP bilgisi), Katıl (Join Code / Direct IP geçişi), Kayıttan Devam Et, `3–6` koltuk listesi, AI Bot ekle/çıkar (yalnızca oda kuran, maç öncesi), **Ek Paket Seçici** (`base_game` sabit + `unnatural_axe` *Deli Balta* aç/kapa), **Maç Kuralları Paneli** (`allow_helper_bailout_escape` — İhanet Kaçışı varsayılan Kapalı), cinsiyet seçici (*Kadın*/*Erkek*) ve **Hazır** butonu (ayar değişince tüm oyuncuların onayı sıfırlanır).
- **Maç İçi İletişim & Ağ HUD'ı:** Tam metin sohbet paneli (`240` karakter sayacı), hızlı emote çubuğu, otomatik aksiyon logu ve oyuncu bazlı bağlantı/RTT göstergesi.
- **Kopma & Kurtarma Arayüzü:** `60` sn duraklatma geri sayım banner'ı, **"Geçici AI Bot Devralsın" / "60 sn Daha Bekle"** oylama penceresi ve sunucu düşmesinde *"Son Tur Sonu Kaydından Yeni Oda Aç"* akışı.

## Cross-References

| Hedef Belge | Referans Türü | Bağlanan Kural / Değer |
| :--- | :--- | :--- |
| [game-brief.md](../game-brief.md) | Temel Tasarım | `3–6` oyuncu, Listen Server + Unity Relay Join Code + Direct IP yedeği, AI Bot, lobi cinsiyet seçimi, tam metin sohbet + hızlı emote + aksiyon logu |
| [game-pillars.md](game-pillars.md) | Tasarım Sütunları | Tarafsız sunucu, Host eşitliği, gizlilik filtresi ve kopma/AFK çoğunluk oylaması ilkeleri |
| [systems-index.md](systems-index.md) | Sistem Haritası | `Foundation` katmanı (`Core`), `Card & Deck Data Engine` ile eş katman bağlantısı |
| [card-deck-engine.md](card-deck-engine.md) | Eş Katman | Tarafsız `MatchServer` otoritesi, Host dahil %100 eşit gizlilik filtresi (`InDeck` kapalı, `InHand` maskeli) |
| [entities.yaml](../registry/entities.yaml) | Kayıt Defteri | `post_combat_window_sec = 8.0`, `post_combat_max_cards = 1`, `contention_window_ms = 150`, `after_escape_roll_window_sec = 10.0`, `mandatory_choice_afk_sec = 120` + bu GDD'ye ait 4 formül ve 10 sabit |
| [turn-state-machine.md](turn-state-machine.md) | Aşağı Yönlü (Hard) | Maç başlatma, kopma duraklatma (`PausedReconnectWait`) ve tur sonu şifreli autosave tetiklemesi |
| [character-equipment.md](character-equipment.md) | Aşağı Yönlü (Soft) | `MatchInit` başlangıç cinsiyeti (`gender`) aktarımı ve `120` sn AFK seçim oylaması |
| [combat-bribery.md](combat-bribery.md) | Aşağı Yönlü (Hard) | Savaş FIFO iletimi, açık pazarlık, `150 ms` RTT telafili 8 sn pencere, `allow_helper_bailout_escape`, sunucu tarih kontrolü ve kopmada sayaç dondurma/sıfırlama (`8.0` sn / `10.0` sn) |
| `delayed-trade.md` `[Provisional]` | Aşağı Yönlü (Hard) | Gizli el kartı önizlemesini yalnızca takas yapan iki istemciye sınırlı gönderme |
| `ai-bot-engine.md` `[Provisional]` | Aşağı Yönlü (Soft) | `PermanentBot` ve oylama sonrası `TempBotControlled` devralma/geri bırakma yaşam döngüsü |
| `tabletop-presentation-vfx.md` & `tabletop-audio-sfx.md` `[Provisional]` | Aşağı Yönlü (Soft) | Lobi UI, sohbet, emote, aksiyon logu, RTT göstergesi, `60` sn kopma sayacı ve oylama penceresi olayları |

## Acceptance Criteria

> *Review note: `qa-lead` incelemesi uygulandı — tüm çekirdek kurallar (1–5), 4 formül + sınır değerleri, 8 uç durum ve `Card & Deck Data Engine` entegrasyonu bağımsız test edilebilir `GIVEN / WHEN / THEN` kriterleriyle kapsandı (#1–#8 otomatik test, #9 canlı ağ playtesti).*

1. **`[Otomatik Test — Lobi Kurulumu, Modüler Paket, İhanet Kaçışı Ayarı & Eşit Başlangıç]`**
   - **GIVEN** `3` insan + `1` AI bot koltuklu (`4` koltuk) lobide tüm insan oyuncular cinsiyet (*Kadın*/*Erkek*) seçip **"Hazır"** durumuna geçtikten sonra oda kuran kişi `enabled_expansions = [base_game, unnatural_axe]` ve `allow_helper_bailout_escape = true` (varsayılan `false`'tan değiştirerek) ayarladığında, **WHEN** kural değişimi işlenip tüm oyuncular tekrar **"Hazır"** dedikten sonra maç başlatıldığında, **THEN** kural değişikliği anında tüm Hazır bayrakları otomatik sıfırlanır; tüm oyuncular yeniden onaylayınca `4` koltuk seçili paket ve `allow_helper_bailout_escape` bayrağıyla `InMatch` durumuna geçer, varsayılan kurulumda `allow_helper_bailout_escape == false` taşınır ve maç başladıktan sonra oda kuran kişinin hiçbir ek görme/yönetim yetkisi kalmaz. *(Sınır: `2` koltukla veya cinsiyeti/Hazır onayı eksik oyuncu varken başlatma reddedilir.)*
2. **`[Otomatik Test — El Sıkışma Sürüm & Katalog Hash Doğrulaması]`**
   - **GIVEN** `MatchServer` `protocol_version = 1` ve geçerli kart katalog SHA-256 hash'i ile çalışırken, **WHEN** farklı `protocol_version` veya değiştirilmiş bir JSON kart kataloğuyla bir istemci bağlanmaya çalıştığında, **THEN** el sıkışma reddedilir, istemci `OfflineIdle` durumuna döner ve uyumsuzluk nedeni açıkça bildirilir.
3. **`[Otomatik Test — Gizlilik Filtresi & Hedefli Takas Önizlemesi]`**
   - **GIVEN** `4` oyunculu maçta Oyuncu A (yerel istemci) ve Oyuncu C (uzak istemci) kapalı el kartı takas önizlemesi başlattığında, **WHEN** `MatchServer` durum güncellemesini `4` istemciye dağıttığında, **THEN** `InDeck` hiçbir istemciye gönderilmez, her oyuncu yalnızca kendi `InHand` kartlarını görür ve seçili takas kartının `card_id` değeri **yalnızca** Oyuncu A ve Oyuncu C'ye iletilir (Oyuncu B ve D görmez).
4. **`[Otomatik Test — Formül 1: compensated_reaction_ms & Son 150 ms Sınır Testleri]`**
   - **GIVEN** `PostCombatWindow8s` açıkken (`post_combat_window_sec = 8.0`, `contention_window_ms = 150`), **WHEN** (a) yerel Oyuncu A `arrival_offset_ms = 2050` (`half_rtt_ms = 0`), uzak Oyuncu B `arrival_offset_ms = 2090` (`half_rtt_ms = 60`) ve aşırı gecikmeli Oyuncu C `arrival_offset_ms = 2250` (`half_rtt_ms = 400`, `150` ms tavan uygulanır) istek gönderdiğinde ve (b) son dilimde Host `7950` ms (`0` ms RTT) ile uzak Oyuncu B `8000` ms (`half_rtt_ms = 60` ms) ulaştığında, **THEN** (a) hesaplanan süreler sırasıyla `2050`, `2030` ve `2100` ms olur ve Oyuncu B'nin kartı kabul edilir; (b) `8000 - 60 = 7940 < 7950 < 8000` olduğu için uzak Oyuncu B kazanır, yerel Host'un `8000` ms isteği ise sıkı `< 8000` kuralıyla reddedilir. *(Sınır: `arrival_offset_ms = 20`, `half_rtt_ms = 60` durumunda sonuç `0` ms'ye sabitlenir, negatif olmaz.)*
5. **`[Otomatik Test — Formül 2 & 3: Kopma, 60 sn Bekleme, Oylama & Eşitlik]`**
   - **GIVEN** `4` insan oyunculu maçta Oyuncu D'nin kalp atışı `10.0` sn kesildiğinde, **WHEN** `MatchServer` kopmayı algılayıp `60` sn beklediğinde (`total_wait_before_vote_sec = 70.0` sn), **THEN** kalan `3` seçmene `ReconnectVote` açılır; `2` kişi "Geçici AI Bot" seçerse (`2 > 1.5`) koltuk `TempBotControlled` olup oyun devam eder; `2` seçmenli eşitlikte (`1–1`, `1 > 1.0` false) sonuç **"60 sn Daha Bekle"** olur.
6. **`[Otomatik Test — 8.0 sn / 10.0 sn Pencerelerde Kopma & Geçici Bot'tan Geri Devralma]`**
   - **GIVEN** (a) `PostCombatWindow8s` sayacı `4.2` sn'deyken (veya `150 ms` çekişme tamponu içindeyken) ya da `after_escape_roll` (`10.0` sn) sayacı `3.5` sn'deyken bir oyuncu koptuğunda ve (b) Oyuncu D `TempBotControlled` durumundayken geçerli `session_token` ile geri bağlandığında, **WHEN** olaylar işlendiğinde, **THEN** (a) `150 ms` tamponu iptal edilip kartlar elde kalır, `8.0` sn / `10.0` sn sayaçları donar ve dönüş/bot devriyle **sıfırdan (`8.0` sn / `10.0` sn)** yeniden başlar; (b) botun mevcut tek atomik hamlesi bitince koltuk `ConnectedHuman` olur ve Oyuncu D gizlilik filtreli tam durum anlık görüntüsünü (*full state resync*) alır.
7. **`[Otomatik Test — Tur Sonu Şifreli Kayıt & Sunucu Düşmesi Kurtarması]`**
   - **GIVEN** `3.` turun sonunda tüm bağlı istemcilere dağıtılmış şifreli/imzalı kayıt paketi varken (`enabled_expansions = [base_game, unnatural_axe]`, `allow_helper_bailout_escape = true` ve `ExiledFromMatch` içinde `1` kart kayıtlıyken) sunucu cihazı kapandığında, **WHEN** başka bir oyuncu bu kayıttan yeni oda + Join Code açıp tüm oyuncular koltuklarına oturup Hazır dediğinde, **THEN** maç `4.` turun başından birebir aynı `enabled_expansions`, `allow_helper_bailout_escape`, `ExiledFromMatch` kutusu, `match_seed`, `shuffle_counter`, desteler, eller ve bekleyen takas sözleşmeleriyle devam eder; ayrıca ham kayıt dosyasında düz metin `card_id` bulunmaz.
8. **`[Otomatik Test — Formül 4: Paket Boyutu, Spam Koruması & Bant Genişliği]`**
   - **GIVEN** `6` oyunculu maçta bir istemci `241` karakterlik sohbet, `1.0` sn içinde 2. sohbet mesajı, `2.0` sn içinde 2. emote veya `32769` baytlık paket gönderdiğinde, **WHEN** `MatchServer` paketleri doğruladığında, **THEN** kural dışı tüm paketler düşürülüp diğer oyunculara yayınlanmaz, günlük hız sınırlı tutulur ve `6` oyunculu normal trafik `server_out_kbps <= 52.5` KB/s (`420` kbps) içinde kalır.
9. **`[Playtest / Ağ — Unity Relay Join Code & Direct IP Yedek Geçişi]`**
   - **GIVEN** farklı bilgisayarlarda (veya Relay erişimi kesilmiş ortamda) başlatılan istemciler, **WHEN** Join Code ile odaya katılındığında veya Relay hatasında Direct IP:Port yedeğine geçildiğinde, **THEN** oyuncular `<= 5` sn içinde lobiye bağlanır; sohbet, hızlı emote ve otomatik aksiyon logu tüm ekranlarda sıralı ve eksiksiz görünür.

## Open Questions

1. **Ağ Kütüphanesi & Unity Relay Paket Seçimi:** Unity Netcode for GameObjects (NGO) + Unity Relay SDK sürümü mimari aşamada (`/create-architecture` + ADR) kesinleştirilecek. *(Sahip: Teknik Tasarım · Hedef: Mimari fazı)*
2. **Şifreli Tur Sonu Kayıt Saklama Süresi:** Cihazda son kaç maçın tur sonu kaydı saklansın (varsayılan öneri: son `3` maçın en güncel turu)? *(Sahip: Kullanıcı · Hedef: Mimari / Vertical Slice öncesi)*
