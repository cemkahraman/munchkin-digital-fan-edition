# Oyuncu geri bildirimi ve düzeltme paketleri — 23 Aralık 2026

## Amaç ve durum

Kullanıcının yayın sonrası oynanış notlarını, aynı gün oluşturulan [proje incelemesiyle](project-review-2026-12-23.md) eşleştiren çalışma listesi. **P1–P7 uygulandı; son birleşik otomatik kabul ve gerçek host + iki istemci senaryoları raporlandı.** [P1 raporu](p1-character-preparation-2026-12-23.md), [P2–P4 birleşik sonuç raporu](p234-integration-2026-12-24.md). [P5–P7 birleşik sonuç raporu](p567-integration-2026-12-24.md). Yayın yapılmadı.

İlk mesajda 28 madde var; başlangıç hazırlığı ilk ve son maddede aynı olduğundan 27 tekil kayıt bulunuyor. U-28, U-01'e bağlandı. Birbirini tamamlayan takas ve kaçış maddeleri aynı paket altında tutuldu; hiçbir talep düşürülmedi.

Görsel referans: [Kullanıcının takas ekranı örneği](</C:/Users/user/Pictures/Screenshots/Ekran görüntüsü 2026-12-23 132836.png>). Görsel; iki oyunculu karşılıklı paneller, altta alınacak/verilecek kart alanları ve kabul/ret düzeni için referanstır. Görseldeki yazılar bağımsız talimat kabul edilmedi; istenen davranış kullanıcının yazılı tarifinden alınmıştır.

## Kullanıcı tarafından netleştirilen kararlar

1. **Ortak envanter yalnız takasta:** el + kuşanılmış + çanta, takas ekranında tek sahip olunan kart havuzu olarak ele alınır. Oyun boyunca bu bölgeler birleşmez.
2. **El sınırı değişmez:** tur sonu 5 kart / Cüce için 6 kart kuralı yalnız `InHand` bölgesine uygulanır. Kuşanılmış ve çantadaki kartlar bu sayıya eklenmez.
3. **Takas sadece eşya ile sınırlı değildir:** eldeki bütün kartlar; sınıf, ırk, lanet ve diğer türler dahil sunulabilir. Kimliğe takılmış sınıf/ırk kartları takasa giremez. Kimlikten çıkarma, normal ıskarta kuralını izler.
4. **Teslim kendi turunda:** anlaşma onayı, iki tarafın kartlarının aynı anda ve koşulsuz taşınması demek değildir. Aktif oyuncunun teslimi kendi turunda gerçekleşir; diğer taraf kendi turunun başında, Kapı çekmeden önce teslim eder.
5. **Teslim garantisi yok:** arada hırsızlık/lanet nedeniyle teslim edilecek kart kaybolursa karşı taraf onu alamaz. Teklif kaydı kartı çalınamaz/lanetlenemez hale getirmemelidir. Önce teslim edilen kart otomatik geri alınmaz.
6. **Seviye 1 yetenek kısıtı:** kullanıcı açıkça seviye 1 Hırsızın hırsızlık yapamamasını, seviye 1 Orkun lanet için seviye ödeyememesini istiyor. Bu davranış kabul kriteridir.
7. **Müdahale süresi:** istenen aralık 15–20 saniye. P5 uygulamasında 20 saniye seçildi; sunucu, sayaç ve ağ doğrulaması bu değeri kullanıyor. Kaçış sonrası kart penceresinin süresiyle karıştırılmayacak.
8. **Şövalye başlığı tek başına da takılabilir.** Katalogda en yakın eşleşme `db_knight_light` / “Şövalye Feneri”; uygulamadan önce kart görseli/kimliği doğrulanacak.

## Paket haritası ve önerilen sıra

