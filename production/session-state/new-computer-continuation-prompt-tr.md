# Munchkin PC — Yeni bilgisayarda devam promptu

Munchkin PC projemi başka bir Windows bilgisayarda geliştirmeye devam ediyorum. Benimle Türkçe iletişim kur. Aşağıdaki devir kaydını bütünüyle oku, ardından kopyalanan projenin gerçek durumunu incele. Çalışmayı bu bağlamla sürdür.

Bu metin 2026-12-20 tarihindeki ilk savaşlı tur ve han masası paketinin uygulamasını, doğrulamalarını, sınırlarını ve taşıma bağımlılıklarını aktarır. Kaynaklar, testler ve koşum kayıtlarıyla birlikte kullan.

## 1. Görev ve çalışma biçimi

Projeyi mevcut çalışan noktadan devam ettir. İlk işin salt okunur durum incelemesi olsun. Yeni bilgisayardaki proje kökünü, Unity sürümünü, kayıtlı sahneyi, paketleri, Git durumunu ve QA kanıtlarının taşınıp taşınmadığını kontrol et.

İlk değerlendirmende mevcut davranışı, eksik taşınan dosyaları, yeni ortama bağlı sorunları, açık kabul kontrollerini, değişmesi gereken dosyaları ve doğrulama planını topluca bildir. Araçla doğruladığın bulguları ilgili kaynaklarla ilişkilendir.

Önceki kullanıcı onayı, aşağıda anlatılan ilk savaşlı tur ve onaylı masa uygulama paketini kapsıyor. Bu paketin devamı için aynı dosya veya test başına tekrar izin isteme. Yeni bir kilometre taşına geçerken kapsamı ve kabul planını tek paket hâlinde sun. Relay, tam maç ve yayın kabulünü kendi kilometre taşlarında ele al.

Çalışma kurallarım şunlardır.

- Mevcut sahne, prefab, serileştirilmiş referans ve kullanıcı düzenlemelerini koru.
- Commit, push ve dışarıya mesaj gönderme.
- Açık Unity Editor veya oyun süreçlerimi kapatma. Yalnız kendi başlattığın, PID, başlangıç zamanı ve yürütülebilir dosya yolu eşleşen test süreçlerini yönet.
- Eski XML, log, süreç sonucu ve görüntüleri koru. Her yeni kabul için benzersiz bir kanıt dizini oluştur.
- Bir kontrolü gerçekten çalıştırdıktan ve sonucunu okuduktan sonra PASS ver.
- EditMode, PlayMode, programatik UI olayı, Windows üzerinden otomatik giriş, oyun içi görüntü, bağımsız ağ süreçleri ve fiziksel insan girişini raporda açıkça belirt.
- Desteklenmeyen kart etkisini görünür Türkçe gerekçeyle bildir. Etkinin uygulanmadığı bir savaşa ödül veya tamamlanmış sonuç üretme.
- Güç, zar, ödül, kart bölgesi ve faz geçişini sunucuda kesinleştir.
- Kapalı deste sırasını ve rakip özel el kimliklerini istemciye gönderme.
- Kart çizimlerini katalogdaki doğru karta bağla ve sağlanan çizimleri koru.
- Görev sonunda kaynakları, testleri, buildi ve QA/devir kayıtlarını birlikte kontrol et.

## 2. Proje konumu ve ortam

Eski bilgisayardaki proje kökü C:\Users\user\Desktop\Developer\Munchkin PC idi. Yeni bilgisayarda gerçek kökü keşfet. Bu metindeki göreli yollar proje köküne göredir.

| Alan | Son doğrulanan durum |
| --- | --- |
| Unity projesi | unity-game/ |
| Unity Editor | 6000.6.11f1, revision 34837772f4f8 |
| Dil ve sunum | C#, URP, UI Toolkit, 2.5D masa |
| Oyuncu sayısı | 3–6 |
| Son build | Windows x64, Mono, Development |
| Başlangıç sahnesi | unity-game/Assets/Scenes/NetworkLobby.unity |
| Ağ prefabı | unity-game/Assets/Prefabs/Networking/MatchGateway.prefab |
| Build girişi | Munchkin.Bootstrap.Editor.NetworkLobbyBuilder.Build |
| Build çıktısı | unity-game/Builds/NetworkLobby/MunchkinPC.exe |
| Ekran hedefi | 1920×1080, 16:9, FullScreenWindow kenarlıksız tam ekran |
| Aktif sprint | Sprint 4, açık |
| Resmî QA | NOT ASSESSED |

Paket sürümlerini unity-game/Packages/manifest.json ve packages-lock.json üzerinden doğrula. Son manifestte NGO 2.14.0, Multiplayer Services 2.5.1, Input System 1.20.2, URP 17.6.0, Unity Test Framework 1.8.0, Newtonsoft JSON 3.2.2 ve uGUI 2.6.0 bulunuyor. Effekseer bir Git paket bağımlılığıyla geliyor. project.yaml ayrıca Effekseer 1.80.8 ve Sculta 0.4.6 araç hedeflerini kaydediyor. Kurulu paket çözümünü kaynak olarak kullan.

Son Git kontrollerinde hem proje kökü hem unity-game için git status çıkışı 128 oldu ve depo bulunamadı. Yeni bilgisayarda yeniden kontrol et. Aktarılmış bir .git varsa mevcut kullanıcı değişikliklerini belirle.

## 3. Önce okunacak kaynaklar

İlk iki kaynak aşağıdakilerdir.

1. production/session-state/next-combat-and-tabletop.md
2. production/session-state/munchkin-masa-onayli-referans.png

Ardından aşağıdaki güncel kayıtları oku.

- production/qa/combat-tabletop-2026-12-20.md
- production/qa/evidence/combat-tabletop-20261220-171357/verification.json
- Aynı dizindeki acceptance-summary.json, file-scope.json, build-files.json ve card-illustration-hashes.json
- production/sprints/sprint-004.md
- production/sprint-status.yaml
- production/qa/qa-plan-sprint-004-2026-12-18.md
- production/qa/qa-signoff-sprint-004-2026-12-18.md
- production/qa/smoke-sprint-004-2026-12-18.md

Kural ve mimari bağlantıları için aşağıdakilere başvur.

- design/gdd/card-deck-engine.md
- design/gdd/turn-state-machine.md
- design/gdd/character-equipment.md
- design/gdd/combat-bribery.md
- design/gdd/multiplayer-lobby-sync.md
- docs/architecture/architecture.md
- docs/architecture/adr-0001-pure-csharp-core-asmdef-event-bus.md
- docs/architecture/adr-0002-ngo2-authority-privacy-relay-rtt-fifo.md
- docs/architecture/adr-0003-card-catalog-json-newtonsoft-dto-loader.md
- docs/architecture/adr-0004-encrypted-turn-end-autosave-recovery.md
- docs/architecture/adr-0005-ui-toolkit-input-system-localization.md
- docs/architecture/adr-0006-urp-rendergraph-effekseer-sculta-3d-dice.md
- docs/architecture/adr-0007-delayed-trade-gold-charity.md
- docs/architecture/adr-0008-ai-bot-utility-2ms-budget.md

