# P4 sınıf, ırk ve lanet denetimi

Bu kayıt P2/P3/P4 ortak uygulamasındaki P4 kapsamını açıklar. Kaynaklar: güncel kart JSON açıklamaları, `design/gdd/character-equipment.md`, `design/gdd/combat-bribery.md`, kaynak kodu ve testler. Fiziksel kural PDF'leri bu alt görevde yeniden okunmadı. **Seviye 1 Hırsızın hırsızlık yapamaması kullanıcının açık kuralıdır**; bu koşul katalog açıklamasında açıkça yazmasa da uygulamada bağlayıcı kabul edildi.

Alt ajan Unity, build veya yayın çalıştırmadı. Entegrasyon testleri ve son kabul ana ajan tarafından yürütülür. Buradaki “uygulandı”, testlerin geçtiği iddiası değildir; son test sonuçları ana paket raporunda tutulmalıdır.

## Dört sınıfın kapsamı

| Sınıf | Özellik | Uygulama ve denetim |
| --- | --- | --- |
| Savaşçı | Beraberlikte zafer | Mevcut owner/helper takım hesabı korunur; iki savaşçı aynı savaşta kendi kartlarını kullanabilir. |
| Savaşçı | Kart başına +1, savaşta en çok 3 | Ortak sayaç yerine oyuncu başına sayaç getirildi. Savaş sahibi 3 kart kullandı diye yardımcı savaşçının hakkı tükenmez. Yeni savaşta sıfırlanır; aynı savaşın yeniden hesabında sıfırlanmaz. |
| Keşiş | Diriliş ile açık çekişi ıskartadan değiştirme | Kapıyı açarken mevcut Diriliş korunur. Kapalı oda yağmalama çekişinde Diriliş reddedilir. Ana ajanın eklediği açık hazine kuyruğu, yardımlı savaşta savaş sahibi ve sonra yardımcıya kendi açık hazine çekişinde Diriliş seçimi sunar. Normal çekme, ödeme kartı, eski revizyon, bot ve bitiş kapıları ortak entegrasyonun parçasıdır. |
| Keşiş | Yaşayan Ölüye karşı kart başına +3, en çok 3 | Oyuncu başına sayaç. Aktif ve lanetsiz Aziz'in Tokmağı da bu yeteneği verir. Sınıfsız Tokmak taşıyıcısının UI'sını engelleyen erken dönüş kaldırıldı. |
| Büyücü | En az 3 kartlık tüm eli atarak tek canavarı büyüleme | Destek veren Büyücü de kendi elini kullanabilir. Tek seçili gerçek/sanal canavar çıkarılır; seviye verilmez; kalan canavar varsa savaş sürer. Son canavarda yardımcıyla ödül paylaşımı uygulanır. Açık ödül varsa Keşiş kuyruğu kullanılır. |
| Büyücü | Kaçış zarından sonra kart başına +1, en çok 3 | Yalnız `EscapeWindow` sırasında; oyuncu başına sayaç. Mevcut kaçış motorunda zar atan oyuncu yalnız savaş sahibi olduğu için yardımcı bu pencerede kart harcayamaz. Yardımcının kişisel kaçış zarı ve kendi Uçma Büyüsü sırası **P5'in kişi × canavar kaçış kapsamıdır**. Böylece şimdilik yardımcının kartının etkisiz yere harcanması engellenir. |
| Hırsız | Hainlik, hedef başına savaşta bir kez -2 | Tek küresel hedef kümesi yerine `(hırsız, hedef)` çifti tutulur. İki farklı Hırsız aynı savaşçıyı birer kez hedefleyebilir; aynı Hırsız aynı hedefi ikinci kez etkileyemez. Aktif Dikiz Aynalı Miğfer korunur. |
| Hırsız | Küçük eşya çalma, kart bedeli, 4+ başarı, başarısızlıkta seviye kaybı | Seviye 1'de bedel harcanmadan reddedilir. Küçük donatılmış/çantadaki eşyalar hedeflenebilir; gizli el ve Büyük eşya hedeflenemez. Lanetli Zamazingo bağlı veya Hamal'ın taşıdığı küçük eşya için hatalı genel yasak kaldırıldı. Aktif/lanetsiz geçerli koruyucu miğfer engeller. Başarılı çalmada sahip değişimi laneti temizler; Hamal taşıyorsa normal ilişki olayı Hamal'ı ıskartaya gönderir. |

