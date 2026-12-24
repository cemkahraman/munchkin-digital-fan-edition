# Sonraki oturum — fiziksel oyuncu kabulü

Kayıt tarihi: 24 Aralık 2026. Kullanıcı bu testi yarın birlikte yapmayı istedi. **Henüz hiçbir fiziksel kabul maddesi geçti sayılmadı.** U-28, U-01'in tekrarıdır.

Başlangıç tabanı: 495/495 EditMode, 33/33 PlayMode, Windows Mono Development build, protokol 7. [Birleşik rapor](p567-integration-2026-12-24.md). Otomatik girdiler fiziksel kabul yerine yazılmayacak.

## Oturum bilgileri

- Tarih/saat, build sürümü veya hash'i, dal/commit:
- Oyuncular; host/client/bot koltukları; aynı/ayrı bilgisayarlar:
- Çözünürlük, ekran modu, fiziksel giriş aygıtları:
- Kanıt/log dizini:

Her satır için sonuca ek olarak adımlar, beklenen/görülen davranış ve varsa hata/kanıt bağlantısı yaz. Kurulamayan senaryo DENENMEDİ kalır. Uzun senaryolar alt satırlara ayrılabilir.

| Kayıt | Paket | Fiziksel kontrol | Sonuç / kanıt |
| --- | --- | --- | --- |
| U-01 | P1 | Kartlar dağıtılınca herkes karakterini hazırlayabilsin; son hazır onayından önce tur başlamasın; hazırlığını değiştirenin hazır durumu kalksın. | DENENMEDİ |
| U-02 | P2 | Şövalye başlığı tek başına ve uygun başka başlığın üzerinde takılsın; bonus/yuva hesabı doğru olsun. | DENENMEDİ |
| U-03 | P2 | Irk/sınıf/cinsiyet eşya kısıtları kart, hover ve detayda okunabilsin. | DENENMEDİ |
| U-04 | P6 | Harita yalnız sahibine ilk en fazla üç Kapıyı göstersin; seçilen sıra sonraki çekişlere uygulansın; vazgeçme Haritayı iade etmesin. | DENENMEDİ |
| U-05 | P3 | El, kuşanılmış ve çanta teklif edilebilsin; takılı kimlik sınıf/ırkı sunulamasın. | DENENMEDİ |
| U-06 | P5 | Eküri/sanal canavar için ayrı kaçış ve kötü sonuç görülsün. | DENENMEDİ |
| U-07 | P4 | Seviye 1 Hırsız çalamasın; seviye 1 Ork lanet bedeli ödeyemesin; geçersiz denemede kart harcanmasın. | DENENMEDİ |
| U-08 | P5 | Takip etmeme ile isteğe bağlı savaşmadan geçme ayrı çalışsın; Kalamarzilla Elf istisnası, Amazon, Avukatlar, Golem ve Wright Kardeşler denensin. | DENENMEDİ |
| U-09 | P3 | İki tarafın canlı takas penceresi, kart seçimi, onay, ret, teklif revizyonu ve kapatma çalışsın; revizyon eski onayları kaldırsın. | DENENMEDİ |
| U-10 | P3 | A kendi turunda teslim etsin; C kendi turunun başında Kapıdan önce teslim etsin; aradaki hırsızlık/lanet kaybı C teslimini boşa çıkarsın, A teslimi geri alınmasın. | DENENMEDİ |
| U-11 | P4 | Hırsızın yasal küçük eşya hedefleri, çanta/kuşanılmış, lanetli ve Hamal bağlantılı örnekleriyle çalışsın; yasal olmayan hedefler reddedilsin. | DENENMEDİ |
| U-12 | P2 | Cinsiyet her oyuncuda görünsün, cinsiyet lanetinden ve yeniden bağlanmadan sonra doğru kalsın. | DENENMEDİ |
| U-13 | P4 | Aşağıdaki bütün sınıf/ırk alt listesi olumlu/olumsuz örnekleriyle denensin. | DENENMEDİ |
| U-14 | P2 | Çanta/kuşanılmış kart serbestçe ele alınıp geri konamasın; izinli taşıma ve özel istisnalar çalışsın. | DENENMEDİ |
| U-15 | P5 | Görünmezlik başarısız kaçış sonrası kullanılsın, tam bir kart tüketilsin ve yalnız kullanan savaşçıyı korusun. | DENENMEDİ |
| U-16 | P5 | Genel müdahale 20 saniye, kaçış tepkisi 10 saniye görülsün; kopma kalan süreyi korusun. | DENENMEDİ |
| U-17 | P2 | Kendi büyük karakter paneli 3–6 koltukta ve iki çözünürlükte okunur olsun; diğer alanları kapatmasın. | DENENMEDİ |
| U-18 | P4 | Oyuncu kaynaklı hedefli lanette uygun eşya/kimlik kartını atan oyuncu seçsin; iptal/geçersiz hedef tutarlı olsun. | DENENMEDİ |
| U-19 | P6 | Su Bulma Kapı/Hazine sekmeleri ve uzun ıskartaları göstersin; iptal kart harcamasın, seçim doğru kartı verip Değneği tüketsin. | DENENMEDİ |
| U-20 | P4 | Aktif Folyo Şapka oyuncu lanetini engellesin; Kapı laneti ve çantada/pasif/lanetli koruma ayrımı doğru olsun. | DENENMEDİ |
| U-21 | P2 | Hile! hangi uygun eşyaya bağlanacağını seçtirsin; eldeki hedef de çalışsın; iptalde tüketim olmasın. | DENENMEDİ |
| U-22 | Ortak | Kart hover/tıklama, uzun metinler, modallar, kaydırma, takas ve zar göstergeleri gerçek fare/klavyeyle kullanılabilir olsun. | DENENMEDİ |
| U-23 | P7 | Kopma/bekleme/oylama sonrası geçici bot gerçek hamle yapsın; hazırlık, zorunlu karar, savaş ve ölüm akışında kilitlenmesin; insan aynı kartlarla geri dönsün, çift hamle olmasın. | DENENMEDİ |
| U-24 | P3 | Ortak havuz yalnız takasta uygulansın; eldeki sınıf/ırk/lanet de sunulsun; 5/6 sınırı çanta/kuşanılmış kartları saymasın. | DENENMEDİ |
| U-25 | P5 | Yardımcı kendi kaçışını yapsın: iki savaşçı × iki canavar, istisna yoksa dört sonuç; her birinin kendi değiştiricisi/bedeli/kötü sonucu olsun. | DENENMEDİ |
| U-26 | P5 | Ork sahibi veya yardımcı varken Fareler hazinesini bırakarak ayrılsın, seviye vermesin; diğer canavarlar korunabilsin. | DENENMEDİ |
| U-27 | P4 | Zamazingo hedefini atan seçsin; eşya-lanet bağı birlikte görünsün; bonus/çıkarma kilidi ve lanet kaldırma/ölüm/çalma çalışsın. | DENENMEDİ |

