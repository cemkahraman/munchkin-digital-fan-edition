# Orijinal Kart Tasarımı, Giriş Ekranı, Avatarlar ve Savaş HUD'u — QA Raporu

- **Tarih:** 2026-12-20
- **Motor:** Unity `6000.6.11f1 (34837772f4f8)`
- **Build:** Windows x64 Mono Development (`Munchkin.Bootstrap.Editor.NetworkLobbyBuilder.Build`)
- **Kanıt dizini:** `production/qa/evidence/visual-cards-menu-combat-20261220/`
- **Sprint 4 resmî QA durumu:** `NOT ASSESSED` (açık)

## Uygulanan Değişiklikler

1. **Orijinal Görsel Assetler (45 PNG, bayt korunarak):**
   - `unity-game/Assets/Scripts/Presentation/Tabletop/Resources/Cards/` (20): `CardFrame_Monster`, `CardFrame_Item`, `CardFrame_Class`, `CardFrame_Race`, `CardFrame_Curse`, `CardFrame_Special`, `CardFrame_MonsterModifier`, `CardFrame_SelectionHighlight`, `CardFrame_Door`, `CardFrame_Treasure` ve 10 kart stat ikonu (`Icon_Strength_Small`, `Icon_Treasures`, `Icon_LevelUp`, `Icon_Gold`, `Icon_Armor`, `Icon_Foot`, `Icon_Helmet`, `icon_Hand`, `Icon_TwoHandedItem`, `Icon_BadStuff`).
   - `unity-game/Assets/Scripts/Presentation/Tabletop/Resources/Combat/` (6): `Icon_Strength`, `Icon_StatBuffArrow`, `Icon_StatDebuffArrow`, `Frame_MonsterInfoBadStuff`, `Frame_MonsterInfoName`, `StrengthGlow`.
   - `unity-game/Assets/Scripts/Presentation/Tabletop/Resources/Avatars/` (6): `BreeHornshield`, `PandolfPocus`, `MorwenGreenfoot`, `OttoOrcington`, `FredFlametoe`, `SallySwording`.
   - `unity-game/Assets/Scripts/Presentation/Tabletop/Resources/Menu/` (13): `backdrop_Splash`, `landingpage_Character_01`, `header_LandingPage`, `btn_LandingPage_01..04`, `btn_Green_Arrow_Up/Over`, `btn_Default_Back_Normal/Highlighted`, `Frame_header_Main`, `Frame_Inputfield_Default`.
2. **Giriş Ekranı ve Menü Teması (`FrontMenuView.cs`, `NetworkLobbyView.cs`, `NetworkLobby.uss`):**
   - Zindan taş duvar arka planı (`backdrop_Splash`), testereli Munchkin karakteri (`landingpage_Character_01`), turuncu kurdele başlık (`MUNCHKIN`), ahşap tahta butonlar (`Yerel Oyun`, `Çevrim İçi Oyun`, `Çık`) ve tüm kurulum/lobi ekranlarında zindan/ahşap/parşömen tema bütünlüğü.
3. **Orijinal Kart Yüzleri, Yelpaze Eğim Uyumu ve Hover Ön İzleme (`TableArt.cs`, `TabletopView.cs`, `Tabletop.uss`, `Tabletop.uxml`):**
   - Kart çerçevesi, sol stat sütunu, 249/249 orijinal çizim, Türkçe başlık ve metin tek kapsayıcı içinde birlikte döner; metin uzunluğuna göre dinamik font ölçeklemesi yapılır.
   - Kapalı Kapı ve Hazine desteleri ile rakip elleri orijinal `CardFrame_Door` ve `CardFrame_Treasure` arka yüzlerini kullanır.
   - Hover/odakta kart düzleşip yükselir, hafifçe büyür (`1.12x`), arkasında altın sarısı parıltı (`CardFrame_SelectionHighlight`) belirir ve sağ altta tam boy orijinal kart çerçeveli ön izleme açılır.
4. **Savaş HUD'u (`TabletopView.cs`, `Tabletop.uxml`, `Tabletop.uss`, `ui_tr.json`):**
   - Solda aktif oyuncunun orijinal avatarı, kırmızı kılıçlı güç kalkanı (`Icon_Strength`), güçlendirme/zayıflatma oku ve net `+N/-N` rozeti (`Sv.N`).
   - Sağda canavar güç kalkanı, temel seviye etiketi (`Seviye N`), güçlendirme/zayıflatma oku ve ödül simgeleri.
   - Kazanan tarafın kalkanında `StrengthGlow` parlaması ve altta `Frame_MonsterInfoBadStuff` şeridi.

