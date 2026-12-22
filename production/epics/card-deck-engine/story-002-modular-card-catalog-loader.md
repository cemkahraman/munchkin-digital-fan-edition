# Story 002: Modüler JSON Kart Katalog Yükleyici, Manifest SHA-256 & Görsel Anahtar Sözleşmesi

> **Epic**: [Card & Deck Data Engine](EPIC.md)
> **Layer**: Foundation
> **Type**: Logic
> **Status**: Complete
> **Last Updated**: 2026-12-18
> **Estimate**: L
> **GDD**: design/gdd/card-deck-engine.md
> **Requirement**: TR-card-001, TR-card-005
> **ADR Governing Implementation**: ADR-0003, ADR-0005
> **ADR Version**: 2026-12-17
> **Manifest Version**: 2026-12-17
> **Engine**: Unity 6000.6.11f1
> **Risk**: HIGH
> **Dependencies**: production/epics/card-deck-engine/story-001-contracts-asmdef-event-bus.md

## Context

Munchkin PC'deki tüm `276` kart (`base_game`: `73` Hazine + `95` Kapı = `168`; opsiyonel `unnatural_axe` / *Deli Balta*: `44` Hazine + `64` Kapı = `108`) `StreamingAssets/Data/Cards/` altındaki `snake_case` JSON dosyalarından yüklenir. Bu story, `Newtonsoft.Json` bağımlılığını `Munchkin.Foundation.Data` içinde izole eden sıkı DTO doğrulama yükleyicisini, `Data/Cards` köküne sabitli path-traversal korumalı `ICatalogFileProvider` sözleşmesini, dosya başı + çerçeveli `IncrementalHash` `32 B` `card_catalog_sha256` bütünlük kontrolünü, `link.xml` IL2CPP korumasını ve `Resources.Load()` yasağına uygun `ICardArtProvider` görsel anahtar sözleşmesini uygular.

## ADR Decision Summary

- **ADR-0003 (Modüler Kart Kataloğu JSON Yükleyici & SHA-256):** `Newtonsoft.Json.dll` yalnızca `Munchkin.Foundation.Data` içinde bağlanır; `Required.Always`/`Required.AllowNull`, `MissingMemberHandling.Error`, `DateParseHandling.None`, `FloatParseHandling.Double`, `MaxDepth = 32`, `CultureInfo.InvariantCulture` ve `StringComparer.Ordinal` enum eşleme tabloları zorunludur. `JToken` dışarı sızmaz (`EffectValue` dönüşümü). Her dosya BOM/CRLF-normalleştirilmiş `sha256` ile doğrulanır ve `IncrementalHash.CreateHash(HashAlgorithmName.SHA256)` ile `32 B` çerçeveli özet üretilir. `unity-game/Assets/Scripts/Foundation/Data/link.xml` DTO'ları ve kripto tiplerini korur.
- **ADR-0005 (`ICardArtProvider` Görsel Anahtar Sözleşmesi):** Uzantısız `art_asset_id` / `art_asset_variants[]` anahtarları `ICardArtProvider` arayüzüyle sunulur; `Resources.Load()` kesinlikle yasaktır.

## Control Manifest Rules

- **Strict `Newtonsoft.Json` Boundary & `.NET Standard 2.1` Models:** `Newtonsoft.Json.dll` (`overrideReferences: true`) `Munchkin.Foundation.Data` içinde izole edilmeli; `Enum.TryParse(..., ignoreCase: true)` ve `IReadOnlySet<T>` kullanılmamalıdır.
- **Root-Pinned File Providers:** `ICatalogFileProvider` yalnızca `Data/Cards` köküne sabitlenmeli, `Path.IsPathRooted` ve `..` geçişlerini reddetmelidir; `Data/Localization` veya `Data/AI` için yeniden kullanılmamalıdır.
- **Validated Card Art:** `art_asset_id` / `art_asset_variants[]` yalnızca `ICardArtProvider` sözleşmesiyle çözülür (`Resources.Load()` yasak).
- **Performance Guardrails:** Card Catalog Loader başlangıç yüklemesi `< 20 ms` (`~350–400 KB`), maç sırasında JSON ayrıştırma `0 ms` / `0 B` olmalıdır.

## Engine Notes

