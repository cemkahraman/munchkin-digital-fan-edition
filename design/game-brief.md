# Munchkin PC — Game Brief

## 1. Oyun Kimliği
- **Tür:** 2.5D Masaüstü Kart & Zindan Oyunu (PC)
- **Oyuncu Sayısı:** 3–6 Oyuncu (Online Multiplayer + AI Bot desteği)
- **Motor & Teknoloji:** Unity 6 (`6000.6.11f1`), C#, EffekseerForUnity (`1.80.8`), Sculta 3D varlıkları
- **Görsel Yön:** Kart ve okunabilirlik odaklı 2.5D masaüstü deneyimi; oyuncu koltukları kompakt portreler ve ekipman alanları olarak sunulurken merkezde 3D kamera, Sculta 3D zarlar/masa objeleri ve Effekseer parçacık efektleri yer alır.
- **İletişim & Aksiyon Logu:** Discord sesli iletişimine ek olarak oyun içi tam metin sohbeti (chat), hızlı emote/tepki sistemi ve otomatik oyun içi aksiyon logu bulunur.

## 2. Temel Kurallar & Lobi Ayarları
- **Başlangıç:** Her oyuncu 1. seviyede başlar; 4 Kapı (Door) ve 4 Hazine (Treasure) kartı alır.
- **Modüler Ek Paket Seçimi (`enabled_expansions`):** Temel Oyun (`73` Hazine + `95` Kapı = `168` kart) her maçta aktiftir. **Munchkin 2: Deli Balta** (`44` Hazine + `64` Kapı = `108` kart; toplam `276` kart) maç öncesinde lobide açılıp kapatılabilir; veri şeması ileride eklenecek yeni ek paketlere (*Keşiş Hataları* vb.) ek kod yazılmadan hazır olacak şekilde modülerdir.
- **Cinsiyet Seçimi:** Lobide her oyuncu karakter cinsiyetini seçer (Kadın / Erkek). Ekipman ve lanet kısıtlamaları bu seçime göre işler.
- **Hızlı Oyun Varyantı:** Kapalıdır (yalnızca klasik kurallar geçerlidir).
- **İhanet Kaçışı (`allow_helper_bailout_escape`):** Lobide maç öncesinde ayarlanabilir kuraldır (**varsayılan: Kapalı / `false`**). Kapalıyken savaşa katılan yardımcı tek başına bireysel kaçış başlatamaz; yalnızca zafer, genel kaçış veya kart etkisiyle (*Yemekte Pastırma Vardı / B.O.*, *Ölü Korkusu*) savaştan ayrılır. Açıldığında yardımcı aktif savaşta istediği an bireysel kaçış zarı atarak ayrılabilir.
- **Irk & Sınıf Değiştirme / Bırakma Kuralı:** Irk (*Elf*, *Cüce*, *Buçukluk*, *Ork*) ve Sınıf (*Savaşçı*, *Büyücü*, *Hırsız*, *Keşiş*) kartları yalnızca oyuncunun kendi turunda savaş dışında değiştirilebilir veya gönüllü bırakılabilir; değiştirilen ya da bırakılan eski Irk/Sınıf kartı asla ele (`InHand`) veya masada pasif konuma (`90° InBackpack`) dönmez, doğrudan **ıskartaya (`InDiscard`)** gider.
- **Deli Balta Mekanik & Baskı Kanonları:**
  - **Ork Irkı:** Seviye `1`'in üzerindeyken kendisine gelen bir Lanet yerine `1` seviye kaybetmeyi seçebilir; tek başına savaştığı canavarı `> 10` (`>= 11`) güç farkıyla yenerse `+1` ek seviye alır.
  - **Eşya Geliştirici (`item_enhancer`) & `YOK OL!` (`ExiledFromMatch`):** Eşya geliştirici kartlar oyundaki bonus veren bir eşyaya kalıcı olarak eklenir (eşya kaybedilirse onunla gider). `YOK OL!` (*Annihilation*) oynandığında hedef kart ıskartaya değil oyundan kalıcı çıkış bölgesine (`ExiledFromMatch` / kutu) gönderilir ve yeni oynanmış bir kartın etkisini iptal edebilir.
  - **Kanon Kararları:** *Jabberwock* Kötü Şey etkisi orijinal İngilizce kurala sadık olarak **"Seviye 1'e in veya tüm eşyaları kaybet"** şeklinde işler; *Oyun Yöneticisinin Bir Yerinden Uydurduğu Yaratık* kartının Cumartesi `-2` kuralı ise **`MatchServer` sistem tarihine** göre değerlendirilir.
