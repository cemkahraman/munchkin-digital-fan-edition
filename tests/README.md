# Test Infrastructure

**Engine**: Unity `6000.6.11f1` (`C#`, `URP`, `.NET Standard 2.1`)
**Test Framework**: Unity Test Framework `1.8.0` (`NUnit`)
**CI**: `.github/workflows/tests.yml`
**Setup date**: 2026-12-17

## Directory Layout

```
unity-game/Assets/Tests/
  EditMode/       # Saf C# birim testleri (ADR-0001 noEngineReferences çekirdek + Data)
  PlayMode/       # Entegrasyon, sahne, UI Toolkit & NGO 2.x testleri

tests/
  README.md       # Bu dosya
  smoke/          # /smoke-check kapısı için kritik yol kontrol listesi

production/qa/
  evidence/       # Ekran görüntüleri ve manuel test onay kayıtları
```

> **Manual evidence lives under `production/qa/evidence/`, not `tests/`** — that
> is where `/smoke-check`, `/test-evidence-review`, `/qa-plan`, and `/story-done` read it.

## Running Tests

Use the Unity `6000.6.11f1` editor executable directly (not the standalone Unity CLI):

```powershell
"<Unity editor>" -batchmode -runTests -projectPath unity-game -testPlatform EditMode -testResults test-results/editmode.xml
"<Unity editor>" -batchmode -runTests -projectPath unity-game -testPlatform PlayMode -testResults test-results/playmode.xml
```

- Exit **0** when every test passes, **2** when any fails, **1** on compile error (no results file written), **3** on failed run, **4** on unknown `-testPlatform`.
- Delete `test-results/editmode.xml` and `test-results/playmode.xml` before each run so stale results are never read.
- Inspect the `<test-run>` element: `testcasecount="0"` means nothing compiled or ran — treat as **not assessed**, never as a pass. Do not pass `-quit`; `-runTests` exits on its own.

Inside Unity Editor: `Window → General → Test Runner` → `EditMode` / `PlayMode` → **Run All**.

## Test Naming

Names follow `test-standards.md` for Unity (`NUnit`):
- **Files & Classes**: `[System]Tests.cs` (`class [System]Tests`) under `unity-game/Assets/Tests/EditMode/` or `PlayMode/`
- **Methods**: `[Scenario]_[Expected]` in PascalCase — e.g. `OrdinalStringComparison_TreatsAsciiCaseDeterministically()`

## Story Type → Test Evidence

| Story Type | Required Evidence | Location |
|---|---|---|
| Logic | Automated unit test — must pass | `unity-game/Assets/Tests/EditMode/` |
| Integration | Integration test OR playtest doc | `unity-game/Assets/Tests/PlayMode/` |
| Visual/Feel | Screenshot + lead sign-off | `production/qa/evidence/` |
| UI | Retained screenshot of each screen touched | `production/qa/evidence/` |
| Config/Data | Smoke check pass | `production/qa/smoke-*.md` |

## CI

Tests run automatically via `.github/workflows/tests.yml` on every push to `main` and on every pull request (`projectPath: unity-game`).
Unity CI requires the `UNITY_LICENSE` secret configured in GitHub repository secrets before the first run.
