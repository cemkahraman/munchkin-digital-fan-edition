# Munchkin PC — Sonraki oturumun yapılacakları

## Güncel durum — 2026-12-20

Kullanıcı savaşlı tur ve masa uygulama paketini onayladı. Topal Goblin ve Salya Sümük için ilk savaşlı tur, yerel bot komutları, Direct IP sonuç yayını, savaş sırasında reconnect ve 3–6 koltuklu han masası uygulandı. Güncel taban 284/284 EditMode, 13/13 PlayMode ve kayıtlı sahneden NetworkLobbyBuilder.Build ile başarılı Windows x64 Mono Development buildi.

Son buildde bir Host ve iki bağımsız Client ile üç savaş senaryosu tamamlandı. Tohum 32 zafer ve başarılı kaçışı, 4478 Salya Sümük kötü sonucunu doğruladı. Bağış ve sonraki koltuğa devir tamamlandı. Yetkisiz karar, görünür Türkçe ret, tekrar karar, tek ödül, özel el gizliliği ve mevcut savaşa yeniden bağlanma denetlendi. Yerel botta tohum 12 zaferi ve 455 kaçışı doğruladı.

Gerçek Windows buildinde 1920×1080 FullScreenWindow kenarlıksız tam ekran ölçüldü. 3/4/5/6 koltuk, iki izleyici, 1/8/20 kartlı el ve ekran içi eylem kontrolü kaydedildi. Dolu envanter karşılaştırmaları herkese açık katalogdan kurulan görsel test durumlarını kullanıyor. Son altı koşumun 12 süreci çıkış 0 verdi ve 45 oyun karesi kaydedildi. Kart çizimlerinin 249/249 özgün bayt eşleşmesi korunuyor.

[Güncel QA raporu](../qa/combat-tabletop-2026-12-20.md) · [Kabul özeti](../qa/evidence/combat-tabletop-20261220-171357/acceptance-summary.json) · [Doğrulama](../qa/evidence/combat-tabletop-20261220-171357/verification.json)

Sprint 4 açık, resmî QA NOT ASSESSED. Foundation/Core 21/26 Complete, 4-4 Complete, 2-6 ve 2-7 In Progress, 1-8/3-6/4-5 Ready. Fiziksel kullanıcı girişi ve canlı deste yenileme animasyonu kabulü açık. Yardım/pazarlık, çoklu canavar, genel tepki kartları, ölüm/yağma, Relay, dış ağ, altı oyunculu trafik, tam maç, dosyadan canlı kurtarma, IL2CPP ve performans sonraki kapsamda. Desteklenmeyen otomatik etkiler görünür gerekçeyle sonucu durduruyor.

Proje kökü ve unity-game Git deposu olarak algılanmadı. Kayıtlı NetworkLobby sahnesi, MatchGateway prefabı ve EditorBuildSettings bayt özetleri önceki kanıtla eşleşiyor. Build ve bağımlılıkları unity-game/Builds/NetworkLobby altında.

## Önceki planlama kaydı

Aşağıdaki §1–§10 onay öncesi araştırmayı ve tasarım kararlarını saklar. Planlamadaki bekleyen durumlar için yukarıdaki güncel doğrulama esas alınır.

## 1. Oyuncu sayısına göre eşit masa düzeni

- 3, 4, 5 ve 6 oyuncunun her birini destekle. Sabit dört koltuk şablonundaki bazı yerleri boş bırakmak yerine, seçilen oyuncu sayısının bütün koltuklarını masa çevresine eşit aralıklarla dağıt.
- Her izleyicinin kendi koltuğu ekranın altında olsun. Diğer koltukları gerçek tur sırasını koruyarak aynı açı aralıklarıyla yerleştir. Yerleşim başlangıcı masanın dünya görünümünde koltuk başına eşit açıdır. Ekran oranı, masa perspektifi ve güvenli kenar boşlukları nedeniyle koordinatlar uyarlanırken komşu koltuklar arasındaki görsel mesafeyi dengeli tut.
- Masanın çevresini alttaki yerel koltuktan başlayarak saat yönünde dolaş. Üç oyuncuda 120° aralıkla altta, sol üstte ve sağ üstte birer koltuk oluşur. Dört oyuncuda 90° aralıkla dört ana yön kullanılır. Beş oyuncuda 72° aralıkla alt koltuğu iki simetrik koltuk çifti çevreler. Altı oyuncuda 60° aralıkla alt ve karşı koltuk ile iki yanda ikişer koltuk oluşur. Önceki sabit üst sıra çizimi yerine bu dağılımı kullan.
- Aynı masadaki bütün koltuklara eşdeğer portre, seviye, kuşanılmış kartlar, açık kimlikler ve pasif çanta alanı ver. Kart kapasitesi, taşma davranışı ve ayrıntı açma yöntemi tüm koltuklarda aynı olsun. Yerel oyuncunun özel yelpaze eli, ortak masa alanından ayrı bir ekran bölgesidir.
- Açık kartlar sahibi hangi koltukta olursa olsun izleyiciye dönük ve düz okunur. Kalabalık kart alanı kendi içinde kaydırılabilir veya açılabilir. Hiçbir koltuk diğer koltuğun alanına ya da ortak karşılaşma bölgesine taşmasın.
- Merkezde karşılaşmaya, yeni açılan Kapı kartına ve savaş sonucuna yer ayır. Dört yığın bütün oyuncu sayılarında aynı ortak alan içinde erişilebilir kalsın.
- Kabulde 3, 4, 5 ve 6 oyuncuyu ayrı çalıştır. 1920×1080 (1080p) tam ekranda koltuk aralıklarını, ayrılan alan ve kart kapasitesinin eşitliğini, dolu envanterleri ve merkezin okunabilirliğini kontrol et. Farklı izleyici koltuklarından aynı açık kartı ve sıra işaretini karşılaştır.