Devir belgesinin başındaki güncel durum bölümü 20 Aralık teslimini anlatıyor. Altındaki §1–§10 onay öncesi araştırmayı ve kararları tarihsel olarak saklıyor. Bu bölümlerdeki bekleyen ifadelerini son kaynak, test ve koşum kayıtlarıyla değerlendir. Çelişkide çalışan kod, testler ve koşum kanıtları öncelikli.

## 4. Değişiklik kapsamı ve sahiplik bilgisi

Bu devirde ayrıntılı olarak anlatılan uygulama, önceki yardımcı oturumunda tamamlanan ilk savaşlı tur ve han masası paketidir. Son kesintiden sonra aynı yardımcı son buildin altı player kabul koşumunu tamamladı, toplu kanıtları yeniledi ve üretim kayıtlarını güncelledi.

Uygulama kapsamı file-scope.json içinde 66 Unity dosyası ve 7 üretim kaydıyla belgeleniyor. 66 sayısı .meta dosyalarını ve dört korunmuş ikon kopyasını içeriyor. Liste zaman damgaları ve dosya özetleriyle çıkarıldı. Git geçmişi bulunmadığı için yazar bazında satır düzeyinde kesin diff atfı yapılamıyor. Bu dosya listesini paket kapsamı olarak kullan ve kullanıcının önceden var olan çalışmalarını gözet.

Projedeki başka araçlara ve oturumlara ait çalışmaların sahipliğini kendi üstüne alma. Önceki paket raporları mevcut altyapının geçmişini açıklar. Kart çizimleri kullanıcının sağladığı kaynaklardır. Mevcut sahne/prefab düzeni korunarak çalışıldı.

## 5. Son paket öncesi mevcut altyapı

Devam ederken aşağıdaki başlangıç davranışlarını dikkate al.

- Türkçe ana menü, Yerel Oyun ve Çevrim İçi Oyun girişleri vardı.
- Yerel kurulum bir insan ve 2–5 bot ile 3–6 koltuğu destekliyordu. Kurulumun varsayılanı dört koltuktu.
- Altı portre seçimi, ad/cinsiyet/hazır durumu, Direct IP lobisi ve sohbet vardı.
- Yerel oyun ağ bağlantısı açmadan MatchServer kullanıyordu.
- Savaşsız turda kapı, oda yağması, tur sonu, bağış ve sonraki koltuğa devir doğrulanmıştı.
- Özel el projeksiyonu, NGO taşıma köprüsü, katalog/sürüm el sıkışması, reconnect ve heartbeat altyapısı vardı.
- Karakter/ekipman, lanetli eşya, Bumerançer, zorunlu seçim, kayıt sözleşmeleri ve çekirdek testleri vardı.
- Canavar açılan turun CombatSubflow aşamasında oynanabilir çözümü bekliyordu.
- Son paket öncesi taban 266 EditMode ve 11 PlayMode testiydi.

Bu geçmiş için production/qa/bootstrap-direct-ip-2026-12-18.md, production/qa/tabletop-turn-2026-12-18.md ve production/qa/visual-table-2026-12-19.md kaynaklarını kullan. Eski 1280×720 RenderTexture görüntüleri bu raporlarda yer alıyor. Güncel ekran kabulü 1920×1080 gerçek Windows player kayıtlarında tutuluyor.

## 6. Uygulanan savaşlı tur

### 6.1. Uçtan uca akış

Gerçek menü ve lobi girişinden üç koltuklu maç başlatılabiliyor. Aktif oyuncu hazırlık işlemlerini yapıyor, kapıyı açıyor ve canavar karşılaşma alanına geliyor. Sunucu oyuncu/canavar gücünü, eşitlik kuralını, kaçış değiştiricisini ve ödülü hesaplıyor. UI yasal kararı gösteriyor. Zafer veya kaçış çözülüyor. Başarısız kaçışta kötü sonuç uygulanıyor. Sonrasında tur sonu, gerekli bağış ve sıradaki koltuğa devir tamamlanıyor.

İlk oynanabilir canavar kapsamı Topal Goblin ve Salya Sümük. Desteklenmeyen canavar veya otomatik etki Unsupported durumuna ve Türkçe gerekçeye yol açıyor. Bu davranışı koru.

### 6.2. Yeni kural assembly’si

Assets/Scripts/Feature/Combat/Munchkin.Feature.Combat.asmdef ve SingleMonsterRules.cs eklendi. Saf C# kural alanı mevcut Contracts sözleşmelerini kullanıyor.

İki katalog handler’ı destekleniyor.

- bad_stuff_lose_one_level
- bad_stuff_lose_footwear_or_level

Canavar desteği SpecialHandlerId ve yapılandırılmış katalog verisine bağlı. Türkçe açıklama metnini ayrıştırarak kural üretme.

SupportsAutomaticEquipment mevcut dar paket için otomatik ekipman etkisini sınırlar. on_escape_roll / escape_modifier tamsayı etkisi destekleniyor. siege_engine_combat_opt_in savaş başı seçimi açık iş olarak kalıyor. Bot ekipman seçimi de bu yetenek kontrolünü kullanıyor.

### 6.3. Güç ve kararlar

- Oyuncu gücüne seviye, yasal aktif ekipman bonusu ve aktif savaş cezası katılıyor.
- Canavar gücü katalog seviyesi ve koşullu bonuslarla hesaplanıyor.
- Savaşçı beraberliği oyuncu lehine kırabiliyor.
- Elf için Salya Sümük’ün +4 koşulu katalogdan okunuyor.
- Tek ırklı Yarım Kan’ın ırk dezavantajı muafiyeti dikkate alınıyor.
- Ork’un mevcut aşırı öldürme seviye koşulu hesaplamaya bağlı.
- Zafer kararı oyuncu kazanabiliyorken kabul ediliyor.
- Gönüllü kaçış kararı oyuncu kazanamıyorken kabul ediliyor. Bu davranış combat-bribery.md kuralıyla ilişkilendirildi.

Karar doğrulaması aktif oyuncuyu, fazı, karşılaşma kimliğini, kontrol yetkisini, bekleyen zorunlu seçimi ve çözümün yeniden giriş durumunu denetliyor. Eski, tekrarlı ve yetkisiz kararlar reddediliyor.

### 6.4. Süreler ve zar

- Zafer penceresi 8 saniye.
- Çekişme payı mevcut FIFO düzeninde 150 ms.
- Kaçış yanıt penceresi 10 saniye.
- Kaçış eşiği zar + değiştirici ≥ 5.
- Zar sunucuda, karşılaşmaya ayrılmış deterministik RNG akışında üretiliyor.
- Topal Goblin kaçışa +1 veriyor.
- Elf kaçış bonusu +1 olarak hesaba giriyor.
- Tabana Kuvvet Veren Ayakkabı yapılandırılmış kaçış +2 etkisini sağlıyor. Lanetli eşyanın etkisi mevcut lanet kurallarına tabi.

Sunucu hem yerel hem ağ oturumunda aynı savaş saatlerini ilerletiyor. UI bu zamanlayıcıların durumunu gösteriyor.

### 6.5. Zafer ve kötü sonuç

Zaferde seviye ve hazine sunucuda uygulanıyor. Hazine kartının yüzü alıcının özel projeksiyonunda kalıyor. Sonuç işaretlemesi, ödül çekiminin tetiklediği olaylar yeniden girdiğinde ikinci ödülü önleyecek sırada yapılıyor.