- Unity `6000.6.11f1` IL2CPP Managed Code Stripping koruması için `unity-game/Assets/Scripts/Foundation/Data/link.xml` içinde `<assembly fullname="Munchkin.Foundation.Data" preserve="all"/>` (DTO'lar parametresiz yapıcı + somut `T[]`/`List<T>` kullanır) ve `ADR-0004` kripto tipleri korunmalıdır.
- `base_kneepads_of_allure` kaydındaki `['cleric', 'cleric']` gibi olası tekrarlar `HashSet<string>(StringComparer.Ordinal)` ile tekilleştirilip tek satırlık yapısal uyarı günlüğe yazılır.

## Acceptance Criteria

1. **`[GDD AC #1 — Modüler Katalog Doğrulaması (Temel + Deli Balta)]`:**
   - **GIVEN** `73` Hazine + `95` Kapı (`168` Temel Oyun kartı) ile `44` Hazine + `64` Kapı (`108` Deli Balta kartı — toplam `276` kart) içeren geçerli `snake_case` JSON kataloğu, **WHEN** **Tarafsız Kural Motoru (`MatchServer`)** kataloğu yalnızca `base_game` ve `base_game + unnatural_axe` seçimleriyle yüklediğinde, **THEN** her iki paket konfigürasyonu da sıfır hata ile yüklenir (`168` ve `276` kart kopyası, her kartta `expansion_id`, `art_asset_id` ve `art_asset_variants.Length == copy_count` dolu); bozuk JSON, bilinmeyen alan (`MissingMemberHandling.Error`), mükerrer `card_id` (`StringComparer.Ordinal`), `unique_definitions`/`total_copies` uyuşmazlığı veya eksik zorunlu alan varsa maç başlatılmaz (*fail-fast*).
2. **Path-Traversal Koruması, Manifest `SHA-256` & Görsel Anahtar Sözleşmesi (`TR-card-001`, `TR-card-005`):**
   - **GIVEN** `ICatalogFileProvider`, `catalog_manifest.json` (`schema_version == 1`) ve `ICardArtProvider` sözleşmeleri varken, **WHEN** mutlak yol veya `..` geçişi verilip okuma istendiğinde, dosya `sha256` özeti değiştirildiğinde veya farklı paket kombinasyonları için `CatalogSha256` hesaplandığında, **THEN** path-traversal anında reddedilir, `sha256` uyuşmazlığı doğrulamada yakalanır, `CatalogSha256` deterministik `32 B` çerçeveli özet üretir ve `art_asset_id` anahtarları `Resources.Load()` olmadan `ICardArtProvider` üzerinden tanımlanır.

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

## Test Evidence

- `unity-game/Assets/Tests/EditMode/Foundation/CardCatalogLoaderTests.cs`

## Files

- **Code:**
  - `unity-game/Assets/Scripts/Foundation/Data/CatalogFileProvider.cs`
  - `unity-game/Assets/Scripts/Foundation/Contracts/ICatalogFileProvider.cs`
  - `unity-game/Assets/Scripts/Foundation/Contracts/ICardCatalogLoader.cs`
  - `unity-game/Assets/Scripts/Foundation/Contracts/ICardArtProvider.cs`
  - `unity-game/Assets/Scripts/Foundation/Contracts/CardDefinition.cs`
  - `unity-game/Assets/Scripts/Foundation/Contracts/LoadedCardCatalog.cs`
  - `unity-game/Assets/Scripts/Foundation/Data/CardCatalogDtos.cs`
  - `unity-game/Assets/Scripts/Foundation/Data/CardCatalogLoader.cs`
  - `unity-game/Assets/Scripts/Foundation/Data/CatalogEnumMaps.cs`
  - `unity-game/Assets/Scripts/Foundation/Data/CatalogHashCalculator.cs`
  - `unity-game/Assets/Scripts/Foundation/Data/link.xml`
- **Tests:**
  - `unity-game/Assets/Tests/EditMode/Foundation/CardCatalogLoaderTests.cs`

## Completion Notes

- **Completed**: 2026-12-18
- **Verification**: Gerçek kart verisinde 168 ve 276 kopya, şema kontrolleri, dosya kapsamı ve SHA-256 doğrulandı.
- **Test Evidence**: Unity `6000.6.11f1` EditMode, bu story için 18/18, Sprint 1 toplamında 95/95 başarılı. NUnit XML ve Unity logu `%TEMP%/MunchkinPC-Sprint001-20261218-004345-778/` dizininde kaydedildi.
- **Closure**: Sprint 1 paketinin toplu kapanışı kullanıcı tarafından onaylandı.
