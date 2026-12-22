# Interaction Pattern Library

> **Status**: Draft Complete
> **Author**: Kullanıcı + Antigravity (`ux-designer`)
> **Last Updated**: 2026-12-17
> **Template**: Interaction Pattern Library

## Overview

Bu kütüphane, Munchkin PC'nin (`Unity 6000.6.11f1`, **yalnızca UI Toolkit** + `2.5D` masaüstü) tüm ekranlarında ve savaş/pazarlık pencerelerinde yeniden kullanılan standart arayüz etkileşim kalıplarını tanımlar. Tüm kalıplar aşağıdaki mimari ve erişilebilirlik kurallarına uymak zorundadır:
- **Salt Okur Sunum (`ADR-0001` / `ADR-0005`):** Hiçbir UI kalıbı oyun durumunu doğrudan değiştirmez; yalnızca `ClientViewState` okur, `IDomainEventBus` dinler ve `IMatchCommandGateway` üzerinden sunucu komutu gönderir.
- **2B / 3B Raycast Ayrımı (`ADR-0005` / `ADR-0006`):** Tüm 2B kalıplar `IPointerUiGate` (`IPanel.Pick` + Y-çevrimi + `TextField` odak koruması) arkasında çalışır; yalnızca boş masa alanından 3D dünya raycast'ine izin verilir.
- **Tier 2 Erişilebilirlik ([accessibility-requirements.md](../accessibility-requirements.md)):** Her kalıp sürükleme gerektirmeyen tıklama/klavye alternatifi, `%100–%150` metin ölçeği, `5` `.theme-*` (metin + ikon ikizliği) ve `.reduced-motion` uyumu sunar.

---

## Pattern Catalog

| # | Kalıp Adı | Kategori | Kullanıldığı Yerler | Tek Satırlık Özet |
| :--- | :--- | :--- | :--- | :--- |
| 1 | **Card Play & Target Selection** | `Input` | `2B InHand`, `2.5D Masa`, Savaş/Reaksiyon | `CardDragManipulator` sürükle-bırak + tıkla-seç / `1–9` + `Enter` hedefleme |
| 2 | **Anchored 3D Card Context Menu** | `Overlay` | `3D Equipped`, `90° InBackpack`, *Hamal*, `InHand` | Dünya koordinatına sabitlenmiş, ekran kırpmalı sağ-tık aksiyon menüsü |
| 3 | **Rich Card Preview & Lock-Reason Tooltip** | `Data Display` | `2B InHand`, `3D Masa`, `DeathLooting`, Takas | Taban/`effective_card_bonus`, kısıtlar ve oynanamama gerekçesi paneli |
| 4 | **Timed Reaction Countdown & Single-Card Lock** | `Feedback / Overlay` | `PostCombatWindow8s`, `PostCombatLockedSingle`, `EscapeRollWindow` | Sıfır-tahsisli `style.scale` geri sayım, `Space` pas ve tek-kart mührü |
| 5 | **Open Bribery & Offer Locking Panel** | `Modal / Overlay` | `ActiveCombatFIFO` (Yardım, İkame, `1`-Hazine) | Kilitli açık hazine pazarlığı, engel gerekçeleri ve `1`-hazine seçimi |
| 6 | **Destructive & Mandatory Confirmation Modal** | `Modal` | *Hamal*, Irk/Sınıf, Altın, Kaçış, `Charity`, Oylama | `IUiScreenCoordinator` yığınıyla geri alınamaz/zorunlu işlem onayı |
| 7 | **Private Counterparty Trade Preview & Delivery Gate** | `Modal / Feedback` | `StartOfTurnPrep`, `PostActionAndTradeGate`, Takas | Yalnızca iki tarafa özel el önizlemesi, `Soft Obligation Lock` ve tur kilidi |
| 8 | **Persistent Action Log, Chat & Quick Emote Bar** | `Data Display / Input` | Maç HUD'ı, Lobi, Kurtarma Lobisi | Kronolojik masa günlüğü, `240` kar. sohbet (`TextField` korumalı) ve emote |

---

## Patterns

### 1. Card Play & Target Selection

**Category**: `Input`
**Used In**: `2B InHand Dock`, `2.5D Tabletop`, `ActiveCombatFIFO`, `PostCombatWindow8s`, `EscapeRollWindow`

**Description**: Oyuncunun `2B InHand` alt yelpazesinden bir kartı seçip `3D` masaüstüne, bir canavara, başka bir oyuncuya veya kendi ekipman/sırt çantası alanına (`90° InBackpack`) oynamasını sağlayan standart girdi kalıbıdır.

