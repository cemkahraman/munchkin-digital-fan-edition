# Story 001: Saf C# Sözleşmeler, .asmdef Sınırları & Sıfır-Tahsisli DomainEventBus

> **Epic**: [Card & Deck Data Engine](EPIC.md)
> **Layer**: Foundation
> **Type**: Logic
> **Status**: Complete
> **Last Updated**: 2026-12-17
> **Estimate**: M
> **GDD**: design/gdd/card-deck-engine.md
> **Requirement**: TR-card-002, TR-card-003
> **ADR Governing Implementation**: ADR-0001, ADR-0003
> **ADR Version**: 2026-12-17
> **Manifest Version**: 2026-12-17
> **Engine**: Unity 6000.6.11f1
> **Risk**: MEDIUM
> **Dependencies**: None

## Context

`Card & Deck Data Engine` ve tüm yukarı katman modülleri (`Core`, `Feature`, `Application.Match`) Unity motorundan bağımsız saf C# `.asmdef` derlemeleri olarak izole edilmelidir. Bu story, `Munchkin.Foundation.Contracts`, `Munchkin.Foundation.Data` ve `Munchkin.Foundation.Cards` derleme sınırlarını, temel değer kimliklerini ve modüller arası döngüsüz iletişimi sağlayan per-instance sıfır-tahsisli `IDomainEventBus` (`EventSubscription`, `CardOwnershipOrZoneChangedEvent`) altyapısını kurar.

## ADR Decision Summary