Topal Goblin yakalarsa bir seviye kaybettiriyor. Salya Sümük kuşanılmış ayak ekipmanını kaybettiriyor. Uygun ayak ekipmanı bulunmazsa bir seviye kaybettiriyor. Seviye tabanı 1. Hedefli kötü sonuçla kaybedilen eşya üzerindeki bağlı lanet mevcut kurala göre temizleniyor.

Sonuçtan sonra canavar Kapı ıskartasına, kaybedilen Hazine ekipmanı kendi ıskartasına gidiyor. Tur fazı, bağış ve sonraki aktif koltuk sunucudan geliyor.

### 6.6. Zamanlayıcı ve ceza regresyonları

Zorunlu seçim sırasında zafer ve kaçış sayaçlarının korunması düzeltildi. ReactionFifoArbiter.Resume(bool restartWindow = true) eklendi. Zorunlu seçimden dönüşte kalan süreyi koruyan kullanım ile reconnect sonrası mevcut pencere davranışı ilgili çağrılarda korunuyor.

Başka oyuncunun savaşı sırasında, savaşa katılmayan oyuncunun bekleyen cinsiyet laneti cezasının tüketilmesi düzeltildi. Bekleyen ceza ilgili oyuncunun kendi savaşı için korunuyor.

## 7. Bot, komut yolu ve sunucu yetkisi

MatchServer.LocalBots.cs botu hazırlık, kapı açma/çözme, yağma, savaş kararı, tur sonu ve bağış aşamalarında ilerletiyor. Bot kararları insan komutlarıyla aynı ApplySeatCommand dağıtıcısından geçiyor.

Yeni karar komutları MatchCommandKind.ClaimCombatVictory ve MatchCommandKind.RunAway. Karşılaşma kimliği komutun Value alanıyla taşınıyor. İstemci niyet iletiyor. Uzak oyuncunun kimliği doğrulanmış bağlantı/koltuk eşlemesinden çözülüyor.

Bot desteklenmeyen otomatik etkili ekipmanı otomatik kuşanmıyor. Dar kapsamlı bu sürücü mevcut yerel oyunu ilerletiyor. Mimari belgelerdeki tam utility AI ve bütün stratejik kararlar için ayrı uygulama/kabul gerekir.

UI, IMatchCommandGateway üzerinden komut gönderip ClientMatchState tüketmeli. Oyuncuya komut gönderme hakkı veren koşulları ve sunucu tarafındaki ikinci doğrulamayı birlikte koru.

## 8. Ağ sözleşmeleri, gizlilik ve reconnect

El sıkışması protokol sürümü 4. MatchWireCodec istemci durum biçimi de 4. Önceki raporlardaki 2 ve 3 sürümleri tarihsel kayıtlardır. Yeni bilgisayardaki Host ve Client buildlerinin katalog ve protokol uyumunu doğrula.

Yeni sözleşmeler ve genişlemeler şunlardır.

- CombatState karşılaşma kimliği, sahibi, canavar, aşama, güçler, eşitlik, kaçış değiştiricisi, zar, ödül ve bildirim taşır.
- CombatStage, Decision, VictoryWindow, EscapeWindow, Won, Escaped, BadStuff, Unsupported değerlerini içerir.
- PublicPileState deste türü, kalan adet, ıskarta adedi, açık üst ıskarta ve karıştırma sayacını taşır.
- CardMovementState sıra numarası, deste türü, önceki/yeni bölge, sahipler ve izin verilen görünür kart yüzünü taşır.
- ClientMatchState savaş, yığın, bildirim ve hareket alanlarıyla genişletildi.
- Açık kart projeksiyonunda lanet, Hile ve Hamal işaretleri eklendi.

Sunucunun son bir saniyelik kart hareketleri projekte ediliyor. Kuyruk üst sınırı 64. Rakibe kapalı el hareketinde ve kapalı desteye giden harekette kart örneği/tanım yüzü taşınmıyor. Codec gizlilik koşulunu, enum/sınırları ve hareket sıralamasını da doğruluyor.

MatchWireCodec.Combat.cs savaş, yığın ve hareket serileştirmesini içeriyor. Codec sınırlarında InvalidDataException yakalama davranışı düzeltildi. Hatalı özel veri paketleri normal ret yoluna düşüyor.

Reconnect sırasında mevcut karşılaşma, aşama ve görünür ortak durum geri geliyor. Dönen oyuncu yalnız kendi özel elini alıyor. Kapalı deste sırası ve rakip özel kart kimlikleri bütün akış boyunca korunmalı. Çalışan sunucuya yeniden bağlanma kabulü mevcut. Dosyadan canlı oturum kurtarma ayrı açık iştir.

Önceden var olan paket sınırları ve bütçeler de korunmalı. Sprint 4 kaydı komut gövdesi için 960 bayt, özel mesaj için 32768 bayt ve monotonik saatli sohbet/emote/komut/çıkış bütçelerini belgeliyor. Yeni genişletmelerde gerçek codec ve testleri denetle.

## 9. Onaylı masa tasarımı ve uygulanan sunum

Ana tasarım referansı production/session-state/munchkin-masa-onayli-referans.png. Sıcak ışık, ahşap masa, zindan hanı atmosferi, okunabilir kartlar ve kısa hamle tepkileri onaylı.

TavernTable.png için özgün han zemini üretildi. Referans PNG tasarım kaydı olarak tutuluyor. Dört deste/ıskarta ikonu verilen mevcut Sprite kaynaklarından baytları korunarak kopyalandı.

### 9.1. Koltuk düzeni

- 3, 4, 5 ve 6 koltuk sırasıyla 120°, 90°, 72° ve 60° eşit açılı dağılıma sahip.
- Yerleşim izleyiciye göre döndürülüyor ve izleyicinin koltuğu altta kalıyor.
- Her koltuğa eşdeğer portre, seviye, el adedi, açık kimlik, kuşanılmış ekipman ve pasif çanta alanı veriliyor.
- Küçük açık kartlar sahibinin alanında duruyor. Alan başlıkları envanteri genişletebiliyor.
- Yarım Kan ve Süper Munchkin kimlik alanında ve uygun kimlik komutuyla sunuluyor.
- Lanet, Hile ve Hamal işaretleri görünür.
- Sıra taşı, portre işareti ve durum metni aktif koltuğu gösteriyor.

### 9.2. El, odak ve açıklamalar

- Özel el altta kısmen örtüşen yelpaze biçiminde.
- Pointer veya klavye odağı kartı yükseltiyor ve kenarını aydınlatıyor.
- Önizleme çizim, Türkçe ad ve tam açıklama sunuyor.
- Büyük kart inceleme görünümü var.
- Açık envanterde de kart ayrıntıları erişilebilir.
- Kalabalık elde odaktaki kartın eylem düğmeleri kartla birlikte yükseliyor.
- 1, 8 ve 20 kartlı el test edildi. Son galeri odaktaki eylem düğmelerinin ekran sınırı içinde kalmasını ölçüyor.

### 9.3. Ortak alanlar ve animasyon

Ortada Kapı, Kapı ıskarta, Hazine ve Hazine ıskarta yığınları bulunuyor. Açık üst ıskarta ve adetler gerçek sunucu durumuna bağlı. Karşılaşma kartı için ayrı merkez alanı var. Güç, yasal karar, ödül, kaçış zarı ve sonuç burada gösteriliyor.

