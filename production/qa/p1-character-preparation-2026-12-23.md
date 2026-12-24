# P1 — Ortak karakter hazırlığı

23 Aralık 2026. Kullanıcı talebi: “1 ile başla.” Kapsam: [oyuncu listesi U-01/U-28](player-feedback-backlog-2026-12-23.md).

## Sonuç

Kartlar dağıtıldıktan sonra ilk turdan önce ortak **Karakter hazırlığı** evresi var. Bütün oyuncular aynı anda kendi ırk/sınıf/ekipman kartlarını oynayabilir. Herkesin hazırlık onayı tamamlanınca mevcut kuralla seçilmiş ilk oyuncunun 1. turu başlar.

- Lobi hazır onayı ile kartlar görüldükten sonraki hazırlık onayı ayrıldı.
- Her koltukta hazır/hazırlanıyor durumu ve üstte hazır oyuncu sayısı gösteriliyor.
- Oyuncu hazır onayını geri alabilir. Kabul edilen karakter/ekipman değişikliği yalnız o oyuncunun hazırlık onayını kaldırır; başarısız komut veya sohbet onayı kaldırmaz.
- Hazırlık sırasında kimsenin aktif turu yok. Kapı, savaş, tur sonu, satış, lanet ve takas komutları bu evrede sunucuda kapalı.
- Kimlik, kuşanma, çanta, ek kart ilişkileri ve pasif unvan karakter kurma işlemleri açık. Mevcut eşya kullanım ve el sınırı kuralları korunuyor.
- Botlar kendi kimlik ve kullanabildikleri ekipmanlarını hazırlayıp onay verir; insanı bekler. İlk hazırlık bot sürücüsü yerel ve host yollarında çalışır.
- Kopma hazırlığı duraklatır; aynı koltuğa dönen oyuncunun hazırlık onayı korunur.
- Yeni evreyi anlamayan eski istemcilerin bağlanmaması için bağlantı ve istemci durum protokolü **5** oldu. Ağdaki herkes güncel buildi kullanmalı.

## Değişiklik alanı

| Alan | Dosyalar / amaç |
| --- | --- |
| Sunucu | Yeni `Application/Match/MatchServer.Preparation.cs`: ayrı hazır kümesi, komut sınırı, tüm koltuklar hazır kontrolü ve bot hazırlığı. `MatchServer.cs`, `.Reconnect`, `.LocalBots`, `.Paket3` entegrasyonu. |
| Tur ve karakter | `CardEnums`, `TurnStateMachine`, `TurnPhaseTransitionTable`, `CharacterActionContext`, `CardDeckEngine`: hazırlık evresi ve sıra dışındaki sahibin karakter işlemleri. Alt seviye tur motorunun hazırlıksız başlatma seçeneği mevcut kural testleri için korundu; gerçek `MatchServer.TryStart` her zaman hazırlıkla başlar. |
| UI | `TabletopView`: hazırlık kart eylemleri, hazır düğmesi/sayaç, koltuk durumları, aktif tur işaretini gizleme, hazır değişikliklerinde yeniden çizim. Türkçe metinler `ui_tr.json` içinde. Hazır etiketi sabit yüksekliğe sığması için mevcut istatistik satırında. |
| Ağ | `NgoMatchCommandGateway`: host üzerinde başlangıç bot hazırlığı. `ConnectionApprovalHandler` ve `MatchWireCodec`: protokol sürümü 5. Hazırlık hazır bilgisi mevcut koltuk hazır alanında taşınıyor. |
| Testler | 7 yeni hazırlık EditMode vakası ve 1 yeni UI PlayMode vakası. Önceden doğrudan oynanabilir tur isteyen 28 test dosyasının başlangıç yardımcıları `TryStartPrepared` ile yeni onayı açıkça tamamlıyor. Bir eski olay-sırası beklentisine hazırlık olayı eklendi. |
| Geliştirme kabulü | Mevcut ağ/yerel probları hazırlık düğmesini kullanıyor. Yeni `NetworkSessionProbe.Preparation.cs`, 3/6 koltuklu normal yerel oturumda dağıtım → bot hazırlığı → insan hazır → ilk tur zincirini denetliyor. Bu prob yalnız açık Development argümanıyla çalışır. |

Sahne/prefab yeniden üretilmedi. `NetworkLobby.unity`, `MatchGateway.prefab`, `EditorBuildSettings.asset` için build öncesi/sonrası dosya hash'leri eşleşti. Kaynaklar commit/push edilmedi; yayın yapılmadı.

## Doğrulama

Kanıt kökü: `production/qa/evidence/p1-preparation-20261223/` (yerel, gitignore kapsamında).