| Sıra / paket | Kapsam | Kayıtlar | Bağımlılık |
| --- | --- | --- | --- |
| P1 — Ortak başlangıç hazırlığı | Kart dağıtıldıktan sonra herkesin karakterini kurması ve ayrı hazır onayı; sonra ilk tur | U-01, U-28 | İlk temel akış; ekipman/kimlik eylemlerinin bu evrede açılması |
| P2 — Ekipman, kimlik ve görünürlük | Şövalye başlığı, kullanım koşulları, canlı cinsiyet, karakter paneli, kart bölgeleri, Hile seçimi | U-02, U-03, U-12, U-14, U-17, U-21, U-22'nin ilgili kısmı | P1 hazırlık ekranıyla birlikte kontrol edilmeli |
| P3 — Karşılıklı takas ve teslim | İki taraflı canlı teklif, bütün uygun kart bölgeleri, teklif revizyonu, tur bazlı teslim, kayıp kart | U-05, U-09, U-10, U-24 | P2 bölge/ek kart kuralları; P1/P2 ile ortak protokol değişiklikleri |
| P4 — Sınıf/ırk, lanet ve koruma | Bütün yetenekler; seviye 1 kısıtları; hırsız hedefleri; atan oyuncunun lanet hedefi; Folyo Şapka; Zamazingo | U-07, U-11, U-13, U-18, U-20, U-27 | P2 ekipman/kimlik; P3 bekleyen teslimin çalınma/lanetle bozulması |
| P5 — Savaş, kaçış ve canavar istisnaları | Oyuncu × canavar kaçışları, Eküri, görünmezlik, saldırmama/takip etmeme, Fareler, müdahale süresi | U-06, U-08, U-15, U-16, U-25, U-26 | P4 ırk/sınıf/koruma hesabı |
| P6 — Özel deste pencereleri | Harita ile gizli ilk 3 Kapı kartını sıralama; Su Bulma ile iki ıskarta destesini tam inceleme/iptal | U-04, U-19 | Yeni UI ve ağ komutları; P2 okunurluk ilkeleri |
| P7 — Bot devri ve ortak kabul | Bot devri, yeni evre/kararlarda bot ilerlemesi; genel UI ve ağ/yerel regresyon | U-23, U-22'nin kalan kısmı; diğer paketlerin bot senaryoları | Bot devri çekirdeği bağımsız düzeltilebilir; son kabul bütün paketlere bağlı |

Öneri sırası, maçı ilk dağıtımdan itibaren tutarlı hale getirip ardından takas/kurallar/savaş katmanlarını ilerletir. Kullanıcı farklı bir öncelik verirse sıra değiştirilebilir. Her paket ayrı kapsam, dosya listesi ve kabul sonucu ile ele alınmalı; tek büyük kod değişikliğine dönüştürülmemeli.

## Taleplerin tekil kaydı

Durum dili: **Kullanıcı gözlemi** = oyunda bildirilmiş; **statik bulgu** = kaynakta bir neden/eksik görüldü; **kısmen mevcut** = ilgili kod var ama kullanıcının gördüğü davranış henüz yeniden üretilmedi. Bunlar canlı test sonucu değildir.