Çekme, kuşanma, bağış, ıskarta ve deste yenilemesi animasyonları sunucu kart hareketlerinden besleniyor. Kısa hareketler oyun durumunu izliyor. Gerçek Windows koşumunda deste tüketip yenileme animasyonunu gözlemleyen ayrı kabul açık.

Masada reddedilen komutlar görünür Türkçe bildirim gösteriyor. NetworkLobbyView içindeki command-error etiketi dört saniye sonra kapanıyor. Son ağ probe’u yetkisiz karar sonrası bu bildirimi de doğruluyor.

### 9.4. Tam ekran kararı

Başlangıç hedefi 1920×1080 FullScreenWindow. ProjectSettings.asset ve player başlangıcındaki Screen.SetResolution davranışı birlikte değerlendirilmeli. İlk exclusive tam ekran denemesi bu ortamda görüntü geçişinde kaldı. Son kabul görünür player pencereleri ve kenarlıksız tam ekranla tamamlandı.

Ekran kayıtlarında screen=1920x1080, fullscreen=True, mode=FullScreenWindow, client=1920x1080, caption=False ve render_texture=false ölçüldü. Yeni bilgisayarda çözünürlük, ekran düzeni ve DPI koşullarını yeniden ölç. Ana menü, lobi ve masayı gerçek Windows buildinde kontrol et.

## 10. Kart verisi ve çizim eşlemesi

Katalog unity-game/Assets/StreamingAssets/Data/Cards/ altında. Yerelleştirme unity-game/Assets/StreamingAssets/Data/Localization/ui_tr.json içinde. Birincil çizimler unity-game/Assets/Art/Cards/Illustrations/ altında ve CardIllustrations kaynağıyla çözülüyor.

Katalog toplam 249 özgün tanım ve 276 fiziksel kopya içeriyor. Temel oyun 147 tanım/168 kopya, Deli Balta 102 tanım/108 kopya. Temel oyun Kapı/Hazine fiziksel adetleri 95/73, Deli Balta için 64/44. Mevcut Bootstrap başlangıcı temel oyun paketini yüklüyor. Manifestteki genişleme varsayılanlarını bu gerçek girişle birlikte değerlendir.

Son pakette iki canavarın special_handler_id alanı bağlandı. cards_base_door.json, catalog_manifest.json ve katalog testlerinin beklenen özetleri buna göre güncellendi.

Son yükleyici katalog özetleri aşağıdadır.

~~~text
Temel oyun
a2d8019ea5f158574f6825c6fec4d69016c2f05ec24f7d1b5e88d7cfca6bd261

Bütün paketler
f237ba9aaf1976fc4d32ca3adfabb229601785158b91a909600e535e95691aee
~~~

249/249 birincil çizimin SHA-256 değeri sağlanan özgün PNG kaynaklarıyla eşleşti. Bu eşleme card-illustration-hashes.json ve PlayMode testiyle belgeleniyor. Kart kimliği, art_asset_id, Türkçe başlık ve açıklama zincirini koru. Görsel taslaktaki örnek kılıç kartı, sayılar ve kurallar oyun içeriğine taşınmamalı. Yeni katalog düzenlemelerinde satır sonu ve manifest özetini yükleyicinin gerçek yöntemine göre doğrula.

## 11. Son test tabanı ve regresyonlar

Güncel kanıt kökü production/qa/evidence/combat-tabletop-20261220-171357/.

| Kontrol | Sonuç | Dosya |
| --- | --- | --- |
| EditMode | 284/284, 0 başarısız, 0 atlanan | EditMode-approved.xml |
| PlayMode | 13/13, 0 başarısız, 0 atlanan | PlayMode-approved.xml |
| Windows build | Success, çıkış 0 | Build-approved.log |

Üç Unity koşumunun süreç ve çıkış JSON kayıtları aynı kökte. Son kaynak dosyalarının onaylı testlerden daha yeni olmadığı verification.json ile denetlendi.

Önceki 266 EditMode ve 11 PlayMode senaryosu karşılaştırıldı. Katalog hash parametresi değişen iki test adı eşleştirildiğinde eksik eski senaryo sıfır. Net artış EditMode için 18, PlayMode için 2.

Yeni veya genişletilmiş regresyonlar aşağıdaki davranışları kapsıyor.

- Gerçek kapıdan savaş, ödülün tek uygulanması ve sonraki tur.
- Kaçış sonucu ve reconnect sonrasında savaş/özel elin korunması.
- Botun yetkili komut dağıtıcısı üzerinden zafer ve kaçışı tamamlaması.
- Savaşçı eşitlik koşulu.
- Salya Sümük ayak ekipmanı kaybı, lanetli ekipman kaybı ve seviye tabanı.
- Salya Sümük’ün Elf koşulu ve Elf kaçış bonusu.
- Tabana Kuvvet Veren Ayakkabı kaçış etkisi ve lanetli durum.
- Desteklenmeyen canavarın görünür kalması ve ödül üretilmemesi.
- Başka oyuncunun savaşında bekleyen cinsiyet cezasının korunması.
- Son kart hareketlerinde kapalı çekim gizliliği.
- Wire codec üzerinden rakip el yüzü sızdıran hareketin reddi.
- Zorunlu seçim sırasında zafer ve kaçış saatinin korunması.
- UI savaş düğmelerinin karşılaşma niyetini taşıması, yelpaze odağı ve tam metin.
- Katalogdaki bütün birincil çizimlerin ve Türkçe metinlerin eşlemesi.

Başlıca test dosyaları SingleMonsterCombatTests.cs, CombatEquipmentChoiceIntegrationTests.cs, CardCatalogLoaderTests.cs ve TabletopViewTests.cs.

## 12. Son bağımsız player kabul koşumları

Aşağıdaki altı approved koşumu son buildle tamamlandı. Toplam 12 player süreci çıkış 0 verdi. Ağ koşumlarında IPv4 loopback üzerinde bir Host ve iki bağımsız Client kullanıldı.

| Dizin | Tohum | Ölçülen sonuç |
| --- | --- | --- |
| network-victory-approved | 32 | Goblin, aktif koltuk 2, güç 4/1, zafer, seviye 1→2, bir hazine, bağış, tur 2/aktif 3 |
| network-escape-approved | 32 | Goblin, ekipmansız güç 1/1, zar 4 + Goblin 1, kaçış başarılı, tur 2/aktif 3 |
| network-footwear-approved | 4478 | Sümük, aktif koltuk 3, Muskalı Takunya, zar 4, kötü sonuç, ayakkabı Hazine ıskartasında, seviye 1, tur 2/aktif 1 |
| local-victory-approved | 12 | Bot 3 zaferden sonra koltuk 1’e devrediyor |
| local-escape-approved | 455 | Bot 2 kaçıştan sonra koltuk 3’e devrediyor |
| gallery-approved | Görsel durumlar | 3/4/5/6 koltuk, iki izleyici, üç envanter bölümü, 1/8/20 kartlı el |

Her ağ koşumunda üç sürecin karşılaşma, sonuç, zar, seviye ve el adedi kayıtları karşılaştırıldı. Yetkisiz koltuk kararı, görünür Türkçe ret, tekrarlı karar, tek ödül ve özel el gizliliği doğrulandı. Zafer/kaçış koşumunda koltuk 2, Sümük koşumunda koltuk 3 savaş sırasında yeniden bağlandı ve aynı özel kart kimliklerini aldı.

