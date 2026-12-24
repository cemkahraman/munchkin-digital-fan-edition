# Yayın sonrası proje haritası ve ilk inceleme — 23 Aralık 2026

Sonraki güncelleme: P1 ortak hazırlık ve yetkilendirilen P2–P4 uygulandı. [P1 sonuç raporu](p1-character-preparation-2026-12-23.md), [P2–P4 birleşik raporu](p234-integration-2026-12-24.md). Aşağıdaki statik inceleme uygulama öncesi tabanı anlatır; güncel farklar paket raporlarında tutuluyor.

## Kapsam ve doğrulama sınırı

Kullanıcının oynarken not ettiği hata/eksik listesini sınıflandırmak ve sonraki düzeltmeleri küçük paketlere ayırmak için hazırlanmıştır. Bu incelemede oyun kodu, sahne, prefab, ayar veya build değiştirilmedi. Yalnızca bu rapor ve kart envanteri eklendi. Commit/push/yayın yapılmadı.

- İncelenen taban: yerel `main` kaynakları, HEAD `2e79a66`. Başlangıç çalışma ağacı temizdi. README, GitHub `v1.0.0` indirme bağlantısı içeriyor.
- Yayındaki ZIP ile bu kaynakların veya yerel EXE'nin birebir aynı olduğu bu incelemede doğrulanmadı.
- Yöntem: kaynak kodu, katalog JSON'ları, UI Toolkit UXML/USS dosyaları, kayıtlı sahne/build ayarları ve mevcut QA belgeleri üzerinden statik inceleme; katalog ve görsel referans sayımı.
- Oyun açılmadı; fiziksel fare/klavye, canlı UI görünümü, tam maç ve ağ oturumu denenmedi. Unity testleri/build yeniden çalıştırılmadı. Aşağıdaki “bağlı” ifadesi kod yolu mevcut demektir; canlı kabul anlamına gelmez.
- İlk inceleme anında kullanıcının oynanış listesi henüz alınmamıştı. Daha sonra gelen liste ve iki kapsam açıklaması [oyuncu geri bildirim planında](player-feedback-backlog-2026-12-23.md) eşleştirildi. Bu rapordaki bulgular düzeltilmiş işler değildir.

## 1. Projenin güncel yapısı

Unity `6000.6.11f1`, Windows, C#, UI Toolkit, NGO/Unity Transport. Build listesindeki tek etkin sahne `Assets/Scenes/NetworkLobby.unity`. Yerel `unity-game/Builds/NetworkLobby/MunchkinPC.exe` mevcut.

Üretim kodunda 120 C# dosyası var. İki ana odak: `TabletopView.cs` 3.625 satır, `MatchServer.Combat.cs` 1.802 satır. Kartlara özel çok sayıda UI ve kural dalı bu dosyalarda toplandığı için düzeltmelerde hem sunucu kuralı hem buton/istemci durumu birlikte kontrol edilmeli.

| Katman | Görevi | Başlıca dosyalar/dizinler |
| --- | --- | --- |
| Başlatma | Katalog ve metin yükleme, menü/masa kurma, yerel veya ağ oturumu | `unity-game/Assets/Scripts/Bootstrap/NetworkLobbyBootstrap.cs` |
| Sunum | Ana menü, eğitim, kurulum, lobi, masa, kart modalları, ayarlar, ses | `Presentation/Lobby/`, `Presentation/Tabletop/`, `Presentation/Artwork/` |
| Uygulama | Komut yönlendirme; savaş, tur, karakter, lanet, satış, bot, yeniden bağlanma | `Application/Match/MatchServer*.cs` |
| Temel kurallar | Irk/sınıf, ekipman yuvaları, tur evreleri, ölüm/yağma, bağış, kazanma | `Core/Character/`, `Core/Turn/` |
| Kart/deste | Kart bölgeleri, çekme/ıskarta, görünürlük, zamanlama, bonus ve ek kart ilişkileri | `Foundation/Cards/`, `Foundation/Contracts/` |
| Veri | JSON katalog, Türkçe metin, kayıt dosyası bileşenleri | `Foundation/Data/`, `Assets/StreamingAssets/Data/` |
| Ağ | Direct IPv4 bağlantı, komut/istemci durumu aktarımı, koltuk ve tekrar bağlanma | `Infrastructure/Networking/` |

