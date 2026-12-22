# Seçenek B — Orijinal Kare Envanter Pulları QA Raporu

- **Tarih:** 2026-12-20
- **Motor:** Unity `6000.6.11f1 (34837772f4f8)`
- **Build:** Windows x64 Mono Development (`Munchkin.Bootstrap.Editor.NetworkLobbyBuilder.Build`)
- **Kanıt dizini:** `production/qa/evidence/inventory-tiles-b-20261220/`
- **Sprint 4 resmî QA durumu:** `NOT ASSESSED` (açık)

## Uygulanan Değişiklikler

1. **Orijinal kare pul çerçeveleri (bayt korunarak kopyalandı):**
   - `unity-game/Assets/Scripts/Presentation/Tabletop/Resources/Cards/Frame_CardThumb_Race_Square.png`
   - `unity-game/Assets/Scripts/Presentation/Tabletop/Resources/Cards/Frame_CardThumb_Class_Square.png`
   - `unity-game/Assets/Scripts/Presentation/Tabletop/Resources/Cards/Frame_Item.png`
2. **`TableArt.SquareThumbFrame` (`TableArt.cs`):** Irk/Yarım Kan, Sınıf/Süper Munchkin ve Eşya/diğer kartlar için doğru orijinal kare çerçeveyi döndürür.
3. **`InventoryTile` (`TabletopView.cs`, `Tabletop.uss`):**
   - Koltuk içindeki **Kimlik**, **Kuşanılmış** ve **Çanta** kartları `74×84` kare pul olarak çizilir: üstte büyük net çizim, sağ üstte kırmızı `+N` bonus rozeti (lanetli/Hile/Hamal için sol üst etiket), altta kısa kalın başlık.
   - Çanta kartları `opacity: 0.68` ile pasif olarak ayrılır.
   - **Hover önizlemesi:** Her envanter pulunda `PointerEnterEvent`/`FocusInEvent` ile sağdaki `300×508` tam boy orijinal kart önizlemesi açılır; tıklanınca büyük inceleme penceresi açılır.
   - **Çoklu eşya (10+ kart):** Yatay `ScrollView` fare tekerleğiyle kaydırılır; bölüm başlığına (`Kuşanılmış · 10` gibi) tıklanınca tüm kartlar tam ekran ızgarada açılır.
4. **Düzeltilen CSS özgüllük sorunu:** `.small-card > Button` kuralının `.tile-face` yüksekliğini `15px`'e sıkıştırması giderildi (`.square-tile > .tile-face` ve `.small-card > Button#table_equip`).

## Doğrulama Sonuçları

| Kontrol Türü | Sonuç | Kanıt |
| --- | --- | --- |
| EditMode (otomatik NUnit) | **PASS** — `284/284`, 0 başarısız, 0 atlanan | [EditMode-invb-01.xml](evidence/inventory-tiles-b-20261220/EditMode-invb-01.xml) |
| PlayMode (otomatik NUnit) | **PASS** — `14/14`, 0 başarısız, 0 atlanan | [PlayMode-invb-02.xml](evidence/inventory-tiles-b-20261220/PlayMode-invb-02.xml) |
| Windows Build (`NetworkLobbyBuilder.Build`) | **PASS** — çıkış `0` | [Build-invb-04.log](evidence/inventory-tiles-b-20261220/Build-invb-04.log) |
| Görsel galeri (`gallery-invb-04`) | **PASS** — çıkış `0`, 19 kare | [gallery.txt](evidence/inventory-tiles-b-20261220/gallery-invb-04/gallery.txt) |
| Loopback ağ (`network-victory-invb-04`, port 17964) | **PASS** — 3/3 süreç çıkış `0`, 6 kare | [host.txt](evidence/inventory-tiles-b-20261220/network-victory-invb-04/host.txt) |
| 1080p pencere ve log taraması | **PASS** — `4/4` süreç çıkış `0`, `25/25` PNG `1920x1080 FullScreenWindow`, **0** exception | İlgili koşum dizinleri |
| Fiziksel kullanıcı klavye/fare girişi | **NOT ASSESSED** | İnsan tarafından oynanan test henüz yapılmadı |

## İncelenen Ekran Görüntüleri

- [table-4-viewer-1.png](evidence/inventory-tiles-b-20261220/gallery-invb-04/table-4-viewer-1.png)
- [client1-combat.png](evidence/inventory-tiles-b-20261220/network-victory-invb-04/client1-combat.png)

## Korunan Varlık SHA-256

- `unity-game/Assets/Scenes/NetworkLobby.unity`: **EŞLEŞTİ** (`97d55217...`)
- `unity-game/Assets/Prefabs/Networking/MatchGateway.prefab`: **EŞLEŞTİ** (`629f88eb...`)
- `unity-game/ProjectSettings/EditorBuildSettings.asset`: **EŞLEŞTİ** (`0a0c109c...`)
