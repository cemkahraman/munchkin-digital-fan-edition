# Yeni Bilgisayar Taban Doğrulaması — 2026-12-20

Unity `6000.6.11f1 (34837772f4f8)`, Windows x64 Mono Development buildi ve kayıtlı `NetworkLobby.unity` sahnesi ile yeni bilgisayarda **kaynak/sahne/prefab değişikliği yapılmadan** taban doğrulaması tamamlandı.

- **Kanıt dizini:** `production/qa/evidence/newpc-baseline-20261220-225100/`
- **Toplu özet:** [newpc-summary.json](evidence/newpc-baseline-20261220-225100/newpc-summary.json)
- **Korunan tarihsel kanıt:** `production/qa/evidence/combat-tabletop-20261220-171357/` (değiştirilmedi)
- **Sprint 4 resmî QA durumu:** `NOT ASSESSED` (açık)

## Sonuç Özeti

| Kontrol türü | Sonuç | Kanıt |
| --- | --- | --- |
| EditMode (otomatik NUnit) | **PASS** — `284/284`, 0 başarısız, 0 atlanan | [EditMode-newpc-02.xml](evidence/newpc-baseline-20261220-225100/EditMode-newpc-02.xml) |
| PlayMode (otomatik NUnit) | **PASS** — `13/13`, 0 başarısız, 0 atlanan | [PlayMode-newpc-01.xml](evidence/newpc-baseline-20261220-225100/PlayMode-newpc-01.xml) |
| Windows Build (`NetworkLobbyBuilder.Build`) | **PASS** — çıkış `0`, önceki `MunchkinPC.exe` SHA-256 ile birebir aynı | [Build-newpc-01.log](evidence/newpc-baseline-20261220-225100/Build-newpc-01.log) |
| Bağımsız loopback ağ — `victory` (tohum 32, port 17911) | **PASS** — 3/3 süreç çıkış `0`, 6 kare | [host.txt](evidence/newpc-baseline-20261220-225100/network-victory-newpc-01/host.txt) |
| Bağımsız loopback ağ — `escape` (tohum 32, port 17912) | **PASS** — 3/3 süreç çıkış `0`, 6 kare | [host.txt](evidence/newpc-baseline-20261220-225100/network-escape-newpc-01/host.txt) |
| Bağımsız loopback ağ — `footwear` (tohum 4478, port 17913) | **PASS** — 3/3 süreç çıkış `0`, 6 kare | [host.txt](evidence/newpc-baseline-20261220-225100/network-footwear-newpc-01/host.txt) |
| Yerel bot — `victory` (tohum 12) | **PASS** — çıkış `0`, 4 kare | [local.txt](evidence/newpc-baseline-20261220-225100/local-victory-newpc-01/local.txt) |
| Yerel bot — `escape` (tohum 455) | **PASS** — çıkış `0`, 4 kare | [local.txt](evidence/newpc-baseline-20261220-225100/local-escape-newpc-01/local.txt) |
| Görsel galeri (3/4/5/6 koltuk, 2 izleyici, 1/8/20 kartlı el) | **PASS** — çıkış `0`, 19 kare (`hand-20-actions.png` mevcut) | [gallery.txt](evidence/newpc-baseline-20261220-225100/gallery-newpc-01/gallery.txt) |
| Oyun içi 1080p görüntü ve pencere ölçümleri | **PASS** — `45/45` PNG `1920x1080`, `FullScreenWindow`, `caption=False`, `render_texture=false` | [newpc-summary.json](evidence/newpc-baseline-20261220-225100/newpc-summary.json) |
| Programatik UI olayları | **PASS** — UI Toolkit `NavigationSubmit` / odak / pointer olayları ve yetkili komut geçidi | Yukarıdaki 6 koşum |
| Player log exception taraması | **PASS** — 12 süreç logunda 0 eşleşme | [newpc-summary.json](evidence/newpc-baseline-20261220-225100/newpc-summary.json) |
| Fiziksel kullanıcı klavye/fare girişi | **NOT ASSESSED** | İnsan tarafından oynanan doğrulama kaydedilmedi |
| Canlı Windows deste yenileme animasyonu | **NOT ASSESSED** | Ayrı canlı kabul koşumu çalıştırılmadı |

## Ölçülen Ağ Konsensüs Sonuçları

| Koşum | Canavar | Güç (Oyuncu/Canavar) | Zar / Kaçış Değ. | Sonuç | Seviye | Tur / Aktif Koltuk |
| --- | --- | --- | --- | --- | --- | --- |
| `network-victory-newpc-01` | `base_lame_goblin` | `4 / 1` | `0 / +1` | `Won` | `2` | `2 / 3` |
| `network-escape-newpc-01` | `base_lame_goblin` | `1 / 1` | `4 / +1` | `Escaped` | `1` | `2 / 3` |
| `network-footwear-newpc-01` | `base_drooling_slime` | `1 / 1` | `4 / 0` | `BadStuff` | `1` | `2 / 1` |

Üç ağ koşumunun her birinde `host`, `client1` ve `client2` süreçlerinde `privacy`, `unauthorized`, `rejection_feedback`, `repeat_decision` ve `reward_once` kontrolleri `PASS` verdi.

## Korunan Varlık SHA-256 Doğrulaması

- `unity-game/Assets/Scenes/NetworkLobby.unity`: `97d55217038842f65616fd62dd2eabf992ff3a4abe34e3afca41173268ef3775` — **EŞLEŞTİ**
- `unity-game/Assets/Prefabs/Networking/MatchGateway.prefab`: `629f88ebcd0e347652a14e4213f32187bd79e6287c8372e41ec12373e9768de6` — **EŞLEŞTİ**
- `unity-game/ProjectSettings/EditorBuildSettings.asset`: `0a0c109c2e88b0a0f2890362729d6b0a1e327c5db224db423e79061953792582` — **EŞLEŞTİ**
- `unity-game/Builds/NetworkLobby/MunchkinPC.exe`: `aa04f67c03a66b96d303f1cc552992987733193633ebd2c04c24d1c6b3898c0d` — **EŞLEŞTİ**

## Ortam Notları

- İlk `EditMode-newpc-01` denemesi sandbox içinde Unity `LicensingClient` IPC kanalına (`LicenseClient-user`) bağlanamadığı için çıkış `199` ile sonlandı; logları korundu. Sonraki Unity EditMode/PlayMode/Build ve player koşumları sandbox dışında çalıştırılarak tamamlandı.
- PowerShell 5.1 uyumu için yeni `run-players.ps1` kopyasında `[ulong]` tipi `[uint64]` olarak düzeltildi.
- `unity-game/Assets/`, `Packages/` ve `ProjectSettings/` altında hiçbir değişiklik yapılmadı.