Göreli kod yollarının kökü, aksi belirtilmedikçe `unity-game/Assets/Scripts/` dizinidir.

### Ana işlem bağlantısı

`Menü / masa butonu → MatchCommand → Bootstrap veya NgoMatchCommandGateway → MatchServer → kural/kart işlemi → ClientMatchState → TabletopView / NetworkLobbyView`

Yerel oyunda `NetworkLobbyBootstrap.Update`, bot sürücüsünü ve durum yayınını çalıştırıyor. Ağ oyununda `NgoMatchCommandGateway.Update`, sunucu komutlarını, bağlantı durumunu ve savaş saatini yürütüyor. Bu iki yol eşdeğer varsayılmamalı; aşağıdaki bot bulgusu bu ayrımdan doğuyor.

## 2. Ekran ve UI haritası

| Kod | Ekran/alan | Mevcut içerik ve bağlı işlemler | Sonraki kontrol odağı |
| --- | --- | --- | --- |
| UI-01 | Ana menü | Eğitim, yerel oyun, çevrimiçi oyun, ayarlar, çıkış | Çözünürlük, geri dönüş, ekran geçişleri |
| UI-02 | Eğitim/kural sayfaları | 4 sabit ders, örnek kartlar | Gerçekleşen kurallarla metin uyumu; Cüce el limiti gibi istisnalar |
| UI-03 | Yerel kurulum | 3–6 koltuk, oyuncu adı, avatarlar, cinsiyet butonları, temel oyun/Deli Balta, kolay/orta/zor | Bot cinsiyeti aktarımı; seçimlerin oyunda korunması |
| UI-04 | Ağ lobisi | IPv4/port, masa aç/katıl, yerel IP listesi, profil, avatar, hazır, set seçimi, başlat | Host ve client yetkileri; 3–6 oyuncu; kopma/geri dönme |
| UI-05 | Masa | İzleyici altta, özel el yelpazesi; herkese açık kimlik/ekipman/çanta; deste/ıskarta; aktif tur | Kart okunurluğu, hover, tıklama, kalabalık el/envanter, 3–6 koltuk |
| UI-06 | Savaş | Oyuncu/canavar gücü, ödül, yardım teklifleri, müdahale/pas, kaçış zarı, sınıf yetenekleri | Hedef seçimi, güçlerin yenilenmesi, pencere kapanması, yardımcı |
| UI-07 | Kart/karar pencereleri | Envanter inceleme, zorunlu ırk/sınıf/büyük eşya/el seçimi, lanet hedefi, eşya hedefi, satış, takas, özel kart seçimleri | Legal butonun görünmesi; reddedilen komutun açıklaması; modal açıkken durum değişimi |
| UI-08 | Sohbet | Ağ lobisi ve masada metin sohbeti; yerelde gizli | Emote arayüzü görünmüyor; tam işlem geçmişi ayrıca kontrol edilmeli |
| UI-09 | Maç sonu / masa menüsü | Kazanan ekranı, ayarlar, masadan ayrılma | Paylaşılan zafer, maça geri dönüş, ayrılma onayı |

Ana dosyalar: `Presentation/Lobby/FrontMenuView.cs`, `NetworkLobbyView.cs`, `Presentation/Tabletop/TabletopView.cs`, `Presentation/Tabletop/Resources/Tabletop.uxml`, `Tabletop.uss`.

## 3. Ayarların bağlantı matrisi

