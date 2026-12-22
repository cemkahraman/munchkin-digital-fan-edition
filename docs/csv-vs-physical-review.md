# CSV ↔ Fiziksel Kart Farkları & Kanon Karar İnceleme Listesi

Bu belge, `Munchkin-Digital-Kart-Bilgileri/` CSV dosyalarından [cards_base_treasure.json](file:///c:/Users/user/Desktop/Developer/Munchkin%20PC/unity-game/Assets/StreamingAssets/Data/Cards/cards_base_treasure.json), [cards_base_door.json](file:///c:/Users/user/Desktop/Developer/Munchkin%20PC/unity-game/Assets/StreamingAssets/Data/Cards/cards_base_door.json), [cards_deli_balta_treasure.json](file:///c:/Users/user/Desktop/Developer/Munchkin%20PC/unity-game/Assets/StreamingAssets/Data/Cards/cards_deli_balta_treasure.json) ve [cards_deli_balta_door.json](file:///c:/Users/user/Desktop/Developer/Munchkin%20PC/unity-game/Assets/StreamingAssets/Data/Cards/cards_deli_balta_door.json) kataloğuna geçerken **fiziksel baskıya göre düzeltilen tüm CSV hatalarını** ve **yorum gerektiren ince noktaları** senin incelemen için listeler. Herhangi bir kartta farklı bir tercih istersen hemen güncelleyebiliriz.

---

## 1. Temel Oyun — Hazine (`73` Kart · `Munchkin-Hazine-Kart.pdf` vs CSV)

| Kart | CSV Değeri | Uygulanan Değer (JSON) | Durum / İnceleme Notu |
| :--- | :--- | :--- | :--- |
| **Atıl Kurt İksiri** (`TRANSFERRAL POTION`) | CSV'de yok (72 kart) | **Eklendi** (73. kart · `300` Altın, `one_shot`, `any_combat`) | PDF Sayfa 13'ten eklendi (`Card_TransferralPotion`). |
| **Viking Kaskı** (`HORNY HELMET`) | `+1` taban, Elf'e **+2** | `+1` taban, **`+2` Elf eki (toplam `+3`)**, `head` | PDF'te `+1 Bonus (+3 Elfler İçin)` yazıyor — CSV hatalıydı. |
| **Tabana Kuvvet Veren Ayakkabı** | Yuva boş | `slot: footwear`, Kaçış `+2` | PDF'te `Ayakkabı` yuvası açıkça yazılı. |
| **Muskalı Takunya** (`SANDALS OF PROTECTION`) | Yuva boş; dış lanet notu eksik | `slot: footwear`; yalnızca `kick_open_door` lanetlerini engeller | Diğer oyuncuların oynadığı lanetler hala etkilidir. |
| **Fare Şiş** (`RAT ON A STICK`) | Yuva boş; taşıma notu eksik | `slot: hand_1`, `gold_value: 0`, `usable_from_backpack: true` | PDF: *"sadece taşıyor olsan bile"* Lv ≤ 8 otomatik kaçış. |
| **Tılsımlı Tuba** (`TUBA OF CHARM`) | Yuva ve *Büyük* etiketi boş | `slot: hand_1`, **`is_big: true`**, Kaçış `+3` + `1` kapalı Hazine | PDF'te hem `1 El` hem `Büyük` işaretli. |
| **4 Tek Kullanımlık Kart** (*Sihirli Lamba*, *Bir Tutam Tutkal*, *Arkadaşlık İksiri*, *Ağız Kokusu İksiri*) | `Tek kullanımlıktır` notu yok | `category: one_shot` | PDF'te *"Sadece bir kere kullanılabilir"* yazılı. |
| **21 Başlık/Yazım + 35 `İ/I` Hatası** | `METALCI DIZLIĞI`, `SERIN HIKAYE BIRADER`, `DOSTLUK IKSIR`, `ZIR`, `TESTER`, `BI TUTAM`, `BÜYÜK İSVIÇRE ÇAKISI`, `KURDELELI YAY` | **`Metalci Dizliği`**, **`Serin Hikaye Birader`**, **`Büyük İsviçre Çakısı`**, **`Kurdeleli Yay`** (CSV yerelleştirme ve doğru yazımları korundu) + PDF'ten `Arkadaşlık İksiri`, `Mitril/Sümüksü Zırh`, `Testere`, `Bir Tutam Tutkal`, `Dikenli` hariç tüm `İ/I` düzeltmeleri | ✅ **Onaylandı:** Kullanıcı 4 başlıkta (`Metalci Dizliği`, `Serin Hikaye Birader`, `Büyük İsviçre Çakısı`, `Kurdeleli Yay`) CSV hâlini teyit etti. |
| **Cezbedici Dizlikler & Zula!** | `Cezbedici Dizlikler`: *"kazanma seviyesi alınamaz"*; `Zula!`: *"nasıl çektiysen"* | **✅ Onaylandı:** *Cezbedici Dizlikler* ile zorla katılan B oyuncusu **hazine alamaz (`0`)**, ancak B **Elf** ise kesilen canavar başına `+1` seviye alır ve **`10.` seviyeye ulaşıp oyunu kazanabilir** (ör. `8.` seviye Elf + `2` canavar); buna karşılık kartı kullanan A oyuncusu bu savaşta kazanma seviyesini (`10.`) **alamaz** (`1→9` normal). *Zula!* çekilme biçiminden bağımsız olarak tüm masaya duyurularak **otomatik `3` kapalı Hazine** çektirir. | ✅ Kullanıcı kuralı kesinleştirdi. |

---

## 2. Temel Oyun — Kapı (`95` Kart · `Munchkin_Kapı_Kart/` vs CSV)

| Kart | CSV Değeri | Uygulanan Değer (JSON) | Durum / İnceleme Notu |
| :--- | :--- | :--- | :--- |
| **Melez** (`HALF-BREED`) | **1** kopya | **2 kopya** (`Card_HalfBreed`, `Card_HalfBreed2`) | Fiziksel fotoğrafta 2 farklı çizimli kopya mevcut (`95` kart toplamı). |
| **4 `Yaşayan Ölü` Canavar** (*Bay Kemik*, *Yaşayan Ölü At*, *Kral Tut*, *Wright Kardeşler*) | `Yaşayan Ölü` etiketi yok | **`tags.is_undead: true`** *(Hortlaklar ve Vampir Özentisi `false`)* | Fiziksel baskılarda yalnızca bu 4 canavarda *Yaşayan Ölü* yazıyor. |
| **Keşiş** (`CLERIC`) | *"Hortlağa karşı"* (karıştırıcı) | ***"Yaşayan Ölüler'e karşı"*** | *Hortlaklar* canavarıyla karışmaması için fiziksel kart metni uygulandı. |
| **Hırsız** (`THIEF`) | Çalma zarı (`4+`) ve savaş başına `1×` sınırı eksik | *Hainlik:* savaşta hedef başına `1×`; *Hırsızlık:* **`4+` zarı** (aksi `-1` seviye) | Fiziksel karttaki tam kural işlendi. |
| **Amazon** | *"seviye cezası alır"* (sayısız) | Sınıf yoksa **`3` seviye** kaybı | Fiziksel karttan tam değer eklendi. |
| **Kalamarzilla** (`SQUIDZILLA`) | Takip eşiği belirsiz | **`will_not_pursue_level_lte: 4`** (Elfler hariç) | Fiziksel karttan net eşik işlendi. |
| **4 Çift Seviyeli Canavar** (*Kırbaçlı Şeytan*, *Kalamarzilla*, *Plütonyum Ejderha*, *Kanatlı Hippo*) | Özet *"Kendi turunda yenersen ek seviye"* diyordu (3 seviye gibi okunuyordu) | Taban **`levels_reward: 2`**, yanıltıcı ek cümle kaldırıldı | Fiziksel kartlarda yalnızca `2 Seviye` yazıyor. |
| **Sigortacı, Avukatlar, Kanatlı Hippo, Hızlı Salyangozlar, Cüce Cin, 1 Büyük Eşya Kaybedin, Irk/Sınıf Değiştirin** | Kısaltılmış/yanlış hedef ("elindeki büyük eşya", eksik el atma vb.) | Fiziksel kart kuralları: *Sigortacı* el + masa; *Avukatlar* soldan 1'er + kalanı at; *Hippo* sağdan 1 kart; *Salyangozlar* zar kadar el/masa; *1 Büyük Eşya* masadaki; *Irk/Sınıf Değiştir* yoksa etkisiz | Tam fiziksel kart kuralları işlendi. |
| **Başlık Düzeltmeleri + 32 `İ/I`** | `EKÜR`, `TOKMAKLI FAR`, `ZIRH/AYAKKABI/MİĞFER KAYBET`, `LANET!` öneksiz | `Eküri`, `Tokmaklı Fare`, `Lanet! Üzerinizdeki Zırhı/Ayakkabıyı/Miğferi Kaybedin`, tüm lanetlere `Lanet!` öneki + tam Türkçe `İ` | Fiziksel kart başlıklarına birebir uyarlandı. |
| **Kral Tut, Sözlük Trollü, Saksı Bitkisi, Buçukluk** | `Kral Tut`: el+eşya; `Sözlük Trollü`: her yüksek seviyeli; `Buçukluk`: *"bir kez"* | **✅ Onaylandı:** *Kral Tut* orijinal/CSV kuralı (**elindeki tüm kartlar + masadaki tüm eşyalar** kaybedilir); *Sözlük Trollü* eşit en yüksek seviyedeki **her oyuncu** `1` eşya alır; *Buçukluk* elinde kart kaldıkça kaçış zarını **birden fazla kez** tekrarlayabilir; *Saksı Bitkisi* *"Kötü Şey: Yok"* + Elf oto-kaçış. | ✅ Kullanıcı 4 maddenin tamamını kesinleştirdi. |

---

## 3. Deli Balta — Hazine (`44` Kart · `Munchkin_DeliBalta_Hazine_Kart/` vs CSV)

| Kart | CSV Değeri | Uygulanan Değer (JSON) | Durum / İnceleme Notu |
| :--- | :--- | :--- | :--- |
| **Takım Taklavat Koruyucu** (`SPIKED CODPIECE`) | Yalnızca Erkek `+2` | **Erkek `+4` / Kadın `+2`** | CSV'de hem değer yanlış hem Kadın `+2` eksikti. |
| **Sevimli Muhabbet Ejderhası** (`CUTE SHOULDER DRAGON`) | Yalnızca Kadın `+2` | **Kadın `+4` / Erkek `+2`** | CSV'de hem değer yanlış hem Erkek `+2` eksikti. |
| **Kalın Kafa Miğferi** (`SKULL HELMET`) | Taban boş, Ork `+2`, yuva boş | **`+2` taban (`+4` Ork), `slot: head`** | CSV taban bonusu ve Miğfer yuvasını unutmuştu. |
| **Havada Durduran İksir (Şahitler Var)** | **`+5`** güç | **`+3` güç**, `one_shot`, `is_potion: true` | **Kritik düzeltme:** Fiziksel kartta `+3` yazıyor! |
| **Aziz'in Tokmağı** (`BLESSED MALLET`) | Yuva ve *Büyük* yok | **`slot: hand_2`, `is_big: true`**, `+4` + Keşiş *Yaşayan Ölü* gücü | Fiziksel kartta `Çift El` + `Büyük` yazılı. |
| **İnek Atar 3000** (`SIEGE ENGINE`) | Yuva yok | **`slot: hand_2`, `is_big: true`, `counts_toward_big_limit: false`**, `+4` | Fiziksel kartta `Çift El` + `Büyük` (taşıma limitine sayılmaz). |
| **Kalamar Dışında Her Şeyi Kesen Kılıç** | Yuva yok | **`slot: hand_1`**, `Kalamarzilla`'ya karşı tutukluk + kaçış | Fiziksel kartta `Tek El` yazılı. |
| **Folyo Şapka & Dikiz Aynalı Miğfer** | Yuva yok | İkisi de **`slot: head`** (*Folyo Şapka* yalnızca oyunculardan gelen lanetleri engeller) | Fiziksel kartlarda `Miğfer` yazılı. |
| **Bumerançer & Kolluk Kuvvetleri** | Yuva yok; dönüş şartları eksik | *Bumerançer:* **`slot: hand_0` (`Elsiz(!)`)**, çalma/lanet/satışta döner, takas/yağma/hediyede yeni sahibe sadık kalır; *Kolluk Kuvvetleri:* **`hand_slot_delta: 2`** (`-2 El`) | Fiziksel kartlardaki tam kurallar işlendi. |
| **Yağmurluk, İnanılmaz İksir, Bit Pazarı, Kıyametin..., Çuval Dolusu Diken, Takma Sakal, Pizza** | Eksik istisna/zamanlama + `OKUN EKİBİNE` yazım hatası | *Yağmurluk:* `over_armor` + yardımcı muaf + Zırhla gider; *İnanılmaz İksir:* tek canavarda 0 hazine; *Bit Pazarı:* `immediate_on_draw_or_own_turn`; *Kıyametin...:* `item_enhancer` (`+2`); *Çuval:* kalıcı; `Oyun Ekibine Pizza Ismarla` | Fiziksel kartlara göre eksiksiz düzeltildi. |
| **Takma Sakal** (`FAKE BEARD`) | CSV: *"Cüce eşyalarını"* | **✅ Onaylandı:** Takan oyuncuya yalnızca Cücelerin kullanabildiği **silahları** kullanma hakkı verir; canavarlar oyuncuyu Cüce görür; başka hiçbir Cüce özelliği (`6` el limiti, sınırsız Büyük eşya) kazandırmaz. | ✅ Fiziksel baskı kuralı onaylandı. |

---

## 4. Deli Balta — Kapı (`64` Kart · `Munchkin_DeliBalta_Kapı_Kart/` vs CSV)

| Kart | CSV Değeri | Uygulanan Değer (JSON) | Durum / İnceleme Notu |
| :--- | :--- | :--- | :--- |
| **Yok Ol!** (`ANNIHILATION`) | **CSV'de tamamen eksik!** | **Eklendi** (64. kart · `anytime_exile_cancel`, `ExiledFromMatch`) | Fiziksel fotoğraftan tam Türkçe metniyle eklendi (`Card_Annihilation`). |
| **Tırmalayan El (Minik Dost)** | CSV'de ayrı 6. satır | Ayrı deste kartı değil; **`Gelmiş Gelmiş`'in `transform_to_item` verisine taşındı** | Fiziksel kartta *"Yüzüğü atın, bu kartı saklayın"* yazıyor (`64` kart toplamı). |
| **4 `Yaşayan Ölü` Canavar** (*Gelmiş Gelmiş*, *Gölge Burun*, *Korkunçlu Palyaçolar*, *Patron Zırhı*) | `Yaşayan Ölü` etiketi yok | **`tags.is_undead: true`** | Fiziksel kartlarda bu 4 canavarda *Yaşayan Ölü* yazıyor. |
| **Jabberwock** | CSV: *"seviye 1'e inmek"* | **Onaylı Kanon Karar:** **`Seviye 1`'e in** (veya tüm eşyaları kaybet) | Türkçe karttaki *"Bir seviye"* baskı hatası yerine orijinal kural uygulandı. |
| **Oyun Yöneticisinin Bir Yerinden Uydurduğu Yaratık** | Detaylar gizli | **Onaylı Kanon Karar:** `MatchServer` tarihine göre **Cumartesi `-2`**, Cüce `+4`, Kadın `+2`, Büyücü `-3`, birikimli Kötü Şeyler | Fiziksel kart metni eksiksiz işlendi. |
| **Ay Cadıları, Ana Yüreği, Dev Kokarca, Lanetli Zamazingo, Ölü Korkusu, Dost Canlısı, Yaşayan Ölü (Geliştirici), Gölge Burun, Noel Dayı, Piñata, Cömertlik, Libidobik, Bekçi Murtaza, Kaçık Sincap** | Eksik kısıtlar ve kısaltılmış Kötü Şeyler | Tüm fiziksel kart kuralları eklendi (*Ay Cadıları* el silahı iptali + açık elden sırayla çekme; *Ana Yüreği* `+10` *Anne*; *Dev Kokarca* yarı altın + yalnızca *Avare/Geliştirici*; *Lanetli Zamazingo* ölümde temizlenme; *Ölü Korkusu* cezasız çıkış; *Gölge Burun* pazarlık yok; *Bekçi Murtaza* `+5` Hırsıza & yağmasız ölüm; *Kaçık Sincap* *Takım Taklavat Koruyucu*) | Eksiksiz işlendi. |
| **13 Türkçe Başlık Farkı** | `TIRMALAYAN EL`, `LANETLİ ŞEY`, `NEKROFOBİ`, `KOCA AYAK`, `B.O.`, `APTAL ALTINI`, `YENİ SÜRÜM KURALLARI`, `MİNİK ELLER`, `ÖLÜ`, `DOSTÇA`, `LİBİDOİK`, `PİNATA` | Fiziksel başlıklar: `Gelmiş Gelmiş`, `Lanet! Lanetli Zamazingo`, `Lanet! Ölü Korkusu`, `Lanet! 53 Numara`, `Lanet! Yemekte Pastırma Vardı`, `Lanet! Umut Fakirin Ekmeğidir`, `Lanet! Final Haftası`, `Lanet! Minimini Eller`, `Ölü Ayı Oynamaz`, `Dost Canlısı`, `Libidobik Canavar`, `Piñata` | Fiziksel Türkçe baskıya birebir hizalandı. |