Son player loglarında exception/failure örüntüsü taramasında eşleşme bulunmadı. Güncel sonuçlar ilgili host.txt, client1.txt, client2.txt, local.txt, gallery.txt, processes.json, oyun kareleri ve *-display.txt dosyalarında.

Ek EditMode tohumları 2235 ile Elf/Sümük koşulunu, 3134 ile ayakkabı/Goblin kaçış bonusunu ve 12 ile ekipmansız kötü sonuç/seviye tabanını sınar. Tam ayrıntıyı ilgili testten oku.

## 13. Görsel kabulün kapsamı ve fiziksel giriş

Son altı koşum toplam 45 adet 1920×1080 oyun karesi içeriyor. Galeri 19 kare, üç ağ senaryosu toplam 18 kare, iki yerel koşum toplam 8 kare üretti.

Galeri gerçek Windows buildinde çalışıyor. Dolu envanterler herkese açık katalog tanımlarından kurulan görsel test durumları. Koltuk başına üç kimlik, üç kuşanılmış kart ve üç çanta kartı yerleştirildi. Amaç yoğunluğu, eşit alanı, taşmayı ve kart erişimini ölçmek. Ağ ve bot koşumları gerçek MatchServer durumuyla ilerliyor.

UI Toolkit piksel yuvarlaması için koltuk alanı karşılaştırmasında 1,1 piksel eşik kullanıldı. Başlangıçta 345/346 piksel ölçümleri görüldü. Aynı stil ve kart kapasitesi kontrol edildi. hand-20-actions.png ek eylem kontrolünü gösteriyor.

UI probe’ları NavigationSubmit, programatik pointer ve odak olayları ile normal komut geçidini kullanıyor. Windows giriş otomasyonunda ana menüden yerel kuruluma bir tıklama gözlendi. Daha ileri adım öncesinde araç iki kez kullanıcı girdisi algıladığını bildirdi ve otomasyon durduruldu. native-input/result.json bu durumu kaydediyor.

Fiziksel insan klavye/fare kabulü NOT ASSESSED. Canlı Windows deste yenileme animasyonu kabulü de NOT ASSESSED. Deste yenileme motorunun EditMode regresyonu başarılı.

## 14. Korunacak özel eşya kuralları

Kullanıcının açık kararı gereği Cüce kaybında lanetli Büyük eşya kuşanılmış kalır, bonus vermez ve Büyük eşya hakkını doldurur. Diğer uygun aktif Büyük eşyalar mevcut pasif çanta kuralıyla InBackpack bölgesine alınır.

Birden fazla lanetli Büyük eşya için de takılı kalma davranışı korunur. Yeni Büyük eşya takılması limitle doğrulanır. Uygun boş normal yuvalar mevcut kurallarla kullanılabilir.

Cüce kimliğini kaybetmek laneti temizlemez. Laneti kaldıran büyü, ölüm ve hırsızlık mevcut temizleme yollarıdır. Hedefli zorunlu eşya kaybı ıskartaya gönderirken bağlı laneti temizleyen mevcut davranışı kullanır. Bu iki olayın kurallarını koru.

İlgili kaynaklar CharacterEquipmentService.cs, MatchServer karakter/ölüm parçaları, character-equipment.md, CursedThingyBoomerangAndDeathTests.cs ve son savaş testleridir.

## 15. Dosya ve sorumluluk haritası

Ek A tam paket dosya listesini içerir. Başlıca uygulama noktaları aşağıdadır. Bu bölümdeki yollar unity-game/Assets/Scripts/ köküne göredir.

| Alan | Dosyalar ve görev |
| --- | --- |
| Savaş | Feature/Combat/SingleMonsterRules.cs, saf destek/kaçış kuralları |
| Yetki | Application/Match/MatchServer.Combat.cs, karşılaşma/karar/sonuç/ödül/yığın |
| Hareket | Application/Match/MatchServer.Tabletop.cs, olaydan filtrelenmiş son kart hareketleri |
| Bot | Application/Match/MatchServer.LocalBots.cs, ortak komut yolu |
| Maç entegrasyonu | MatchServer.cs, .Turn.cs, .Character.cs, .Death.cs, .Reactions.cs, .Reconnect.cs |
| Zaman | Application/Match/ReactionFifoArbiter.cs, kalan süreyi koruyan resume |
| Ekipman | Core/Character/CharacterEquipmentService.cs, ilgili savaş/ceza entegrasyonu |
| DTO | Foundation/Contracts/CombatState.cs, CardMovementState.cs, ClientViewState.cs, IMatchCommandGateway.cs |
| Wire | Infrastructure/Networking/MatchWireCodec.cs, .Combat.cs, durum sürümü ve sınırlar |
| NGO | NgoMatchCommandGateway.cs, ConnectionApprovalHandler.cs, kimlik ve protokol |
| Başlatma | Bootstrap/NetworkLobbyBootstrap.cs, yerel/ağ saatleri ve ekran |
| Kabul | Bootstrap/NetworkSessionProbe.cs, .Combat.cs, .TabletopAcceptance.cs |
| Masa | Presentation/Tabletop/TabletopView.cs ve Resources/Tabletop.uxml, .uss |
| Görsel | Presentation/Artwork/TableArt.cs, masa zemini/yığın ikonları/kart kaynağı |
| Menü/lobi | Presentation/Lobby/FrontMenuView.cs, NetworkLobbyView.cs, NetworkLobby.uss |

Yeni assembly referansları uygulama, artwork, EditMode ve PlayMode asmdef dosyalarına bağlandı. Assembly sınırlarını ve saf C# alanların Unity bağımsızlığını koru.

## 16. Korunan sahne/prefab özetleri

Son paket öncesi ve sonrası aşağıdaki SHA-256 değerleri eşleşti. Yeni bilgisayarda kullanıcı değişikliklerini değerlendirirken bunları tarihsel taban olarak kullan.

~~~text
unity-game/Assets/Scenes/NetworkLobby.unity
97d55217038842f65616fd62dd2eabf992ff3a4abe34e3afca41173268ef3775

unity-game/Assets/Prefabs/Networking/MatchGateway.prefab
629f88ebcd0e347652a14e4213f32187bd79e6287c8372e41ec12373e9768de6

unity-game/ProjectSettings/EditorBuildSettings.asset
0a0c109c2e88b0a0f2890362729d6b0a1e327c5db224db423e79061953792582
~~~

Build için mevcut NetworkLobbyBuilder.Build girişini kullan. GenerateAndBuild veya sahne/prefab üretimini çağırma. Build kayıtlı sahne üzerinden Windows x64 Mono Development çıktısı üretir ve önceki scripting backend ayarını sonunda geri yükler.

## 17. Yeni bilgisayara taşıma ve betik bağımlılıkları

Projenin Assets, .meta dosyaları, Packages, ProjectSettings, StreamingAssets kataloğu, çizimler, onaylı referans ve üretim/QA kayıtlarının birlikte taşındığını doğrula. Kaynak doğrulaması ve eski kanıt karşılaştırması için ilgili kök veri/çizim klasörlerini ve kural PDF’lerini erişilebilir tut.

