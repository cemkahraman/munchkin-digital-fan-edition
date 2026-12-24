# P6 — Harita ve Su Bulma Değneği

> Son birleşik doğrulama: **495/495 EditMode, 33/33 PlayMode, Windows build ve gerçek host + iki client kabulü PASS.** Güncel kanıt: [P5–P7 birleşik raporu](p567-integration-2026-12-24.md). Aşağıdaki uygulama anı notlarının doğrulama bekleyen ifadeleri bu sonuçla güncellendi.

U-04 ve U-19 için kaynak uygulaması eklendi. Bu rapor yazıldığında yeni Unity testleri henüz çalıştırılmadı; başarılı kabul sonucu olarak okunmamalı. Birleşik P5–P7 doğrulaması ayrıca kaydedilecek.

## Davranış

- Harita eldeki normal kart eyleminden kendi turunun hazırlık/serbest eylem evrelerinde açılır. Kart önce `Resolving` bölgesine alınır, sonra yalnız sahibine ilk en fazla üç Kapı kartı gösterilir. Tam sıra sunucuda doğrulanır; tekrarlı/eksik/yabancı kart ve başka oyuncunun onayı reddedilir.
- Onay, ilk çekilecek kartı başa koyar ve Harita'yı ıskartaya gönderir. Vazgeçme mevcut sıra korunarak Harita'yı harcar. Gösterilen gizli bilgiyi geri almış gibi kartı ele döndürmez; tekrar ücretsiz bakış yoktur.
- Sıfır, bir ve iki kartlık Kapı destesi desteklenir. Boş önizleme de açık bir karar olarak tamamlanabilir. Deste sürümü değişirse eski sıra onaylanmaz; vazgeçerek karar kapatılabilir.
- Bekleyen Harita seçimi diğer oyun komutlarını durdurur, zorunlu karar sahibi ve bot devri akışına katılır; kararsız anlık görüntü kaydedilmez. Bot geçerli mevcut sırayı onaylar, eskimiş önizlemede vazgeçer.
- Su Bulma Değneği geniş ayrı pencerede Kapı/Hazine sekmelerini ve kaydırılabilir bütün ıskarta listesini gösterir. Kart adı ve açıklaması okunur; 19 kart sınırı yoktur. İptal hiçbir komut göndermez ve Değneği harcamaz. Seçim mevcut sunucu handler'ında tekrar doğrulanır, Değnek bir kez harcanır ve seçilen kart ele alınır.

## Dosyalar

- `MatchServer.Decks.cs`: Harita karar yaşam döngüsü ve bot adımı.
- `PrivateDeckPeekService.cs`: açık karar belirteci, boş deste için tek kullanım, tüketimli vazgeçme.
- `TabletopView.Decks.cs`: gizli sıralama ve iki tam ıskarta tarayıcısı.
- Ana sunucu, komut sözleşmesi, ana UI, zorunlu karar ve kayıt kapıları: birleşik çalışmada kök ajan tarafından bağlandı.

## Yeni doğrulama kapsamı

`P6DeckDecisionTests`: normal komut yolu, sahip dışı gizlilik, Kapı çekme kapısı, tam ters sıra, tekrarlı/yabancı onay, 0/1/2 kart, vazgeçme sonrası harcanma, eski sürüm reddi ve iki destede de 19'dan eski karta Su Bulma erişimi.

`P6DeckViewTests`: UI Toolkit olaylarıyla özel sıra değişikliği, diğer oyuncuda düğme yokluğu, her destede 25 kartın tamamı, iptal komutsuzluğu ve ikinci sekmeden kart seçimi. Bu programatik test fiziksel fare/klavye veya görünür masaüstü kabulü yerine geçmez.

`git diff --check` kaynak düzenlemesi sonunda geçti; yalnız Git LF/CRLF uyarısı görüldü. Unity çalıştırma ve canlı ağ sonucu henüz yok.

## Canlı ağ kabul aracı

`NetworkSessionProbe.Package567.cs`, geliştirme build'inde açıkça `--mpc-p567-network <dizin>` ile çalıştırılmak üzere eklendi. Host ve iki ayrı client gerçek eşit tohumlu destede normal oyun komutlarını kullanır; kart enjekte etmez. İlk aktif elde Harita ve normal seviye kartı, herhangi bir elde Değnek bulunan deterministik tohumu önbellekli katalogla bulur. Bilinen tohum sonraki koşumlarda `--mpc-seed` ile verilebilir.

Üç rol Harita önizlemesini, sahip dışı boş özel görünümü, normal UI ile sıralamayı, Değnekte iptal ve Hazine sekmesinden gerçek kart aktarımını gözler. Sonraki gerçek Kapı çekişinin onaylanan ilk kart olması da doğrulanır. Rol sonuçları ve isteğe bağlı ekran çizimleri kanıt dizinine yazılır. Araç bu aşamada yalnız eklendi; çalıştırılmadan PASS sayılmaz. Bot devri ayrı P7 aracında tutulur.
