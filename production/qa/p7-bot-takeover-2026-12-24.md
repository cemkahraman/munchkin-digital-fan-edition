# P7 — Geçici bot devri ve karar ilerlemesi

> Son birleşik doğrulama: **495/495 EditMode, 33/33 PlayMode, Windows build ve gerçek host + iki client kabulü PASS.** Güncel kanıt: [P5–P7 birleşik raporu](p567-integration-2026-12-24.md). Aşağıdaki uygulama anı notlarının doğrulama bekleyen ifadeleri bu sonuçla güncellendi.

P1–P4 kayıt noktasının üzerine uygulandı. Birleşik derleme/test sonuçları ana P5–P7 kabul raporunda tutulacak; bu not tek başına canlı kabul kanıtı değildir.

## Değişiklikler

- Yetkili bot sürücüsü hem kalıcı hem oylamayla devralan geçici botları işler. Ağ gateway'i yalnız hazırlık/takas yerine bütün tur sürücüsünü 650 ms aralıkla çağırır.
- Bot komutları `BeginThinking → CommitBotAction → finally CompleteBotAction` sınırından geçer. İnsan dönüşü düşünmeyi iptal eder; kesinleşmiş tek eylem tamamlandıktan sonra kontrol insana döner.
- Hazırlık, takas teklif/onay, normal tur, savaş müdahalesi, ölüm ganimeti, zorunlu ırk/sınıf, büyük eşya/el yuvası kararları, yardım cevabı, Ork ve açık Hazine kararları desteklenir. P5 kaçış ve P6 Harita kararları aynı sürücüye bağlandı.
- Kopma sırasında kaçış ve müdahale saatleri kalan süreyi korur; dönüşte pencereler baştan başlatılmaz. Harita kararı beklerken müdahale saati devam ettirilmez.
- Kopma, henüz kesinleşmemiş müdahale adaylarını iptal eder; kesinleşip kart kilidine geçmiş sonucu korur. Bu iptal saati uzatmaz ve normal zorunlu seçim duraklamasına uygulanmaz. İki ayrı regresyon vakası bu sınırı doğrular.
- Ana entegrasyon; zorunlu karar sahibini normal aktif oyuncu ve hazırlık bekleyen koltuğa kadar genişletir, açık oylama bilgisini istemciye taşır, oy düğmesinin durumunu ve insan komut yetkisini denetler.

## Eklenen doğrulamalar

`P7TemporaryBotActionTests`: geçici botun gerçek Kapı açma eylemi, insan dönüşünde aynı elin korunması/ikinci bot eyleminin engellenmesi, ölüm ganimetinden yalnız bir seçim, maç öncesi güvenli sürücü çağrısı. Önceden var olan çoğunluk oylaması, zaman aşımı, eşzamanlı kopma ve kesinleşmiş tek eylem sırasında insan dönüşü testleri de birleşik koşuma dahildir.

Fiziksel giriş, farklı bilgisayarlarda ağ ve tam maç görsel kabulü bu notta doğrulanmış sayılmaz.

## Canlı ağ koşum altyapısı

`NetworkSessionProbe.Takeover.cs`, Development build içinde `--mpc-p7-takeover DIR --mpc-role host|client1|client2 --mpc-port PORT` ile açılır. `production/qa/run-p7-takeover.ps1 -RunDirectory ABSOLUTE_EMPTY_DIR` üç gizli player başlatır. Koşum gerçek bağlantıyı keser, gerçek 60 saniyelik bekleme/çoğunluk oylamasını ve botun Kapı açmasını bekler; ardından aynı oturum jetonuyla insanı döndürür. Üç taraf kontrol durumunu, özel kart görünürlüğünü ve dönüşten sonra yeni bot eylemi olmamasını doğrular. Dönen oyuncu başlangıçtaki sahip olunan kart kimliklerinin korunduğunu ayrıca denetler; botun legal kuşanma hareketleri korunabilir. Sonuç dosyaları üretilmeden bu senaryo başarılı sayılmaz.