Builds/NetworkLobby taşınmışsa çalıştırılabilir dosya, MunchkinPC_Data, MonoBleedingEdge, UnityPlayer.dll ve aynı buildin diğer bağımlılıkları birlikte kullanılmalı. Son build manifesti 397 dosyayı kaydeder. Derlenmiş oyun assembly’leri ve veri dosyalarının bütünlüğünü build-files.json üzerinden değerlendir.

Library, Temp ve yerel makine süreç kimlikleri eski ortamın üretimleridir. Yeni Unity importunun/paket çözümünün sonucunu güncel loglardan doğrula. Sürüm veya paket değişimini yeni bir değişiklik olarak kaydet.

Eski kanıt kökündeki betikler aşağıdadır.

- run-unity.ps1, EditMode/PlayMode/Build çalıştırır.
- run-players.ps1, Network/Local/Gallery çalıştırır ve kendi süreç kimliklerini kaydeder.
- finalize-evidence.py, onaylı altı koşumu ve eski paket manifestlerini denetleyip o paketin toplu JSON kayıtlarını üretir.

PowerShell betiklerinde eski proje yolu ve Unity exe yolu sabit yazılmıştır. run-players.ps1 eski buildin tam yolunu kullanır. Eski run-unity.ps1 aynı RunName için üzerine yazmayı engelleyen genel bir koruma sağlamaz. finalize-evidence.py eski paket adlarına, approved sonuçlarına, 284/13 sayılarına, 45 kareye ve manifest-history-delivery tabanına bağlıdır.

Yeni koşumlar için betiklerin kopyasını yeni kanıt dizinine al, gerçek proje/Unity/build yollarını uyarlayıp doğrula ve benzersiz isimler kullan. Tarihsel kanıt kökünü yeni ortam sonuçlarının hedefi yapma. finalize-evidence.py için yeni test tabanı ve dizin adlarını açıkça uyarlamak gerekir. Eski kanıtı incelemek amacıyla mevcut XML/JSON/log dosyalarını okuyabilirsin.

Python yardımcı manifest denetleyicisi eski ortamda Python 3.12.10 ile çalıştı. Python bu QA yardımcı aracının bağımlılığıdır.

Yeni Windows build kabulünde gerekli Unity lisansı, Windows Build Support, paket erişimi ve uygun GPU/masaüstü oturumu bulunmalı. Eksik bağımlılıkta somut hatayı, denenen düzeltmeyi ve kalan engeli bildir. Eski süreç PID’lerini yeni makinede süreç yönetimi için kullanma.

## 18. Yeniden doğrulama için senaryo komutları

Aşağıdaki komutları yolları uyarlanmış ve yeni kanıt dizinine kopyalanmış betiklerle kullan. RunName değerleri örnektir. Gerçek çalıştırmada benzersiz ad seç. Unity test/build koşumlarını ve player kabullerini sıralı ilerlet.

~~~powershell
& '.\run-unity.ps1' -Mode EditMode -RunName EditMode-newpc-01
& '.\run-unity.ps1' -Mode PlayMode -RunName PlayMode-newpc-01
& '.\run-unity.ps1' -Mode Build -RunName Build-newpc-01

& '.\run-players.ps1' -Mode Network -RunName network-victory-newpc-01 -Scenario victory -Seed 32 -Port 17911
& '.\run-players.ps1' -Mode Network -RunName network-escape-newpc-01 -Scenario escape -Seed 32 -Port 17912
& '.\run-players.ps1' -Mode Network -RunName network-footwear-newpc-01 -Scenario footwear -Seed 4478 -Port 17913

& '.\run-players.ps1' -Mode Local -RunName local-victory-newpc-01 -Scenario victory -Seed 12
& '.\run-players.ps1' -Mode Local -RunName local-escape-newpc-01 -Scenario escape -Seed 455
& '.\run-players.ps1' -Mode Gallery -RunName gallery-newpc-01
~~~

Portları yeni bilgisayarda kullanılabilirliğe göre seç. Runner’ın Host dinleme, player tamamlanma ve timeout davranışını oku. Her koşumun gerçek .txt, .log, .json, görüntü ve ekran ölçümlerini denetle.

Geliştirme probe’larının mevcut komut satırı alanları --mpc-combat-result, --mpc-role, --mpc-case, --mpc-seed, --mpc-port, --mpc-local-combat ve --mpc-acceptance-gallery. Kaynakta debug build koşulları bulunuyor. Yeni kabul düzeni kurarken NetworkSessionProbe içindeki gerçek dalları incele.

## 19. Düzeltilen sorunlar ve sonuçsuz ön denemeler

İlk geliştirme ve kabul iterasyonları kanıt kökünde kendi adlarıyla tutuluyor. Son approved sonuçları değerlendirme tabanıdır.

Düzeltilen sorunlar arasında eksik assembly referansı, katalog testlerinin eski özetleri, UI durum imzasında sayısal oyuncu kimliği, yakalanmayan InvalidDataException, zorunlu seçimde sayaç korunması, başka oyuncunun savaşında ceza tüketimi, kalabalık elde eylem konumu ve masada komut ret bildirimi bulunuyor.

Piksel yuvarlama farkı 1,1 piksel toleransla ele alındı. İlk exclusive fullscreen denemesi görüntü geçişinde kaldı. Gizli player penceresi denemesinde pencere tanıtıcısı sıfır ölçüldü. Son kabul görünür test player’ları ve FullScreenWindow ile yapıldı.

Son player tekrarları bir aşamada otomatik onay incelemesinin kullanım limitine takıldı. Kullanıcı devam istediğinde aynı onay yolu üzerinden yeniden çalıştırıldı ve altı son koşum tamamlandı. Bu geçmiş araç engeli son teslimde çözüldü. Yeni aracın kendi ortam ve izin sonuçlarını güncel olarak değerlendir.

Katalogdaki yinelenen kısıt uyarıları sürüyor. Önceki Effekseer/FixedShader uyarıları için performans kabulü yapılmadı. Yeni ortamda derleme uyarılarını ve oyuncu loglarını ayrıca değerlendir.

## 20. Açık işler ve destek sınırları

### 20.1. Mevcut paket kabulünde açık kontroller

- Fiziksel kullanıcı klavye/fare ile menü, kurulum, el odağı, kart ayrıntısı, savaş kararı, bağış ve tur devri.
- Gerçek Windows buildinde bir desteyi tüketip yenileme animasyonunu ve doğru yığını gözleme.
- Yeni bilgisayarda Unity importu, derleme, ekran ölçüleri ve mevcut davranışın yeniden doğrulanması.

### 20.2. Daha geniş savaş kapsamı

- Yardımcı çağırma, yardım/pazarlık ve rüşvet akışları.
- Çoklu canavar savaşları ve genel kart etkileri.
- Genel pas mutabakatı ve tepki kartlarının uçtan uca kullanımı.
- Kart harcayan sınıf hamleleri.
- Savaş başında özel ekipman seçimi gerektiren etkiler.
- Savaş kaynaklı ölüm/yağmanın genel oynanabilir akışla tamamlanması.
- İki destekli canavar dışındaki katalog handler’larının tek tek uygulanması ve kabulü.

