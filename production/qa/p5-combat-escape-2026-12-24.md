# P5 - Savas, kacis ve canavar istisnalari

> Son birleşik doğrulama: **495/495 EditMode, 33/33 PlayMode, Windows build ve gerçek host + iki client kabulü PASS.** Güncel kanıt: [P5–P7 birleşik raporu](p567-integration-2026-12-24.md). Aşağıdaki uygulama anı notlarının doğrulama bekleyen ifadeleri bu sonuçla güncellendi.

24 Aralik 2026. Kapsam: U-06, U-08, U-15, U-16, U-25, U-26. P1-P4 kaynaklari korunarak uygulanmistir. Bu rapor kaynak uygulamasini kaydeder; son birlesik kabul sonucu ana P5-P7 raporunda tutulacaktir.

## Uygulanan davranis

- Gercek canavarlar ile Ekuri/Ana Yuregi sanal kopyalari ayri kacis hedefleridir. Savas sahibi ve yardimci, her hedef icin kendi zari ve kendi irk/esya/Ucma Buyusu degistiricisiyle kacar.
- Her zar icin ayri 10 saniyelik tepki penceresi vardir. Genel zafer/mudahale penceresi 20 saniyeye cikarilmistir. Ayri kacis penceresi 10 saniye olarak korunmustur.
- Basarisiz sonucun kotu etkisi sonraki canavarin zarindan once uygulanir. Irk/esya/seviye kaybi sonraki kacisin hesabini etkiler. Zorunlu ekipman secimi kacisi bekletir; secim sonrasi siradaki zar acilir.
- Olen savascinin kalan kacislari durur; diger savasci kacmaya devam eder. Olumler biriktirilip iki savascinin sonuclari tamamlaninca tek ceset yagmasi oturumuna verilir.
- Gorunmezlik Iksiri sadece o anda kacan oyuncunun basarisiz zarindan sonra kullanilabilir. Tam bir kopya is kartaya gider. Kullanan oyuncuyu kalan canavarlardan kacirir; diger savasciyi kendiliginden kacirmaz. Tutkal, engellenemez kart haric otomatik kacisa mudahale edebilir.
- Hileli Zar/Bucukluk yeniden atisi ve Buyucu Ucma odemesi dogru kacan oyuncuya aittir; yardimci kendi kartini harcar. Diger savasci kendi Hileli Zarini bu zara uygulayamaz.
- Seviye nedeniyle takip etmeme, savasi otomatik kazanmak anlamina gelmez; savas karari korunur, kacista takip kurali uygulanir.
- Kalamarzilla seviye 4 ve alti Elf olmayan oyuncuya odulsuz savasmadan gecme secenegi verir. Elf dusuk seviyede de takip edilir.
- Heder Olmus Fareler savastaki bir Ork nedeniyle otomatik ayrilir ve hazinesini birakir; seviye vermez. Sanal kopyalar da ayrilir. Ork olmayan oyuncunun kacis cezasi katalogdaki -1 degeridir; ikinci kez dusulmez.
- Hortlak Kardesler: seviye 3 uzerinde basarili kacis 2 seviye kaybettirir; yakalanma seviye 1 sonucunu uygular.
- Amazon, Avukatlar, Kafasi Guzel Golem, Kacik Sincap ve Kesisin Vampir Ozentisini uzaklastirmasi mevcut ozel karar yolunda korunmustur. Bu kararlar normal takip etmeme kuraliyla karistirilmaz.
- Avukatlar: Hirsiz odulsuz savasmadan gecebilir; istege bagli yenilemede oyuncunun sectigi iki farkli el Hazine karti is kartaya gider, iki Hazine gelir. Rastgele ilk iki el kartini atma ve bedelsiz iki Hazine alma kaldirilmistir. Eksik/yanlis hedefler kart harcamadan reddedilir.
- Bot kacisi basarisizken kendi Gorunmezlik kartini kullanabilir. Normal sure/katilimci tepkileri kacisi ilerletir; bot tepki suresini atlayamaz.

## Ag ve bilgi

CombatState.EscapeRollSucceeded, otomatik kacis/takip etmeme ve kacilamaz canavar kurallari dahil sunucunun gercek sonucunu tasir; UI yalniz ham zar toplamina bakmaz. Ters ham sonuc iceren iki ag roundtrip testi eklendi.

CombatState o andaki kacan oyuncuyu, canavar kaynagini/adini, sira/toplam sayisini ve son 12 tamamlanmis zar sonucunu tasir. Sunucu tum oturum sonuclarini saklar; ag projeksiyonu paket boyutunu sinirlamak icin son 12 kaydi gonderir. Kopyanin kaynak karti gercek canavardan farklidir; kotu sonuc orijinal canavar tanimini kullanir. Yeniden baglanma ayni oyuncu/zari/sonuclari korur. Protokol degisikligi ana birlesik uygulamadadir.

## Dosyalar

- Application/Match/MatchServer.Escape.cs: kacis sirasi, kisiye ozel degistirici, sirali kotu sonuc/olum, Ork-Fareler, bot iksiri.
- Application/Match/MatchServer.Combat.cs: sanal canavar sablonu, kacis eylemleri, kimlikli hedefler, ozel canavar kararlari.
- Foundation/Contracts/CombatState.cs: acik kacis DTO ve sonuclar.
- Infrastructure/Networking/MatchWireCodec.Combat.cs: kacis durumu kodlama/dogrulama.
- Foundation/Cards/PostCombatWindowArbiter.cs: genel 20 saniye varsayilani (P7 duraklatma duzeltmesiyle birlikte).
- Tests/EditMode/Match/P5EscapeSessionTests.cs: 15 yeni kabul vakasi; mevcut sure ve coklu kacis testleri davranisa gore guncellendi.
- Sunum ve ana protokol/komut entegrasyonu ana ajan tarafindan tamamlanir.

## Dogrulama durumu

Ilk 8 yeni P5 vakasi editmode-03 kosumunda gecti. Sonradan eklenen 7 canavar/Avukatlar vakasi ve son kaynaklarin birlesik EditMode/PlayMode/build/ag kabul sonucu henuz bu rapora islenmedi. Ana ajan sonuclari tamamlayacak. Fiziksel fare-klavye veya farkli bilgisayar testi yapildigi iddia edilmez.