| Kontrol | Sonuç | Kanıt |
| --- | --- | --- |
| Tam EditMode | **403/403 PASS**, 0 başarısız/atlanan; 7 yeni hazırlık vakası dahil | [editmode-05.xml](evidence/p1-preparation-20261223/editmode-05.xml) |
| Son UI ile tam PlayMode | **26/26 PASS**, 0 başarısız/atlanan | [playmode-02.xml](evidence/p1-preparation-20261223/playmode-02.xml) |
| Son Windows x64 Mono Development build | **PASS**, Unity çıkış 0; kayıtlı sahneden | [build-final.log](evidence/p1-preparation-20261223/build-final.log) |
| Yerel, 1 insan + 2 bot | **PASS**, süreç çıkış 0; ilk dağıtım, gizlilik, bot onayları, insanı bekleme, ilk tur | [local-3-final/result.txt](evidence/p1-preparation-20261223/local-3-final/result.txt) |
| Yerel, 1 insan + 5 bot | **PASS**, süreç çıkış 0; 5/6 hazırken ilk tur kapalı, insan onayıyla açılıyor | [local-6-final/result.txt](evidence/p1-preparation-20261223/local-6-final/result.txt) |
| Direct IP loopback, 1 host + 2 bağımsız client | **PASS**, 3 süreç çıkış 0; herkesin hazırlık onayı, özel el, heartbeat ve tam ilk tur | [host](evidence/p1-preparation-20261223/network-final/host.txt), [client1](evidence/p1-preparation-20261223/network-final/client1.txt), [client2](evidence/p1-preparation-20261223/network-final/client2.txt) |
| Ağ tur tutarlılığı | Üç süreç de tur 2, ilk koltuk 2, sonraki aktif koltuk 3 bildirdi; özel el 8 ve privacy PASS | Yukarıdaki üç sonuç dosyası |
| Son çalışma logları | Yerel 2 + ağ 3 logunda `NullReferenceException`, `InvalidOperationException`, `ArgumentException`, `Assertion failed`, `Unhandled Exception` eşleşmesi **0** | `local-*-final/player.log`, `network-final/*.log` |
| Korunan varlıklar | **3/3 hash eşleşti** | [önce/sonra](evidence/p1-preparation-20261223/protected-assets-after-build.json) |
| Görsel inceleme | Son 6 koltuklu 5/6 hazır UI render'ı incelendi; başlık taşması giderildi. Son ilk-tur render'ı da incelendi. | [hazırlık](evidence/p1-preparation-20261223/local-6-final/waiting-for-human.png), [ilk tur](evidence/p1-preparation-20261223/local-6-final/first-turn.png) |
| Fiziksel kullanıcı girişi / görünür masaüstü kabulü | **NOT ASSESSED** | UI olayları programatik gönderildi. |

EditMode vakaları; 3/6 insanın ayrı onayı, başlangıç elinin gizliliği, erken Kapı/tur sonu reddi, aktif olmayan koltuğun karakter işlemi, onay geri alma, kabul edilen değişiklikte yalnız sahibinin onayının kalkması, başkasının eşyasıyla işlem reddi, durum paketinin dönüşümü, bot hazırlığı ve kopma/geri dönüşü kapsıyor.

### Görsel kanıtın sınırı

Son yerel görüntüler gerçek çalışan oyunun mevcut UI ağacının **1920×1080 ekran dışı render hedefinden** alındı. Görünür Windows masaüstü ekran görüntüsü veya fiziksel girdi kabulü değildir. Sonuç dosyaları bunu `visual=offscreen_UI_1920x1080` ve `input=programmatic_UI` olarak işaretliyor.

İlk gizli pencere denemelerinde native pencere alanı 0×0 ve görüntü siyah olduğu için o koşumlar başarısız bırakıldı (`local-3`, `local-6`). Bunlar PASS kanıtı olarak kullanılmadı. İlk sandbox EditMode denemesi lisans IPC erişiminde takıldı; yalnız o denemeye ait batch süreç doğrulanarak durduruldu ve lisans erişimiyle yeniden çalıştırıldı. Derleme/test düzeltmelerinden önceki başarısız loglar tanı amacıyla saklandı. Sonuç tablosunda yalnız son başarılı koşumlar esas alındı.

## Denenecek yerel build

`unity-game/Builds/NetworkLobby/MunchkinPC.exe`

EXE'nin yanındaki `MunchkinPC_Data`, `UnityPlayer.dll`, Mono ve diğer build bağımlılıkları birlikte kullanılmalı. Güncel oyun kodunun hash'leri [build-assembly-hashes.json](evidence/p1-preparation-20261223/build-assembly-hashes.json) içinde; Unity'nin küçük EXE başlatıcısı kod değişince tek başına değişmeyebilir.

Manuel kabul: 3 veya 6 kişilik yerel oyun kur → dağıtımdan sonra karakterini hazırla → botların hazır olduğunu gör → hazır ver → ilk tur başlasın. Ağda aynı build ile üç oyuncu bağlan → herkes ayrı hazırlık onayı versin → yalnız son onay ilk turu açsın. Hazır verdikten sonra son oyuncu henüz hazır değilken ekipman değiştirip kendi onayının kalktığı da denenebilir.

## Kalan kapsam

P1 uygulaması ve yukarıdaki otomatik kabul tamamlandı. P2–P7 işleri bu pakette tamamlanmış sayılmıyor. Özellikle Şövalye başlığı, Hile'nin eldeki hedefleri, canlı cinsiyet ve takas/kaçış kural düzeltmeleri ayrı paketlerde. Farklı bilgisayarlar arası ağ, 6 insanlı ağ oturumu, Relay, tam maç ve fiziksel kullanıcı girişi bu pakette değerlendirilmedi.