| Ayar | Kaydetme | Gerçek uygulama/bağlantı | Durum |
| --- | --- | --- | --- |
| Dil | Tek Türkçe seçenek | Çeviri verisi `ui_tr.json`; dil değiştirme işlevi yok | Tek dilli tasarım, hata sayılmadı |
| Kart hover önizlemesi | PlayerPrefs | `ShowHover` ve ayar değişim dinleyicisi okuyor | Bağlı |
| İpuçlarını göster | PlayerPrefs | Getter, setter ve ayar ekranı dışında tüketici bulunmadı | Bağlantı eksik, A-01 |
| Hızlı animasyon | PlayerPrefs | Zar animasyon aralığı ve kart hareketi okuyor | Bağlı; bütün animasyonlara etki ettiği varsayılmamalı |
| İşlem onayı | PlayerPrefs | Oyun eylemlerinde okuma/koşul bulunmadı | Bağlantı eksik, A-02 |
| FPS 60 / 120 / sınırsız | PlayerPrefs | `Application.targetFrameRate` | Uygula ile bağlı; VSync etkisi ve yeniden açılış kontrol edilmeli |
| Pencereli / tam ekran | PlayerPrefs | `Screen.SetResolution` | Uygula ile bağlı; başlangıçta sabit 1080p tam ekran, A-03 |
| Çözünürlük | PlayerPrefs | 1920×1080, 1600×900, 1280×720 | Uygula ile bağlı; başlangıç geri yükleme eksik, A-03 |
| Grafik kalitesi | PlayerPrefs | UI 4 seçenek; projede 6 kalite seviyesi, ham indeks kullanılıyor | Etiket eşleşmesi hatalı, A-04 |
| VSync | PlayerPrefs | Kalite seçmeden önce `vSyncCount` atanıyor | Kalite ayarı seçimi ezebilir, A-05 |
| Ana ses + susturma | PlayerPrefs | `AudioListener.volume` | Bağlı; açılışta uygulanıyor |
| Müzik + susturma | PlayerPrefs | Müzik AudioSource | Bağlı |
| Ortam + susturma | PlayerPrefs | Ortam AudioSource | Bağlı |
| Efekt + susturma | PlayerPrefs | Efekt AudioSource / PlayOneShot | Bağlı |
| Varsayılanlar | PlayerPrefs + SaveAndApply | Alanlar ve çalışma ayarları güncelleniyor | Bağlı |

Ses kaynağı dizininde 13 WAV mevcut: 1 müzik, 1 ortam, 11 efekt. Kaynak dosyalarının varlığı gerçek ses çıkışı dinlenerek doğrulanmış değildir.

Ayarların uygulanma zamanı da farklı: ses ve genel/oynanış checkbox'ları etkileşim sırasında değişiyor; video/FPS alanları Uygula ile değişiyor. Kapat düğmesinin “iptal” anlamına gelmediği kullanıcı beklentisi açısından değerlendirilmeli.

Sahip dosyalar: `Presentation/Artwork/GameSettings.cs`, `SettingsModal.cs`, `GameAudio.cs`.

## 4. Oyun akışı ve mekanik grupları

| Kod | Grup | Kaynakta bulunan işlemler | Temel bağımlılıklar |
| --- | --- | --- | --- |
| TUR | Kurulum ve tur | Başlangıç dağıtımı, hazırlık, kapı açma/çözme, bela arama veya oda yağmalama, savaş, tur sonu, bağış, sıra devri | `MatchServer.Turn`, `TurnStateMachine`, `CardDeckEngine` |
| KIM | Kimlik | Cinsiyet, ırk/sınıf kartı oynama/çıkarma, Melez/Süper Munchkin, zorunlu kimlik seçimi | `CharacterState`, `CharacterIdentityService`, `MatchServer.Character` |
| EKP | Ekipman | Kuşanma, otomatik değişim, çantaya koyma/geri alma, yuva/el/büyük eşya sınırı, Hamal, Hile!, güçlendirici, lanetli eşya | `EquipmentSlotValidator`, `CharacterEquipmentService`, ilgili ek kart servisleri |
| SAV | Savaş ve yardım | Tek/çoklu canavar; anlık bonus; canavar güçlendirici; açık yardım teklifi/pazarlık; hazine paylaşımı; pas/müdahale; zafer | `MatchServer.Combat`, `CombatState`, reaksiyon bileşenleri |
| KAC | Kaçış | Zar, 5+ eşik ve değiştiriciler; Hileli Zar/Tutkal; Buçukluk tekrar zar; otomatik kaçışlar; çoklu canavar/yardımcı durumları | `MatchServer.Combat`, `SingleMonsterRules` |
| LAN | Lanet ve kötü sonuç | Kimlik/cinsiyet/eşya/seviye kaybı; kalıcı durum rozetleri; Dilek Yüzüğü; canavar kötü sonucu | `MatchServer.Paket3`, `MatchServer.Combat` |
| EKO | Satış/takas/bağış | Eşya satışı → seviye; eşya teklif/kabul/red; tur sonu fazla kart dağıtımı | `MatchServer.Paket3`, `MatchServer.cs`, `LevelResolver`, `CharityPhaseResolver` |
| OLU | Ölüm ve dönüş | Ölüm havuzu, sırayla yağma, yağmasız ölüm istisnası, sonraki tur yeniden kart dağıtımı | `MatchServer.Death`, `DeathLootingResolver`, `PlayerRespawnService` |
| KAZ | Kazanma | Normal kazançta seviye 9 sınırı; canavarla 10; Elf yardımı istisnaları; İlahi Müdahale | `LevelResolver`, `WinConditionEvaluator`, `MatchServer.Turn` |
| BOT | Yapay zekâ | Kolay/orta/zor; ekipman, kapı, savaş/kaçış, bazı taktik kartlar, satış/seviye kartı, takas yanıtı, bağış/yağma | `MatchServer.LocalBots`, Bootstrap |
| AG | Bağlantı | Direct IP, heartbeat, kopmada duraklama, aynı koltuğa dönüş, bot oylaması, özel el projeksiyonu | Bootstrap, Gateway, ReconnectCoordinator, SeatHandoffController |
| KAY | Kayıt/kurtarma | Tur sonu snapshot/kayıt ve recovery servisleri var | Uygulama girişine bağlı değil, A-09 |