## Dört ırk ve ek kimlikler

| Kimlik | Özellik | Uygulama ve denetim |
| --- | --- | --- |
| Cüce | 6 kartlık gizli el ve Büyük eşya istisnası | Mevcut `HandLimit` ve yuva kontrolü korunur. Takasta ortak havuz görünümü, gizli el sınırına çanta/kuşanılmış kartları eklemez. Irk kaybında fazla Büyük eşya seçimi ve lanetli Büyük eşya davranışı mevcut testlerin kapsamındadır. |
| Elf | Kaçış +1 ve yardım ederek öldürülen canavar başına seviye | Mevcut aktif savaş sahibinin kaçış bonusu ve yardım zaferi korunur. Seviye 10'a gönüllü yardım giriş kısıtı ile zorunlu yardım istisnası korunur. Yardımcının kendi kaçış zarı P5'e aittir. |
| Buçukluk | Turda bir eşyayı çift değerle satma | Seçilen satış kartı `OtherCard` ile taşınır; seçili paketin parçası olmalı. Sunucu yalnız bir kartın değerini bir kez daha ekler ve tur bazında kullanımı tutar. Başarısız/geçersiz satış hakkı tüketmez. UI normal satış veya hangi kartın iki kat sayılacağını sunar; `HalflingSaleAvailable` durumu kullanılır. |
| Buçukluk | Başarısız kaçışta kart atıp yeniden deneme | Mevcut `ModifyEscapeDie` akışı korunur; ödeme kartı gerçekten gider ve nonce ile tekrar zar değişir. Kişisel yardımcı kaçışı P5 kapsamındadır. |
| Ork | Seviye 1 üzerinde bir lanet yerine 1 seviye ödeme | Seviye 1 kontrolü korunur. Oyuncu tarafından atılan lanette yeni zorunlu karar vardır: Folyo kontrolü önce yapılır; korunmayan Ork kabul/ödeme seçeneği görür. Seçimden önce eşya/ırk/seviye etkisi uygulanmaz. Sunucu hedef ve revizyonu doğrular. Bot varsayılan olarak laneti kabul eder. Kapıdan açılan lanette mevcut Ork iptal düğmesi korunur. |
| Ork | Tek başına 10'dan büyük güç farkıyla zaferde ek seviye | Eksik `yardımcı yok` koşulu eklendi. Yardımcıyla kazanılan savaş bu ek seviyeyi vermez. |
| Melez | İki ırk; tek ırkta ırk dezavantajını kaldırma | Mevcut iki farklı ırk/son ırk kaybı/kimlik zorunlu seçimi korunur. Savaş hesabında artık bütün koşullu bonuslar silinmez: yalnız eşleşen ırka karşı **pozitif canavar bonusu** dezavantaj olarak kaldırılır; sınıf, cinsiyet, tarih ve negatif avantajlar korunur. |
| Süper Munchkin | İki sınıf; tek sınıfta sınıf dezavantajını kaldırma | Mevcut kapasite ve eşya kısıtı istisnalarına ek olarak savaşta tek sınıfa karşı pozitif canavar bonusu kaldırılır. Cinsiyet/diğer etkiler korunur. |
| İki savaşçının kimliği | Yardımcının ırk/sınıf/cinsiyet koşulları | Koşul iki savaşçıdan herhangi birine uyarsa uygulanır; ikisi aynı özelliği taşıyor diye aynı koşul iki kez toplanmaz. Melez/Süper Munchkin istisnası her savaşçı için ayrı değerlendirilir. Aktif Takma Sakal'ın canavarlara karşı Cüce sayılması da bu eşleşmeye dahildir. |

## Lanet, hedef ve koruma