## Doğrulama Sonuçları

| Kontrol Türü | Sonuç | Kanıt |
| --- | --- | --- |
| EditMode (otomatik NUnit) | **PASS** — `284/284`, 0 başarısız, 0 atlanan | [EditMode-visual-03.xml](evidence/visual-cards-menu-combat-20261220/EditMode-visual-03.xml) |
| PlayMode (otomatik NUnit) | **PASS** — `14/14`, 0 başarısız, 0 atlanan (`AuthenticCardFramesCombatModifiersAndAvatarsRenderCleanly` eklendi) | [PlayMode-visual-05.xml](evidence/visual-cards-menu-combat-20261220/PlayMode-visual-05.xml) |
| Windows Build (`NetworkLobbyBuilder.Build`) | **PASS** — çıkış `0` | [Build-visual-06.log](evidence/visual-cards-menu-combat-20261220/Build-visual-06.log) |
| Loopback ağ — `victory` (3 süreç, port 17942) | **PASS** — çıkış `0`, 6 kare | [host.txt](evidence/visual-cards-menu-combat-20261220/network-victory-visual-04/host.txt) |
| Loopback ağ — `escape` (3 süreç, port 17932) | **PASS** — çıkış `0`, 6 kare | [host.txt](evidence/visual-cards-menu-combat-20261220/network-escape-visual-02/host.txt) |
| Loopback ağ — `footwear` (3 süreç, port 17933) | **PASS** — çıkış `0`, 6 kare | [host.txt](evidence/visual-cards-menu-combat-20261220/network-footwear-visual-02/host.txt) |
| Yerel bot — `victory` / `escape` | **PASS** — çıkış `0`, 4 + 4 kare | [local-victory](evidence/visual-cards-menu-combat-20261220/local-victory-visual-02/local.txt) · [local-escape](evidence/visual-cards-menu-combat-20261220/local-escape-visual-02/local.txt) |
| Görsel galeri (3/4/5/6 koltuk, 2 izleyici, 1/8/20 kart) | **PASS** — çıkış `0`, 19 kare | [gallery.txt](evidence/visual-cards-menu-combat-20261220/gallery-visual-04/gallery.txt) |
| Programatik UI ve 1080p pencere ölçümleri | **PASS** — `12/12` süreç çıkış `0`, `45/45` PNG `1920x1080 FullScreenWindow`, `caption=False`, `render_texture=false`, **0** exception | Yukarıdaki koşum dizinleri |
| Fiziksel kullanıcı klavye/fare girişi | **NOT ASSESSED** | İnsan tarafından oynanan test henüz yapılmadı |
| Canlı Windows deste yenileme animasyonu | **NOT ASSESSED** | Ayrı canlı kabul koşumu çalıştırılmadı |

## Görsel İnceleme Notları

İlk görsel turda yakalanan 4 nokta düzeltildi ve son buildde yeniden doğrulandı:
1. `MUNCHKIN` başlığının kurdele kıvrımına taşması → `padding-right` ve font boyutu ayarlandı (`local-victory-visual-02/home.png`).
2. `CardFrame_SelectionHighlight.png` dolu beyaz maske olduğu için hover'da kartı örtmesi → kart arkasına alınıp altın sarısı tint verildi (`gallery-visual-04/table-4-viewer-1-hover.png`, `gallery-visual-04/hand-20-actions.png`).
3. `.hover-card` yüzde padding sıkışması → piksel padding ve açık genişlik/yükseklikle düzeltildi.
4. 4/6 koltukta `.combat-info` ve `.encounter` çakışması → `top: 22.5%` ve `top: 36%` ile üst/alt koltuklar arasına temiz yerleştirildi (`gallery-visual-04/table-4-viewer-1.png`).

## Korunan Varlık SHA-256

- `unity-game/Assets/Scenes/NetworkLobby.unity`: **EŞLEŞTİ** (`97d55217...`)
- `unity-game/Assets/Prefabs/Networking/MatchGateway.prefab`: **EŞLEŞTİ** (`629f88eb...`)
- `unity-game/ProjectSettings/EditorBuildSettings.asset`: **EŞLEŞTİ** (`0a0c109c...`)