**Specification**:
- **Sürükle-Bırak (`CardDragManipulator : PointerManipulator`):** `8–12 px` hareket eşiği aşılınca işaretçi yakalanır (`CapturePointer`) ve `pickingMode = PickingMode.Ignore` ayarlı 2B hayalet kart gösterilir; geçerli hedefler üzerinde görsel + metinli hedef çerçevesi yanar. Bırakma anında `Pointer.current.position.ReadValue()` ile ön-tahsisli `RaycastHit[8]` üzerinde `Physics.RaycastNonAlloc` çalıştırılarak en yakın `hit.distance` seçilir; `PointerCaptureOutEvent`, `PointerCancelEvent`, `Esc`, sağ-tık veya kartın elden çıkması hâlinde hayalet anında temizlenir.
- **Zorunlu Tıklama & Klavye Alternatifi (`Tier 2`):** Hiçbir kart sürükleme zorunluluğu taşımaz. Oyuncu:
  1. Kartı **tek sol tıkla** seçip ardından hedef masa bölgesine/oyuncuya/canavara tıklayabilir (veya `InHand` kartına sağ tıklayıp açılan menüden oynayabilir).
  2. Klavyede **`1–9`** tuşuyla el kartını seçip **`Enter`** ile birincil yasal hedefe/aksiyona onay verebilir (`Tab` ile hedefler arasında gezebilir, **`Esc`** ile seçimi iptal eder).
- **Görsel / İşitsel Geri Bildirim & Veri Akışı:** Oynanabilir kartlar çerçeve + aktif rozetle, kilitli kartlar kilit ikonu + tooltip gerekçesiyle gösterilir. Onayda yalnızca `IMatchCommandGateway` komutu gönderilir ve `IDomainEventBus.Publish(new UiSoundRequestedEvent(UiSoundCue.CardPlay | UiSoundCue.CardLocked))` tetiklenir.
- **Erişilebilirlik (`Tier 2`):** Minimum `44×44 px` el kartı tıklama alanı (`1080p`); `TextField` odaklıyken `1–9` kısayolları bastırılır; `.reduced-motion` açıkken hayalet animasyonsuz taşınır.

**When to Use**: Elden masaya, savaşa, ekipman yuvasına veya sırt çantasına (`90° InBackpack`) kart oynanan/indirilen tüm aksiyonlarda.
**When NOT to Use**: Masadaki mevcut `3D` kartların bağlam aksiyonlarında (bkz. `Anchored 3D Card Context Menu`) veya zorunlu çoklu seçim formlarında (bkz. `Destructive & Mandatory Confirmation Modal`).

**Reference**:
```text
[2B InHand: (1) Canavar +5 | (2) Silah +3 | (3) İksir]
   ├─ Sürükle (8–12px eşik) ──► [Hayalet (PickingMode.Ignore)] ──► [3D RaycastNonAlloc]
   └─ Tıkla-Seç / [1–9] ──────► [Hedef Vurgulu (Tıkla veya Enter / Esc İptal)] ──► [IMatchCommandGateway]
```

---

### 2. Anchored 3D Card Context Menu

**Category**: `Overlay`
**Used In**: `3D Equipped Cards`, `90° InBackpack`, `Hireling (Hamal)`, `2B InHand`

