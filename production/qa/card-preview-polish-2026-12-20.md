# Kart Önizleme Düzeltmeleri ve Birebir Munchkin Kart Cilası — QA Raporu

- **Tarih:** 2026-12-20
- **Motor:** Unity `6000.6.11f1 (34837772f4f8)`
- **Build:** Windows x64 Mono Development (`Munchkin.Bootstrap.Editor.NetworkLobbyBuilder.Build`)
- **Kanıt dizini:** `production/qa/evidence/card-preview-polish-20261220/`
- **Sprint 4 resmî QA durumu:** `NOT ASSESSED` (açık)

## Uygulanan Düzeltmeler

1. **Eksik orijinal varlıklar (bayt korunarak kopyalandı):**
   - `unity-game/Assets/Scripts/Presentation/Tabletop/Resources/Cards/icon_LevelCard.png` (canavar seviye kutusu)
   - `unity-game/Assets/Scripts/Presentation/Tabletop/Resources/Fonts/CaslonAntique-Bold.ttf` (`çğıİöşüÇĞÖŞÜ` tam Türkçe karakter desteği doğrulandı)
2. **Birebir `666×1130` kart geometrisi (`Tabletop.uss`, `TabletopView.cs`):**
   - Gerçek `CardFrame_Monster.png` piksel ölçümlerine göre (`top inner: 9.0%`, `divider: 52.9%–58.4%`, `bottom inner: 97.5%`, `left strip: 10.8%–26.6%`) tüm kart boyutlarında üst çizim ve alt açıklama alanları ayırıcı çubuğa değmeden hizalandı.
   - Sol stat şeridinde canavar seviyesi `icon_LevelCard` içinde ortalı beyaz sayı, ekipman bonusu `Icon_Strength_Small` kalkanı içinde ortalı beyaz `+N` olarak gösterildi.
   - Kart başlıkları ve ana menü/kurulum kurdele başlıkları `CaslonAntique-Bold` fontuna bağlandı.
3. **Kart önizleme hatalarının düzeltilmesi (`TabletopView.cs`, `Tabletop.uss`):**
   - Fan kartlarında hover dinleyicileri yalnızca `row` üzerinde bırakıldı; fare kart yüzünden eylem butonlarına inerken önizlemenin titreyip kapanması giderildi.
   - Sağdaki hover önizlemesi (`.hover-card`, `300×508`) birebir `666:1130` oranında, piksel padding ve dinamik açıklama fontuyla yenilendi.
   - Tıklanarak açılan büyük kart inceleme penceresi (`.detail-card-frame`, `410×695`) aynı orijinal kart çerçevesi düzenine geçirildi ve `Kapat` butonu çerçevenin altına alındı (`#detail` içindeki ilk `<Image>` sözleşmesi korundu).

## Doğrulama Sonuçları

| Kontrol Türü | Sonuç | Kanıt |
| --- | --- | --- |
| EditMode (otomatik NUnit) | **PASS** — `284/284`, 0 başarısız, 0 atlanan | [EditMode-preview-01.xml](evidence/card-preview-polish-20261220/EditMode-preview-01.xml) |
| PlayMode (otomatik NUnit) | **PASS** — `14/14`, 0 başarısız, 0 atlanan | [PlayMode-preview-01.xml](evidence/card-preview-polish-20261220/PlayMode-preview-01.xml) |
| Windows Build (`NetworkLobbyBuilder.Build`) | **PASS** — çıkış `0` | [Build-preview-01.log](evidence/card-preview-polish-20261220/Build-preview-01.log) |
| Görsel galeri (`gallery-preview-01`) | **PASS** — çıkış `0`, 19 kare | [gallery.txt](evidence/card-preview-polish-20261220/gallery-preview-01/gallery.txt) |
| Loopback ağ (`network-victory-preview-01`, port 17951) | **PASS** — 3/3 süreç çıkış `0`, 6 kare | [host.txt](evidence/card-preview-polish-20261220/network-victory-preview-01/host.txt) |
| Yerel bot (`local-victory-preview-01`) | **PASS** — çıkış `0`, 4 kare | [local.txt](evidence/card-preview-polish-20261220/local-victory-preview-01/local.txt) |
| 1080p pencere ve log taraması | **PASS** — `5/5` süreç çıkış `0`, `29/29` PNG `1920x1080 FullScreenWindow`, `caption=False`, `render_texture=false`, **0** exception | İlgili koşum dizinleri |
| Fiziksel kullanıcı klavye/fare girişi | **NOT ASSESSED** | İnsan tarafından oynanan test henüz yapılmadı |
| Canlı Windows deste yenileme animasyonu | **NOT ASSESSED** | Ayrı canlı kabul koşumu çalıştırılmadı |

## İncelenen Ekran Görüntüleri

- [table-4-viewer-1-hover.png](evidence/card-preview-polish-20261220/gallery-preview-01/table-4-viewer-1-hover.png)
- [hand-20-actions.png](evidence/card-preview-polish-20261220/gallery-preview-01/hand-20-actions.png)
- [client1-combat.png](evidence/card-preview-polish-20261220/network-victory-preview-01/client1-combat.png)
- [home.png](evidence/card-preview-polish-20261220/local-victory-preview-01/home.png)

## Korunan Varlık SHA-256

- `unity-game/Assets/Scenes/NetworkLobby.unity`: **EŞLEŞTİ** (`97d55217...`)
- `unity-game/Assets/Prefabs/Networking/MatchGateway.prefab`: **EŞLEŞTİ** (`629f88eb...`)
- `unity-game/ProjectSettings/EditorBuildSettings.asset`: **EŞLEŞTİ** (`0a0c109c...`)
