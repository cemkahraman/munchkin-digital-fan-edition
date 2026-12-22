# ADR-0004: Şifreli Tur-Sonu Otomatik Kayıt (Encrypted Autosave) & Host Düşmesinde Toparlanma

## Status
Accepted

## Date
2026-12-16

## Last Verified
2026-12-17

## Decision Makers
Kullanıcı + Antigravity (`unity-specialist` doğrulamalı; `TD-ADR skipped — Solo/Lean mode`)

## Summary
Her `TurnEnd` anında `MatchServer` tarafından alınan değişmez `MatchSnapshot` anlık görüntüsünü `Munchkin.Foundation.Data` içinde `GZip` (`<= 524288 B` açılma tavanı) ve Encrypt-then-MAC (`AES-256-CBC` + `HMACSHA256` üzerinde RFC 5869 `HKDF`) ile `70 B` kimlik doğrulamalı little-endian başlığa sahip ikili zarfa sarar; tek-yazıcılı arka plan kuyruğunda `.NET Standard 2.1`-uyumlu atomik `.tmp → .sav` değişimiyle (`File.Move`/`File.Replace` + Windows kilit tekrarı) diske yazar. Zarf ayrıca `ADR-0002` `CustomMessagingManager` (`ReliableFragmentedSequenced`, `<= 32768 B`) üzerinden tüm uzak insan eşlere çoğaltılır, böylece Listen Server Host düştüğünde herhangi bir eş `InDeck`/`InHand` sızıntısı olmadan Kurtarma Lobisi açıp maçı `Turn N+1` başından temiz şekilde sürdürür.

---

## Engine Compatibility

| Field | Value |
| :--- | :--- |
| **Engine** | `Unity 6000.6.11f1` (`C#`, `.NET Standard 2.1` — `ProjectSettings.asset:683` `apiCompatibilityLevel: 6`, `URP`, `PC`) |
| **Domain** | `Core` (`Save/Load & Security`) |
| **Layer** | `Foundation` |
| **Knowledge Risk** | `MEDIUM` |
| **References Consulted** | `docs/engine-reference/unity/VERSION.md`, `docs/engine-reference/unity/breaking-changes.md`, `docs/engine-reference/unity/deprecated-apis.md`, `docs/engine-reference/unity/current-best-practices.md`, `docs/engine-reference/unity/modules/networking.md`, `docs/registry/architecture.yaml`, `unity-game/ProjectSettings/ProjectSettings.asset` |
| **Post-Cutoff APIs Used** | `UnityEngine.Awaitable` (`Awaitable.MainThreadAsync()`, tek `await`, `destroyCancellationToken` kontrolü), `CustomMessagingManager` (`ReliableFragmentedSequenced`, `<= 32768 B` — `ADR-0002`), `Newtonsoft.Json.dll` (`Munchkin.Foundation.Data` + `link.xml` — `ADR-0003`) |
| **Verification Required** | Paket kurulumu sonrası Unity `6000.6.11f1` **Project Auditor** çalıştırılması; `Awaitable.MainThreadAsync()` imzasının `6000.6.11f1`'de derlenip test edilmesi; Mono ve IL2CPP Windows PC derlemelerinde (Managed Code Stripping açık) `Aes.Create()`, `HMACSHA256`, `GZipStream` ve `MatchSnapshot` DTO'larının (`link.xml`) budanmadığının doğrulanması; `UnityTransport.MaxPayloadSize >= 32768` ve simüle çökme (`.tmp` artığı, Windows dosya kilidi geri çekilmesi, bozulmuş HMAC reddi) kurtarma testi; ilk playtest öncesi `ProjectSettings.asset` içinde `runInBackground = 1`, `companyName` ve `productName` ayarlarının sabitlenmesi |

---

## ADR Dependencies

| Field | Value |
| :--- | :--- |
| **Depends On** | `ADR-0001`, `ADR-0002`, `ADR-0003` *(tümü `Accepted` olmadan uygulanamaz)* |
| **Enables** | `ADR-0007` *(bekleyen `DelayedTrade` kontratı serileştirmesi)*, `ADR-0008` *(Kurtarma Lobisinde gelmeyen koltuklara `TempBotControlled` devri)* |
| **Blocks** | Şifreli otomatik kayıt, Kurtarma Lobisi ve Listen Server Host düşmesi toparlanma hikayeleri *(henüz epic/story oluşturulmadı)* |
| **Ordering Note** | `ADR-0001` → `ADR-0002` & `ADR-0003` kabul edildikten sonra kabul edilebilir; `ADR-0002`'nin `no_live_host_migration_v1` kararını tamamlar ve `UnityTransport.MaxPayloadSize >= 32768` ayarını gerektirir. |