| ID | Kullanıcı talebi | Paket / mevcut incelemeyle eşleşme | Kabul ölçütü ve kaynak notu |
| --- | --- | --- | --- |
| U-01 | İlk kart dağıtımından sonra herkes kartlarını oynayıp karakterini hazırlasın; herkes hazır verince turlar başlasın. | P1 / yeni akış | Tur dışı ortak hazırlık evresi; herkes kendi kart/kimlik/ekipmanını yönetebilir; tek kişinin hazır olması ilk turu açmaz; son insan hazır olunca başlayabilir. Botlar hazırlanıp hazır verir. Hazırlığını değiştirene tekrar hazır gerekir. Kapı çekme/savaş bu evrede kapalıdır. |
| U-02 | Şövalye miğferi başka miğfer olmadan da giyilsin. | P2 / statik bulgu | `db_knight_light`, head + over_head. `EquipmentSlotValidator.FitsOverlay` taban başlık gerektiriyor. Tek başına ve başka başlığın üstünde kullanım; yuva/bonus ve taban başlık kaybı ayrı test edilir. |
| U-03 | Kartlarda hangi ırk/sınıfın giyebileceği yazsın; özel eşyalar ayırt edilsin. | P2 / yeni UI | Kart yüzü, hover ve detayda izinli/yasak ırk/sınıf ve varsa cinsiyet koşulu okunur; uygun değilse nedeni görünür. Metin doğrudan katalog kısıtlarından üretilir, ayrı bir kural listesi türetilmez. |
| U-04 | T.C. Zindan Yolları Haritası sıradaki 3 Kapı kartını sahibine gösterip yeniden sıralatsın. | P6 / A-10 | Normal kart eylemi → yalnız sahibine özel önizleme → sırayı düzenleme → sunucu doğrulaması → sonraki çekişte aynı sıra. 0–2 kart kalan deste ve iptal davranışı kontrol edilir. Kartı çekmekle otomatik kullanmak, katalogdaki kendi turunda oynama koşulundan ayrı tutulur. |
| U-05 | Takasta el, kuşanılmış ve çanta kartları sunulsun; takılı sınıf/ırk verilmesin. | P3 / U-09/U-24 ile aynı kapsam | Kullanıcı açıklamasıyla kapsam bütün el kartlarına genişledi. Aynı kart iki kez sunulamaz; takılı kimlik kartları listelenmez. Bölge ve kimlik denetimi sunucuda da yapılır. |
| U-06 | Eküri ile iki canavar varsa her biri için kaçış zarı atılsın. | P5 / kısmen mevcut | Eküri sanal canavar oluşturuyor. `ResolveEscapeNow` gerçek InCombat canavarlarını listeliyor; sanal kopyanın ayrı kaçış ve kötü sonuç hedefi olduğu doğrulanmalı. Her canavar ayrı kimlik/sonuç taşır. |
| U-07 | Seviye 1 Hırsız çalamasın; seviye 1 Ork laneti seviye vererek iptal edemesin. | P4 / statik bulgu + kısmen mevcut | Hırsız yolunda seviye kapısı yok; Orkta `Level <= 1` kapısı mevcut. UI butonu ve doğrudan komut ikisinde de tutarlı reddetmeli; geçersiz denemede kart/seviye harcanmamalı. |
| U-08 | Seviye/ırk/sınıf nedeniyle saldırmayan veya savaşmadan geçilebilen canavarlar tam çalışsın; uygun olanlarda oyuncu savaşmayı seçebilsin. | P5 / kısmen mevcut | “Takip etmez” ile “saldırmaz / savaşmayı tercih edebilirsin” ayrı kurallardır. `WillNotPursueLevelLte` verisi var; yalnız kaçış hesabında kullanılıyor. Her kart için tetik anı, tercih ve ödül ayrı tanımlanır; genel otomatik atlama uygulanmaz. |
| U-09 | Referans görsele benzer iki taraflı canlı takas; oyuncu seçimi, her iki tarafta ekran, seçilen/alınacak/verilecek kartlar; ret ve ekranı kapatmadan teklif değişimi. | P3 / büyük UI + protokol değişikliği | Altta kimin ne verdiği/alacağı açık; iki oyuncu aynı teklif revizyonunu onaylar. Teklif değişirse önceki onaylar sıfırlanır. Ret, mevcut teklifi reddeder; oyuncular ekranı kapatmadan yeni teklif hazırlayabilir. Ayrı çıkış/iptal oturumu kapatır. |
| U-10 | Anlaşma hemen kabul edilsin; aktif oyuncu kendi turunda teslim etsin, diğer oyuncu kendi turu başında Kapıdan önce versin; arada çalınan/lanetlenen eşya alınamasın. | P3 / mevcut anlık atomik takasa davranış değişikliği | A aktif/C karşı taraf: A teslimi → B turunda C'nin borçlu kartına hırsızlık/lanet → C turu öncesi kayıp teslim gerçekleşmez. Önceki A teslimi geri sarılmaz. Aynı kartın başka teslim borçlarıyla çakışması denetlenir; çalınma/lanet engellenmez. |
| U-11 | Hırsızın kuralların izin verdiği bütün hedefleri çalabilmesi. | P4 / kapsam denetimi | Mevcut hedefler Equipment + Equipped/InBackpack + küçük, lanetsiz, Hamal taşımayan şeklinde daraltılmış. Fiziksel kural/kart metniyle her hariç tutma doğrulanır; “her şey” diye büyük eşya veya gizli kart izni kendiliğinden eklenmez. Seviye 1 kısıtı kullanıcı kararı olarak korunur. |
| U-12 | Karakter alanında cinsiyet belirteci olsun; cinsiyet laneti sonrası güncellensin. | P2 / statik bulgu | `ClientSeatState` mevcut cinsiyet yerine `LobbySeat.Gender` alıyor. Gösterge canlı `CharacterState.Gender` değerini izlemeli. Host/client ve botta lanet sonrası aynı görünmeli; yeniden bağlanmada korunmalı. |
| U-13 | Bütün sınıf/ırk yetenekleri faal ve doğru olsun. | P4 / A-07/A-08 dahil | Savaşçı, Keşiş, Büyücü, Hırsız; Cüce, Elf, Buçukluk, Ork; Melez/Süper Munchkin için yetenek başına olumlu/olumsuz senaryo. Pasif bonus, aktif bedel, kullanım sayısı, uygun evre, yardımcı ve kimlik kaybı denetlenir. Buçukluk çift satışı ve Orkun yalnız savaşta ek seviyesi mevcut ilk açıklar. |
| U-14 | Çantadaki/kuşanılmış kartların serbestçe ele alınıp geri konması hatası düzelsin. | P2 / kullanıcı gözlemi | El/masa bölgeleri takas dışında birleşmez. İzinli taşıma, ele geri alma, evre, el sınırı, lanetli eşya, Hamal/Hile! bağlantısı ve rakibin görebildiği bilgi birlikte doğrulanır. İstenmeyen serbest geri almanın hangi yol üzerinden olduğu yeniden üretilir. |
| U-15 | Görünmezlik İksiri başarısız kaçış zarından sonra oynanabilsin ve kullanıldığında elden gitsin. | P5 / kısmen mevcut | Katalog `after_escape_roll`, handler `auto_escape_self`; savaş kodunda EscapeWindow kontrolü ve ıskartaya taşıma var. Normal UI yolunda, başarısız zar sonrasında tam 1 kopya harcanması ve doğru savaşçı/canavar sonucuna etki etmesi yeniden üretilmeli. Kart tek başına bütün savaşçıları kaçırmamalı. |
| U-16 | Müdahale süresi 15–20 saniye olsun. | P5 / A-ayarlarla ilişkili | Öneri 20 sn; sunucu saati, UI sayaç ve kopma/devam davranışı aynı değeri kullanmalı. 8 saniye adını içeren enum/test/metinler taranmalı. Ayrı kaçış penceresi bilinçsizce değiştirilmemeli. |
| U-17 | Kendi karakter paneli daha büyük olsun. | P2 / UI | İzleyicinin paneli daha büyük; seviye/güç/cinsiyet/kimlik/ekipman okunur. 3–6 koltuk ve desteklenen çözünürlüklerde el, savaş düğmeleri, modal veya rakip panelini örtmez. |
| U-18 | Oyuncunun attığı hedefli lanette hangi uygun eşya/ırk/sınıfın etkileneceğini atan kişi seçsin. | P4 / komut ve karar akışı | Önce hedef oyuncu, sonra legal hedef kart(lar) seçilir; hedef UI'dan keyfi değiştirilemez. Seçim beklerken kart yer değiştirirse yeniden doğrulama yapılır. Kapıdan çıkan lanetin seçim sahibi, oyuncu kaynaklı lanetten ayrı kuraldır. |
| U-19 | Su Bulma Değneği iki ıskarta destesinden istenen kartı seçsin; geniş ekran ve iptal olsun. | P6 / kısmen mevcut | Şu an `OpenWandOfDowsingModal` istemci durumundaki InDiscard kartlarını listeliyor; sunucu iki ıskartayı da projekte ediyor. Kaynakta sabit 19 sınırı görülmedi. Tam ekran/scroll, Kapı/Hazine seçimi, bütün ıskarta kartları ve belirgin iptal doğrulanır. İptalde değnek harcanmaz; kabulde 1 kez harcanır. |
| U-20 | Folyo Şapka ve benzer koruyucu eşya etkileri düzelsin. | P4 / güçlü bağlantı adayı | `CurseOriginFilter` var; doğrudan `TryPlayCurse` yolu filtre çağırmadan etki uyguluyor. Oyuncu laneti engellenmeli; Kapı laneti katalog gereği geçmeli. Çantada/pasif/lanetli koruyucu eşya yanlış bağışıklık vermemeli. |
| U-21 | Hile! oynarken bağlanacağı eşya seçilsin. | P2 / kısmen mevcut | `OpenItemTargetModal` var ama yalnız Equipped/InBackpack hedeflerini gösteriyor; eldeki uygun eşya görünmüyor. Elden hedef seçimi, bağlama/kuşanma ve iptal tek tutarlı akış olmalı; Hile!/eşya birlikte doğru bölgeye gitmeli. |
| U-22 | Genel UI iyileştirmeleri. | P2/P3/P5/P6/P7 / çapraz kapsam | Somut alt başlıklar: kart koşulları, cinsiyet, kendi paneli, takas, hedef seçimi, ıskarta/önizleme, zarların kime/neye ait olduğu, devretme sonucu. Belirsiz sınırsız görsel yeniden tasarım olarak ele alınmaz. |
| U-23 | Bota devret bazen uygulanmıyor. | P7 / A-11 | Oylama → koltuk kontrolü → bot gerçekten karar verir → tur ilerler → insan geri döner zinciri denenir. Ağ yolunda bot sürücüsü ve TempBotControlled kapsamı eksik görünüyor. Zorunlu seçim, savaş ve hazırlık evrelerinde kilitlenmemeli. |
| U-24 | El ve envanter bir bütün sayılsın. | P3 / kullanıcı tarafından netleştirildi | Yalnız takasta ortak havuz. El sınırı ve kart görünürlüğü ayrı bölgelerde kalır. Eldeki bütün kartlar dahil; takılı sınıf/ırk hariç. |
| U-25 | Kaçış zarını yalnız savaş sahibi değil, yardımcı da atsın. | P5 / statik bulgu | Kaçış oturumu katılımcı × aktif canavar boyutunda ele alınır. 2 savaşçı × 2 canavar, takip/kart istisnası yoksa 4 ayrı kaçış sonucudur. Her oyuncu kendi değiştiricisini/kartını ve kötü sonucunu kullanır. Ölüm/sıra/yardımcı ayrılması tekrar ödül veya kayıp üretmez. |
| U-26 | Heder Olmuş Fareler Orktan kaçsın; benzer ırk/sınıf istisnaları çalışsın. | P5 / kısmen mevcut | `TryMonsterSpecialAction` içinde Ork için handler var; erişilebilir UI eylemi, doğru anda tetiklenme ve hazine bırakma denetlenmeli. Diğer ırklara -1 kaçış koşulu korunmalı. Aynı savaştaki diğer canavarlar yanlış silinmemeli. |
| U-27 | Lanetli Zamazingo hedefini atan seçsin; lanet ile eşya envanterde birleşik görünsün. | P4 + P2 sunum | Seçili uygun eşya → sunucu bağı → bonus 0 ve çıkarma kilidi → birleşik görsel/rozet/detay. Lanet kaldırma, eşya kaybı, ölüm/yağma ve takas/çalma istisnaları birlikte denetlenir. Kartın hedefi rastgele/ilk eşya olarak seçilmez. |
| U-28 | Başlangıç hazırlığının tekrarı. | U-01 | Ayrı iş açılmadı; U-01'in bütün kabul kriterleri geçerli. |