- `CurseTargetRules` ortak sözleşmesi UI ve sunucunun hangi açık kartların uygun olduğunu aynı kuralla seçmesini sağlar. Küçük/Büyük eşya, yuva, ırk/sınıf kaybı/değişimi ve Zamazingo hedefleri kapsanır. Sıfır uygun hedefte etkisiz oynama mümkündür; birden fazla hedef varsa sunucu seçim olmadan ilk kartı kendiliğinden kaybettirmez.
- Oyuncu önce hedef oyuncuyu sonra uygun açık kartı seçer. Başkasına ait veya yanlış bölge/türdeki hedef, lanet kartı harcanmadan reddedilir. Gizli elin içeriği bu seçim için açılmaz.
- Gerçekten Pis Bir Lanet en yüksek etkili bonusa sahip eşya kısıtını sunucuda ayrıca doğrular; eşitlik varsa seçilen kart etkilenir.
- Folyo Şapka yalnız başkasının oynadığı laneti engeller. Kapı laneti farklı köken olarak değerlendirilir; Muskalı Takunya gibi Kapı koruması kendi kökenini engeller. Çantadaki, lanetli veya kullanımı geçersiz koruyucu eşya bağışıklık sağlamaz. Engellenen lanet uygulanmadan ıskartaya gider.
- Zamazingo doğrudan seçilen uygun aktif eşyaya bağlanır. Eşya bonusu sıfır olur, gönüllü çıkarma/takas kilidi sürer; P2 envanterindeki bağlı-lanet rozeti ve açıklaması aynı eşya üzerinde gösterilir. Takas borcu bu lanet nedeniyle geçersizleşebilir; önceden teslim edilen karşı kart geri alınmaz.
- Hedefli zorunlu eşya kaybında lanetli/Hileli/Hamal ilişkisi yüzünden “kaybedildi” bildirip kartı yerinde bırakma yolu kapatıldı. Geçerli zorunlu `Curse` hareketi, normal ek kart ve kimlik/ekipman uzlaştırma olaylarıyla yürür.
- Minimini Eller yanlışlıkla ek el kapasitesi veren kartları arıyordu; asıl iki elli eşya yuvası (`Hand2`) esas alındı.
- Bir Dilek Yüzüğü bütün aktif lanetleri temizlemez. UI tek kalıcı lanet bayrağı veya tek Zamazingo eşyası seçtirir; sunucu o hedefi doğrular. Cinsiyetin kendisi tersine çevrilmez, yalnız cinsiyet lanetinin bekleyen/aktif savaş cezası kaldırılır. Gelmiş Gelmiş dönüşümü ve açılmış Kapı lanetini anında iptal etme ayrı düğmeler olarak korunur.

## Yeni test kapsamı ve uyarlamalar

`P4ClassRaceCurseTests.cs`: caster'ın doğru küçük eşyayı seçmesi, belirsiz/yanlış hedefte kart harcanmaması, aktif/pasif/lanetli Folyo ayrımı, Kapı kökeni, Ork kabul/ödeme/revizyon/yanlış oyuncu/seviye 1/koruma/bot/saat dondurma, Buçukluk tek seferlik seçili satış, iki savaşçının ayrı +3 bütçesi, iki Hırsızın ayrı hainlik hakkı, Melez/Süper Munchkin koşul ayrımı, yardımcının koşulu, tek Yüzük tek lanet, lanetli veya Hamal'lı eşyanın çalınması, yardımcı Büyücünün kendi elini kullanması.

Mevcut testlerde yalnız değişen kuralın başlangıcı/beklentisi uyarlandı: Uçma Büyüsü önce kaçış zarını açar; yardımcı Büyücü artık reddedilmez ve kararlaştırılmış hazine payı doğrulanır; Dikiz Aynalı Miğfer testinde Hırsız en az seviye 2 yapılarak reddin doğru koruyucudan kaynaklanması sağlanır. Kapalı oda yağmalama Dirilişi testi artık kart harcamadan reddi bekler.

## Açık kabul sınırları

- P5'in kişi × canavar kaçış modeli, Eküri/çoklu kaçış, yardımcıya kendi zar penceresi ve canavar takip etmeme istisnaları bu raporda bitmiş sayılmıyor.
- Fiziksel fare/klavye, tam maç ve ayrı bilgisayarlarda ağ kabulü bu alt ajan tarafından çalıştırılmadı.
- Sınıf/ırk kartlarının katalog metinleri ve eski tasarım belgeleriyle kullanıcı tarafından özellikle değiştirilmiş kurallar ayrıdır; yeni davranışların son UI/build ve birlikte çalışan P2/P3/P4 testleri ana ajan raporuyla doğrulanmalıdır.