## U-13 alt listesi

Her güç için yasal kullanım, yanlış evre/hedef/bedel, kullanım sayısı, kimlik kaybı ve ilgiliyse yardımcı kullanımını kontrol et.

- [ ] Savaşçı: eşitlik ve Berserk kart bedeli/sınırı.
- [ ] Keşiş: undead karşısı güç; açık Hazine diriltme ve ödeme/seçim sırası.
- [ ] Büyücü: cazibe bedeli ve yardımcı kullanımı; kişisel Uçma ödemesi/kaçış etkisi.
- [ ] Hırsız: hırsızlık ve arkadan bıçaklama; seviye 1 kısıtı ve oyuncu/hedef başına kullanım.
- [ ] Cüce: altı el kartı ve büyük eşya sınırı; ırk kaybında zorunlu seçim.
- [ ] Elf: kişisel kaçış bonusu ve yardım ödülü; ilgili kazanma/seviye koşulları.
- [ ] Buçukluk: seçilen eşyanın çift satış değeri ve tur başına sınır; kaçış yeniden atışı.
- [ ] Ork: lanet bedeli, seviye 1 kısıtı, yalnız savaşta fazla güçten ek seviye; Fareler istisnası.
- [ ] Melez / Süper Munchkin: çoklu kimlik, eşya koşulları ve kimlik kaybı seçimleri.

## Oturum ve dağıtım kapanışı

- [ ] En az bir tam fiziksel maç; 3 ve 6 koltuk düzeni; 1920×1080 ve 1280×720 kontrolü. Kurulamayanları ayrıca belirt.
- [ ] Mümkünse ayrı bilgisayarlarda host/client; Relay ancak gerçekten denendiyse kabul edilir.
- [ ] İlk incelemenin paket dışı ayar/kurtarma/özel kötü sonuç bulgularını ayrıca gözden geçir; açık kalanları kaydet.
- [ ] Hataları U/P koduyla listele; düzeltmeler için uygun otomatik ve fiziksel regresyonu tamamla.
- [ ] Sonuçları kullanıcıyla değerlendir; açık kalan kritik sorunlarla tamamlanmış kabulü karıştırma.
- [ ] Testlerden sonra branch/remote/diff kontrolü, commit ve normal GitHub push; mevcut yayın düzenine uygun Windows paketi.
- [ ] Kaynak push'u ile indirilebilir release paketini ayrı doğrula; yayımlanan paketi GitHub'dan temiz ayrı bir dizine indir, bütünlük/sürüm ve açılış kontrolünü yap, gerçek bağlantıyı paylaş.

GitHub hedefi son kontrolde `origin=https://github.com/cemkahraman/munchkin-digital-fan-edition.git`, dal `main`. Dağıtım adımında yeniden doğrulanacak. Kullanıcı bugün yayın istemedi; bu adımlar sonraki fiziksel kabulün ardından yapılacak.
