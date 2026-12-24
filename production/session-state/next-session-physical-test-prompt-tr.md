Munchkin PC projesine kaldığımız yerden devam edelim. Bu oturumun amacı önce fiziksel oyuncu kabulünü tamamlamak, bulduğumuz hataları düzeltmek, sonra GitHub'a güncel sürümü göndermek ve yayımlanan paketi indirip doğrulamak.

Proje: C:\Users\user\Desktop\Developer\Munchkin PC
Unity: unity-game / 6000.6.11f1
GitHub: https://github.com/cemkahraman/munchkin-digital-fan-edition.git
Son bilinen dal: main. Önce mevcut dalı, remote'u ve çalışma ağacını yeniden kontrol et; yerel değişiklikleri koru.

İlk olarak şu dosyaları oku:
- production/session-state/p1-p7-checkpoint-2026-12-24.md
- production/qa/p567-integration-2026-12-24.md
- production/qa/p234-integration-2026-12-24.md
- production/qa/player-feedback-backlog-2026-12-23.md
- production/qa/physical-acceptance-next-session-tr.md

P1–P7 kaynak uygulaması tamamlandı. Son kayıt 495/495 EditMode, 33/33 PlayMode, Windows Mono Development build ve protokol 7. Gerçek host + iki istemciyle Harita/Su Bulma, geçici bot devri/insan dönüşü ve canlı takas regresyonları geçti. Bunlar programatik UI girdileri ve ekran dışı görüntülerle yapılan otomatik testlerdi. Fiziksel fare-klavye ile tam maç kabulü hâlâ YAPILMADI. Eski tasarım notlarını ve ilk statik bulguları güncel uygulama sonucu sanma; raporları ve gerçek kaynakları esas al.

Bugün benimle fiziksel testi adım adım yürüt:
1. Kullanacağımız build'i ve bütün oyuncularda aynı sürüm/protokol olduğunu doğrula. Oynanabilir dosya unity-game/Builds/NetworkLobby/MunchkinPC.exe; yanındaki bağımlılıklar da gerekli.
2. Fiziksel test planındaki U-01–U-27 kayıtlarını ve sınıf/ırk alt kontrol listesini tek tek ele al. Her sonucu GEÇTİ / KALDI / DENENMEDİ diye kaydet. Benim gerçek tıklamalarım ve gözlemlerim olmadan fiziksel test geçmiş sayılmasın. Gerekli elle yapılacak adımları kısa ve anlaşılır anlat.
3. Başlangıç hazırlığı, ekipman/Hile/cinsiyet, bütün sınıf ve ırk güçleri, hedefli lanetler/Folyo/Zamazingo, karşılıklı takas, yardımcı ve Eküri dahil kaçışlar, Görünmezlik, canavar istisnaları, Harita/Su Bulma, bot devri ve insan dönüşünü kontrol et. 3–6 oyuncu yerleşimini ve 1920×1080/1280×720 okunurluğunu incele; mümkünse ayrı bilgisayarlarda ağ ve en az bir tam maç dene. Kuramadığımız senaryoları açık bırak.
4. Hataları ilgili P1–P7 paketi ve U koduyla kaydet, yeniden üret, düzelt ve değişikliğe uygun regresyonları çalıştır. Yeni kullanıcı gözlemlerimi listeye ekle. Paket dışı eski ayar/kurtarma/özel kötü sonuç bulgularını da görünür tut; kendiliğinden kapanmış sayma.

Kesinleşen kuralları koru: yalnız takasta el+kuşanılmış+çanta ortak seçim havuzu; eldeki bütün türler takas edilebilir, takılı sınıf/ırk edilemez. 5/6 kart sınırı yalnız eldeki kartlara uygulanır. Takas iki taraf onaylar; her oyuncu kendi turunda, Kapı çekmeden önce teslim eder. Arada çalınan/lanetle kaybolan vaat edilmiş kart teslim edilemez; önceki teslim geri alınmaz. Genel müdahale 20 saniye, ayrı kaçış tepkisi 10 saniye. Seviye 1 Hırsız çalamaz; seviye 1 Ork lanet için seviye ödeyemez.

Fiziksel sonuçları birlikte gözden geçirip gerekli düzeltmeleri bitirdikten sonra GitHub aşamasına geçelim. Önce son diff'i, branch/remote'u, test ve build sonucunu kontrol et; uygun commit'i oluştur ve güncel kaynakları normal push ile gönder. Başkalarının değişikliklerini silme, force push yapma. GitHub'daki mevcut dağıtım/release düzenini incele: kaynak push'u tek başına indirilebilir oyunu güncellemiş sayılmaz. Güncel Windows paketini bütün bağımlılıklarıyla o düzene göre hazırla/yayımla. Gerekli sürüm/tag tercihini mevcut düzenden çıkar, belirlenemiyorsa o aşamada sor. Sonra GitHub'dan gerçekten yayımlanan paketi ayrı temiz bir dizine indir; sürüm ve dosya bütünlüğünü karşılaştır, açılışını doğrula ve indirme bağlantısını bana ver. İndirme/açılış yapılmadıysa bunu açıkça belirt.

Şu ana kadar commit, push veya release yayını YAPILMADI. Önce fiziksel kabul ve düzeltmeler; ardından GitHub ve indirilen sürümün doğrulaması. İşe mevcut kayıtları okuyup ilk fiziksel test adımını hazırlayarak başla.
