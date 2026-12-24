# P5–P7 birleşik uygulama ve kabul — 24 Aralık 2026

P1 ve P2–P4 [kontrol noktası](../session-state/p1-p234-checkpoint-2026-12-24.md) korunarak P5, P6 ve P7 uygulandı. Kullanıcının yetkilendirmesiyle üç alt ajan paralel çalıştı; ortak komut, DTO, UI ve ağ bağlantıları ana ajan tarafından birleştirildi. Commit, push veya yayın yapılmadı.

## Son davranış

- **P5 / U-06, U-08, U-15, U-16, U-25, U-26:** sahibi ve yardımcı için gerçek/sanal her canavarda ayrı kaçış; kişisel değiştirici ve kart ödemesi; sıradaki kaçıştan önce kötü sonuç; ölen oyuncunun kalan kaçışlarının durması ve ortak ceset yağması. Görünmezlik başarısız zar sonrası bir kez tüketilir ve yalnız kullananı korur. Genel müdahale 20 saniye, ayrı kaçış tepkisi 10 saniyedir. Takip etmeme ile isteğe bağlı savaşmadan geçme ayrıldı; Ork–Fareler, Kalamarzilla–Elf, Wright Kardeşler ve Avukatlar düzeltildi. Avukatlarda isteğe bağlı yenileme için iki el Hazine kartı oyuncu tarafından seçilir.
- **P6 / U-04, U-19:** Harita elde oynanıp yalnız sahibine sonraki en fazla üç Kapı kartını gösterir; sıra sunucuda doğrulanır. Vazgeçme mevcut sırayı korur, gösterilmiş Haritayı geri vermez. Boş/kısa deste, eski sıra ve yetkisiz seçim test edildi. Su Bulma bütün Kapı/Hazine ıskartalarını geniş, sekmeli ve kaydırılabilir pencerede sunar; iptal kart harcamaz. Harita gerçek kart yüzlerini ve kompakt sıralama düğmelerini gösterir.
- **P7 / U-23 ve ilgili U-22:** açık oylama ve bekleme durumları görünür; kalıcı/geçici botlar aynı gerçek hamle sürücüsünü kullanır. Hazırlık, zorunlu kimlik/ekipman, yardım, ölüm ganimeti, Ork/Keşiş, Harita, kaçış ve takas kararları bağlandı. Bot hamlesi atomik kontrol devri sınırından geçer; insan dönüşünde çift hamle oluşmaz. Yeniden bağlanma kalan süreyi korur, yalnız kesinleşmemiş müdahale adaylarını iptal eder.

Paket ayrıntıları: [P5](p5-combat-escape-2026-12-24.md), [P6](p6-deck-decisions-2026-12-24.md), [P7](p7-bot-takeover-2026-12-24.md).

## Doğrulama

Ham kanıt dizini: `production/qa/evidence/p567-20261224/` (gitignore kapsamındadır).

| Kontrol | Sonuç / kanıt |
| --- | --- |
| Tüm EditMode testleri | **495/495 PASS**, `editmode-06.xml` |
| Son UI kaynaklarıyla PlayMode | **33/33 PASS**, `playmode-03.xml` |
| Windows Mono Development build | **PASS**, `build-02.log` |
| Harita + Su Bulma gerçek host ve iki client | **Üç rol PASS**, `decks-network-02/`, tohum 199 |
| Bot devri gerçek host ve iki client | **Üç rol PASS**, `takeover-network-02/`, tohum 2 |
| Önceki canlı takas regresyonu | **Üç rol PASS**, `../p234-20261224/p567-trade-regression/`, tohum 27 |
| En büyük katalog + takas + son 12 kaçış kayıtlı ağ paketi | **27.814 / 32.768 bayt**, EditMode çıktı kaydı |
| Sahne, gateway prefabı, build sahne listesi | SHA-256 karşılaştırması değişmedi; `protected-before.json` / `protected-after.json` |

Harita ağ kabulü özel önizlemenin rakibe sızmamasını, UI sırasının gerçek sonraki Kapı çekişine uygulanmasını; Değneğin iptal ve Hazine seçimiyle doğru tüketimini denetler. Takas regresyonu iki taraf onayını ve kendi turunda Kapıdan önce gecikmeli teslimi denetler. Bot kabulü gerçek bağlantı kesilmesini, gerçek 60 saniyelik beklemeyi, UI üzerinden çoğunluk oylamasını, botun Kapı açmasını, oturum jetonuyla aynı oyuncunun dönüşünü, kart kimliklerinin korunmasını ve dönüşten sonra ikinci bot hamlesi olmamasını denetler.

İlk koşumlardaki hatalar giderilerek tekrar test edildi: eski süre varsayımları; kopmadan önceki kesinleşmemiş müdahale adayı; Kalamarzilla ölüm metninin ayrıştırılması; zar atılmadan önce kaçış hesabının çağrılması. Geçmeyen ilk koşumlar da ham kanıt dizininde tutuldu.

## Sınırlar ve çalıştırma

Girdiler programatik UI Toolkit olaylarıdır. Görüntüler ekran dışında üretilmiştir; Harita/Su Bulma son görüntüsü 1920×1080'de incelendi. 720p için kompakt düzen kodu vardır; son modalın 720p fiziksel görsel kabulü yapılmadı. Fiziksel fare-klavye ile tam maç, ayrı bilgisayarlar ve Relay test edilmedi. Bütün kart kombinasyonlarının kusursuz olduğu iddia edilmez. İlk genel incelemenin paket dışı ayar/kurtarma/özel kötü sonuç bulguları ayrıca açık kalır.

Yeni ağ protokolü **7**; bütün oyuncular aynı build'i kullanmalı. Son oynanabilir dosya `unity-game/Builds/NetworkLobby/MunchkinPC.exe`; yanındaki Data/Mono/UnityPlayer dosyalarıyla birlikte kullanılmalı. Bu çalışma sürümü otomatik olarak yayınlanmadı.