## Takas sözleşmesinin ayrıntıları

### Görünüm ve özel bilgi

- Takası başlatan oyuncu bir muhatap seçer; karşı oyuncuya da aynı oturumun ekranı açılır. Oyunu bozmayacak davet/ret ve meşgul durumu gerekir.
- Solda başlatan, sağda davet edilen; oyuncu adları, kartların hangi bölgeden geldiği ve teslim durumu açıkça görünür. Kullanıcının referansındaki alt iki alan, her tarafın vereceği/alacağı kartları gösterir.
- Her oyuncu kendi elinin tamamını seçebilir; karşı tarafın gizli elinin tamamı sırf ekran açıldı diye ifşa edilmez. Seçip teklife koyduğu gizli kartlar muhataba gösterilir. Açık ekipman/çanta zaten açık bilgidir.
- Seçilebilir kapsam bütün eldeki kartlar ve uygun masa kartlarıdır. Takılı sınıf/ırk kartları dışarıdadır. Hamal, Hile!, güçlendirici, lanetli eşya ve bağlantılı kartların birlikte taşınıp taşınamayacağı kendi kurallarıyla doğrulanır.
- Her teklif revizyonu iki oyuncu tarafından da onaylanmalı. Bir taraf sonradan kart ekleyip/çıkarınca önceki onaylar geçersizleşir. Aynı onay iki kez kart transferi doğurmamalı.