**Description**: Masadaki `3D` kartlara (`Equipped`, `90°` yan çevrilmiş `InBackpack`, *Hamal*'a bağlı eşya) veya eldeki kartlara sağ tıklandığında ya da klavye menü kısayoluyla çağrıldığında kartın yanına sabitlenmiş yasal aksiyon listesini açan kalıptır.

**Specification**:
- **Dünya-Panel Sabitleme & Kırpma (`ADR-0005`):** `3D` kart seçildiğinde önce `camera.WorldToViewportPoint(worldPos).z > 0` doğrulanır; ardından `RuntimePanelUtils.CameraTransformWorldToPanel` ile UI Toolkit panel koordinatı hesaplanır ve menü kenarlardan taşmayacak şekilde görünüm alanına kırpılır (`clamp`).
- **Bağlamsal Yasal Aksiyonlar (`GDD #1`, `#4`, `#6`, `#7`):**
  - `90° InBackpack` kartında: **"Kuşan"** *(savaş dışı kendi turunda kısıtlar sağlanıyorsa aktif)* ve **"Eline Al"** *(yalnızca `can_pickup_backpack_item == true` — `StartOfTurnPrep`/`PostActionAndTradeGate`, savaş dışı, canlı ve `hand_count < hand_limit` ise aktif; aksi hâlde kilit ikonu + gerekçe)*.
  - *Hamal* (*Hireling*) kartında: **"Hamal'ı Bırak & Eşyayı Çöz"** *(seçildiğinde `Destructive & Mandatory Confirmation Modal` açılır)*.
  - Genel yasal eylemler: **"Altın İçin Sat"**, **"Takas İçin Seç"**, **"İncele"** (sabit tooltip sabitle).
- **Girdi Eşlemesi & Kapanış:** Sağ-tık veya seçili kartta klavye bağlam tuşu (`Shift+F10` / `App`) menüyü açar; ok tuşları (`Yukarı/Aşağı`) ve `Enter` ile seçim yapılır; `Esc`, menü dışı tıklama veya sunucu tur fazı değişimi menüyü anında kapatır (`IUiScreenCoordinator.HideTabletopContextMenu()`).
- **Görsel / İşitsel & Erişilebilirlik (`Tier 2`):** Açılışta `UiSoundRequestedEvent(UiSoundCue.ButtonClick)`; her satır minimum `44×44 px` (`1080p`), `.text-scale-100/125/150` ve `5` `.theme-*` uyumlu; devre dışı satırlarda mutlaka kısa kilit nedeni gösterilir.

**When to Use**: Masadaki `3D` veya eldeki tek bir kart üzerinde birden çok yasal işlem (`Kuşan`, `Eline Al`, `Sat`, `Hamal'ı Bırak`) seçilebildiğinde.
**When NOT to Use**: Tek eylemli birincil tur fazı butonlarında (`Kapıyı Tekmele`) veya oyunun akışını durduran zorunlu seçimlerde (`Charity`, `DeathLooting`).

**Reference**:
```text
[3D Kart: 90° InBackpack] ──(Sağ-Tık / Shift+F10)──► [CameraTransformWorldToPanel + Clamp]
                                                            ├─ [✓] Kuşan
                                                            ├─ [🔒] Eline Al (El dolu: 5/5)
                                                            └─ [✓] Altın İçin Sat (300g)
```

---

### 3. Rich Card Preview & Lock-Reason Tooltip

**Category**: `Data Display`
**Used In**: `2B InHand`, `3D Tabletop Cards`, `DeathLooting Pool`, `Private Trade Preview`, `Card Inspection`

**Description**: Oyuncunun masadaki küçük veya `90°` yan dönmüş bir kartı, elindeki bir kartı ya da açık havuzdaki bir kartı büyütüp tam Türkçe kural metnini, hesaplanmış efektif bonusunu ve o anda neden oynanamadığını tek bakışta okumasını sağlayan etkileşim kalıbıdır.

**Specification**:
- **Bileşen Davranışı (`PickingMode.Ignore`):** İmleç `~150–250 ms` beklediğinde (veya klavyeyle kart seçilip/odaklandığında `Tab` / `1–9`) tıklama akışını bloklamayan (`pickingMode = PickingMode.Ignore`) önizleme kartı açılır; sağ-tık bağlam menüsünden *"İncele"* ile de sabitlenebilir.
- **Gösterilen Alanlar (`GDD #1`, `ADR-0003`, `ADR-0005`):**
  - `ICardArtProvider.TryGetCardIllustration(art_asset_id, ...)` görseli + `title_tr` (`CaslonAntique-Bold` SDF) + `description_tr` (`Dynamic LiberationSans` SDF).
  - Taban bonus ve anlık hesaplanmış **`effective_card_bonus`** (ör. *Viking Kaskı*: `+1 (+3 Elf)` veya *Lanetli Zamazingo* ile `0`), `attached_enhancer_bonus`, `gold_value` (*Değersiz* dahil), `is_big` (*Büyük* rozeti), `slot` / `overlay_slot` ve sınıf/ırk/cinsiyet kısıtları.
  - **Kilit Gerekçesi Şeridi:** Kart mevcut `ResolutionWindow` veya kısıt nedeniyle oynanamıyorsa, üst/alt şeritte kilit ikonu (`🔒`) + `ILocalizationService` üzerinden gelen net Türkçe gerekçe gösterilir *(ör. "Sadece savaş dışında kuşanılabilir", "Ölü durumda kart oynanamaz", "Lanetli Zamazingo takılı")*.
- **Girdi Eşlemesi & Kapanış:** Fare imleci karttan ayrılınca, `CardDragManipulator` sürüklemeye geçince veya `Esc` basılınca kapanır (`1280×720`–`3840×2160` ekran sınırlarına kırpılır).
- **Görsel / İşitsel & Erişilebilirlik (`Tier 2`):** Açılışta hafif `UiSoundRequestedEvent(UiSoundCue.CardHover)` (debounce'lu); `>= 4.5:1` kontrast, `.text-scale-100/125/150` ve `5` `.theme-*` tam uyumu; `.reduced-motion` açıkken belirme `0 ms`'dir.

**When to Use**: Küçük masa kartlarında, `2B InHand` el kartlarında, `DeathLooting` havuzunda ve takas önizlemelerinde kart ayrıntısı veya kilit nedeni okunurken.
**When NOT to Use**: Kart üzerinde komut seçilecek aksiyon listelerinde (bkz. `Anchored 3D Card Context Menu`) veya yalnızca `1–2` satırlık basit HUD buton açıklamalarında.

**Reference**:
```text
┌─────────────────────────────────────┐
│ [Kart Görseli]  VİKİNG KASKI   [Büyük]│
│                 Başlık · +1 (+3 Elf)│
│ "Elfler için +3 bonus..."  | 400 Altın│
├─────────────────────────────────────┤
│ 🔒 KİLİTLİ: Savaş içinde değiştirilemez│
└─────────────────────────────────────┘
```

---

### 4. Timed Reaction Countdown & Single-Card Lock

**Category**: `Feedback / Overlay`
**Used In**: `PostCombatWindow8s` (`8.0` sn), `PostCombatLockedSingle`, `EscapeRollWindow` (`10.0` sn), `PausedReconnectWait` (`60` sn)

**Description**: Savaş sonu (`8.0` sn) ve kaçış zarı sonrası (`10.0` sn) ortak masa tepki pencerelerinde kalan süreyi, koltuk bazlı *Pas* durumunu, tek-kart kilidini ve bağlantı kopması sıfırlamasını gösteren yüksek gerilimli geri sayım kalıbıdır.

**Specification**:
- **Sıfır-Tahsisli Sayaç & `style.scale` (`ADR-0005`):** İlerleme çubuğu `style.width` yerine yalnızca **`style.scale`** (`Scale(x = normalized, y = 1)`, `transform-origin: left center`) ile güncellenir (Yoga layout yeniden hesaplaması yok); kalan süre etiketi ön-tahsisli statik `0.0 sn..10.0 sn` (`101` girdi) ve `0 sn..120 sn` (`121` girdi) tablolarından okunur (`0 B` GC).
- **Durumlar (`GDD #2`, `#5`, `ADR-0002`):**
  - *Açık Pencere (`PostCombatWindow8s` / `EscapeRollWindow`):* Her oyuncu koltuğunda metin + ikonlu *"Pas"* veya *"Bekleniyor"* rozeti; *"Pas"* butonuna basınca koltuk kendi görünümünde pasifleşir (ancak `anytime_curse_cancel` / `anytime_exile_cancel` kartları varsa ilgili uyarı korunur).
  - *Tek-Kart Kilidi (`PostCombatLockedSingle`):* `8.0` sn içinde sunucu ilk yasal kartı kabul ettiğinde pencere **"KİLİTLENDİ — Tek Kart Çözülüyor"** mühür rozetine geçer; diğer `post_combat_window` kartları devre dışı kalırken yalnızca yasal *Dilek Yüzüğü* (`anytime_curse_cancel`) veya *YOK OL!* (`anytime_exile_cancel`) kısa anlık pencerede aktif kalır.
  - *Bağlantı Kopması Sıfırlaması:* `PausedReconnectWait` sırasında sayaç duraklar ve `"Bağlantı bekleniyor..."` banner'ıyla donar; dönüşte/bot devrinde `8.0` sn veya `10.0` sn sıfırdan yeniden başlar.
- **Girdi Eşlemesi:** **"Pas / Erken Geç"** butonu tıklama (`>= 44×44 px`) veya **`Space`** (yeniden atanabilir; `TextField` odaklıyken bastırılır) ile tetiklenir; yasal reaksiyon kartı oynamak için `Card Play & Target Selection` kullanılır.
- **Görsel / İşitsel & Erişilebilirlik (`Tier 2`):** Son `3.0` sn içinde opsiyonel `UiSoundRequestedEvent(UiSoundCue.TimerTickWarning)` çalar; aynı bilgi sayısal sayaç + `style.scale` doluluk + saat ikonuyla %100 görsel verilir. `.reduced-motion` açıkken titreme/nabız efekti kapalıdır ve saniyede `> 3` flaş yasaktır.

**When to Use**: Zaman sınırlı ortak masa reaksiyon pencerelerinde (`8.0` sn, `10.0` sn) ve kopma/AFK bekleme banner'larında.
**When NOT to Use**: Sabit zaman aşımı olmayan `StartOfTurnPrep` / `TradeProposalSession` akışlarında (gereksiz zaman baskısı yaratmamak için).

**Reference**:
```text
┌────────────────────────────────────────────────────────┐
│ ⏱ SAVAŞ SONU MÜDAHALE PENCERESİ            [5.4 sn]   │
│ [████████████████░░░░░░░░░░]  (style.scale x = 0.675)  │
│ Koltuklar: [A: ✓ Pas] [B: ⏳] [C: ✓ Pas]   [Pas (Space)]│
└────────────────────────────────────────────────────────┘
```

---

### 5. Open Bribery & Offer Locking Panel

**Category**: `Modal / Overlay`
**Used In**: `ActiveCombatFIFO` (Yardım Talebi, Savaş Ortası İkame, Canavar Ekleme Yeniden Pazarlığı, `1`-Hazine Seçimi)

**Description**: Savaş sahibinin yardım istediği, diğer oyuncuların masaya açık hazine paylaşım teklifleri sunduğu, tekliflerin kilitlendiği ve savaş sonunda tek hazine kalırsa sahibinin karar verdiği ortak pazarlık panosu kalıbıdır.

**Specification**:
- **Bileşen Davranışı (`GDD #5`):**
  - *Açık Pazarlık (`BriberyOfferState`):* Savaş sahibi tek başınaysa (`helpers_used_this_combat == 0`) yardım isteyebilir; tüm oyuncular canlı teklif tablosunu görür.
  - *Teklif Kilitleme & Yeniden Açma:* Gönderilen her hazine paylaşımı teklifi anında kilitlenir (`🔒 Kilitli`). Savaş sahibi tekliflerden birini seçebilir veya tümünü reddedip/eşitlik durumunda (`2+` aynı teklif) yeniden teklif açabilir.
  - *Katılım Engeli Gerekçeleri:* Katılamayan koltuklarda (`level + |active_monsters| >= 10` Elf veya ölü `is_dead_awaiting_respawn`) teklif butonları kilitli gösterilir ve kısa tooltip nedeni (`"9. seviye Elf doğrudan kazandıran savaşa katılamaz"`) yazılır.
  - *Özel Durumlar:* *Cezbedici Dizlikler* ile zorlanan yardımcıda **`0 Hazine (Zorla Yardım)`** rozeti görünür; aktif yardımcı varken yeni canavar eklenirse yeniden pazarlık istemi açılır; savaş zaferinde toplam hazine `1`'e düştüğünde (`base_helper_share > 0`) savaş sahibine **`"1 Hazine Ne Yapılsın? — Kendime Alacağım / Yardım Edene Vereceğim"`** seçim istemi çıkar.
- **Girdi Eşlemesi:** Teklif değeri artırma/azaltma (`0..N` Hazine), **"Teklif Ver"**, **"Kabul Et"** ve **"Tümünü Reddet"** butonları fare tıklaması (`>= 44×44 px`) ve `Tab`/`Ok`/`Enter`/`Esc` klavye gezinimiyle tam çalışır.
- **Görsel / İşitsel & Erişilebilirlik (`Tier 2`):** Yeni teklifte `UiSoundRequestedEvent(UiSoundCue.BribeOfferPlaced)` + aksiyon logu satırı; kilitli/onaylı tekliflerde metin + ikon ikizliği, `>= 4.5:1` kontrast ve `.text-scale-100/125/150` uyumu zorunludur.

**When to Use**: `ActiveCombatFIFO` içinde açık masa hazine pazarlığı, ikame yardımcısı açılımı ve `1`-hazine paylaşım kararı sırasında.
**When NOT to Use**: Yalnızca iki oyuncu arasındaki gizli el takaslarında (bkz. `Private Counterparty Trade Preview & Delivery Gate`).

**Reference**:
```text
┌──────────────────────────────────────────────────────────┐
│ 🤝 AÇIK RÜŞVET PAZARLIĞI (Toplam Ödül: 3 Hazine)       │
│  • Oyuncu B: [2 Hazine] 🔒   [Kabul Et]                  │
│  • Oyuncu C: [1 Hazine] 🔒   [Kabul Et]                  │
│  • Oyuncu D: 🔒 Katılamaz (Lv 9 Elf yardım engeli)       │
│                                [Tümünü Reddet & Yenile]  │
└──────────────────────────────────────────────────────────┘
```

---

### 6. Destructive & Mandatory Confirmation Modal

**Category**: `Modal`
**Used In**: *Hamal* Bırakma/Kurban, Irk/Sınıf Bırakma (`InDiscard`), Altın Satışı, *Kaçışa Geç*, Atomik `Charity`, Kopma/AFK Bot Oylaması

**Description**: Geri alınamaz kart/eşya kayıplarında oyuncudan açık onay alan veya sunucunun ilerlemek için beklediği zorunlu kararları (`Charity`, `Bad Stuff`, `Bot Devralma Oylaması`) `IUiScreenCoordinator` modal yığını üzerinde yöneten kalıptır.

**Specification**:
- **Bileşen Davranışı (`IUiScreenCoordinator` — `ADR-0005`):**
  - Modal `PushModal`/`PopModal` yığınıyla açılır; arkasındaki 2B HUD ve 3D masa tıklamaları `IPanel.Pick` ile tamamen bloklanır.
  - *Yıkıcı Onay Modu:* Sonuç özeti kalın/net yazılır: *Hamal* bırakmada *"Hamal ıskartaya gider, taşıdığı eşya 90° masaya iner"*; Irk/Sınıf bırakmada *"Kart doğrudan ıskartaya (InDiscard) gider"*; Altın satışında *"Toplam X Altın → +Y Seviye (Z küsurat yanar)"*; *Kaçışa Geç* aksiyonunda yalnız yenilirken (`not is_player_side_winning`) tetiklenir.
  - *Zorunlu Karar Modu:* Atomik `Charity` (`SubmitCharityDistributionCommand` — kalan fazla kart sayacı `charity_excess_cards`, eşit en düşük rakiplere *"Iskartaya At / Bağışla"*), zorunlu *Kötü Şeyler* seçimi (`120` sn AFK sayacıyla) veya `"Geçici AI Bot Devralsın / 60 sn Daha Bekle"` oylaması.
- **Girdi Eşlemesi & Odak Güvenliği:** İsteğe bağlı yıkıcı onaylarda **`Esc`** pencereyi kapatır (`TryDismissTopModal`); zorunlu sunucu kararlarında `Esc` kapatmaz (kilit uyarısı verir). Yıkıcı onay butonu asla varsayılan `Enter` odağıyla başlamaz — varsayılan odak güvenli *"İptal"* veya tarafsız seçim üzerindedir (`Tab` / ok tuşları ile gezilir).
- **Görsel / İşitsel & Erişilebilirlik (`Tier 2`):** Açılışta `UiSoundRequestedEvent(UiSoundCue.NotificationAlert)`; butonlar `>= 44×44 px` (`1080p`), `>= 4.5:1` kontrast, `.text-scale-100/125/150` uyumlu; `.reduced-motion` açıkken modal açılış/kapanış `0 ms` anlıktır.

**When to Use**: Geri alınamaz kart kayıplarında (`Hamal`, `Irk/Sınıf`, `Altın`), *Kaçışa Geç*'te ve oyuncunun karar vermeden tur/maçın ilerlemediği zorunlu seçimlerde.
**When NOT to Use**: Ortak masa hazine pazarlığında (bkz. `Open Bribery & Offer Locking Panel`) veya yalnızca tek kartlık sağ-tık listelerinde (`Anchored 3D Card Context Menu`).

**Reference**:
```text
┌──────────────────────────────────────────────────────────┐
│ ⚠ HAMAL'I BIRAK & EŞYAYI ÇÖZ                            │
│  Hamal kartı doğrudan ıskartaya (InDiscard) gidecektir.  │
│  Taşıdığı [Büyük Baltalı Zırh] 90° InBackpack'e iner.    │
│             [ İptal (Esc) ]   [ Onayla ve Bırak ]        │
└──────────────────────────────────────────────────────────┘
```

---

### 7. Private Counterparty Trade Preview & Delivery Gate

**Category**: `Modal / Feedback`
**Used In**: `StartOfTurnPrep`, `PostActionAndTradeGate`, `#6 Delayed Trade`, `FullMatchResyncDto`

**Description**: Yalnızca teklif eden aktif oyuncu (`A`) ile muhatap oyuncu (`C`) arasında `InHand` ve masa kartları için gizli önizlemeli, sabit zaman aşımı olmayan gecikmeli takas pazarlığını (`TradeProposalSession`), `Soft Obligation Lock` borç işaretini ve tur bitirme teslim kilidini yöneten kalıptır.

**Specification**:
- **Gizlilik & Süresiz Oturum (`ADR-0007`):**
  - Takas yalnızca `StartOfTurnPrep` ve `PostActionAndTradeGate` fazlarında açılabilir (`1` açık `TradeProposalSession`, sabit zaman aşımı yok).
  - `InHand` kartları yalnızca `A` ve `C`'ye gönderilen `PrivateTradePreviewDto` (`PrivacyGate` `SendTo.SpecifiedInParams`, `<= 16` kart/taraf) içinde görünür. Katılmayan diğer oyuncular (ve katılmayan Host) yalnızca *"A ↔ C arasında takas görüşülüyor"* göstergesini ve `FullMatchResyncDto`'da maskelenmiş özet (`card_definition_id = null, is_hidden_card = true`) görür.
- **`Soft Obligation Lock` & Teslim Kilidi (`GDD #3`, `ADR-0007`):**
  - Anlaşma kabul edildiğinde `A → C` anında gerçekleşir; `C`'nin söz verdiği kart(lar) üzerinde **`"🤝 Takas Sözü (C → A)"`** mühür rozeti yanar. Bu kart satılamaz, gönüllü ıskartaya atılamaz, `Charity`'de bağışlanamaz veya başka takasa sunulamaz; ancak masada kuşanılıp kullanılabilir (`Rich Card Preview` tooltip nedeni gösterir).
  - `C`'nin turunda `pending_trade_deliveries > 0` iken **"Turu Bitir"** butonu kilitlenir, borçlu kart vurgulanır ve *"Teslim Et"* aksiyonu öne çıkarılır. Ara turda hırsızlık, *Lanetli Zamazingo* veya alacaklı ölümüyle kontrat düşerse (`TradeContractVoidedEvent`) mühür kalkar ve aksiyon loguna neden yazılır.
- **Girdi Eşlemesi:** Kart seçimi `Card Play & Target Selection` (tıkla veya `1–9`) ile yapılır; **"Teklif Gönder"**, **"Kabul Et"**, **"Reddet / İptal (Esc)"** ve **"Borcu Teslim Et"** butonları fare + klavye (`>= 44×44 px`) ile tam çalışır.
- **Görsel / İşitsel & Erişilebilirlik (`Tier 2`):** Açılış/iptalde `UiSoundRequestedEvent(UiSoundCue.NotificationAlert)`; yalnızca-renge dayanmayan el sıkışma/mühür ikonu, `>= 4.5:1` kontrast, `.text-scale-100/125/150` ve `.reduced-motion` uyumludur.

**When to Use**: Sıra bağımlı gecikmeli takas tekliflerinde (`StartOfTurnPrep`/`PostActionAndTradeGate`), borçlu kart vurgulamasında ve `"Turu Bitir"` teslim kapısında.
**When NOT to Use**: Savaş içi açık masa hazine pazarlığında (bkz. `Open Bribery & Offer Locking Panel`).

**Reference**:
```text
┌──────────────────────────────────────────────────────────┐
│ 🤝 GİZLİ TAKAS ÖNİZLEMESİ (A ↔ C · Zaman Aşımı Yok)      │
│  Teklifiniz (A): [Ateşli Kılıç] ──► C                    │
│  İstenen (C):    [🔒 Gizli El Kartı: Büyücü (Sadece siz)] │
│          [ İptal / Reddet (Esc) ]   [ Teklifi Onayla ]   │
└──────────────────────────────────────────────────────────┘
  Tur Sonu Kapısı: [🔒 Turu Bitir — Önce Takas Borcunu Teslim Et]
```

---

### 8. Persistent Action Log, Chat & Quick Emote Bar

**Category**: `Data Display / Input`
**Used In**: `Match HUD`, `Lobby`, `Recovery Lobby`

**Description**: Masa başında gerçekleşen tüm kart, savaş, zar, rüşvet, iptal (*YOK OL!* / *Dilek Yüzüğü*) ve takas olaylarını kronolojik metin günlüğü olarak saklayan; Discord sesli sohbetine tam metin alternatifi sunan `240` karakterlik sohbet ve hızlı emote çubuğu kalıbıdır.

**Specification**:
- **Bileşen Davranışı (`GDD #1`, `#2`, `ADR-0002`, `ADR-0005`):**
  - *Aksiyon Logu:* Daraltılabilir/kaydırılabilir panelde tüm otomatik masa olayları zaman damgası veya tur sırasıyla listelenir; log satırlarındaki kart adlarına gelindiğinde `Rich Card Preview` açılabilir.
  - *Tam Metin Sohbet:* `TextField` (`max_chat_chars = 240`, canlı `0/240` sayacı) + `chat_cooldown_sec = 1.0` sn hız sınırı; tüm şablon ve sistem mesajları `ILocalizationService` (`ui_tr.json`) üzerinden üretilir.
  - *Hızlı Emote Çubuğu:* Önceden tanımlı kısa masa tepkileri (`emote_cooldown_sec = 2.0` sn hız sınırı; hem koltuk rozetinde kısa baloncuk hem logda metin olarak görünür).
- **`TextField` Odak Tuzağı Koruması (`ADR-0005`):** `IPointerUiGate.IsTextInputFocused` (`focusedElement is TextField || focusedElement?.GetFirstAncestorOfType<TextField>() != null`) `true` iken `TabletopShortcuts` haritası askıya alınır; sohbete yazarken **`Space`**, **`M`** veya **`1–9`** kesinlikle oyun hamlesi tetiklemez. `Enter` sohbete odaklanır/mesaj gönderir, `Esc` yalnızca metin odağını bırakır.
- **Görsel / İşitsel & Erişilebilirlik (`Tier 2`):** `Dynamic LiberationSans` Türkçe SDF (`ÇĞİIıÖŞÜçğöşü`); `>= 4.5:1` kontrast; `.text-scale-100/125/150` ve `5` `.theme-*` uyumu; işitme/mikrofon engelli oyuncular için Discord sesli sohbetine %100 eşit alternatif. Yeni mesajda opsiyonel hafif `UiSoundRequestedEvent(UiSoundCue.NotificationAlert)`.

**When to Use**: Oyuncuların sürekli referans alması gereken masa olay akışında ve lobi/maç içi sosyal iletişimde.
**When NOT to Use**: Acil tek-karar onaylarında (bkz. `Destructive & Mandatory Confirmation Modal`) veya zaman sınırlı sayaç çubuklarında (`Timed Reaction Countdown & Single-Card Lock`).

**Reference**:
```text
┌──────────────────────────────────────────────────────┐
│ 📜 AKSİYON LOGU / SOHBET             [Daralt / Aç]   │
│  [T3] Ali: "Kapıyı Tekmele" -> Dev Kokarca (Lv 12)   │
│  [T3] Can: YOK OL! ile Lanet iptal edildi!           │
│  [Sohbet] Mert: 2 hazineye yardıma gelirim           │
├──────────────────────────────────────────────────────┤
│ [👍] [😱] [🤝] [🎲]                                  │
│ [Mesaj yaz (Enter)...                        42/240] │
└──────────────────────────────────────────────────────┘
```

---

## Gaps & Patterns Needed

Aşağıdaki kalıplar doğrudan ekran tasarımına (`/ux-design hud`, `lobby`, `settings`) bırakılmıştır; bu ekranlar tasarlandığında kütüphaneye eklenecektir:
1. **Lobby & Recovery Lobby Form / Seat-List Pattern (`#2 Multiplayer`):** `3–6` koltuk listesi, Join Code kopyalama + Direct IP geçişi, ek paket (`base_game`/`unnatural_axe`) ve `allow_helper_bailout_escape` anahtarları, cinsiyet seçici ve *"Ayar değişiminde Hazır sıfırlanır"* banner'ı.
2. **5-Phase Turn Bar, DeathLooting & Victory Banners (`#3 Turn State`, `#8 HUD`):** Aktif koltuk vurgusu, 5 fazlı tur çubuğu, `DeathLooting` sıralı açık kart havuzu ve `SoloVictory` / `SharedVictory` zafer özeti banner'ı (`/ux-design hud` kapsamında netleştirilecek).
3. **Accessibility & Key-Rebinding Settings Panel (`ADR-0005`, `Tier 2`):** `.text-scale-100/125/150`, `5` `.theme-*` seçici, `.reduced-motion`, `4` ses kanalı sürgüsü ve `MunchkinInputActions.inputactions` tuş yeniden atama bileşeni.

---

## Open Questions

1. **`design/player-journey.md` Eksikliği (`ux-design` Faz 2b):** Oyuncu yolculuğu haritası henüz oluşturulmamıştır; `.claude/docs/templates/player-journey.md` şablonundan hazırlanması ekran bazlı UX spesifikasyonlarında duygu/bağlam doğrulamasını güçlendirecektir.
2. **`design/art/art-bible.md` Eksikliği (`ux-design` Faz 2f):** Kart çerçeveleri, renk paleti ve UI yüzey dokuları için henüz Art Bible yazılmamıştır; ilk ekran tasarımları öncesinde veya eş zamanlı olarak `/art-bible` çalıştırılabilir.
3. **`#6–#8` `[Provisional]` GDD Senkronu:** `delayed-trade.md`, `gold-selling-charity.md` ve `tabletop-presentation-vfx.md` yazıldığında bu kütüphanedeki `<= 4–6` bilgi grubu sınırı ve kalıp referansları tekrar doğrulanacaktır.