Takas için iki ayrı yapı var: temel katmanda gecikmeli teslim/yükümlülük bileşenleri; görünür masa akışında kabulden sonra doğrudan çantaya aktaran teklif sistemi. Tasarım belgesindeki gecikmeli teslim davranışının şu an oynanan davranış olduğu varsayılmamalı.

## 5. Sınıflar ve ırklar

Kartların setlere göre ayrı tanımları var; oynanabilir farklı sınıf sayısı 4, ırk sayısı 4. Irk kartı yokken varsayılan insan kimliği; sınıf kartı yokken sınıfsız karakter.

| Grup | Kimlik | Kodda bulunan mekanik | İnceleme notu |
| --- | --- | --- | --- |
| Sınıf | Savaşçı | Eşitlikte kazanma; kart atarak +1, en çok 3 | Yardımcıyla sayaç paylaşımı sonraki regresyon konusu |
| Sınıf | Keşiş | Yaşayan ölüye karşı kart başına +3; diriliş/ıskarta kapısı; İlahi Müdahale | Çoklu canavar/diriliş hedefi ve ödül ayrıca oynanmalı |
| Sınıf | Büyücü | En az 3 kartlık tüm eli atıp seçili canavarı büyüleme; kaçışa kart başına +1 | Çoklu canavar ve yardımcı hazine paylaşımı ayrı kontrol edilmeli |
| Sınıf | Hırsız | Başkasının savaşına kartla -2; savaş dışı eşya çalma, zar ve hedef sınırlamaları | Birden fazla hırsız/aynı hedef, koruyucu eşya ve kötü zar senaryoları |
| Irk | Cüce | El sınırı 6, büyük eşya istisnası | Irk kaybı/lanetli büyük eşya/Hamal birlikte kontrol edilmeli |
| Irk | Elf | Kaçış +1; yardım zaferi seviye kazancı ve 10'a giriş kısıtı | Normal ve zorunlu yardım ayrı dallar |
| Irk | Buçukluk | Başarısız kaçışta kart atıp tekrar zar | Turda bir eşyanın çift değerle satılması bağlı görünmüyor, A-07 |
| Irk | Ork | Lanet yerine seviye feda etme; büyük güç farkında ek seviye | Ek seviyede tek başına savaşma koşulu eksik, A-08 |
| Ek kimlik | Melez / Süper Munchkin | İki ırk/sınıf; tek kimlikle dezavantaj istisnaları; ek kart kaybında zorunlu seçim | Kimlik değişiminin ekipman/güç/elde tutma sınırına zincir etkisi önemli |

Ekipman yuvaları: başlık, zırh, ayakkabı, 2 el; yuvasız eşya ve ek yuva/katman istisnaları. Normalde 1 büyük eşya, Cücede istisna. Çanta pasif alan; Hamal/Hile!/lanet/güçlendirici ilişkileri ayrıca takip ediliyor.