### Kabul ve teslim

- **Anlaşma anı** ve **kart teslim anı** ayrı durumlar olmalı. UI, “anlaşıldı / sen teslim ettin / karşı tarafın turu bekleniyor / teslim edilemedi” ayrımını göstermeli.
- A'nın turunda A↔C anlaşırsa A'nın o turda verilecek kartları teslim edilir; C'nin teslimi kendi turu geldiğinde Kapı eyleminden önce işlenir. Alıcı henüz kartı teslim almadan bonus/kimlik kazanmaz.
- B, C'nin teslim etmesi gereken kartı çalar veya yok eden bir lanet uygularsa o kart A'ya taşınmaz. Teklif/borç kaydı hırsızlığı veya laneti reddetme bahanesi olamaz. Kart başka bir sahibinden zorla çekilip teslim edilmez.
- Kart yok edilmez ama lanetle değiştirilir/pasif hale gelirse “halen legal olarak teslim edilebilir mi?” kontrolü gerekir; her lanet otomatik kart kaybı demek değildir. Kullanıcının riskli takas kuralını koruyacak şekilde kartın güncel durumu esas alınır.
- Borçlu kartın satılması, ikinci takasta kullanılması, ölümde yağmalanması ve bağlantı kopması ayrıca tanımlanıp denenmeli; önceki koda ait soft-lock davranışı bu taleple otomatik uyumlu sayılmayacak.
- Kartın teslim edildiği bölge kimlik/ekipman bonusunu otomatik etkinleştirmemeli. Sınıf/ırk/lanet gibi elde takas edilen kartlar alıcının eline gitmeli; masa eşyasının teslim bölgesi masa kuralları ve el sınırını korumalı.

