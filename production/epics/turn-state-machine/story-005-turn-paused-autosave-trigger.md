# Story 005: TurnPaused Kopma Duraklatması & OnTurnCompleted Şifreli Autosave Tetikleyicisi

> **Epic**: [Turn State Machine & Win Rules](EPIC.md)
> **Layer**: Core
> **Type**: Integration
> **Status**: Complete
> **Estimate**: M
> **GDD**: design/gdd/turn-state-machine.md
> **Requirement**: TR-turn-001
> **ADR Governing Implementation**: ADR-0001, ADR-0004
> **ADR Version**: 2026-12-17
> **Manifest Version**: 2026-12-17
> **Engine**: Unity 6000.6.11f1
> **Risk**: MEDIUM
> **Dependencies**: production/epics/turn-state-machine/story-001-turn-phase-machine-seat-order.md, production/epics/multiplayer-lobby-sync/story-004-reconnect-vote-temp-bot-handoff.md, production/epics/multiplayer-lobby-sync/story-005-encrypted-autosave-recovery-lobby.md

## Context

`Turn State Machine`, bağlantı kopması (`PausedReconnectWait`) veya savaş içi zorunlu lanet seçimi (`CombatPaused`) sırasında mevcut `TurnPhase` ve alt seçimleri bozmadan `TurnPaused` durumuna dondurur; ayrıca şifreli tur-sonu otomatik kaydının (`OnTurnCompleted`) yalnızca tur eksiksiz bittiğinde (`TurnEndAutosave`, aktif savaş/sayaç/duraklatma yokken) tetiklenmesini garanti eder.

## ADR Decision Summary

- **ADR-0001 (`IDomainEventBus`):** `TurnPauseController` ve `TurnEndAutosaveTrigger` `OnTurnCompleted` olayını `IDomainEventBus` üzerinden yayınlar.
- **ADR-0004 (`TurnEnd` Autosave Tetikleyicisi):** Autosave yalnızca `TurnEndAutosave` adımında (savaş, aktif sayaç veya duraklatma yokken) tetiklenir; tur ortası `TurnPaused` anında kesinlikle kayıt alınmaz.

## Control Manifest Rules

- **Pure C# Core Assemblies:** `"noEngineReferences": true`, `"useGUIDs": false`; Core → Feature bağımlılığı yasak.
- **Autosave Invariant (`ADR-0004`):** `TurnEndAutosave` dışında autosave tetiklenemez.

## Engine Notes

- Saf C# (`noEngineReferences: true`), `.NET Standard 2.1` uyumlu; `EditMode` entegrasyon testlerinde `TurnStateMachine` + `ReconnectCoordinator` / `Autosave` tetikleyici kancaları doğrulanır.

## Acceptance Criteria

1. **`[GDD AC #8 — Çapraz Sistem: Kopma Duraklatması (TurnPaused) & Şifreli Autosave]`:**
   - **GIVEN** (a) aktif oyuncu `Charity` fazındayken ve (b) savaş sırasında `PostCombatWindow8s` (`8.0` sn) veya `after_escape_roll` (`10.0` sn) sayacı akarken `Multiplayer & Lobby Sync` `PausedReconnectWait` (`heartbeat_timeout_sec = 10.0`) tetiklediğinde, **WHEN** kopan oyuncu geri bağlanıp (veya geçici bot devralıp) aksiyonu tamamladığında, **THEN** (a) `Charity` `TurnPaused` durumunda bozulmadan dondurulup dönüşte kaldığı yerden devam eder ve `OnTurnCompleted` / şifreli autosave paketi yalnızca `TurnEndAutosave` adımında üretilir; (b) `8.0` sn ve `10.0` sn tepki sayaçları dönüşte sıfırdan yeniden başlar (`CombatPaused` zorunlu lanet seçimi ise kaldığı ms'ten devam eder).

## QA Test Cases

*N/A — no qa-lead specs at this tier; implement against the Acceptance Criteria above*

## Test Evidence

- `unity-game/Assets/Tests/EditMode/Core/TurnPauseAndAutosaveTriggerTests.cs`

## Files

- **Code:**
  - `unity-game/Assets/Scripts/Core/Turn/TurnPauseController.cs`
  - `unity-game/Assets/Scripts/Core/Turn/TurnEndAutosaveTrigger.cs`
- **Tests:**
  - `unity-game/Assets/Tests/EditMode/Core/TurnPauseAndAutosaveTriggerTests.cs`

## Completion Notes

- Kapanış tarihi 2026-12-18.
- Story 3-5 için toplu uygulama kapanışı ve QA kayıt paketi kullanıcı tarafından onaylandı.

- AC 1 için Charity kopma boyunca kart ve dağıtım durumunu korudu, duraklatılmış komutlar reddedildi ve dönüşte aynı faz devam etti. OnTurnCompleted yalnızca tamamlanmış turda bir kez üretildi.
- Çekişme sırasında kopmada aday kart elde kaldı, 8 saniyelik pencere ve 10 saniyelik kaçış penceresi tam süreden yeniden başladı. Kopmadan önce kuyrukta kalmış reaksiyon komutları geçersizleştirildi.
- Üst üste duraklatma nedenleri fazı korudu. Savaşta zorunlu Cüce ekipman seçimi sürerken kopma/dönüş, 300 ms’de duran savaş saatini değiştirmedi. Seçim sonrası saat 325 ms’ye ilerledi.
- Savaş, aktif sayaç veya duraklatma varken tur-sonu tetikleyicisi reddedildi. Tekrar değerlendirme ikinci tamamlanma olayı üretmedi ve olay dinleyicisinin yeniden girişle turu ilerletmesi engellendi. 2-5 ortak testinde snapshot tur ilerlemeden alındı ve şifreli kayıt arka planda tamamlandı.
- 2-4 ve 2-5 bağımlılıkları bu toplu kapanış paketinde kayıt altına alındı. Canlı ağ üzerinde duraklatma ve kayıt akışı NOT ASSESSED.

- Story test dosyası `unity-game/Assets/Tests/EditMode/Core/TurnPauseAndAutosaveTriggerTests.cs`, sonuç 7/7 PASS.
- Unity 6000.6.11f1 EditMode koşumu 2026-12-18 12.04.47–12.04.49 TRT tarihinde 212/212 başarılı tamamlandı. Önceki 168 test ve yeni 44 test geçti. Başarısız, atlanan ve belirsiz sonuç sayıları 0, Unity çıkış kodu 0.
- Kanıt klasörü `C:/Users/user/AppData/Local/Temp/MunchkinPC-Sprint003-20261218-120441-813/`. NUnit sonuçları `EditMode.xml`, koşum kaydı `Unity.log` dosyasında. Kapanış öncesi kaynak/paket/proje ayarı değişikliği bulunmadığı kontrol edildi.
- Sprint 3 resmî QA sonucu NOT ASSESSED. [QA kapanış raporu](../../qa/qa-signoff-sprint-003-2026-12-18.md) · [Smoke raporu](../../qa/smoke-sprint-003-2026-12-18.md)