## 6. Kart envanteri

Kaynak: `unity-game/Assets/StreamingAssets/Data/Cards/`. Temel oyun 168 kopya; Deli Balta 108 kopya. Toplam 249 tanım / 276 fiziksel kart; 96 farklı dolu `special_handler_id` değeri.

| Kategori | Farklı katalog tanımı | Fiziksel kopya |
| --- | ---: | ---: |
| Sınıf | 8 | 16 |
| Irk | 7 | 16 |
| Ekipman | 60 | 60 |
| Eşya güçlendirici | 1 | 1 |
| Canavar | 64 | 64 |
| Canavar güçlendirici | 11 | 11 |
| Lanet | 27 | 30 |
| Tek kullanımlık | 32 | 34 |
| Seviye kartı | 17 | 17 |
| Özel kart | 22 | 27 |
| **Toplam** | **249** | **276** |

Kart bazında ayrıntı: [project-card-inventory-2026-12-23.csv](project-card-inventory-2026-12-23.csv). Alanlar: kimlik, Türkçe başlık/açıklama, kategori/set/deste/adet, özel işleyici, zamanlama, yuva/büyük/el kapasitesi, altın/bonus/canavar ödülleri, sınıf/ırk/cinsiyet kısıtları ve görsel referans durumu.

Ana görsellerin 249/249'u `CardIllustrations.asset` içindeki PNG referanslarıyla eşleşti. Kopya varyantlarında 17 tanımın toplam 27 ek görsel adı kayıtlı görsellerle eşleşmedi. Mevcut masa kodu ana `ArtAssetId` değerini kullandığından bunu “17 kartın resmi bozuk” olarak yorumlamamak gerekir. Varyant sağlayıcısı ile görünür UI'nın bağlantısı ayrı bir veri/sunum borcu.

Özel kart kümeleri: kimlik ekleri (Melez/Süper Munchkin), ekipman ekleri (Hile!/Hamal/güçlendirici), savaş değiştirme/çıkarma (Avare Canavar, İlizyon, Öğle Arası vb.), iptal/sürgün (Dilek Yüzüğü/Yok Ol!), çekme/ıskarta (Zula/Kirli Çıkı/Su Bulma Değneği/Harita), ödül/seviye ve hedefli eşya işlemleri. Her kartın katalogda bulunması, butonunun ve etkisinin bütünüyle çalıştığını kanıtlamaz.

## 7. İlk somut bulgular ve kontrol adayları

“Statik açık”: kaynakta eksik bağlantı veya koşul doğrudan görüldü. “Risk”: kod yolu görüldü, canlı sonuç veya istenen kural ayrıca netleştirilmeli. Öncelikler başlangıç önerisidir; kullanıcının listesiyle değişebilir.