Mevcut çekirdek bazı ilgili mekanizmaları ve testleri içeriyor. Her yeni özellikte çekirdek varlığını, normal UI girişini ve bağımsız ağ kabulünü birlikte denetle. Destekli dar savaşta genel tepki gönderimi açıkça reddediliyor. Sonraki kart etkisi paketinde bu kapının tasarımı ve testleri birlikte ele alınmalı.

### 20.3. Ağ ve tam oyun kilometre taşları

- Relay DTLS/Join Code kurulumu ve gerçek iki bilgisayar bağlantısı.
- Dış ağ koşulları, altı oyuncuda ölçülmüş trafik ve canlı bütçe kabulü.
- Emote ve otomatik aksiyon logunun ilgili story kabulü.
- Takas, ekonomi ve bot kararlarıyla 3–6 oyunculu tam maç.
- Dosyadan canlı maç kurtarma ve Host kaybı sonrası toparlanma.
- Genişletilmiş bot stratejisi ve bütçe ölçümü.

### 20.4. Yayın ve performans kabulü

- Windows IL2CPP Release.
- Unity Project Auditor.
- Hedef donanımda ölçülmüş FPS, kare süresi, bellek ve çizim çağrısı bütçeleri.
- Yeni render/VFX/3D zar çalışmasının kendi kabulü.

project.yaml 60 FPS, 16,67 ms, 50 draw call ve 512 MB hedeflerini kaydediyor. Bunları hedef olarak ele al. Mimari belgelerdeki daha geniş VFX/3D zar/utility AI tasarımlarının uygulama durumunu sahip kaynak ve kanıt üzerinden değerlendir.

## 21. Sprint ve kayıt durumu

Son üretim kaydına göre Foundation/Core 21/26 Complete. Story 4-4 Complete. 2-6 ve 2-7 In Progress. 1-8, 3-6 ve 4-5 Ready. Sprint 4 açık ve resmî QA NOT ASSESSED.

Sprint 4 kapanışından önce açık kabul kapılarını ve story ölçütlerini yeniden değerlendir.

Son yardımcı aşağıdaki kayıtları güncelledi.

- production/qa/combat-tabletop-2026-12-20.md
- production/session-state/next-combat-and-tabletop.md
- production/sprints/sprint-004.md
- production/sprint-status.yaml
- Sprint 4 QA planı, signoff ve smoke dosyaları
- Son kanıt kökündeki dört toplu manifest

Önceki toplu manifestlerin bayt kopyaları manifest-history-delivery/ altında saklandı. dev, candidate, final, delivery, accepted koşumları tarihsel olarak korunuyor. Son dar paket tabanı approved dosyaları ve dizinleridir.

## 22. Yeni araçtan beklediğim ilk çıktı

İlk yanıtında aşağıdakileri kapsayan tek bir durum raporu ver.

1. Bulduğun gerçek proje kökü, Unity sürümü, paket çözümü, kayıtlı sahne ve Git durumu.
2. Bu devirle uyuşan çalışan uygulama ve kaynak noktaları.
3. Eksik taşınan dosyalar veya yeni bilgisayara özgü yollar/bağımlılıklar.
4. Test ve build kanıtlarının tarihleri, kaynakla tutarlılığı ve yeni koşum gereksinimi.
5. Açık kabul kontrolleri ve sonraki geliştirme için önerdiğin ilk sınırlı paket.
6. Değişmesi gereken dosyalar ve kabul planı.

Onaylı mevcut kapsamda ilerlerken uygulama, doğrulama ve QA kaydını birlikte tamamla. Somut bir engelde denediğin yolu ve kalan bağımlılığı açıkça yaz. Benden gelen sonraki yönlendirmeyi bu devirle birlikte uygula.

## Ek A. Son savaş ve masa paketinin tam Unity dosya listesi

Aşağıdaki liste file-scope.json içindeki 66 kaydın yol dökümüdür. Dosya boyutları ve SHA-256 değerleri asıl manifestte bulunur.

~~~text
unity-game/Assets/Scripts/Application/Match/MatchServer.Character.cs
unity-game/Assets/Scripts/Application/Match/MatchServer.Combat.cs
unity-game/Assets/Scripts/Application/Match/MatchServer.Combat.cs.meta
unity-game/Assets/Scripts/Application/Match/MatchServer.Death.cs
unity-game/Assets/Scripts/Application/Match/MatchServer.LocalBots.cs
unity-game/Assets/Scripts/Application/Match/MatchServer.Reactions.cs
unity-game/Assets/Scripts/Application/Match/MatchServer.Reconnect.cs
unity-game/Assets/Scripts/Application/Match/MatchServer.Tabletop.cs
unity-game/Assets/Scripts/Application/Match/MatchServer.Tabletop.cs.meta
unity-game/Assets/Scripts/Application/Match/MatchServer.Turn.cs
unity-game/Assets/Scripts/Application/Match/MatchServer.cs
unity-game/Assets/Scripts/Application/Match/Munchkin.Application.Match.asmdef
unity-game/Assets/Scripts/Application/Match/ReactionFifoArbiter.cs
unity-game/Assets/Scripts/Bootstrap/NetworkLobbyBootstrap.cs
unity-game/Assets/Scripts/Bootstrap/NetworkSessionProbe.Combat.cs
unity-game/Assets/Scripts/Bootstrap/NetworkSessionProbe.Combat.cs.meta
unity-game/Assets/Scripts/Bootstrap/NetworkSessionProbe.TabletopAcceptance.cs
unity-game/Assets/Scripts/Bootstrap/NetworkSessionProbe.TabletopAcceptance.cs.meta
unity-game/Assets/Scripts/Bootstrap/NetworkSessionProbe.cs
unity-game/Assets/Scripts/Core/Character/CharacterEquipmentService.cs
unity-game/Assets/Scripts/Feature.meta
unity-game/Assets/Scripts/Feature/Combat.meta
unity-game/Assets/Scripts/Feature/Combat/Munchkin.Feature.Combat.asmdef
unity-game/Assets/Scripts/Feature/Combat/Munchkin.Feature.Combat.asmdef.meta
unity-game/Assets/Scripts/Feature/Combat/SingleMonsterRules.cs
unity-game/Assets/Scripts/Feature/Combat/SingleMonsterRules.cs.meta
unity-game/Assets/Scripts/Foundation/Contracts/CardMovementState.cs
unity-game/Assets/Scripts/Foundation/Contracts/CardMovementState.cs.meta
unity-game/Assets/Scripts/Foundation/Contracts/ClientViewState.cs
unity-game/Assets/Scripts/Foundation/Contracts/CombatState.cs
unity-game/Assets/Scripts/Foundation/Contracts/CombatState.cs.meta
unity-game/Assets/Scripts/Foundation/Contracts/IMatchCommandGateway.cs
unity-game/Assets/Scripts/Infrastructure/Networking/ConnectionApprovalHandler.cs
unity-game/Assets/Scripts/Infrastructure/Networking/MatchWireCodec.Combat.cs
unity-game/Assets/Scripts/Infrastructure/Networking/MatchWireCodec.Combat.cs.meta
unity-game/Assets/Scripts/Infrastructure/Networking/MatchWireCodec.cs
unity-game/Assets/Scripts/Infrastructure/Networking/NgoMatchCommandGateway.cs
unity-game/Assets/Scripts/Presentation/Artwork/Munchkin.Presentation.Artwork.asmdef
unity-game/Assets/Scripts/Presentation/Artwork/TableArt.cs
unity-game/Assets/Scripts/Presentation/Lobby/FrontMenuView.cs
unity-game/Assets/Scripts/Presentation/Lobby/NetworkLobby.uss
unity-game/Assets/Scripts/Presentation/Lobby/NetworkLobbyView.cs
unity-game/Assets/Scripts/Presentation/Tabletop/Resources/Icon_CardDoor.png
unity-game/Assets/Scripts/Presentation/Tabletop/Resources/Icon_CardDoor.png.meta
unity-game/Assets/Scripts/Presentation/Tabletop/Resources/Icon_CardTreasure.png
unity-game/Assets/Scripts/Presentation/Tabletop/Resources/Icon_CardTreasure.png.meta
unity-game/Assets/Scripts/Presentation/Tabletop/Resources/Icon_Discard_Door.png
unity-game/Assets/Scripts/Presentation/Tabletop/Resources/Icon_Discard_Door.png.meta
unity-game/Assets/Scripts/Presentation/Tabletop/Resources/Icon_Discard_Treasure.png
unity-game/Assets/Scripts/Presentation/Tabletop/Resources/Icon_Discard_Treasure.png.meta
unity-game/Assets/Scripts/Presentation/Tabletop/Resources/Tabletop.uss
unity-game/Assets/Scripts/Presentation/Tabletop/Resources/Tabletop.uxml
unity-game/Assets/Scripts/Presentation/Tabletop/Resources/TavernTable.png
unity-game/Assets/Scripts/Presentation/Tabletop/Resources/TavernTable.png.meta
unity-game/Assets/Scripts/Presentation/Tabletop/TabletopView.cs
unity-game/Assets/StreamingAssets/Data/Cards/cards_base_door.json
unity-game/Assets/StreamingAssets/Data/Cards/catalog_manifest.json
unity-game/Assets/StreamingAssets/Data/Localization/ui_tr.json
unity-game/Assets/Tests/EditMode/Core/CombatEquipmentChoiceIntegrationTests.cs
unity-game/Assets/Tests/EditMode/Foundation/CardCatalogLoaderTests.cs
unity-game/Assets/Tests/EditMode/Match/SingleMonsterCombatTests.cs
unity-game/Assets/Tests/EditMode/Match/SingleMonsterCombatTests.cs.meta
unity-game/Assets/Tests/EditMode/Munchkin.Tests.EditMode.asmdef
unity-game/Assets/Tests/PlayMode/Networking/Munchkin.Tests.PlayMode.Networking.asmdef
unity-game/Assets/Tests/PlayMode/Networking/TabletopViewTests.cs
unity-game/ProjectSettings/ProjectSettings.asset
~~~

