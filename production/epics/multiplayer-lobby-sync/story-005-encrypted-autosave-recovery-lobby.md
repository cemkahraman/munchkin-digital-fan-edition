# Story 005: Şifreli Tur-Sonu Otomatik Kayıt (AES-256-CBC + HMAC-SHA256), Eş Çoğaltma & Kurtarma Lobisi

> **Epic**: [Multiplayer & Lobby Sync](EPIC.md)
> **Layer**: Foundation
> **Type**: Integration
> **Status**: Complete
> **Estimate**: L
> **GDD**: design/gdd/multiplayer-lobby-sync.md
> **Requirement**: TR-net-006
> **ADR Governing Implementation**: ADR-0004, ADR-0002
> **ADR Version**: 2026-12-17
> **Manifest Version**: 2026-12-17
> **Engine**: Unity 6000.6.11f1
> **Risk**: HIGH
> **Dependencies**: production/epics/multiplayer-lobby-sync/story-001-matchserver-lobby-state-clock.md, production/epics/card-deck-engine/story-002-modular-card-catalog-loader.md, production/epics/card-deck-engine/story-003-seeded-rng-deck-zone-machine.md

## Context

Listen Server (Host) cihazı turun ortasında düşerse, hiçbir oyuncu kapalı desteleri veya rakiplerin elini okuyamadan en güncel tur sonu kaydından yeni bir oda açıp maça devam edebilmelidir. Her `TurnEnd` anında (savaş/sayaç/duraklatma yokken) değişmez `MatchSnapshot` (`enabled_expansions`, `allow_helper_bailout_escape`, `ExiledFromMatch`, `match_seed`, `SeededRng`, `shuffle_counter`, `ADR-0007` alanları dahil) `GZip` + `AES-256-CBC` + RFC 5869 `HKDF` + `HMACSHA256` ile mühürlenir, tüm bağlı insan eşlere çoğaltılır ve Kurtarma Lobisi akışını besler.

## ADR Decision Summary

- **ADR-0004 (Şifreli Tur-Sonu Otomatik Kayıt & Kurtarma Lobisi):** `70 B` Little-Endian AAD başlığı + `GZip` (`MaxDecompressedSnapshotBytes = 524288`, `<= 65536 B` disk sınırı) + `AES-256-CBC` + RFC 5869 `HKDF` + `HMACSHA256` (`Encrypt-then-MAC`), `RandomNumberGenerator` ile `Salt`/`IV`, `finally` içinde `Array.Clear`, `.NET Standard 2.1` uyumlu `File.Move`/`File.Replace` + `5` denemeli Windows AV geri çekilme (son `3` tur tutulur). Eşler şifre çözmeden `70 B` AAD + `HMAC` doğrulaması yapar. Geri yüklemede `card_catalog_sha256`, `3 <= seats <= 6` ve tam kart korunumu doğrulanır.
- **ADR-0002 (`CustomMessagingManager` Çoğaltma):** Şifreli zarflar (`<= 32768 B`) yalnızca uzak insan eşlere `CustomMessagingManager` (`ReliableFragmentedSequenced`) ile gönderilir (botlar atlanır).

## Control Manifest Rules