- **Kazanma Koşulu:** Seviye 10'a **yalnızca canavar öldürerek** ulaşılabilir. *Seviye Atla* kartları veya eşya satarak 9. seviyeden 10. seviyeye çıkılamaz ve oyun kazanılamaz.
- **9. Seviye & Çoklu Canavar Elf Kısıtı:** Bir **Elf** oyuncu katıldığında doğrudan `10.` seviyeye çıkacağı bir savaşa (`seviye + aktif canavar sayısı >= 10`; ör. `9.` seviyedeyken `1+` canavara, `8.` seviyedeyken hâlihazırda `2+` canavar olan savaşa) yardıma gidemez ve yardım teklifi veremez.
- **Eş Birincilik (Shared Victory):** Yalnızca iki durumda gerçekleşir: (1) Oyunda birden fazla **Keşiş (Cleric)** oyuncu varsa ve Kapı Tekmeleme aşamasında **İlahi Müdahale (Divine Intervention)** kartı açılıp aynı anda `10.` seviyeye çıkarlarsa; veya (2) `1` canavarlı bir savaşa yasal olarak katılan `8.` seviye bir **Elf** yardımcı varken rakipler sonradan `2.` bir canavar ekleyip hem `9.` seviye savaş sahibi hem `8.` seviye Elf birlikte `10.` seviyeye ulaşırsa.

## 3. Tur Akışı (Klasik)
1. **Tur Başı Düzenleme:** Varsa önceki turdan kalan takas teslimi (tur sonuna da bırakılabilir), ekipman kuşanma/çıkarma, eşya satma (1000 Altın = +1 Seviye, 9'dan 10'a hariç), Seviye Atla/Sınıf/Irk kartlarını oynama.
2. **Kapıyı Tekmele:** Kapı destesinden 1 açık kart çekilir:
   - *Canavar:* Savaş başlar.
   - *Lanet:* Hemen uygulanır (Dilek Yüzüğü veya koruma eşyası ile engellenebilir).
   - *Diğer (Sınıf, Irk, Özel vb.):* Ele alınır veya uygunsa hemen oynanır.
3. **Belaya Bulaş veya Odayı Yağmala:** Kapıdan canavar çıkmadıysa oyuncu elinden bir canavarla savaşabilir (Belaya Bulaş) ya da Kapı destesinden 1 kapalı kart çeker (Odayı Yağmala).
4. **Takas Teslim Kontrolü:** Oyuncu önceki turlardan bir takas anlaşması nedeniyle kart teslim etmekle yükümlüyse, **teslim etmeden turu bitiremez** (sistem uyarı gösterir ve tur geçişini kilitler; kart ara turda çalınmış veya lanetlenmişse borç düşer).
5. **Hayırseverlik / Bağış (Tur Sonu):** El limiti 5 karttır (Cüce için 6). Oyuncu önce oynayabildiklerini veya satabildiklerini azaltır; kalan fazla kartları en düşük seviyeli oyuncuya verir. Turu bitiren oyuncu tek başına en düşük seviyedeyse fazlalıkları çöpe (ıskartaya) atar; en düşük seviyeyi başka oyuncularla paylaşıyorsa (ör. 4, 4, 6, 4 durumunda 4. seviyedeki oyuncu), fazla kartlarını ister ıskartaya atar ister diğer en düşük seviyedeki oyunculara verir (tamamen kendi inisiyatifindedir).

