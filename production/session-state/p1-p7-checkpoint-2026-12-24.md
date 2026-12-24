# Kayıt noktası — P1–P7 uygulandı

24 Aralık 2026. P1–P4 önce ayrı arşivlendi; kullanıcının isteğiyle P5/P6/P7 paralel uygulandı ve birleştirildi. Bütün kaynaklar diskte. Commit, push veya yayın yapılmadı.

- Son kabul: **495/495 EditMode, 33/33 PlayMode**, Windows Mono Development build, protokol **7**.
- Gerçek host + iki client: Harita/Su Bulma (tohum 199), 60 saniyelik kopma sonrası geçici bot/insan dönüşü (tohum 2), canlı takas regresyonu (tohum 27): bütün roller PASS.
- Son build: `unity-game/Builds/NetworkLobby/MunchkinPC.exe`; yan dosyalarıyla birlikte kullanılmalı.
- [Birleşik rapor ve kapsam sınırları](../qa/p567-integration-2026-12-24.md), [kullanıcı geri bildirim listesi](../qa/player-feedback-backlog-2026-12-23.md).
- Ham kanıt: `production/qa/evidence/p567-20261224/`; takas regresyonu ayrıca `production/qa/evidence/p234-20261224/p567-trade-regression/`.
- Korunan sahne/prefab/build sahne listesi değişmedi. Fiziksel girişle tam maç, ayrı bilgisayar/Relay ve son modalın 720p görsel kabulü yapılmadı. Paket dışı ilk inceleme bulguları açık tutuldu.

Geri dönüş kaydı: `checkpoints/p1-p7-20261224.zip`, takip edilen değişiklikler için `.patch`, bütün arşiv dosyaları için SHA-256 `.manifest.json`. Arşiv git tarafından değişmiş/yeni görülen kaynak/meta/notları göreli yollarıyla saklar; Library, Builds, ham QA kanıtı ve diğer checkpoint arşivleri dahil değildir. Önceki P1–P4 arşivi korunmuştur.

## Sonraki oturum için kullanıcı kararı

Fiziksel kabul bugün yapılmayacak; kullanıcıyla yarın birlikte yürütülecek. [Hazır devam promptu](next-session-physical-test-prompt-tr.md) ve [27 tekil kayıt için fiziksel kabul listesi](../qa/physical-acceptance-next-session-tr.md) kaydedildi. Fiziksel sonuçlar ve gerekli düzeltmeler birlikte değerlendirildikten sonra normal GitHub push, mevcut yayın düzenine uygun güncel Windows paketi ve GitHub'dan temiz indirme/açılış doğrulaması yapılacak. Bugün bu dış işlemler yapılmadı.

Bu devir notlarını da içeren ek arşiv: `checkpoints/p1-p7-handoff-20261224.zip` ve ilgili manifest/patch; ilk P1–P7 arşivi aynen korundu.