| ID | Kategori / öncelik | Bulgular ve dayanak | Durum / kabul senaryosu |
| --- | --- | --- | --- |
| A-01 | Ayar / orta | `ShowHints` yalnızca `GameSettings` ve `SettingsModal` içinde; ipucu sunumunda okunmuyor. | Statik açık. Kapat/aç, masadaki ilgili ipuçlarının değişmesi gerekir. |
| A-02 | Ayar / orta | `ConfirmActions` saklanıyor; eylem gönderme/modal akışında okuma yok. | Statik açık. Hangi kritik eylemlerin onay gerektireceği kullanıcı listesiyle belirlenecek. |
| A-03 | Görüntü / orta | `NetworkLobbyBootstrap.cs:65` her açılışta 1920×1080 tam ekran atıyor. Başlangıçta `ApplyVideo()` çağrısı yok; yalnızca SaveAndApply üzerinden çağrılıyor. | Statik açık. 720p pencere/FPS/kalite ayarla, kapat-aç, değerler uygulanmalı. |
| A-04 | Görüntü / orta | UI kalite seçenekleri Düşük/Orta/Yüksek/Ultra (0–3); `QualitySettings.asset` sırası Very Low/Low/Medium/High/Very High/Ultra (0–5). Ham indeks kullanılıyor. | Statik açık. UI'daki Ultra şu an High indeksini seçiyor. Gerçek kalite eşleşmesi denetlenmeli. |
| A-05 | Görüntü / orta | `GameSettings.ApplyVideo` içinde VSync önce atanıyor, sonra `SetQualityLevel` çalışıyor; kalite seviyelerinin kendi VSync değerleri var. | Kaynakta sıra riski. Her kalite ile VSync açık/kapalı ve FPS limiti ölçülmeli. |
| A-06 | Kurulum / orta | `FrontMenuView.cs:405` bot cinsiyetini değiştirebiliyor; `:528` başlatma çağrısı bu diziyi taşımıyor. Bootstrap bot cinsiyetini koltuk numarasından üretiyor. | Statik açık. Tüm botların cinsiyetini değiştirip kur; görünen seçim ile karakter eşleşmeli. |
| A-07 | Irk/satış / yüksek | Buçukluk açıklaması turda 1 eşyanın çift satışını söylüyor. `MatchServer.Paket3.cs:64` yalnızca ham altın topluyor; ırk/çift satış seçimi veya kullanım takibi yok. | Statik açık. Örn. 500 altınlık tek eşya uygun kullanımda 1000 sayılmalı; aynı tur ikinci kez kullanılamamalı. |
| A-08 | Irk/savaş / yüksek | `MatchServer.Combat.cs:179` Ork için fark >10 kontrol ediyor ama yardımcı olmamasını kontrol etmiyor. Katalog açıkça tek başına diyor; `LevelResolver.OrcOverkillBonus` doğru koşulu içeriyor fakat bu akışta kullanılmıyor. | Statik açık. Aynı güç farkı tek başına ve yardımcıyla savaşta farklı ek seviye sonucu vermeli. |
| A-09 | Kayıt / yüksek | `ConfigurePersistence` tanımı var; üretim başlangıç/ağ kodunda çağrısı bulunmadı. Kayıt deposu/recovery UI'sı kurulmuyor. | Statik bağlantı eksikliği. Tur sonu dosya oluşumu ve uygulama yeniden açılınca yükleme uçtan uca kurulmadan “otomatik kayıt çalışıyor” denmemeli. |
| A-10 | Kart/UI / yüksek | Harita için `PrivateDeckPeekService`, `TryOpenMapPreview`, `TryApplyMapOrder` var; üretim UI'sında/komut enum'unda önizleme açma ve sıralamayı gönderme yolu bulunmadı. | Statik açık. Haritayı normal UI ile oyna, yalnız sahibine 3 kart göster, sıralamayı değiştir ve sonraki çekişi doğrula. |
| A-11 | Bot/ağ / yüksek | Bot sürücüsü yalnız yerel Bootstrap yolundan çağrılıyor. Ağ Gateway Update yolunda yok; `TryStepLocalBot` aktif koltukta yalnız `PermanentBot` kabul ediyor, `TempBotControlled` değil. | Statik açık. Ağda kopan oyuncuya bot oylamasından sonra maçın gerçekten ilerlemesi doğrulanmalı. |
| A-12 | Bot/kart / orta | Zor bot `MatchServer.LocalBots.cs:58` içinde `wandering_monster` arıyor; katalog, UI ve savaş kodu `wandering_monster_add` kullanıyor. | Statik açık. Botun Avare Canavar müdahale dalı kartı bulamaz. |
| A-13 | Canavar/kötü sonuç / yüksek | `3872 Ork` katalogda zar 1–2 ölüm, diğer sonuçlarda zar kadar seviye kaybı diyor; özel handler yok. `ApplyCatalogBadStuff` metinde “ölüm” görünce doğrudan ölüm yoluna giriyor. | Statik kural uyuşmazlığı. Yakalanma sonrası ayrı kötü sonuç zarının 1–6 sonuçları denenmeli. Genel Türkçe metinden kural türetme diğer canavarlar için de risk. |
| A-14 | Ağ kapsamı / bilgi | Çalışan bağlantı yüzeyi Direct IPv4. Relay/join code uygulama/UI yolu bulunmadı. | Tasarım/kapsam farkı; talep edilmeden hata veya yeni geliştirme paketi sayılmayacak. |
| A-15 | Kart/kural / orta | Seyyar Burun'un `floating_nose_200g_bribe` handler'ı katalogda var, üretim C#'ta adıyla karşılığı yok; 200 altınlık eşya verme seçeneği görünmüyor. | Güçlü bağlantı adayı. Normal savaş UI'sından en az 200 değerinde eşya verip savaştan çıkma senaryosu doğrulanmalı. |
| A-16 | Görsel/veri / düşük | Ana görseller bağlı; ek kopya varyant adlarının 27'si registry'de yok ve UI ana görsel kullanıyor. | Veri/sunum farkı. Varyantların farklı görünmesi isteniyorsa ayrı paket. |
| A-17 | İletişim / düşük | `Emote` komutu ve ağ işleme yolu mevcut; üretim sunumunda gönderme kontrolü bulunmadı. | UI bağlantı adayı; mevcut metin sohbetinden ayrı. |