- **ADR-0001 (Saf C# Çekirdek vs Unity Derleme Sınırları & `IDomainEventBus`):** `Munchkin.Foundation.Contracts`, `Munchkin.Foundation.Data` (`overrideReferences: true`, `Newtonsoft.Json.dll`) ve `Munchkin.Foundation.Cards` `.asmdef` dosyaları `"noEngineReferences": true`, `"useGUIDs": false` ve açık `rootNamespace` taşımalıdır. `DomainEventBus` per-instance olmalı, `readonly struct` olaylar kullanmalı, `EventSubscription` kutulama (boxing) yapmayan `readonly struct : IDisposable` olmalı ve `Publish` sırasında yapılan abonelik değişikliklerini ertelenmiş (deferred) tamponla uygulamalıdır.
- **ADR-0003 (Katalog DTO & `.NET Standard 2.1` Modelleri):** `.NET 5+` `IReadOnlySet<T>` yerine `.NET Standard 2.1` uyumlu `OrdinalStringSet` (`HashSet<string>(StringComparer.Ordinal)` sarmalayıcısı) ve polimorfik efekt değerleri için `JToken` sızdırmayan `EffectValue` ayrık birleşimi `Contracts` içinde tanımlanır.

## Control Manifest Rules

- **Pure C# `.asmdef` Isolation:** `Munchkin.Foundation.Contracts`, `Munchkin.Foundation.Data`, `Munchkin.Foundation.Cards` `.asmdef` dosyalarında `"noEngineReferences": true`, `"useGUIDs": false` ve açık `rootNamespace` zorunludur; `unity-game/Assets/Scripts/` altında hiçbir `.cs` dosyası `.asmdef` dışında bırakılamaz.
- **Per-Instance Zero-Alloc `DomainEventBus`:** `EventChannel<TEvent>` her `DomainEventBus` örneği içinde saklanır (`static` abone listesi yasaktır); `readonly struct` olaylar ve deferred subscribe/unsubscribe tamponu kullanılır.
- **Forbidden Approaches:** `Contracts`, `Data`, `Cards` içinde `UnityEngine`/`UnityEditor` referansı, `static Instance` singleton'lar veya `.NET 5+` `IReadOnlySet<T>` kullanımı yasaktır.
- **Performance Guardrails:** `DomainEventBus.Publish` `<= 0.05 ms` yürütme süresi ve `0 B` sıcak-yol GC tahsisi sağlamalıdır.

## Engine Notes

- Unity `6000.6.11f1`, `.NET Standard 2.1` (`apiCompatibilityLevel: 6`) yüzeyini kullanır; bu nedenle `IReadOnlySet<T>` yerine `OrdinalStringSet` kullanılır.
- `Disable Domain Reload` güvenliği için hiçbir olay kanalı veya abone listesi `static` alanlarda tutulamaz.
- EditMode test erişimi için gerektiğinde `[assembly: InternalsVisibleTo("Munchkin.Tests.EditMode")]` eklenir.

## Acceptance Criteria

1. **`.asmdef` Derleme Sınırları & Saf C# İzolasyonu (`ADR-0001`):**
   - **GIVEN** `Munchkin.Foundation.Contracts`, `Munchkin.Foundation.Data` ve `Munchkin.Foundation.Cards` `.asmdef` dosyaları oluşturulduğunda, **WHEN** EditMode derlemesi ve sınır kontrolleri çalıştırıldığında, **THEN** her üç derleme de `"noEngineReferences": true`, `"useGUIDs": false` ve açık `rootNamespace` ile hatasız derlenir; `Contracts` hiçbir başka proje derlemesine bağımlı değildir ve `Data` dışındaki katmanlar `Newtonsoft.Json` referansı almaz.
2. **Per-Instance Sıfır-Tahsisli `DomainEventBus` & Deferred Güvenlik (`ADR-0001`):**
   - **GIVEN** iki ayrı `DomainEventBus` örneği (`busA`, `busB`) ve `Publish` sırasında kendi aboneliğini iptal eden veya yeni abone ekleyen dinleyiciler varken, **WHEN** `busA.Publish(in evt)` çağrıldığında, **THEN** `busB` tetiklenmez (`static` sızıntı yok), `EventSubscription` kutulama yapmadan `Dispose()` ile aboneliği kaldırır, `Publish` sırasında `InvalidOperationException` oluşmaz ve sıcak yolda `0 B` GC tahsisi ile `<= 0.05 ms` içinde tamamlanır.
3. **`OrdinalStringSet`, `EffectValue` & Çapraz Sistem Olay Sözleşmesi (`GDD AC #14(a)`, `ADR-0003`):**
   - **GIVEN** `OrdinalStringSet` (`StringComparer.Ordinal`), `EffectValue` (`None | Int | Double | Bool | String | StringList | RawJson`) ve `CardOwnershipOrZoneChangedEvent` (`OnCardOwnershipOrZoneChanged`) tipleri tanımlandığında, **WHEN** Türkçe `I/ı/İ` içeren kimliklerle sorgulama ve bölge/sahiplik değişimi yayını yapıldığında, **THEN** `OrdinalStringSet` kültür-bağımsız `Ordinal` eşleştirme yapar (`"ı"` / `"i"` karışmaz), `EffectValue` `JToken` olmadan tüm türleri taşır ve `CardOwnershipOrZoneChangedEvent` eski/yeni sahip ile bölge değişimini eksiksiz yayınlar.

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

## Test Evidence

- `unity-game/Assets/Tests/EditMode/Foundation/DomainEventBusTests.cs`
- `unity-game/Assets/Tests/EditMode/Foundation/OrdinalStringSetTests.cs`
- 2026-12-17 Unity `6000.6.11f1` EditMode koşumu: 11/11 başarılı, çıkış kodu 0. Test, `Munchkin.Foundation.Contracts.dll`, `Munchkin.Foundation.Data.dll` ve `Munchkin.Foundation.Cards.dll` çıktılarının oluştuğunu doğruladı.
- Isıtılmış tek dinleyiciyle 20.000 yayında `0 B` tahsis ve yayın başına ortalama `0.000055 ms` ölçüldü.
- NUnit XML ve Unity logu: `%TEMP%/MunchkinPC-story-1-1-editmode-20261217-175522-788/` içindeki `EditMode.xml` ve `Unity.log`.

## Files

- **Code:**
  - `unity-game/Assets/Scripts/Foundation/Contracts/Munchkin.Foundation.Contracts.asmdef`
  - `unity-game/Assets/Scripts/Foundation/Contracts/DomainEventBus.cs`
  - `unity-game/Assets/Scripts/Foundation/Contracts/EventSubscription.cs`
  - `unity-game/Assets/Scripts/Foundation/Contracts/CardEnums.cs`
  - `unity-game/Assets/Scripts/Foundation/Contracts/OrdinalStringSet.cs`
  - `unity-game/Assets/Scripts/Foundation/Contracts/EffectValue.cs`
  - `unity-game/Assets/Scripts/Foundation/Contracts/CardEvents.cs`
  - `unity-game/Assets/Scripts/Foundation/Data/Munchkin.Foundation.Data.asmdef`
  - `unity-game/Assets/Scripts/Foundation/Data/AssemblyInfo.cs`
  - `unity-game/Assets/Scripts/Foundation/Cards/Munchkin.Foundation.Cards.asmdef`
  - `unity-game/Assets/Scripts/Foundation/Cards/AssemblyInfo.cs`
- **Tests:**
  - `unity-game/Assets/Tests/EditMode/Munchkin.Tests.EditMode.asmdef` (Contracts başvurusu)
  - `unity-game/Assets/Tests/EditMode/Foundation/DomainEventBusTests.cs`
  - `unity-game/Assets/Tests/EditMode/Foundation/OrdinalStringSetTests.cs`

## Completion Notes

- **Completed**: 2026-12-17
- **Criteria**: 3/3 doğrulandı. Üç Foundation DLL’i üretildi. Yayın sırasında abonelik değişiklikleri, ordinal metin eşleştirmesi ve kart olay sözleşmesi test edildi.
- **Test Evidence**: Unity `6000.6.11f1`, EditMode 11/11. NUnit XML ve Unity logu [Test Evidence](#test-evidence) bölümünde kayıtlı.
- **Reviewed by**: `/code-review` ve bağımsız Unity incelemesi, `APPROVED WITH SUGGESTIONS`.
- **Deviations**: `0 B` ölçümü ısıtılmış ve sabit tek dinleyicili yayın yolunu kapsar. Yayın içinde yeni kanal oluşturulması veya abonelik tamponunun büyümesi tahsis yapabilir. Bu kapsam notuyla kapanış kullanıcı tarafından onaylandı.

## Calls beyond design

- Oyuncu ve kart örnek kimlikleri maç içi `int` değer tipleri olarak temsil edilir. Sahipsiz kart için sahip kimliği `null` olur.
- `DomainEventBus` tek simülasyon iş parçacığından kullanılır. İç içe yayınlarda abonelik değişiklikleri en dıştaki yayın döndüğünde uygulanır.