- **Serializable PRNG & Authenticated Autosave:** `TurnEnd` anında `MatchSnapshot` şifreli mühürlenir; `link.xml` `Aes`, `HMACSHA256`, `GZipStream` tiplerini korur.
- **Forbidden Approaches:** Düz metin/XOR `.sav` yazmak, `524288 B` sınırı olmadan `GZip` açmak, 3-arg `File.Move(src, dst, true)` veya `System.Security.Cryptography.HKDF` kullanmak (`.NET Standard 2.1`'de yok), `Application.persistentDataPath`'i Main Thread dışında okumak veya yazma ortası `FileStream`'e iptal token'ı geçirmek yasaktır.
- **Performance Guardrails:** Main Thread değişmez kopya `<= 1 ms`, sıkıştırılmış dosya `~3–8 KB` (`<= 65536 B`), Kurtarma başlık taraması `< 5 ms`, `Application.quitting` tahliyesi `<= 2000 ms`.

## Engine Notes

- Unity `6000.6.11f1` `.NET Standard 2.1` (`apiCompatibilityLevel: 6`) nedeniyle `HKDF` RFC 5869 `HMACSHA256` ile `HkdfSha256` içinde uygulanır; `Application.persistentDataPath` yalnızca `Bootstrap` tarafından Main Thread'de bir kez okunup enjekte edilir.

## Acceptance Criteria

1. **`[GDD AC #7 — Tur Sonu Şifreli Kayıt & Sunucu Düşmesi Kurtarması]`:**
   - **GIVEN** `3.` turun sonunda tüm bağlı istemcilere dağıtılmış şifreli/imzalı kayıt paketi varken (`enabled_expansions = [base_game, unnatural_axe]`, `allow_helper_bailout_escape = true` ve `ExiledFromMatch` içinde `1` kart kayıtlıyken) sunucu cihazı kapandığında, **WHEN** başka bir oyuncu bu kayıttan yeni oda + Join Code açıp tüm oyuncular koltuklarına oturup Hazır dediğinde, **THEN** maç `4.` turun başından birebir aynı `enabled_expansions`, `allow_helper_bailout_escape`, `ExiledFromMatch` kutusu, `match_seed`, `SeededRng` durumu, `shuffle_counter`, desteler, eller ve bekleyen takas sözleşmeleriyle devam eder; ayrıca ham kayıt dosyasında düz metin `card_id` bulunmaz, bozulmuş `HMAC` veya `524288 B` üstü GZip paketi reddedilir.

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

## Test Evidence

- `unity-game/Assets/Tests/EditMode/Foundation/EncryptedAutosaveRecoveryTests.cs`

## Files

- **Code:**
  - `unity-game/Assets/Scripts/Foundation/Contracts/ISaveSnapshotCodec.cs`
  - `unity-game/Assets/Scripts/Foundation/Contracts/ISaveRepository.cs`
  - `unity-game/Assets/Scripts/Foundation/Contracts/MatchSnapshot.cs`
  - `unity-game/Assets/Scripts/Foundation/Data/EncryptedSaveSnapshotCodec.cs`
  - `unity-game/Assets/Scripts/Foundation/Data/HkdfSha256.cs`
  - `unity-game/Assets/Scripts/Foundation/Data/AtomicFileSaveRepository.cs`
  - `unity-game/Assets/Scripts/Application/Match/RecoveryLobbyService.cs`
- **Tests:**
  - `unity-game/Assets/Tests/EditMode/Foundation/EncryptedAutosaveRecoveryTests.cs`

## Completion Notes

- Kapanış tarihi 2026-12-18.
- Story 2-5 için toplu uygulama kapanışı ve QA kayıt paketi kullanıcı tarafından onaylandı.

- AC 1 için şifreli snapshot round-trip, rastgele salt/IV, başlık/şifreli gövde/HMAC değişikliğinin reddi, düz metin kart adlarının zarfta bulunmaması ve doğrulanmış GZip bombasında 524288 bayt açılma sınırı doğrulandı.
- Atomik değiştirme, son üç tur rotasyonu, geçici dosya temizliği, bozuk son kayıttan önceki sağlam tura dönüş ve iki repository örneğinden eşzamanlı yazım testleri geçti. Arka plan yazım hatasından sonra aynı snapshot yeniden kaydedilebildi ve sonraki tur kayıtları devam etti.
- Üçüncü tur sonu snapshot dördüncü turun başına geri yüklendi. İlk koltuktan farklı bir insan kurtarma Host’u olabildi. Kart/bölge/sıra, sonraki çekim, paketler, kural bayrağı, Hamal/Hile/geliştirici bağlantıları, seviye, cinsiyet cezası, sürgün ve ölü koltuk durumu doğrulandı. RNG durumları korundu ve dönüşte yeni koltuk token’ları üretildi.
- Kurtarma lobisi bütün insan koltukların Hazır olmasını bekledi. Kayıt çoğaltma callback’i uzak insanları hedefledi, Host ve kalıcı bot alıcılar dışarıda kaldı. Sunucu göndereni, MatchId ve ilerleyen tur kontrolü ile tekrarlanan zarf reddi doğrulandı.
- Bekleyen takas gibi alt sistem verisi IMatchSnapshotParticipant üzerinden değişmez bölüm olarak taşınıyor. Testte bir katılımcı ile round-trip ve eksik veri sahibi reddi doğrulandı. Gerçek takas sistemiyle uçtan uca doğrulama açık.
- 96 kartlık test kurulumunda snapshot kopyası ortalama 0,047020 ms, tek kayıt başlığı listeleme ortalama 0,260915 ms ve çıkış kuyruk tahliyesi 46,257000 ms ölçüldü. Bunlar EditMode test kurulumu ölçümleridir.
- MatchServer.Persistence.cs arka plan kayıt kuyruğunu ve geri yüklemeyi bağladı. Tam restorasyon için DeckState.cs, DeathLootingResolver.cs ve TurnEvents.cs de güncellendi. Snapshot DTO’larının link.xml koruma kayıtları eklendi.
- Gerçek CustomMessagingManager/Relay çoğaltması, yeni oda/Join Code üzerinden kurtarma, Windows Mono/IL2CPP build ve Project Auditor NOT ASSESSED.

- Story test dosyası `unity-game/Assets/Tests/EditMode/Foundation/EncryptedAutosaveRecoveryTests.cs`, sonuç 17/17 PASS.
- Unity 6000.6.11f1 EditMode koşumu 2026-12-18 12.04.47–12.04.49 TRT tarihinde 212/212 başarılı tamamlandı. Önceki 168 test ve yeni 44 test geçti. Başarısız, atlanan ve belirsiz sonuç sayıları 0, Unity çıkış kodu 0.
- Kanıt klasörü `C:/Users/user/AppData/Local/Temp/MunchkinPC-Sprint003-20261218-120441-813/`. NUnit sonuçları `EditMode.xml`, koşum kaydı `Unity.log` dosyasında. Kapanış öncesi kaynak/paket/proje ayarı değişikliği bulunmadığı kontrol edildi.
- Sprint 3 resmî QA sonucu NOT ASSESSED. [QA kapanış raporu](../../qa/qa-signoff-sprint-003-2026-12-18.md) · [Smoke raporu](../../qa/smoke-sprint-003-2026-12-18.md)