## 2. Kart eli, envanter ve ortak yığınlar

- Yerel oyuncunun elindeki kartları hafif açılı, bir kısmı görünen yelpaze düzeninde göster. Her kartın fareyle hedeflenebilir bir bölümü açık olsun. Üzerine gelince veya klavyeyle odaklanınca kart öne ve yukarı çıksın, etrafında yumuşak bir ışık belirsin.
- Elde ve oyuncunun önündeki açık kartlarda resim, Türkçe ad ve açıklama birlikte bulunsun. Yelpaze örtüşmesinde veya dar alanda, kart öne çıktığında açıklamanın tamamı rahatça okunsun. Mevcut büyük kart inceleme işlevi tıklamayla erişilebilir kalsın.
- Kuşanılmış kartların, açık kimliklerin ve pasif çantadaki kartların yerleri anlaşılır olsun. Rakiplerin ellerinde yalnız kart adedi ve görünür kart arkaları olsun. Rakip eldeki kart kimlikleri ve kapalı deste sırası istemciye iletilmesin.
- Masanın ortasında kapalı Kapı destesi ile yanındaki Kapı ıskartası, kapalı Hazine destesi ile yanındaki Hazine ıskartası yer alsın. Her çift kart arkası, simge ve yazıyla ayırt edilsin. Boş ıskarta yuvası görünsün. Sunucunun ıskartaya taşıdığı kart türüne ait yığına gitsin. Iskartanın görünen yüzü mevcut oyun kurallarına ve görünürlük iznine uysun.
- Sıra taşı aktif oyuncuya geçsin. Portrede simge ve “Sıra onda”, aktif oyuncunun kendi ekranında “Sıra sende” metni gösterilsin. Bütün istemciler aynı aktif oyuncuyu kendi masa yerleşimine göre işaretlesin.

## 3. Görsel yön ve verilen asetlerin kullanımı