## Değişiklik alanları ve paket kabul planları

Dosya listeleri öngörülen kapsamdır; uygulama öncesi son kod incelemesiyle daraltılıp somutlaştırılacak. Sahne/prefab yeniden üretimi veya assetlerin toplu değiştirilmesi planlanmıyor.

| Paket | Öngörülen dosya alanı | Asgari doğrulama |
| --- | --- | --- |
| P1 | `CardEnums`, `TurnStateMachine`, `TurnPhaseTransitionTable`, `CharacterActionContext`, `MatchServer`/`.Turn`/`.LocalBots`, istemci sözleşmesi/codec/gateway, `TabletopView`, Türkçe metin; ilgili testler | 3 ve 6 koltuk; herkes hazır olmadan Kapı açılamaz; başka oyuncunun sırası beklenmeden kendi hazırlığı; hazır iptali; bot hazırlığı; ağda aynı evre ve el gizliliği |
| P2 | `EquipmentSlotValidator`, `CharacterEquipmentService`, `MatchServer.Character`, istemci cinsiyet projeksiyonu, `TabletopView`, USS/UXML, katalogdaki gerekirse hedefli başlık verisi; ilgili testler | Tek başlık/katman; kimlik koşulları; lanet sonrası cinsiyet; Hile! hedefleri; illegal ele alma; 720p/900p/1080p ve 3–6 koltuk görüntüsü |
| P3 | Takas sözleşme/durum tipleri, `MatchServer` takas/turn/persistence etkileşimi, kodlayıcı/gateway, `TabletopView` takas modalları, bot takas yanıtı, Türkçe metin; ilgili testler | A/C teklif → revizyon → çift kabul; iki ekranda aynı kartlar; bekleyen C teslimi; B'nin çalması/laneti; Kapı öncesi teslim; takılı kimlik reddi; gizli el sızıntısı olmaması |
| P4 | `MatchServer.Paket3`/`.Combat`/`.Character`, `CurseOriginFilter`, karakter/ek kart servisleri, hedef bilgisi taşıyan komutlar, UI ve görünür bağlantı bilgisi; ilgili testler | Her sınıf/ırk için legal/illegal kullanım; seviye 1; Folyo oyuncu/Kapı ayrımı; lanet atan seçimi; Zamazingo bağlı eşyanın bonus/kilit/ölüm/temizleme akışı |
| P5 | `CombatState`, `MatchServer.Combat`/`.Reactions`/`.Reconnect`, `PostCombatWindowArbiter`, codec, zar/hedef UI, bot savaş akışı; ilgili testler | 1×1, 1×2, 2×1, 2×2 kaçış; Eküri dahil sanal canavar; görünmezlik tüketimi; bireysel kötü sonuç; takip etmez/savaş tercihi; 20 sn sınırı; kopma/yeniden bağlanma |
| P6 | `PrivateDeckPeekService`, `MatchServer` özel kart/istemci projeksiyonu, yeni komut/codec/gateway, Harita ve Su Bulma UI'sı; ilgili testler | Harita 3/2/1/0 kart, gizlilik ve sıra; Su Bulma 2 deste/tam liste/boş deste/iptal; çift tıklama veya eski kart seçimiyle kart çoğalmaması |
| P7 | `MatchServer.LocalBots`/`.Reconnect`, `SeatHandoffController`, Bootstrap/Gateway bot sürüşü, devir UI'sı; ilgili testler | Oy → geçici kontrol → gerçek bot hamlesi → insan dönüşü; bekleyen modal/savaş/ölüm/hazırlık sırasında ilerleme; yerel ve en az host+2 client koşumu |