P1 adayı: oyunu kilitleme/yanlış kural/ilerleme kaybı (özellikle A-09/10/11/13). P2: yetenek ve ayar doğruluğu. P3: veri/görsel ayrıntılar. “Yüksek” burada otomatik uygulama izni değildir; düzeltme kapsamı kullanıcı bulgularıyla birlikte oluşturulacak.

## 8. Test ve geçmiş belge durumu

- Güncel kaynak ağacında 49 EditMode ve 2 PlayMode C# test dosyası var; dosya sayısı test vaka sayısı değildir.
- Sonraki mekanik paketleri için `Paket13...Paket23...` ve `Paket3...Paket6...` isimli testler mevcut. Eski QA notlarındaki 284/284 gibi toplamlar bugünkü test kapsamını temsil ediyor kabul edilmedi.
- 20 Aralık QA notları bazı otomatik koşumları başarılı bildiriyor; ancak bu checkout'ta referans verdikleri `production/qa/evidence/` dizini/XML/log/PNG dosyaları yok. Sonuçlar bu tur yeniden doğrulanmadı.
- `tests/README.md` push/PR'da otomatik CI diyor; gerçek `.github/workflows/tests.yml` yalnız `workflow_dispatch` ile elle çalışıyor. Bu seçim commit mesajıyla uyumlu; belge eskimiş.
- `production/session-state/active.md` eski aşama kayıtları içeriyor. Önceki “savaş yok/CombatSubflow'da kalıyor” türü notlar bugünkü genel durum olarak kullanılmamalı.
- Fiziksel UI kabulü, tam maç, farklı bilgisayarlar arası ağ ve yayın ZIP'inin bu kaynakla eşleşmesi bu raporda değerlendirilmedi.

## 9. Kullanıcının listesi geldiğinde eşleştirme

Güncelleme: Liste alındı; 28 giriş, 27 tekil kayıt ve 7 düzeltme paketi [player-feedback-backlog-2026-12-23.md](player-feedback-backlog-2026-12-23.md) içinde. Takasta bütün el kartları dahil; takılı sınıf/ırk hariç. El/çanta/ekipman birleşimi yalnız takas arayüzüne ait, 5/6 el sınırı değişmiyor.

Her madde için şu kayıt açılacak: `Kullanıcı hata no → kategori → ilgili kart/ekran → beklenen/olan → yeniden üretim → ilgili A-xx bulgusu → etkilenen dosyalar → kabul senaryosu → durum`.

Kategori sözlüğü: `UI`, `AYAR`, `TUR`, `SINIF`, `IRK`, `EKIPMAN`, `KART`, `SAVAS`, `KACIS`, `LANET`, `EKONOMI`, `OLUM`, `BOT`, `AG`, `KAYIT`.

Önerilen ayrım: (1) maçı durduran ve ilerlemeyi kaybettiren işler, (2) kural/karakter/kart doğruluğu, (3) UI ve ayar bağlantıları, (4) bot/ağ senaryoları, (5) görsel/metin ayrıntıları. Kullanıcının maddeleri ortak kök nedene sahipse aynı pakette; aynı ekranda olup farklı risk taşıyorsa ayrı pakette ele alınacak.

Her düzeltme paketinde ilgili sunucu kuralı + normal UI + gerekiyorsa yerel/ağ yolu birlikte doğrulanacak. Paket seçilene kadar bu listedeki eksikler otomatik düzeltilmeyecek.