---

## Context

### Problem Statement
`ADR-0002` gereği Munchkin PC v1'de canlı Host Migration yapılmaz; dolayısıyla Listen Server (Host) oyuncunun oyunu çökmesi veya bağlantısının kopması durumunda arkadaş grubunun uzun maçını kaybetmemesi için her tur sonunda güvenilir bir otomatik kayıt ve kurtarma mekanizması şarttır. Ancak bu mekanizma şu üç kritik sorunu aynı anda çözmelidir:
1. **Gizli El & Hile Koruması:** Kayıt dosyaları doğrudan arkadaşların yerel diskine yazılacağından düz JSON veya basit Base64/XOR karartma kullanılırsa herhangi bir oyuncu kendi `.sav` dosyasını açarak kapalı desteleri (`InDeck`) ve diğer oyuncuların elini (`InHand`) okuyabilir veya tur/seviye değerlerini elle değiştirebilir.
2. **`.NET Standard 2.1` & Arka Plan I/O Güvenliği:** `unity-game/ProjectSettings/ProjectSettings.asset:683` üzerinde `apiCompatibilityLevel: 6` (`.NET Standard 2.1`) tanımlıdır; `.NET 5+` API'leri (`File.Move(tmp, sav, true)`, `System.Security.Cryptography.HKDF`, `AesGcm`) derlenmez veya çalışma zamanında kırılır. Ayrıca disk yazımı Ana İş Parçacığını dondurmamalı ve alt-tab'da `runInBackground` yüzünden yarıda kalmamalıdır.
3. **Eş Doğrulaması (Şifre Çözmeden) & GZip Bomb Koruması:** Uzak eşlerin kendi yerel dosyalarını gizlice çözmesine gerek kalmadan sahte/bozuk paketleri elerken `HMAC-SHA256` doğrulayabilmesi ve Kurtarma Lobisinin hangi turun daha güncel olduğunu okuyabilmesi gerekir.