## 4. Savaş, Açık Yardım Teklifi ve Müdahale Penceresi
- **Tek Kullanımlık Kartlar:** Savaşan oyuncu isterse elindeki tek kullanımlık güçlendirme/zayıflatma kartlarını oynar, isterse oynamadan yardım isteyebilir.
- **Açık Hazine Pazarlığı:** Gücü yetmeyen oyuncuya diğer oyuncular masada herkesin göreceği **açık hazine paylaşım teklifleri** sunar (ör. D oyuncusu "2 hazine karşılığı gelirim", B oyuncusu "1 hazine karşılığı gelirim"). Savaşın sahibi istediği teklifi kabul etmekte özgürdür (9. seviye Elf teklif sunamaz).
- **Yardım Sonrası Müdahale:** Teklif kabul edilip güçler birleştikten sonra, savaşa dahil olmayan diğer oyuncular da ister oyunculara ister canavara tek kullanımlık bonus/ceza kartları oynayabilir.
- **8 Saniyelik Savaş Sonu Müdahale Penceresi (Tek Kart Kilidi):** Savaş sırasında kartlar sırayla (FIFO) oynanıp etkileri birikir; tüm oyuncular *"yapacak bir şeyim kalmadı (pas)"* dediğinde hazine dağıtımından önce **8 saniyelik** son müdahale sayacı başlar. Bu sürede *Beklenmedik Duvar*, *Arkadaşlık İksiri*, *Anlamsız Şiddet*, *Bir Tutam Tutkal* gibi zamanlamaya duyarlı kartlar oynanabilir; **sunucunun kabul ettiği ilk yasal kart tek kart olarak etkisini gösterir ve pencereyi anında kapatır** (eşzamanlı/sonraki istekler reddedilip sahiplerinin elinde kalır).
- **Hazine Dağıtımı:** Savaş zaferle bittiğinde önce savaşın asıl sahibi (A), ardından yardımcı oyuncu (B) anlaşılan sayıdaki hazine kartını çeker (ör. A bütün kartları alıp B hiç almayabilir).
- **Kaçış:** Yenilemeyen savaştan kaçış için zar atılır (5+ başarılı; bonus/ceza ve *Hileli Zar* / *Görünmezlik İksiri* / *Bir Tutam Tutkal* gibi kartlar zar sonucunu değiştirebilir veya tekrar zar attırabilir). Başarısız kaçışta canavarın *Kötü Şeyler (Bad Stuff)* etkisi uygulanır.

## 5. Takas Kuralları (Sıra Bağımlı Gecikmeli Teslim)
- Sırası gelen oyuncu (A), masadaki başka bir oyuncunun (C) önündeki açık kart veya elindeki gizli kartla takas anlaşması yapabilir (eldeki kartlar yalnızca takas yapan iki tarafa gösterilir).
- Sıra A'da olduğu için **A kendi kartını hemen kendi turunda C'ye verir**.
- **C oyuncusu** kendi sırası geldiğinde söz verdiği kartı ister tur başında, ister odayı yağmaladıktan/savaştan sonra tur bitmeden verir.
- **Ara Tur Riski:** A ve C arasındaki turlarda (ör. B'nin turunda) diğer oyuncular C'nin söz konusu kartına **lanet uygulayıp ıskartaya çıkarabilir veya Hırsızlık ile çalabilir**. Bu durumda C kartı kaybettiği için takas anlaşması düşer ve A kartı alamaz.

## 6. Kart Veri Şeması Gereksinimleri (Temel Oyun + Deli Balta Kataloğu)
Fiziksel baskı fotoğrafları ve PDF kaynakları üzerinden doğrulanan **168 Temel Oyun kartı** (`73` Hazine + `95` Kapı) ile **108 Deli Balta kartı** (`44` Hazine + `64` Kapı — toplam **276 kart**, ilerideki ek paketlere açık) aşağıdaki veri alanlarını gerektirir:
- `card_id`, `expansion_id` (`base_game` | `unnatural_axe` | ...), `title_tr`, `english_title`, `art_asset_id` (`Munchkin_AllAssets` görsel anahtarı), `deck_type` (`treasure` / `door`), `category` (`equipment`, `one_shot`, `go_up_level`, `special`, `item_enhancer`, `monster`, `curse`, `class`, `race`, `enhancer`)
- `bonus` (sayısal değer + çift kademeli / koşullu bonus kuralları, ör. *Viking Kaskı*: Elf için +3, *Takım Taklavat Koruyucu*: Erkek +4 / Kadın +2)
- `slot` (`head`, `armor`, `footwear`, `hand_0`, `hand_1`, `hand_2`, `none`), `overlay_slot` (`none`, `over_head`, `over_armor`), `hand_slot_delta` (ör. *Kolluk Kuvvetleri*: `+2`), `is_big` (*Büyük*) ve `counts_toward_big_limit` (*İnek Atar 3000* muafiyeti)
- `tags` (`is_undead` — *Yaşayan Ölü*, `is_potion`, `is_fire`, `is_clothing_or_armor`, `no_corpse_looting`)
- `restrictions` (sınıf/ırk/cinsiyet izin/yasak listesi)
- `gold_value` (`0` = `Değersiz` dahil)
- `timing_window` (`own_turn`, `any_combat`, `post_combat_window`, `after_escape_roll`, `anytime`, `anytime_curse_cancel`, `immediate_on_draw`, `immediate_on_draw_or_own_turn`, `anytime_exile_cancel`)
- `effects` (makine-okunabilir efekt tanımları ve `special_handler_id`: kaçış bonusu, otomatik kaçış, zar değiştirme, tekrar zar attırma, canavarı papağana çevirme, çöpten kart alma, Hamal, `ExiledFromMatch` kutuya kaldırma, deste üstüne bakma, dönüşen canavar/eşya vb.)