- Kullanıcı önceki tek renk, düz görünümü cansız buldu. Önerilen görsel yön, sıcak ışıklı bir zindan hanındaki ganimet masası. Eskimiş koyu ahşap kenar, daha açık oyun yüzeyi, amber ışık, serin gölgeler ve kenarlarda az sayıda sahne ayrıntısı. Masa ve kartlar renk, doku, ışık ve hamleye bağlı hareketle karakter kazansın.
- Kapı için koyu kırmızı ve demir, Hazine için altın ve mor, açık ekipman için sıcak parşömen önerildi. Canavar, lanet ve ekipman çerçevesi ile simgeleriyle ayırt edilebilir. Bazı renkler görsel denemede değişebilir. Türkçe açıklamaların kontrastı korunmalı.
- Kapı açılışı dikkati merkeze çeksin. Hazine desteden ele, ıskarta doğru yığına hareket etsin. Sıra taşı koltuk değiştirirken bunu görünür kılsın. Animasyon kısa, yumuşak ve oyun durumuna bağlı olsun.
- Fairtravel Battle CCG’deki kısmen örtüşen alt el ve düz saha kartları el ve açık masa için referans. Munchkin Digital’daki portrelerin, alt elin, merkezdeki karşılaşma ve zarın görsel ağırlığı ikinci referans. Bu inceleme Steam galeri kareleriyle yapıldı. Fare davranışı canlı oyunda gözlemlenmedi. Munchkin PC kendi masa yerleşimini ve görsel bileşimini kullanacak.
- Kaynaklar: [Fairtravel Battle CCG](https://store.steampowered.com/app/917820/Fairtravel_Battle_CCG/) · [Munchkin Digital](https://store.steampowered.com/app/1722860/Munchkin_Digital/).
- Kullanıcının verdiği kart resimlerini yeniden çizmeden ve değiştirmeden kullan. Kart kimliğini katalogdaki mevcut çizim anahtarı, Türkçe başlık ve açıklamayla eşleştir. Görsel incelemede Topal Goblin ile Tabana Kuvvet Veren Ayakkabı kontrol edildi. Önceki doğrulama 249/249 birincil çizim eşleşmesi gösteriyor. Unity’ye alınmış PNG’ler esas alınacak. Ham asetler, kart fotoğrafları ve CSV’ler eşleştirmeyi doğrulamak için kullanılabilir. Kapı ve Hazine ıskarta simgesi adayları bulundu. Kapalı deste arka yüzü eşleşmesi uygulamadan önce doğrulanacak.
- Unity önerisi 2.5D. Kart yüzleri ve metin Unity UI Toolkit ile okunabilir kalabilir. Yelpaze, gölge, yükselme ve deste kalınlığı için özel kart modeli gerekmez. Işık ve fiziksel derinlik istenirse basit masa yüzeyi, deste gövdesi ve sıra taşı için Unity geometrisi denenebilir. Ayrı canavar veya eşya modelleri ilk geçişe dahil değildir.

## 4. İlk savaşlı tur

- Mevcut kanıtları ve kaynakları esas al. Kapıdan canavar çıkınca kart zaten InCombat bölgesine, tur CombatSubflow fazına geçiyor. Eksik halka masadan yasal karar verilmesi, MatchServer’ın sonucu uygulaması ve istemci görünümüne yansıması.
- İlk öneri Relay’den önce 3 koltuklu tek canavar savaşını bağlamak. Yerel oyun ve Direct IP aynı yetkili komut ve sonuç yolunu kullansın. Oyuncu ve canavar gücünü, Savaşçı eşitlik kuralını, zar ve kaçış eşiğini, seviyeyi, hazineyi ve kötü sonucu sunucu hesaplasın. Mevcut bonus, kart bölgeleri, seviye, tepki süresi, tur geçişi ve bağış kuralları tekrar kullanılmalı.
- İlk kapsam önerisi Topal Goblin ve Salya Sümük. Topal Goblin’in +1 kaçışı ve Salya Sümük’ün Elf’e karşı +4 gücü veriden okunur. Goblin’in yakalayınca bir seviye düşürmesi ve Salya Sümük’ün ayak ekipmanını, yoksa bir seviyeyi alması açık kurallara bağlanmalı. Yapılandırılmış Tabana Kuvvet Veren Ayakkabı +2 kaçış etkisi de önerilen kapsamda. Uygulanmamış kart etkileri masada açıkça belirtilmeli. Bunları atlayarak savaşa tamamlandı sonucu verilmemeli.
- Savaş sahibi mevcut durumda yasal zafer veya kaçış eylemini görsün. Üç koltuk aynı açık canavarı, gücü, saatleri, zarı ve sonucu görsün. Özel el ve ödül kimliği yalnız sahibi tarafından görülsün. Kopup dönen oyuncu aynı koltukta güncel karşılaşmayı ve kendi elini edinmeli. Mevcut zamanlayıcı yeniden bağlanma ve zorunlu seçim kurallarını korusun.
- Yerel bot kazanıyorsa zafer yolunu, yeniliyorsa kaçış yolunu aynı sunucu komutlarıyla çalıştırsın. Zafer, başarılı kaçış veya ölümcül olmayan kötü sonuçtan sonra PostActionAndTradeGate, gerekiyorsa Charity ve sonraki koltuk çalışsın. Bir savaş sonucu iki kez uygulanmasın.
- Lanetli Büyük eşya bonusu sıfır olsa da Büyük eşya sınırını doldurur. Cüce kaybında lanetli Büyük eşyalar takılı kalır, diğer limit kapsamındaki aktif Büyük eşyalar InBackpack olur. Yeni Büyük eşya reddedilir, boş normal yuvalar kullanılabilir. Cüce kaybı laneti temizlemez ve zorunlu seçimi veya savaş saatini kilitlemez. Lanet kaldırma büyüsü, ölüm, hırsızlık ve hedefli zorunlu kayıp yolları korunur.
- Yardım ve pazarlık, çoklu canavar, genel pas mutabakatı, genel tepki kartları, savaş kaynaklı ölüm/yağma ve 3B zar bu dar savaş paketi önerisinde açık. Relay, altı oyuncu ağ trafiği, tam maç, canlı kayıt/kurtarma, fiziksel giriş, IL2CPP Release, Project Auditor ve hedef donanım ölçümleri ayrı kabul işleri.

## 5. Uygulama ve QA koşulları

- Proje kökü Munchkin PC, Unity projesi unity-game. Unity 6000.6.11f1, URP, C# ve .NET Standard 2.1. Başlangıçta güncel dosyalar, gerçek koşum kayıtları ve Git durumu kontrol edilecek. Proje kökü ve unity-game son kontrolde Git deposu değildi.
- Okuma sırası: project.yaml, Sprint 4 planı, sprint-status.yaml ve epic dizini, visual-table-2026-12-19, tabletop-turn-2026-12-18, bootstrap-direct-ip-2026-12-18, Sprint 4 QA planı/signoff/smoke, control-manifest ve ilgili GDD/ADR/story dosyaları. Eski active.md güncel kaynakların önüne geçmez.
- Savaş paketi için dosya kapsamı ve kabul planı topluca onaylanacak. Onaydan sonra aynı paket için yeniden izin istemeden uygulama, doğrulama ve QA kaydı tamamlanacak. Mevcut sahne ve prefab düzenlemeleri korunacak. Commit, push veya dışarıya mesaj gönderilmeyecek. Açık Unity ve oyun süreçlerine dokunulmayacak. Yalnız başlatılan ve kimliği doğrulanan test süreçleri yönetilecek.
- Gerçek oyun girişinde deterministik zafer ve kaçış/kötü sonuç çalıştır. Önerilen tohum adayları Direct IP zafer için 32, Salya Sümük ve Muskalı Takunya kaybı için 455, yerel bot için 12. Bunlar kaynak üzerinden seçilmiş adaylar. Buildde doğrulanmaları gerekiyor.
- Kazanma, kaçış başarısı ve kötü sonuçta seviye, ödül, kart bölgeleri, sonraki faz, aktif koltuk ve bağışı önceden tanımlayıp ölç. Yetkisiz karar, farklı koltuğa özel el sızıntısı, savaş ortası reconnect ve tekrarlanan sonuç regresyonlarını kontrol et.
- EditMode ve PlayMode XML’lerini 266/11 tabanıyla karşılaştır. Windows x64 Mono Development build için kayıtlı sahneden NetworkLobbyBuilder.Build girişini kullan. Sahne üretimi yapan GenerateAndBuild kullanılmasın. Bir Host ve iki bağımsız Client sürecinde savaş sonucu ve tur devri, yerelde botlu savaşlı tur doğrulansın. Probe argümanları güncel koddan kontrol edilsin.
- Yeni QA dizinine XML, build logu, gerçek masa render’ı ve süreç başına sonuç yaz. Eski kanıtların üzerine yazma. Otomatik test, programatik UI olayı, oyun içi render, ayrı loopback ağ süreçleri ve fiziksel kullanıcı girişini ayrı raporla. Yalnız çalıştırılan kontrol PASS olsun.
- Son doğrulanmış durum: Sprint 4 açık ve resmî QA NOT ASSESSED. Foundation/Core 21/26 Complete. 4-4 Complete, 2-6 ve 2-7 In Progress, 1-8, 3-6 ve 4-5 Ready. 3-5 Sprint 3 kapsamında tamamlandı. Güncel kaynak değişmişse dosyalar esas alınacak.

## 6. Önceki iki tasarım açıklamasından uygulanacak işler

### Görsel yön — Zindan hanında ganimet masası

- [ ] Önce masanın açık oyun yüzeyi, eskimiş ahşap kenarı, amber ışığı ve serin gölgeleriyle bir 2.5D masa görünümü kur. Kartların ve koltukların etrafında sakin, okunabilir bir zemin bırak. Küçük ortam ayrıntılarını kenarlarda tut.
- [ ] Mevcut çizimleri değiştirmeden kart türlerinin görsel dilini kur. Kapı kartlarında koyu kırmızı ve demir, Hazine kartlarında altın ve mor, açık ekipmanda sıcak parşömen tonlarını dene. Çerçeve ve simge, kart türünü renk dışında da belli etsin. Katalogdaki resim, Türkçe ad ve açıklama aynı kart yüzünde birlikte görülsün.
- [ ] Masayı hamlelere tepki verir hâle getir. Kapı açılınca merkezde odak oluşsun, karşılaşma kartı öne çıksın, hazine desteden ele ve ıskarta kendi yığınına gitsin. Sıra taşı koltuklar arasında hareket etsin. Yelpazedeki kart fareyle yükselsin ve kenarı hafif parlasın.
- [ ] Derinlik için ihtiyaç duyulan basit masa yüzeyi veya sıra taşı Unity geometrisiyle kurulabilir. Kart yüzleri ve metin UI Toolkit’te okunabilir kalsın. Fairtravel Battle CCG’nin fiziksel el hissini ve Munchkin Digital’ın canlı karşılaşma sunumunu referans al.

### Oyuncu sayısına göre yerleşim — Aynı sahne, dört düzen

- [ ] Tek masa sahnesinde 3, 4, 5 ve 6 oyuncu için uygun düzeni seç. Yerel izleyiciyi altta tut ve saat yönündeki gerçek tur sırasını koru. Aralıklar oyuncu sayısına göre sırasıyla 120°, 90°, 72° ve 60° olsun. Beş ve altı oyuncuda önceki sabit sıra örnekleri yerine son eşit dağılım kararı uygulanacak.
- [ ] Her oyuncunun portre, açık kimlik, kuşanılmış ekipman ve pasif çanta alanına eşit kapasite ve aynı taşma davranışını ver. Yoğun envanter kendi alanında kaydırılsın veya genişletilsin. Her masada yerel yelpaze eli ve merkezdeki karşılaşma alanı için yer ayır.
- [ ] Bütün açık kartları izleyiciye düz göster. Fare odağında kartın tam Türkçe açıklamasına erişilebilsin. Aynı aktif koltuğu her ekranda o ekranın yerleşimine göre sıra taşıyla işaretle.
- [ ] Dört oyuncu sayısını da 1920×1080 tam ekranda, dolu envanterlerle görsel olarak kontrol et. Eşit dağılım, komşu koltukların çakışmaması, dört yığının erişilebilirliği ve karşılaşmanın okunabilirliği tamamlanma koşullarıdır.

## 7. Dijital kart oyunları — araştırma ve uygulanacak işler

Araştırma kamuya açık oynanış kareleri ve kural sayfaları üzerinden yapıldı. Canlı bir maç başlatılmadı. Karelerde görülen yerleşim ile kural kaynaklarından doğrulanan kart hareketleri aşağıda belirtilmiştir.

| Referans | Gözlem ve Munchkin PC için karşılığı |
| --- | --- |
| [Fairtravel Battle CCG Steam galerisi](https://store.steampowered.com/app/917820/Fairtravel_Battle_CCG/) | Oyuncunun eli alt kenarda kavisli ve kısmen örtüşüyor. Oynanmış kartlar sahada düz duran ayrı bölgelerde. Masanın yanında kart yığınları var. Munchkin PC'de özel yelpaze eli ile koltuk önündeki okunabilir açık kart alanını görsel olarak ayır. |
| [Munchkin Digital Steam galerisi](https://store.steampowered.com/app/1722860/Munchkin_Digital/) | Alt kenarda görünen kart eli, portrelerde oyuncu bilgileri, merkezde zindan karşılaşması ve zar. Munchkin PC'de merkezdeki karşılaşma okunabilir kalırken sıra, ekipman ve çanta koltuklara bağlansın. Açılan Kapı kartı el bölgesinin üstünü örtmesin. |
| [Magic: The Gathering Arena Steam galerisi](https://store.steampowered.com/app/2141910/Magic_The_Gathering_Arena/) ve [Magic temel kuralları](https://magic.wizards.com/en/how-to-play) | Tanıtım karesinde açık masa kartları oyuncuların kendi sıralarında, kart kümeleri kenarlarda ve büyük kart görünümü sağda. Temel kurallarda deste karıştırılıp kapalı yerleşiyor ve başlangıç eli oradan çekiliyor. Kalıcı kartlar savaş alanında kalıyor, anlık büyüler çözülünce mezarlığa gidiyor. Munchkin PC'de bir kartın durduğu alan, elde, kuşanılmış, çantada veya ıskartada olduğunu ilk bakışta göstermeli. |
| [Dominion Steam galerisi](https://store.steampowered.com/app/1131620/Dominion/) ve [Dominion kural özeti](https://www.ultraboardgames.com/dominion/game-rules.php) | Çevrim içi 1–6 oyuncu destekleniyor. Görselde üstte ortak kaynak sıraları, aşağıda oynanan kartlar ve el, yığınlarda da sayımlar görülüyor. Kurala göre satın alınan kart kişisel ıskartaya gidiyor, turun temizliğinde oynanmış ve elde kalmış kartlar oraya ekleniyor. Çekerken deste yetmezse önce kalan kartlar çekiliyor, sonra ıskarta karıştırılarak kapalı deste yenileniyor. Munchkin PC için alınacak fikir, farklı yığınların yeri ve yenilenme hareketinin açık olması. Munchkin'in kendi kuralları ve ortak iki deste yapısı esas alınacak. |

### Sonraki uygulama için kontrol listesi

- [ ] **Dağıtım ve kapalı yığınlar.** MatchServer başlangıç ellerini mevcut Kapı ve Hazine destelerinden verdiğinde kartların kaynağını kısa ve okunur bir hareketle göster. Yerel oyuncuya gelen kart yüzü kendi elinde açılır. Diğer koltuklara verilen kartın yalnız arkası görünür. Kapalı yığınlar birbirinden ayırt edilebilir ve fiziksel kalınlık hissi verir. Kalan adet yalnız kuralların ve ağ görünümünün paylaşmasına izin verdiği durumda gösterilir.
- [ ] **El ve okunabilir ayrıntı.** Eldeki kartlar arttıkça yelpaze örtüşmesini ayarla, her kartın seçilebilir bir bölümü kalsın. Fare veya odak bir kartı öne çıkarınca çizim, ad ve tam açıklama okunabilsin. Büyütülen kart komşu koltuğun eylem alanını, hedefi veya sıra göstergesini kapatmasın.
- [ ] **Önündeki kartlar ve envanter.** Elde, kuşanılmış, çantada ve karşılaşmada bulunan aynı kart örneğinin konumları görsel olarak ayrışsın. Çanta ayrı bir açık oyuncu bölgesi olsun. Sıkıştığında genişletilebilsin ve kartın açıklaması görülebilsin. Masadan kaybolmuş, kopyalanmış veya yanlış sahibin alanında kalmış kart görünmesin.
- [ ] **Iskarta.** Sunucu bir kartı ıskartaya taşıdığında kart kaynağından, türüyle eşleşen Kapı veya Hazine ıskartasına hareket etsin. Oyunun izin verdiği üst kart ve adet birlikte güncellensin. Görünürlük kapsamı tanımlanmadan tam ıskarta geçmişi veya gizli kimlikler istemciye açılmasın. Deste boşalır ve oyun motoru uygun ıskartayı yeniden karıştırırsa yalnız ilgili çiftin hareketini göster.
- [ ] **Birden çok ekran.** 3, 4, 5 ve 6 oyuncuda bir kart çekme, kuşanma, çantaya geçirme ve ıskarta hareketini karşılaştır. Her koltukta eşit masa alanı korunsun. Yerel el özel kalsın. Yeniden bağlanan oyuncunun masa, yığın ve el görünümü sunucunun güncel durumundan kurulsun.

## 8. Fiziksel Munchkin ve dijital uyarlama — görüntü incelemesi ve sonraki oturumun işleri

Bu bölüm §7'deki dijital kart oyunu araştırmasını gerçek oyuncuların masa başında çekilmiş kayıtlarıyla genişletir. Belirtilen zamanlarda görüntü ve gerektiğinde ekrandaki altyazı incelendi. Kayıtların tamamı izlenmedi. Fiziksel çekimlerde görülen masa alışkanlıkları tasarım referansıdır. Oynama ve görünürlük kararlarında Munchkin PC'nin onaylı GDD'si ile sunucu kuralları esas alınır.

### Görüntüde gözlenen fiziksel davranışlar

| Kaynak ve an | Gözlem | Munchkin PC karşılığı |
| --- | --- | --- |
| [Watch It Played — kurulum, 00:50](https://www.youtube.com/watch?v=RFJwq-xURgY&t=50s) ve [yuvalar, 00:59](https://www.youtube.com/watch?v=RFJwq-xURgY&t=59s) | İki kalın kapalı kart yığını arka yüzlerindeki kapı ve hazine işaretlerinden ayırt ediliyor. Deluxe tahtasında her deste ve ona ait ıskarta için ayrı basılı yer var. Henüz kart konmamış ıskarta yeri de görünüyor. | Birbirine yakın iki Kapı ve iki Hazine yuvası kullan. Kapalı çekme yığını arka yüzünü göstersin. Çekme, ıskarta ve boş yuva birbirinden ilk bakışta seçilsin. Deluxe tahtasının grafiği oyun arayüzüne alınmaz. |
| [Watch It Played — kuşanma ve taşıma, 04:30](https://www.youtube.com/watch?v=RFJwq-xURgY&t=270s) ve [açık kart sırası, 04:51](https://www.youtube.com/watch?v=RFJwq-xURgY&t=291s) | Anlatıcı bir grup kartı gövdesine doğru ve hafif yelpaze biçiminde tutuyor. Masa yakın planında Elf ve Savaşçı kimlik kartları ile yay ve başlık yan yana, resim ve metin yukarı bakacak biçimde görünüyor. Anlatım, bir eşyanın masada taşınmasıyla kuşanılıp bonus sağlamasını ayrı ele alıyor. | Özel el kısa bir yay, masadaki kimlik ve eşyalar açık kart yüzleridir. Kuşanılmış ve pasif kartlar aynı portreye ait iki alt alan kullanır. Pasif kart, proje GDD'sindeki 90° dönüşü kompakt yerleşimde yansıtır. Okuma görünümü kartı düz ve tam boy açar. |
| [Geek & Sundry TableTop — ilk savaş, 04:20–04:35](https://www.youtube.com/watch?v=V6oMBSiL7Zs&t=260s) | Dört kişinin Deluxe maçından örnekte oyuncular el kartlarını gövdelerine dönük tutuyor. İncelemek veya göstermek için bir kartı gruptan ayırabiliyorlar. Açık kartlar masada kalıyor, ortada ortak tahta ve savaş için erişilebilen bir alan var. O sırada konuşan kişi ve sahadaki kart, diğerlerinin dikkatini topluyor. | Açık karşılaşma kartına ve savaş sahibine öncelik ver. Fareyle incelenen özel kart yalnız sahibinin ekranında öne çıksın. Sunucunun açtığı ortak kart merkezde bütün oyuncular için öne çıksın. |
| [KUTULU — Türkçe dört kişilik maç, 15:03–15:24](https://www.youtube.com/watch?v=TkmnZwZ0UFs&t=903s) | Oyuncular kartlarını ellerinde kendilerine dönük tutuyor. İki oyuncunun kartlarını ayrı gruplar hâlinde tuttuğu ve bazı açık kartların sahiplerine yakın durduğu görülüyor. Tur sonunu masaya duyurma üzerinde duruluyor. Tahta masa daha sade görünse de el, kişisel açık kartlar ve herkesin yöneldiği ortak alan okunabiliyor. | Koltuk ışığı ve sıra taşı, fiziksel masada yapılan sözlü tur devrinin karşılığı. Sıra değiştiğinde portre ve metin birlikte güncellensin. Bir oyuncunun elini incelemesi diğer koltukların ortak durumu takip etmesini engellemesin. |
| [Watch It Played — deste tükenmesi, 17:24–17:30](https://www.youtube.com/watch?v=RFJwq-xURgY&t=1044s) | Anlatımda çekim gerektiğinde tükenen destenin kendi ıskartasından karıştırılarak yenilendiği belirtiliyor. Bu kesitte tüm bir karıştırma işlemi kare kare gözlenmedi. | Projedeki deste yenilemesi çıktığında yalnız ilgili çift üzerinde kısa bir yığın hareketi göster. Karıştırılan kartları kapalı göster ve yeni sıra hakkında bilgi verme. |

### Dijital ekranla karşılaştırma

- [Munchkin Digital — kuşanılmış eşya](https://www.direwolfdigital.com/munchkin/#img_2) karesinde Tuba of Charm büyük bir kart yüzü olarak açılıyor. Çizim, başlık ve etki metni birlikte okunuyor. Sahibi ve kuşanılmış durumu üstte belirtilirken alt yelpaze elde kalıyor. Bizim masada eşya sahibinin açık alanında duracak. Büyütüldüğünde portre bağı ve “Kuşanılmış” ya da “Çantada” durumu korunacak.
- [Munchkin Digital — savaş](https://www.direwolfdigital.com/munchkin/#img_4) karesinde oyuncu ve Gazebo güçleri kalkanlarda, canavarın özel kuralı ve kötü sonucu yanında. Kendi elindeki kartlar ve diğer oyuncuların el sayıları aynı görüntüde kalıyor. Bizim masada mevcut canavar çizimi, iki güç değeri, ödül ve kötü sonuç merkezi bir görüş alanında okunacak.
- [Fairtravel Battle CCG](https://store.steampowered.com/app/917820/Fairtravel_Battle_CCG/) örneğindeki kısmen örtüşen alt el ve düz saha kartları fiziksel görüntüdeki yelpaze/açık masa ayrımını ekrana taşıyor. Çok koltukta örtüşmeyi özel elde kullan. Açık masa kartlarına sahipliği, türü ve durumu okunacak kadar yer ayır.
- Dijital galeri kareleri fare etkileşimini veya bir maç boyunca bütün ıskarta hareketlerini doğrulamıyor. Fiziksel kayıtların incelenen bölümleri de 3–6 bütün oyuncu sayıları için örnek sunmuyor. Bu davranışlar Munchkin PC içinde §1'deki dört yerleşimle ayrıca doğrulanacak.

### Kuralla ve güncel kaynakla karşılaştırma

- [Steve Jackson Games resmî SSS](https://munchkin.game/gameplay/faq/) eldeki kartla masadaki açık kartı ayrı durumlar olarak ele alıyor. Açık ve kapalı çekimin ikisi de çekme destesindendir. Bir kart açıkça izin verdiğinde ıskartadan kart alınabilir. Fiziksel oyunda savaşta oynanan tek kullanımlık eşyanın ıskartaya geçişi savaş sonuna kadar bekleyebilir. Munchkin PC animasyonları sunucunun gerçek kart bölgesi geçişini takip edecek.
- Unity'de CardDeckEngine deste, ıskarta ve yenileme işlemlerine zaten sahip. CardVisibilityProjector şu anda InDiscard kartlarını açık sınıflandırıyor. Dört yığını çizmek için sunucu sırasına dayalı üst ıskarta kartı ve varsa adet bilgisi kullanılmalı. Açık kart listesinin son elemanı üst kart varsayılmamalı. Yığınlara yeni gizli kart kimlikleri, deste sırası veya gereksiz bir tam ıskarta geçmişi eklenmemeli.
- Oyuncuya ait InBackpack alanı açık ve pasiftir. Çantadaki kartın görünümü bonus sağladığı izlenimi vermesin. Lanetli Büyük eşya ve hedefli kayıp istisnaları §4'teki onaylı davranışa göre sunulsun.

### Uygulama ve kabul listesi

- [ ] **Dört sabit yığın.** Kapı ve Hazine için ikişer etiketli yuva kur. Her birinde boş, dolu, kart çekiliyor ve ıskarta yenileniyor durumlarını göster. Kapı ve Hazineyi arka yüz ve simgeyle ayırt et. Deste arkası için verilen asetler arasından doğru eşleşmeyi doğrula ve resim dosyalarını değiştirmeden kullan.
- [ ] **İki görünürlükte çekim.** Kapı açılırken kartın deste → ortak karşılaşma yolunu ve herkes için açılmasını göster. Kapalı hazine veya yağma çekiminde arka yüzü gösterebilirsin. Yüzü ancak izin verilen sahibin özel elinde aç. Oynama, kuşanma, çanta, ödül, ıskarta ve deste yenilemesi animasyonları MatchServer güncellemesi gelince başlasın.
- [ ] **Elde kart seçme.** 1, birkaç ve kalabalık el durumlarında yelpaze açısını, aralığını ve seçilebilir kart şeridini kontrol et. Fare ve klavye odağı kartı kısa hareketle yükseltsin, öne getirsin ve yumuşak kenar ışığı versin. Ön yüzde Türkçe resim, ad ve açıklama birlikte okunabilsin. Odağı kaldırınca kart doğal konumuna dönsün.
- [ ] **Açık envanter.** Her koltuğa eşdeğer kimlik, kuşanılmış kart ve çanta alanı ver. Açık kartlar her ekranda düz okunsun. Çanta durumu ve varsa lanet görünür olsun. Açılan ayrıntı sahip, durum, çizim, Türkçe ad ve açıklamayı korusun.
- [ ] **Iskarta ve yenileme.** Bir Kapı kartı ile bir Hazine kartını kendi yığınlarına gönder. Açık üst kart ve adet doğru değişsin. Bir deste tükendiğinde yalnız kendi uygun ıskartası yenilensin. Kutuya kaldırılmış, bekleyen dönüşü korunan veya henüz çözülmemiş kartlar motorun kuralları dışında yeniden desteye girmesin. Kapalı sıra ve rakip eli istemciye sızmasın.
- [ ] **Sıra ve karşılaşma.** Fiziksel masadaki “tur bitti” bilgisinin karşılığını portre, sıra taşı ve kısa durum metniyle ver. Ortada açılan canavar, taraf güçleri ve sonuç görülsün. Aynı anda özel el ile diğer oyuncuların açık kartlarına erişilebilsin.
- [ ] **Dört masa boyutu.** 3, 4, 5 ve 6 koltukta, 1920×1080 tam ekranda ve en az iki izleyici açısından kart çekme, kuşanma, çantaya alma, ıskarta ve tur devri örneği kaydet. Her masada eşit koltuk aralığı ve eşdeğer açık kart alanı, yığın erişimi, okunabilir Türkçe metin ve el gizliliği kontrol edilsin.

## 9. Kullanıcı onaylı masa referansı

[Onaylanan masa taslağı](munchkin-masa-onayli-referans.png). Kullanıcı sıcak zindan hanı temasını, ahşap masa atmosferini ve kart bölgelerinin yerleşimini onayladı. Önceki araştırma ve şemaları uygulamaya taşırken bu taslak ana görsel referanstır.

- [ ] Sıcak ışık, koyu ahşap masa, parşömen tonlu kart yüzleri ve kolay ayırt edilen Kapı/Hazine yığınları yönünü koru. Her kapalı destenin yanında kendi ıskartası, ortada açılan karşılaşma kartı bulunsun.
- [ ] Kullanıcı koltuğu ve sıra taşı alt kenarda, özel el yelpazede, açık ekipman ve çanta kartları sahiplerinin önünde kalsın. Fareyle seçilen kart hafif yükselip kenarı ışıklansın. Görseldeki küçük slot simgeleri konum referansıdır. Oyunda açık envanterde kartın kendi çizimi, Türkçe adı ve açıklaması kullanılacak.
- [ ] 3, 4, 5 ve 6 koltukta eşit aralık ve her oyuncuya eşdeğer alan kararını koru. Altı kişilik ana görsel ve alttaki dört küçük plan yerleşim niyetini gösterir. Uygulamada taşma, kart boyutu ve okunabilirlik gerçek masa üzerinde doğrulanacak.
- [ ] Oyun kartlarında kullanıcının sağladığı ve projede ilgili kart kimliğine eşlenmiş mevcut çizimleri kullan. Çizim dosyalarını değiştirmeden katalogdaki Türkçe ad, açıklama ve gerçek kurallarla birleştir. Taslaktaki kılıç kartı yazısı, güç sayıları ve örnek çizimler yalnız görsel yer tutucudur.
- [ ] Referans PNG tasarım kaydı olarak tutulur. Unity sahnesine veya kart paketine bütün hâliyle alınmaz.

Onay görsel yön içindir. Bu oturumda Unity uygulaması başlatılmadı. Savaşlı tur paketinin kapsam onayı §4 ve §5'teki haliyle bekliyor.

## 10. Windows ekran hedefi — 1920×1080 tam ekran

- [ ] Windows oyununu varsayılan olarak 1920×1080 (1080p, 16:9) tam ekran açılacak şekilde hazırla. Ana menü, lobi ve masa yerleşimi tam ekran alanını kullansın. 720p pencere boyutu uygulama veya kabul hedefi değildir. Bu karar önceki 720p ve iki çözünürlüklü kabul önerilerinin yerine geçer.
- [ ] 3, 4, 5 ve 6 oyunculu düzeni gerçek Windows buildinde 1920×1080 tam ekranda kontrol et. Pencere çerçevesi olmadan ekranı doldurduğunu, kartların ve Türkçe açıklamaların okunabilirliğini, fareyle açılan kartın ekran içinde kaldığını ve eşit oyuncu alanlarını doğrula. Tam ekran çalıştırma kanıtını geçmiş RenderTexture kayıtlarından ayrı raporla.

Bu oturumda yalnızca hedef kaydedildi. Ekran ayarı, Unity ve oyun buildi üzerinde değişiklik yapılmadı.