## İnceleme raporuyla çapraz bağlar

- A-06 bot cinsiyeti, U-12'nin canlı cinsiyet projeksiyonundan farklı bir hata; P2'de beraber izlenebilir.
- A-07 Buçukluk satışı ve A-08 Ork ek seviye, U-13 altında korunuyor.
- A-10 Harita → U-04; A-11 bot devri → U-23.
- A-01/02/03/04/05 ayar bağlantıları, kullanıcının kart listesine karıştırılmadan inceleme raporunda açık tutuluyor; U-22 kapsamında unutulmayacak.
- A-09 dosyadan kayıt/kurtarma eksikliği ve A-13 3872 Ork kötü sonucu ayrıca açık. Kullanıcının listesinde doğrudan yazmıyor diye kapanmış sayılmayacak.

## Son durum ve sonraki adım

P1–P7 kaynak uygulaması tamamlandı. Son otomatik doğrulama 495/495 EditMode ve 33/33 PlayMode; Windows Mono Development build ve protokol 7. Harita/Su Bulma, geçici bot devri/insan dönüşü ve önceki canlı takas regresyonu gerçek host + iki istemciyle doğrulandı. Ayrıntılar [P5–P7 raporunda](p567-integration-2026-12-24.md).

Bu belgedeki “statik bulgu/kısmen mevcut” ifadeleri ilk inceleme anını kaydeder; güncel davranış için paket sonuç raporları esas alınır. Fiziksel fare-klavye ile tam maç, farklı bilgisayarlar/Relay ve bütün kart kombinasyonları için kullanıcı kabulü ayrıca gerekir. İlk incelemedeki A-01–A-05 ayar bağlantıları, A-09 dosyadan kurtarma ve A-13 özel kötü sonuç gibi bu paketlerin dışındaki bulgular kapanmış sayılmadı.