## Ek B. Paketle güncellenen üretim kayıtları

~~~text
production/qa/combat-tabletop-2026-12-20.md
production/qa/qa-plan-sprint-004-2026-12-18.md
production/qa/qa-signoff-sprint-004-2026-12-18.md
production/qa/smoke-sprint-004-2026-12-18.md
production/session-state/next-combat-and-tabletop.md
production/sprints/sprint-004.md
production/sprint-status.yaml
~~~

## Ek C. Eklenen testlerin tam adları

Bu adlar verification.json içindeki regresyon karşılaştırmasından alınmıştır. Katalog hash parametresi güncellenen iki mevcut senaryo aynı kayıtta expectedHashNameUpdates alanında tutuluyor.

### EditMode

~~~text
Munchkin.Tests.EditMode.Match.SingleMonsterCombatTests.AnotherPlayersFightDoesNotConsumeAPendingGenderCursePenalty
Munchkin.Tests.EditMode.Match.SingleMonsterCombatTests.EscapeResolvesAndReconnectKeepsCombatAndPrivateCards(32UL)
Munchkin.Tests.EditMode.Match.SingleMonsterCombatTests.EscapeResolvesAndReconnectKeepsCombatAndPrivateCards(455UL)
Munchkin.Tests.EditMode.Match.SingleMonsterCombatTests.EscapeResolvesAndReconnectKeepsCombatAndPrivateCards(12UL)
Munchkin.Tests.EditMode.Match.SingleMonsterCombatTests.LocalBotFinishesSupportedCombatUsingTheCommandDispatcher(12UL,Won)
Munchkin.Tests.EditMode.Match.SingleMonsterCombatTests.LocalBotFinishesSupportedCombatUsingTheCommandDispatcher(455UL,Escaped)
Munchkin.Tests.EditMode.Match.SingleMonsterCombatTests.RealDoorVictoryAwardsOnceAndAdvances(32UL)
Munchkin.Tests.EditMode.Match.SingleMonsterCombatTests.RecentDrawMovementsRevealOnlyTheRecipientsOwnFaces
Munchkin.Tests.EditMode.Match.SingleMonsterCombatTests.RunningBootsContributeTheirStructuredEscapeEffectUnlessCursed(False,3)
Munchkin.Tests.EditMode.Match.SingleMonsterCombatTests.RunningBootsContributeTheirStructuredEscapeEffectUnlessCursed(True,1)
Munchkin.Tests.EditMode.Match.SingleMonsterCombatTests.SlimeDiscardsEquippedFootwearIncludingItsCurse(4478UL,False)
Munchkin.Tests.EditMode.Match.SingleMonsterCombatTests.SlimeDiscardsEquippedFootwearIncludingItsCurse(4478UL,True)
Munchkin.Tests.EditMode.Match.SingleMonsterCombatTests.SlimeReadsItsElfDisadvantageFromTheCatalogAndElfEscapeBonusApplies
Munchkin.Tests.EditMode.Match.SingleMonsterCombatTests.UnsupportedMonsterRemainsVisibleAndNeverAwardsAResult
Munchkin.Tests.EditMode.Match.SingleMonsterCombatTests.WarriorTieIsExplicit(1,1,False,False)
Munchkin.Tests.EditMode.Match.SingleMonsterCombatTests.WarriorTieIsExplicit(1,1,True,True)
Munchkin.Tests.EditMode.Match.SingleMonsterCombatTests.WarriorTieIsExplicit(2,1,False,True)
Munchkin.Tests.EditMode.Match.SingleMonsterCombatTests.WireRejectsAnOpponentHandFaceHiddenInAMovement
~~~

### PlayMode

~~~text
Munchkin.Tests.PlayMode.Networking.TabletopViewTests.CombatButtonsCarryEncounterIntentAndFanFocusShowsFullText
Munchkin.Tests.PlayMode.Networking.TabletopViewTests.EveryCatalogFaceUsesItsPrimaryUnmodifiedIllustrationAndTurkishText
~~~

## Ek D. Kanıt araçları ve sonuç dosyaları

Son paket kanıt kökündeki başlıca dosyalar aşağıdadır. Yeni bilgisayarda kökü göreli konumuyla bul.

~~~text
run-unity.ps1
run-players.ps1
finalize-evidence.py
EditMode-approved.xml
EditMode-approved.log
EditMode-approved-process.json
EditMode-approved-exit.json
PlayMode-approved.xml
PlayMode-approved.log
PlayMode-approved-process.json
PlayMode-approved-exit.json
Build-approved.log
Build-approved-process.json
Build-approved-exit.json
verification.json
acceptance-summary.json
file-scope.json
build-files.json
card-illustration-hashes.json
native-input/result.json
~~~