### Constraints
- `unity-game/ProjectSettings/ProjectSettings.asset`: `apiCompatibilityLevel: 6` (`.NET Standard 2.1`); `runInBackground: 0` (oyun sırasında `1` yapılmalıdır); `companyName`/`productName` Windows `%LocalAppData%Low\` yolunu belirler.
- `ADR-0001` / `ADR-0003`: Saf C# oyun çekirdeği (`Contracts`, `Data`) `noEngineReferences: true` kalır; `Newtonsoft.Json` yalnızca `Munchkin.Foundation.Data` içinde izole edilir ve `link.xml` ile korunur; `Application.persistentDataPath` arka plan iş parçacığından **asla** çağrılamaz.
- `ADR-0002`: Ağ dağıtım üst sınırı `max_packet_bytes = 32768` bayttır (`CustomMessagingManager` `ReliableFragmentedSequenced` + `UnityTransport.MaxPayloadSize >= 32768`).
- `multiplayer-lobby-sync.md` (`TR-net-006`) & `game-pillars.md`: Kayıt dosyaları kapalı desteleri ve elleri gizler, tur sonunu otomatik saklar ve Host düşmesinde temiz kurtarma sağlar.

### Requirements
- `TR-net-006 (provisional)`: Şifreli tur-sonu otomatik kayıt (`Encrypted Autosave`) & Host düşmesinde toparlanma.
- Kalıcı durum kapsama: `turn-state-machine.md`, `character-equipment.md` (`pending_next_combat_penalty`, `is_dead_awaiting_respawn`, `item_enhancer`, *Lanetli Zamazingo*, *Hamal*, *Hile*), `card-deck-engine.md` (`match_seed`, PRNG durumu, `32 B` `card_catalog_sha256`, tüm kart bölgeleri sırasıyla) ve `ADR-0007` (`active_trade_contracts[]`, `next_trade_contract_id`, `pending_boomerang_returns[]`, `has_santa_treasure_block`; mekanik `cleansed_from_owner_id` kullanıcı kararıyla kaldırıldı).

---

## Decision

### 1. Katman Ayrımı & Saf C# Kayıt Sözleşmeleri (`ADR-0001` / `ADR-0003` Uyumu)
- **`Munchkin.Foundation.Contracts` (`noEngineReferences: true`):** Değişmez **`MatchSnapshot`**, **`SaveHeaderMetadata`**, **`ISaveSnapshotCodec`** ve **`ISaveRepository`** arayüzlerini barındırır.
- **`Munchkin.Foundation.Data` (`noEngineReferences: true`, `link.xml` korumalı):** Strict `Newtonsoft.Json` wire DTO'larını (`Required.Always` / `Required.AllowNull`, `MissingMemberHandling.Error`, `DateParseHandling.None`, `MaxDepth = 32`), `GZip` + Encrypt-then-MAC kodekini ve enjekte edilen `savesRootPath` dizesiyle çalışan saf C# **`AtomicFileSaveRepository`** sınıfını uygular *(UnityEngine olmadan atomik değişim, bozuk dosya yedeği ve tur rotasyonu doğrudan EditMode'da test edilebilir)*.
- **`Munchkin.Bootstrap`:** Açılışta Ana İş Parçacığında `Application.persistentDataPath` değerini **bir kez** yakalayıp saf `string` (`Path.Combine(persistentDataPath, "Saves")`) olarak enjekte eder; `Munchkin.Infrastructure.Networking` ise `CustomMessagingManager` eş çoğaltmasını ve `Awaitable.MainThreadAsync()` bildirimini yönetir.

### 2. Serileştirilebilir Deterministik PRNG (`Xoshiro256**` / `PCG32`) & `TurnEnd` Anlık Görüntüsü
- **`SeededRng` (`Munchkin.Foundation.Cards`):** `System.Random` iç durumu taşınabilir ve serileştirilebilir olmadığı için `SeededRng` açık `ulong[]` durum kelimeleri ile çağrı sayacını (`PrngStateSnapshot`) dışa açan özel **`Xoshiro256**`** *(veya `PCG32`)* algoritması kullanır.
- **`TurnEnd` Ön-Koşulları (`<= 1 ms` Main Thread Kopyası):** Kayıt **yalnızca** `TurnPhase == TurnEnd` anında, aktif savaş yokken, bekleyen reaksiyon sayacı yokken ve `PausedReconnectWait` aktif değilken alınır. `MatchServer` (`Munchkin.Application.Match`) Ana İş Parçacığında `<= 1 ms` içinde değişmez `MatchSnapshot` nesnesini dondurur:
  - `snapshot_schema_version = 1`, `match_id` (`16 B Guid` → dosya yolunda `matchId.ToString("N")` 32 küçük hex karakteri), `turn_number`, `active_seat_index`, `match_seed`, `PrngStateSnapshot`, `card_catalog_sha256` (`32 B`), `enabled_expansions[]`, `allow_helper_bailout_escape`, tüm kart bölgeleri tam sırasıyla (`InDeck`, `InHand`, `Equipped`, `InBackpack`, `InDiscard`, `ExiledFromMatch`), koltuk bazlı tam karakter/ekipman durumları (`level`, `gender`, `races`, `classes`, *Yarım Kan*/*Süper Munchkin*, *Hamal*, *Hile*, `item_enhancer`, `has_cursed_thingy`, `pending_next_combat_penalty`, `is_dead_awaiting_respawn`, `has_santa_treasure_block`, `PermanentBot`/insan koltuk tipi), `next_trade_contract_id`, `pending_boomerang_returns[]` ve bekleyen `active_trade_contracts[]` (`ADR-0007`).

### 3. Kimlik Doğrulamalı `70 B` İkili Zarf Başlığı, Encrypt-then-MAC & GZip Bomb Koruması
- **İkili Zarf Formatı (Tamamı `BinaryPrimitives` Little-Endian):**
  ```text
  [Magic "MPCS" (4 B)] [FormatVersion (ushort 2 B)] [MatchId (16 B Guid)] [TurnNumber (int32 4 B)]
  [SavedUtcUnixSeconds (int64 8 B)] [Salt (16 B)] [IV (16 B)] [CiphertextLength (int32 4 B)]
  ─────────────────────────────── 70 B Kimlik Doğrulamalı AAD Başlığı ───────────────────────────────
  [Ciphertext (N B)] [HmacSha256 (32 B — 70 B Başlık + Ciphertext üzerinden)]
  ```
  - Bu düz ama HMAC kapsamındaki `70 B` başlık sayesinde uzak eşler zarfı **çözmeden** `HMAC-SHA256` bütünlüğünü, `MatchId == activeMatchId` ve `TurnNumber > lastSavedTurnNumber` koşullarını doğrular; Kurtarma Lobisi ise tüm kayıtları çözmeden hızlıca listeler.
- **`.NET Standard 2.1` Uyumlu Kriptografi (`Aes-256-CBC` + RFC 5869 `HKDF` + `HMACSHA256`):**
  - `Salt` ve `IV` her kayıtta **yalnızca `RandomNumberGenerator`** (`CSPRNG`) ile üretilir.
  - `System.Security.Cryptography.HKDF` `.NET Standard 2.1`'de olmadığı için `HMACSHA256` üzerinde ~20 satırlık **RFC 5869 HKDF-Extract + HKDF-Expand** uygulanarak alan ayrımlı `encKey` (`info = "MPCS-v1-enc" || matchIdBytes`) ve `macKey` (`info = "MPCS-v1-mac" || matchIdBytes`) türetilir.
  - `Aes.Create()` (`Mode = CipherMode.CBC`, `Padding = PaddingMode.PKCS7`, `KeySize = 256`, `BlockSize = 128`) şifreler; ardından `HMACSHA256` zarfı mühürler (**Encrypt-then-MAC**).
  - Çözme öncesinde `HMAC` doğrulaması taşınabilir `[MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]` sabit-zamanlı XOR döngüsüyle yapılır; `finally` bloklarında `Array.Clear(...)` ile `encKey`, `macKey`, `prk` ve düz metin tamponları sıfırlanır; tüm kripto nesneleri `using` ile bırakılır.
- **Boyut & `GZipStream` Decompression Bomb Koruması:**
  - Ön kontrol: Disk dosyası `<= 65536 B`, ağ paketi `<= max_packet_bytes (32768 B)`, `CiphertextLength > 0 && CiphertextLength % 16 == 0` ve tam dosya/paket uzunluğu `== 70 + CiphertextLength + 32`.
  - Açma kontrolü: `GZipStream` `4 KB` parçalarla okunur; açılan JSON boyutu sert **`MaxDecompressedSnapshotBytes = 524288` (`512 KB`)** tavanını aşarsa okuma anında reddedilir (normal `276` kartlık anlık görüntü ~`15–40 KB` düz, ~`3–8 KB` sıkıştırılmış olur).

### 4. `.NET Standard 2.1` Atomik Disk Yazımı, Windows Kilit Koruması & Kapanış
- **Tek-Yazıcılı Arka Plan Kuyruğu:** `SemaphoreSlim(1, 1)` + `Task.Run` tüm sıkıştırma, şifreleme ve disk G/Ç'sini sıraya koyar.
- **`.NET Standard 2.1` Atomik Değişim & Windows Defender Tekrarı:** `File.Move(src, dst, overwrite: true)` `.NET Standard 2.1`'de mevcut değildir; bunun yerine:
  1. `<yol>.tmp` yaz → `fs.Flush(flushToDisk: true)` → stream'i kapat (`using`).
  2. `!File.Exists(sav)` ise 2 parametreli `File.Move(tmp, sav)`; varsa **`File.Replace(tmp, sav, bak, ignoreMetadataErrors: true)`** ardından `.bak` dosyasını sil.
  3. Windows Defender / Search Indexer kaynaklı geçici kilitlere (`IOException` / `UnauthorizedAccessException`) karşı `5` denemeli (`25–400 ms`) geri çekilme (backoff) döngüsü uygula.
- **Yol Güvenliği & Rotasyon:** `Saves/Match_<matchId.ToString("N")>/Turn_<NNNN>.sav` yolu katı hex karakter filtresi + `Path.GetFullPath` kök sınırı denetimiyle korunur. Son **`3` tamamlanan tur** (`N`, `N-1`, `N-2`) tutulur; `turn_(N-3)` yalnızca `turn_N` temiz yer değiştirdikten sonra silinir ve en fazla `20` yakın maç klasörü saklanır (tamamlanmış/kazanılmış maçlar budanır).
- **`Awaitable.MainThreadAsync()`, İptal & Temiz Çıkış:** `Task.Run` tamamlandığında `await Awaitable.MainThreadAsync()` ile Ana İş Parçacığına dönülür; **orta-yazım `FileStream` asla iptal token'ı almaz** (yarım `.tmp` bozulmasını önler), iptal (`destroyCancellationToken.IsCancellationRequested`) ve `activeMatchSessionId` eşleşmesi **Main Thread'e dönüldükten sonra** kontrol edilir. Hatalar canlı maçı durdurmaz (hız sınırlı log + `AutosaveFailedEvent`). `Application.quitting` kuyruğu `<= 2000 ms` içinde boşaltır; açılışta artık `*.tmp` temizlenir ve `turn_N.sav` bozuksa otomatik `turn_(N-1).sav` yedeğine düşülür.

### 5. Eşlere Çoğaltma (`CustomMessagingManager`) & Kurtarma Lobisi (`Recovery Lobby`)
- **Host → Uzak İnsan Eşler (`<= 32768 B`):** Host şifrelenmiş zarfı (`~3–8 KB`) yalnızca bağlı **uzak insan eşlere** (`NetworkManager.ServerClientId` ve AI botlar hariç) `ADR-0002` `CustomMessagingManager.SendNamedMessage(..., NetworkDelivery.ReliableFragmentedSequenced)` ile yollar (`UnityTransport.MaxPayloadSize >= 32768`).
- **Uzak Eş Tarafında Şifre Çözmeden Doğrulama:** Alıcı `senderClientId == NetworkManager.ServerClientId`, `reader.TryBeginRead(...)`, boyut `<= 32768 B`, `MatchId == activeMatchId`, `TurnNumber > lastSavedTurnNumber` ve `HMAC-SHA256` kontrolünü **şifre çözmeden** yapar; kopyalanan `byte[]` baytlarını diske atomik yazar.
- **Host Düşmesinde Toparlanma (`Recovery Lobby`):**
  1. Herhangi bir eş Kurtarma Lobisini açıp kayıtlı turları (yalnızca `70 B` başlıktan okunan `(MatchId, TurnNumber, SavedUtcTime)`) listeler, yeni Host (Relay veya Direct IP) olur ve seçilen kaydı çözer.
  2. **Alan Değişmezleri (`MatchServer` Restore Doğrulaması):** `snapshot_schema_version == 1`, tam `32 B` `card_catalog_sha256` + `enabled_expansions[]` eşleşmesi (uyuşmazlıkta yerelleştirilebilir `ERR_SAVE_CATALOG_MISMATCH`), zarf başlığı `(MatchId, TurnNumber)` == JSON `(match_id, turn_number)`, `3 <= seats <= 6`, kazanan Seviye `10` koltuğu olmaması, geçerli `DelayedTrade` referansları ve **tam kart korunumu** (katalogdaki her fiziksel kart kopyası tüm bölgelerde tam `1` kez yer alır).
  3. **Koltuk Bağlama:** `SeatRegistry` yeni Kurtarma Host'unun `ServerClientId`'sini kendi seçtiği kayıtlı koltuğa bağlar *(Seat 0'a sabitlenmez)*; tüm koltuklar için taze `128-bit` `client_seat_token` üretir (bağlanamayan arkadaşlar oylamayla `TempBotControlled` yapılabilir) ve oyun `Turn N+1` `StartOfTurnPrep` fazından devam eder.

### 6. Dürüst Tehdit Modeli (`security-engineer`)
- Kimlik doğrulamalı şifreleme (`AES-256-CBC + HMAC-SHA256`) yerel `.sav` dosyalarının düz metin okumasını, kapalı deste/el gözetlemeyi ve hex/JSON düzenleme hilelerini tamamen engeller; `%100` çevrimdışı/LAN uyumludur.
- Çevrimdışı herhangi bir eşin Host düşmesinde oyunu devralabilmesi gerektiğinden anahtar malzemesi oyun istemci ikili dosyasında (bölünmüş/karartılmış + kayıt başı `Salt`) bulunur; gelişmiş tersine mühendislik ve hata ayıklayıcı (debugger) saldırılarına karşı tam sunucu-tarafı gizlilik ancak merkezi dedicated sunucu mimarisiyle mümkündür (`ADR-0002` kapsam dışı).

### Architecture Diagram

```text
  [MatchServer (#3 TurnEnd, Main Thread <= 1ms)]
        │ (Savaş yok, sayaç yok) ──► Değişmez MatchSnapshot Kopyası (Xoshiro256** durumu dahil)
        ▼
  [Munchkin.Foundation.Data (Background Task.Run + SemaphoreSlim(1,1))]
        ├── 1. Newtonsoft DTO -> GZipStream -> AES-256-CBC + RFC 5869 HKDF + HMAC-SHA256 (70B AAD)
        ├── 2. .tmp Flush(true) -> File.Move / File.Replace + AV Retry (Son 3 Tur)
        ▼
  [Awaitable.MainThreadAsync() + destroyCancellationToken / activeMatchSessionId kontrolü]
        │
        ├──(Yalnızca Uzak İnsan Eşlere, <= 32768 B)──► [CustomMessagingManager ReliableFragmentedSequenced]
        │                                                       │ Şifre Çözmeden HMAC + TurnNumber Kontrolü
        ▼                                                       ▼
  [Host Çöktü mü?] ──► [Herhangi Bir Eş Kurtarma Lobisi Açar -> En Yüksek Tur .sav -> Yeni Host + Turn N+1]
```

### Key Interfaces

```csharp
// Munchkin.Foundation.Contracts (Saf C# — noEngineReferences: true)
namespace Munchkin.Foundation.Contracts
{
    public readonly struct SaveHeaderMetadata
    {
        public ushort FormatVersion { get; }
        public Guid MatchId { get; }
        public int TurnNumber { get; }
        public long SavedUtcUnixSeconds { get; }
    }

    public interface ISaveSnapshotCodec
    {
        byte[] Seal(in MatchSnapshot snapshot, long savedUtcUnixSeconds);
        bool TryVerifyHeader(ReadOnlySpan<byte> envelope, out SaveHeaderMetadata header);
        MatchSnapshot Unseal(ReadOnlySpan<byte> envelope); // <= 524288 B GZip açılma tavanı uygular
    }

    public interface ISaveRepository
    {
        void CommitAtomic(string matchHexId, int turnNumber, ReadOnlySpan<byte> envelopeBytes);
        IReadOnlyList<SaveHeaderMetadata> ListMatchesAndTurns();
        byte[] ReadEnvelope(string matchHexId, int turnNumber);
        void CleanupOrphanedTempFiles();
    }
}
```

### Implementation Guidelines
1. **`.NET Standard 2.1` Disiplini:** Asla 3 parametreli `File.Move(src, dst, true)` veya `System.Security.Cryptography.HKDF` kullanılmaz; 2 parametreli `File.Move` / `File.Replace` + Windows kilit tekrarı ve `HMACSHA256` üzerinde RFC 5869 `HKDF` uygulanır.
2. **Boyut & `GZipStream` Tavanları:** `MaxDecompressedSnapshotBytes = 524288` (`512 KB`), disk zarf tavanı `65536 B`, ağ paketi tavanı `max_packet_bytes = 32768 B` zorunludur.
3. **Kripto Hijyeni:** `Salt` ve `IV` yalnızca `RandomNumberGenerator` ile üretilir; `encKey`, `macKey`, `prk` ve düz metin tamponları `finally` içinde `Array.Clear` ile sıfırlanır.
4. **`ProjectSettings.asset` & `Awaitable`:** Çok oyunculu PC Listen Server için `runInBackground = 1` ve son `companyName`/`productName` ayarlanmalıdır; `Application.persistentDataPath` arka planda asla okunmaz; orta-yazım diske iptal verilmez.
5. **Serileştirilebilir PRNG:** `SeededRng` asla `System.Random` ile durum saklamaz (`Xoshiro256**`/`PCG32` zorunludur); kurtarmada tam **kart korunumu** ve `card_catalog_sha256` eşleşmesi doğrulanır.

---

## Alternatives Considered

### Alternative 1: Düz (Şifresiz) JSON veya Base64 / XOR Yerel Kayıt
- **Description:** `MatchSnapshot` verisini doğrudan düz JSON ya da basit XOR/Base64 kodlamasıyla diske kaydetmek.
- **Pros:** Kriptografi kodu veya `70 B` ikili zarf gerektirmez; geliştirme sırasında metin editörüyle okunabilir.
- **Cons:** Oyuncular yerel dosyayı açarak kapalı destedeki kart sırasını, rakiplerin elini görebilir veya el/seviye verisini değiştirebilir (`game-pillars.md` ve `multiplayer-lobby-sync.md` ihlali).
- **Rejection Reason:** Gizli el mahremiyeti ve dosya bütünlüğü gereksinimlerini doğrudan ihlal ettiği için reddedildi.

### Alternative 2: Harici Bulut Kayıt (`UGS Cloud Save` / Merkezi Veritabanı)
- **Description:** Her tur sonunda anlık görüntüyü uzak bulut servisine yükleyip Host düştüğünde oradan çekmek.
- **Pros:** Anahtar yönetimi ve yerel `.sav` saklama ihtiyacını azaltır.
- **Cons:** LAN / Direct IP çevrimdışı modunu bozar, harici servis kesintisine ve UGS kota/yetki maliyetine bağımlılık yaratır.
- **Rejection Reason:** Çevrimdışı arkadaş lobisi ve sıfır sunucu maliyeti sütunuyla çeliştiği için reddedildi.

---

## Consequences

### Positive
- Her tur sonunda tüm bağlı arkadaşların diskinde kurcalamaya kapalı, `~3–8 KB` boyutunda doğrulanmış kurtarma noktası bulunur.
- Uzak eşler CPU harcamadan ve gizli kartları çözmeden `70 B` başlık + `HMAC-SHA256` üzerinden paketin özgünlüğünü doğrular.
- Arka plan tek-yazıcılı kuyruk sayesinde `TurnEnd` anında oyun akışı veya ses/animasyon takılmaz.
- Saf C# `ISaveRepository` sayesinde atomik değişim, `.tmp` kurtarma ve bozuk dosya yedeği EditMode'da tamamen test edilebilir.

### Negative
- Listen Server offline kurtarma doğası gereği anahtar istemci ikili dosyasında taşınır (dedicated sunucu seviyesinde debugger koruması sağlamaz).
- `MatchSnapshot` şeması değiştikçe `snapshot_schema_version` artırımı veya göç kuralı gerektirir.

---

## Risks
1. **IL2CPP Stripping (`Aes.Create()`, `HMACSHA256`, `GZipStream`, `MatchSnapshot` DTO'ları):** Release PC derlemesinde tipler budanabilir → **Azaltma:** `link.xml` + IL2CPP Windows PC test kapısı.
2. **Windows Antivirüs / Explorer Geçici Dosya Kilidi:** `.tmp → .sav` sırasında `IOException` fırlayabilir → **Azaltma:** `5` denemeli geri çekilme döngüsü + `turn_(N-1).sav` yedek koruması.
3. **`UnityTransport.MaxPayloadSize` Varsayılanı (`6144 B`):** `~3–8 KB` kayıtları sessizce düşürebilir → **Azaltma:** `ADR-0002` `MaxPayloadSize >= 32768` zorunluluğu ve `65536 B` üst sınırı.
4. **`ProjectSettings.asset` (`runInBackground = 0`)**: Host alt-tab yaparsa `Awaitable.MainThreadAsync()` ve kayıt akışı duraklayabilir → **Azaltma:** İlk playtest öncesi `runInBackground = 1` ayarı.

---

## GDD Requirements Addressed

| GDD System | Requirement | How This ADR Addresses It |
| :--- | :--- | :--- |
| `multiplayer-lobby-sync.md` | `TR-net-006 (provisional)`: Şifreli tur-sonu otomatik kayıt (`Encrypted Autosave`) & Host düşmesinde toparlanma | `TurnEnd` anında `AES-256-CBC + HMAC-SHA256` ikili zarfıyla kayıt alır, `CustomMessagingManager` ile eşlere dağıtır ve Kurtarma Lobisinden `Turn N+1` başlangıcını sağlar |
| `turn-state-machine.md` | `TurnEnd` tetikleyicisi, `match_seed`, `StartOfTurnPrep`, `is_dead_awaiting_respawn` ve bölge sırası | Tüm tur durumu ve `Xoshiro256**`/`PCG32` RNG durumu tam korunumla kaydedilip geri yüklenir |
| `character-equipment.md` & `ADR-0007` | `pending_next_combat_penalty`, `has_santa_treasure_block`, `PermanentBot`/`TempBotControlled`, ekipman/Hamal/Hile/`item_enhancer`, `active_trade_contracts[]`, `next_trade_contract_id`, `pending_boomerang_returns[]` | Koltuk bazlı tam kimlik, ekipman ve takas/ekonomi bayrakları kayıpsız saklanır (`cleansed_from_owner_id` `ADR-0007` ile kaldırıldı) |
| `card-deck-engine.md` | `32 B` `card_catalog_sha256`, `enabled_expansions`, `InDeck`/`InHand`/`Equipped`/`InBackpack`/`InDiscard`/`ExiledFromMatch` dizileri | Katalog hash doğrulaması (`ERR_SAVE_CATALOG_MISMATCH`) ve tüm kart kopyalarının tam korunumu uygulanır |

---

## Performance Implications
- **CPU:** Ana İş Parçacığında yalnızca `<= 1 ms` değişmez snapshot kopyası; JSON + `GZip` + AES/HMAC tamamen arka plan `Task.Run` iş parçacığında yürür.
- **Memory:** `~3–8 KB` çıkış zarfı; okuma tarafında `MaxDecompressedSnapshotBytes = 524288` (`512 KB`) sert tampon tavanı.
- **Load Time:** Kurtarma Lobisinde yalnızca `70 B` başlıklar okunduğundan kayıt listeleme anlıktır (`< 5 ms`).
- **Network:** Tur başına `1` kez `~3–8 KB` veri (`max_packet_bytes = 32768` sınırı içinde, ortalama bant genişliğine ihmal edilebilir etki).

---

## Migration Plan
Yeşil alan (greenfield) projesidir; ilk sprint öncesinde `ProjectSettings.asset` (`runInBackground = 1`, `companyName`, `productName`) güncellenecek ve `SeededRng` başlangıçtan itibaren `Xoshiro256**` / `PCG32` üzerine yazılacaktır.

---

## Validation Criteria
1. **EditMode Birim Testleri (`Munchkin.Tests.EditMode`):** Round-trip şifreleme/çözme, bozulmuş `HMAC` reddi, `> 524288 B` GZip decompression bomb reddi, farklı `MatchId` ile eş doğrulama reddi, eksik `*.tmp` artığı temizliği, `turn_N` bozulduğunda `turn_(N-1)` kurtarma testi ve kart korunumu doğrulaması geçer.
2. **Mono & IL2CPP Windows PC Derleme Testi:** Managed Code Stripping açıkken `Aes.Create()`, `HMACSHA256`, `GZipStream` ve `MatchSnapshot` DTO'ları (`link.xml`) hatasız çalışır; Unity `6000.6.11f1` **Project Auditor** ve `Awaitable.MainThreadAsync()` temiz doğrulanır.
3. **Çoklu Eş Çökme Simülasyonu:** Host aktif maç sırasında sonlandırılır; uzak eş Kurtarma Lobisi ile Seat `1+` kendi koltuğunu bağlayarak `Turn N+1` `StartOfTurnPrep`'ten maçı sürdürür.

---

## Related
- [ADR-0001: Saf C# Çekirdek vs Unity Derleme Sınırları & IDomainEventBus](adr-0001-pure-csharp-core-asmdef-event-bus.md)
- [ADR-0002: NGO 2.x Ağ Yetkisi, Gizli El Filtresi, Unified Relay/Direct IP & RTT FIFO](adr-0002-ngo2-authority-privacy-relay-rtt-fifo.md)
- [ADR-0003: Veri Odaklı Kart Kataloğu, Newtonsoft.Json DTO & Ek Paket Yükleyici](adr-0003-card-catalog-json-newtonsoft-dto-loader.md)
- [Master Architecture v1](architecture.md) · [Architecture Stances Registry](../registry/architecture.yaml)
- [Multiplayer & Lobby Sync GDD](../../design/gdd/multiplayer-lobby-sync.md) · [Turn State Machine GDD](../../design/gdd/turn-state-machine.md)
