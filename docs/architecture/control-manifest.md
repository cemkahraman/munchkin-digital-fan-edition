# Control Manifest

> **Engine**: Unity 6000.6.11f1 (C#, URP, .NET Standard 2.1 / C# 9.0, PC)
> **Last Updated**: 2026-12-17
> **Manifest Version**: 2026-12-17
> **ADRs Covered**: ADR-0001, ADR-0002, ADR-0003, ADR-0004, ADR-0005, ADR-0006, ADR-0007, ADR-0008
> **Status**: Active — regenerate with `/create-control-manifest update` when ADRs change

`Manifest Version` is the date this manifest was generated. Stories embed it when
they are written, and `/story-readiness` compares a story's version with this one
to find stories written against old rules. It always equals `Last Updated`: the
same date, for different readers.

This manifest is a programmer's quick reference taken from the Accepted ADRs, the
project config and the engine reference docs. For the reason behind a rule,
read its ADR.

---

## Foundation Layer Rules

*Applies to: assembly boundaries, event bus, networking/RPCs, data & JSON loading, save/load, scoped file providers, engine start-up*

### Required Patterns
- **Pure C# `.asmdef` Isolation:** `Munchkin.Foundation.Contracts`, `Munchkin.Foundation.Data`, `Munchkin.Foundation.Cards`, and `Munchkin.Application.Match` `.asmdef` files must set `"noEngineReferences": true`, `"useGUIDs": false`, and an explicit `rootNamespace`; leave zero `.cs` files under `unity-game/Assets/Scripts/` outside an explicit `.asmdef` — source: ADR-0001
- **Single Composition Root:** Wire all pure-C# services via constructor DI and inject scene/`NetworkBehaviour` adapters via `Initialize(...)` before `StartHost()`/`StartClient()` strictly inside `Munchkin.Bootstrap` — source: ADR-0001
- **Per-Instance Zero-Alloc `DomainEventBus`:** Store `EventChannel<TEvent>` per `DomainEventBus` instance, define all events as `readonly struct`, return non-boxing `readonly struct EventSubscription : IDisposable`, and apply mid-`Publish` subscribe/unsubscribe changes via deferred buffers — source: ADR-0001
- **Unified NGO 2.x RPCs & Authoritative Sender Resolution:** Use `[Rpc(SendTo.*)]` with `InvokePermission = RpcInvokePermission.Everyone` where non-owners react, and derive the acting seat strictly from `RpcParams.Receive.SenderClientId → SeatRegistry` — source: ADR-0002
- **Versioned Handshake, PrivacyGate & Zombie Peer Cleanup:** Send `<= 128 B` binary `ConnectionPayload` (`protocol_version`, `32 B` `card_catalog_sha256`, `16 B` `client_seat_token`), set `CreatePlayerObject = false`, return localizable `ERR_*` codes, filter `ClientViewState` per seat via `PrivacyGate`, and call `DisconnectClient` at `10.0 s` heartbeat timeout with aligned `UnityTransport.DisconnectTimeoutMS` — source: ADR-0002
- **Monotonic Clock & `150 ms` RTT Contention FIFO:** Measure `arrival_offset_ms` and all server timers with `Stopwatch`-backed `IMonotonicClock` (`0 ms` Host + `150 ms` contention hold); reserve `IServerClock.UtcNow` strictly for calendar/date card rules — source: ADR-0002
- **Strict `Newtonsoft.Json` Boundary & `.NET Standard 2.1` Models:** Isolate `Newtonsoft.Json.dll` (`overrideReferences: true`) inside `Munchkin.Foundation.Data` with `Required.Always`/`Required.AllowNull`, `MissingMemberHandling.Error`, `DateParseHandling.None`, `FloatParseHandling.Double`, `MaxDepth = 32`, `CultureInfo.InvariantCulture`, `StringComparer.Ordinal` enum tables, `Contracts.EffectValue`, `.NET Standard 2.1`-compatible `OrdinalStringSet`, framed `IncrementalHash` `32 B` SHA-256, and co-located `Foundation/Data/link.xml` (preserving DTOs plus `Aes`, `HMACSHA256`, `GZipStream`) — source: ADR-0003, ADR-0004
- **Root-Pinned File Providers:** Keep each `StreamingAssets/Data/*` subfolder behind its own scoped interface with absolute/`..` path-traversal rejection (`ICatalogFileProvider` → `Data/Cards`, `ILocalizationFileProvider` → `Data/Localization`, `IAiProfileFileProvider` → `Data/AI`) — source: ADR-0003, ADR-0005, ADR-0008
- **Serializable PRNG & Authenticated TurnEnd Autosave:** Implement `SeededRng` with serializable `Xoshiro256**` or `PCG32` state; at `TurnEnd` (no combat, timers, or pause), seal immutable `MatchSnapshot` with `70 B` Little-Endian AAD header + `GZip` + `AES-256-CBC` + RFC 5869 `HKDF` + `HMACSHA256` (`Encrypt-then-MAC`), `RandomNumberGenerator` `Salt`/`IV`, `Array.Clear` in `finally`, and `.NET Standard 2.1` `File.Move`/`File.Replace` with `5`-attempt Windows AV backoff (`tmp → sav`, keeping last `3` turns) — source: ADR-0004
- **Recovery Lobby & Snapshot Invariants:** Replicate encrypted envelopes (`<= 32768 B`) only to remote human peers via `CustomMessagingManager` (`ReliableFragmentedSequenced`), verify `HMAC` without decrypting, and on restore enforce `card_catalog_sha256`, `3 <= seats <= 6`, full card conservation, and `ADR-0007` contract/boomerang/Santa fields (`next_trade_contract_id`, `pending_boomerang_returns[]`, `has_santa_treasure_block`) — source: ADR-0004, ADR-0007
- **Safe `Awaitable` & Cleanup Lifecycle:** Pass a fresh `Awaitable` + `destroyCancellationToken` on every adapter wait, capture `Application.persistentDataPath` once on the Main Thread in `Bootstrap`, and unsubscribe all NGO/`CustomMessagingManager` callbacks in `OnDestroy` (`Disable Domain Reload` safe) — source: ADR-0001, ADR-0002, ADR-0004

### Forbidden Approaches
- **Never** reference `UnityEngine` or `UnityEditor` inside `Contracts`, `Data`, `Cards`, or `Application.Match` — breaks EditMode testability and CoreCLR boundaries — source: ADR-0001
- **Never** store game state in `static Instance` singletons or store event subscribers in `static` fields — leaks across EditMode tests and `Disable Domain Reload` — source: ADR-0001
- **Never** implement core rules in `MonoBehaviour`/`ScriptableObject` or use Unity DOTS/ECS `Entities` — `6000.6` deprecates managed ECS components and breaks pure C# simulation — source: ADR-0001, ADR-0003
- **Never** replicate `InDeck`, opponent `InHand`, or private trade cards via `NetworkVariable<T>` or `PublicTableDeltaDto` — leaks hidden hand information to clients/Host — source: ADR-0002, ADR-0007
- **Never** trust `PlayerId` claimed inside an incoming RPC payload, cache `RpcTarget.Single(..., RpcTargetUse.Temp)`, or read `FastBufferReader` without `TryBeginRead` and size bounds — spoofing, lifetime, and OOM DoS risk — source: ADR-0002
- **Never** expose `Newtonsoft.Json` or `JToken` outside `Munchkin.Foundation.Data`, use `JsonUtility` for card/save JSON, or use `Enum.TryParse(..., ignoreCase: true)` / locale-sensitive string comparisons — Turkish `I/ı/İ` bugs and missing-field blind spots — source: ADR-0003
- **Never** use `.NET 5+` `IReadOnlySet<T>`, 3-arg `File.Move(src, dst, true)`, or `System.Security.Cryptography.HKDF` — unavailable under `.NET Standard 2.1` (`apiCompatibilityLevel: 6`) — source: ADR-0003, ADR-0004
- **Never** write plaintext/XOR `.sav` files, decompress `GZip` without `MaxDecompressedSnapshotBytes = 524288`, read `Application.persistentDataPath` off the Main Thread, or pass cancellation to mid-write `FileStream` — tampering, decompression bomb, and `.tmp` corruption risk — source: ADR-0004
- **Never** use `System.Random` for deck RNG state or attempt live Host Migration in v1 — breaks deterministic save/resume — source: ADR-0002, ADR-0004
- **Never** reuse `Data/Cards`-pinned `ICatalogFileProvider` for `Data/Localization` or `Data/AI` — rejected by `Data/Cards` path-traversal sandbox — source: ADR-0005, ADR-0008

### Performance Guardrails
- **`DomainEventBus.Publish`**: `<= 0.05 ms` execution, `0 B` hot-path GC allocation — source: ADR-0001
- **Card Catalog Loader**: `< 20 ms` startup load (`~350–400 KB`), `0 ms` / `0 B` JSON parsing during match — source: ADR-0003
- **Autosave Pipeline**: `<= 1 ms` Main Thread immutable snapshot copy; `~3–8 KB` compressed output (`<= 65536 B` disk cap, `524288 B` GZip decompression cap), `< 5 ms` Recovery header scan, `<= 2000 ms` `Application.quitting` drain — source: ADR-0004
- **Network Wire & Bandwidth (`server_out_kbps`)**: single `[Rpc]` `<= 1024 B`, fragmented `CustomMessagingManager` resync `<= 32768 B`, `3`-player `~10.6 KB/s`, `6`-player average `~26.5 KB/s`, peak `<= 52.5 KB/s` — source: ADR-0002
- **Startup Initialization**: UGS auth + Relay allocation `~200–800 ms` async `Awaitable` (instant Direct IP fallback) — source: ADR-0002

---

## Core Layer Rules

*Applies to: turn state machine, win conditions, character gender/race/class, equipment slots, `90° InBackpack`, Hireling, Cheat!, Curse!*

### Required Patterns
- **Pure C# Core Assemblies:** `Munchkin.Core.Turn` and `Munchkin.Core.Character` must set `"noEngineReferences": true`, `"useGUIDs": false`, and explicit `rootNamespace` — source: ADR-0001
- **Strict Acyclic Layering:** Core assemblies may depend only on `Contracts`, `Cards` (and `Turn` from `Character`), never on any `Feature.*` assembly (`Trade`, `Economy`, `Combat`, `AI`) — source: ADR-0001, ADR-0007
- **Identity & *Lanetli Zamazingo* Rules:** Direct Race/Class replacement or abandonment directly to `InDiscard`; lock *Lanetli Zamazingo* host item at `0` bonus with remove/trade/discard blocked until cleansed on theft or death — source: ADR-0001, ADR-0007
- **Headless EditMode Verification:** Author Core rules so all state transitions and edge cases run in NUnit EditMode tests (`Munchkin.Tests.EditMode`, `UNITY_INCLUDE_TESTS`) without Unity scenes — source: ADR-0001

### Forbidden Approaches
- **Never** reference `UnityEngine`, `UnityEditor`, or `Newtonsoft.Json` in `Munchkin.Core.Turn` or `Munchkin.Core.Character` — source: ADR-0001
- **Never** inject `ITradeObligationQuery` or `Munchkin.Feature.Trade` into `TurnStateMachine` or `CharacterEquipmentService` constructors — causes circular DI with Feature layer — source: ADR-0007
- **Never** enforce a mechanical `cleansed_from_owner_id` re-trade/charity block after *Lanetli Zamazingo* theft-cleanse — removed by user ruling to avoid Charity deadlocks — source: ADR-0007

### Performance Guardrails
- **Core EditMode Suite**: keep pure C# rule assemblies decoupled from Unity so unit tests execute in `< 1 s` without PlayMode — source: ADR-0001

---

## Feature Layer Rules

*Applies to: combat & open bribery, delayed trade contracts, gold selling & charity, utility AI bot engine*

### Required Patterns
- **Pure C# Acyclic Feature Assemblies:** `Munchkin.Feature.Combat`, `Munchkin.Feature.Trade`, `Munchkin.Feature.Economy`, and `Munchkin.Feature.AI` must use `"noEngineReferences": true`, `"useGUIDs": false`, and explicit `rootNamespace`; keep `Trade` and `Economy` completely independent of each other — source: ADR-0001, ADR-0007, ADR-0008
- **Compiler-Enforced AI Privacy Boundary:** `Munchkin.Feature.AI.asmdef` must reference **only** `Munchkin.Foundation.Contracts` and read game state strictly through reusable `BotObservationView` populated by `PrivacyGate.PopulateBotObservation` (producing only `PlayerActionCommandDto`) — source: ADR-0008
- **Command-Gate Soft Lock & Pending Delivery Enforcement:** Enforce `ITradeObligationQuery.IsCardSoftLocked` inside `MatchServer` and `Economy` across all voluntary exits (gold selling, new trade offers, `Charity`, and all voluntary discards: Wizard, Thief, Cleric, Hireling drop) and block `PostActionAndTradeGate → Charity` while `pending_trade_deliveries > 0` — source: ADR-0007
- **Deadlock-Free Trade Voiding & Re-Entrancy Guard:** Subscribe via concrete `struct EventSubscription` fields to `CardOwnershipOrZoneChangedEvent` (including `NoCorpseLootingDeath`), `PlayerDiedEvent` (creditor death), and `CardCurseStateChangedEvent` (*Lanetli Zamazingo*); transition `Active → Fulfilled` **before** transferring cards in `DeliverTradeContract`, ignore `TradeDelivery`/`SelfZoneMove`, and iterate voids via pre-allocated `_voidScratch` — source: ADR-0007
- **Gold Selling, Charity & *Noel Dayı*:** Reject `level == 9` and `level == 8` `2000+` Gold sales (`level + gained_levels >= 10`), consume Halfling `2x` only when applied, resolve Charity via single atomic `SubmitCharityDistributionCommand` (shared-lowest-level discretion), and allow both Trade (`#6`) and Charity (`#7`) under *Noel Dayı* (`has_santa_treasure_block`) — source: ADR-0007
- **Private Trade Preview & Masked Resync:** Send `PrivateTradePreviewDto` (`<= 1024 B`, `<= 16` cards/side) only to the two human counterparties via fresh per-target `RpcTarget.Single(..., RpcTargetUse.Temp)` (skip bots), and mask contracted `InHand` cards (`card_definition_id = null, is_hidden_card = true`) for non-participants in `FullMatchResyncDto` — source: ADR-0007
- **Mandatory-First Utility AI & Anti-Oscillation:** Run Phase 1 mandatory scorers (`MandatoryChoice`, `DebtDelivery`, `Charity`, `KickDoor`, `DeathLooting`, `EscapeRoll`) with `GuaranteedLegalFallback` before Phase 2 tactical scorers across all `5` trigger contexts, using stateless `SplitMix64` tie-breaking, equip hysteresis, per-phase action cap, and rejected-command suppression — source: ADR-0008
- **Non-Recursive AI Timers & Atomic Human Handoff:** Mark only a ready flag inside `ITimerDriver` callbacks and drain commands in `MatchServer.Tick()`; cancel all active bot `Thinking` timers immediately on `PausedReconnectWait`, and on `TempBotControlled → ConnectedHuman` cancel `Thinking` immediately or finish only the single in-flight `ActionCommitted` move before `FullMatchResyncDto` — source: ADR-0008

### Forbidden Approaches
- **Never** reference `Core`, `Feature.*`, `Application.Match`, `Newtonsoft.Json`, or `UnityEngine` from `Munchkin.Feature.AI`, nor expose `InDeck`, opponent `InHand`, or unmasked third-party `InHand` trade contracts in `BotObservationView` — source: ADR-0008
- **Never** build hard-coded `if/else` AI trees, run MCTS lookahead, or allow early-pass (`best_utility < pass_threshold`) in mandatory states — source: ADR-0008
- **Never** allocate `List<T>`, use `LINQ`, call `new BotObservationView()`, or format strings in per-frame AI ticks, nor replicate `BotDiagnosticEntry` over NGO (gate hidden-score views behind `#if UNITY_EDITOR || DEVELOPMENT_BUILD`) — source: ADR-0008
- **Never** use `static` contract ID counters, box `EventSubscription` into `IDisposable`, or mutate contract collections during void iteration — source: ADR-0007
- **Never** apply a fixed timeout to `TradeProposalSession` or create `Trade ↔ Economy` direct assembly references — source: ADR-0007
- **Never** run bot evaluation or command submission recursively inside `ITimerDriver` timer callbacks — source: ADR-0008
- **Never** configure `ai_bot_profiles.json` with `post_combat_min_delay_sec <= 0.15` (must exceed the `150 ms` human contention window) — source: ADR-0008

### Performance Guardrails
- **AI Decision Engine (`Munchkin.Feature.AI`)**: max `1` `Idle` bot evaluated per frame, `1.5 ms` soft cutoff (Phase 2 only), hard **`<= 2.0 ms/frame`** ceiling, `0 B/frame` GC (`BotCandidateAction[64]`, `BotDiagnosticEntry[256]`), `< 5 ms` `ai_bot_profiles.json` startup load — source: ADR-0008
- **Delayed Trade (`Munchkin.Feature.Trade`)**: `< 0.02 ms` per event, `0 B` hot-path GC (`_voidScratch`, `struct EventSubscription`), `< 2 KB` active state, `<= 1024 B` (`<= 16` cards/side) private preview — source: ADR-0007
- **Combat & Reaction Timers (`Munchkin.Feature.Combat`)**: `150 ms` RTT contention buffer, `8.0 s` `PostCombatWindow8s`, and `10.0 s` `EscapeRollWindow` driven via `IMonotonicClock` / `ITimerDriver` — source: ADR-0002

---

## Presentation Layer Rules

*Applies to: UI Toolkit HUD/dock, Input System & raycast gate, localization, URP RenderGraph, Effekseer VFX, GPU-instanced 3D cards, pre-baked Sculta 3D dice*

### Required Patterns
- **Read-Only Presentation Boundary:** `Munchkin.Presentation.Tabletop`, `Presentation.Vfx`, and `Presentation.Audio` may reference only `Contracts` and their own engine modules; read `ClientViewState`, subscribe to `IDomainEventBus`, and send commands solely through `IMatchCommandGateway` — source: ADR-0001, ADR-0005, ADR-0006
- **UI Toolkit-Only 2D Stack:** Build all 2D screens, HUDs, modals, chat/log, context menus, and the local `InHand` dock strictly with UI Toolkit (`UIDocument`, UXML/USS, `BindingMode.ToTarget` + `BindingUpdateTrigger.OnSourceChanged`, `partial` `[UxmlElement]`/`[UxmlAttribute]`, `[GeneratePropertyBag]`, `Presentation/Tabletop/link.xml`) — source: ADR-0005
- **Input System & `TextField` Shortcut Suppression:** Use a single `InputActionAsset` + `InputSystemUIInputModule` (`activeInputHandler: 1`, v1 PC Keyboard/Mouse waiver documented) and suppress `Space`/`M`/`1–9` shortcuts whenever `focusedElement is TextField || focusedElement?.GetFirstAncestorOfType<TextField>() != null` — source: ADR-0005
- **2D/3D Raycast Gate (`IPointerUiGate`) & World Anchoring:** Set `rootVisualElement.pickingMode = PickingMode.Ignore`, query `IPanel.Pick` using Y-flipped coordinates (`Screen.height - screenPos.y`) via `RuntimePanelUtils.ScreenToPanel`, and anchor 3D card context menus with `WorldToViewportPoint.z > 0` + `CameraTransformWorldToPanel` + screen clamping — source: ADR-0005
- **`UIDocument` Lifecycle & Zero-Alloc Timers:** Bind `Q<T>()`, `dataSource`, and `IDomainEventBus` subscriptions inside `BindUi()` (guarded by `_isInitialized` in `OnEnable()` and `isActiveAndEnabled` in `Bootstrap.Initialize`), unbind in `OnDisable()`, animate countdown bars with `style.scale`, read static pre-allocated countdown strings, and emit UI sounds via `UiSoundRequestedEvent` — source: ADR-0005
- **Localization, Accessibility & SDF Fonts:** Load `ui_tr.json` via `ILocalizationFileProvider` (`Data/Localization`) + `ILocalizationService` (`StringComparer.Ordinal`, single-pass `StringBuilder` `Format` overloads); configure `PanelSettings` (`1920×1080`, `.text-scale-100/125/150`, `5` `.theme-*` modes with mandatory text+icon pairing, `.reduced-motion`) and `CaslonAntique-Bold` static Turkish SDF + `Dynamic LiberationSans` fallback — source: ADR-0005
- **Validated Card Art & `SpriteAtlas` Settings:** Resolve `art_asset_id` / `art_asset_variants[]` through `ICardArtProvider` (`CardArtRegistry` + `SpriteAtlas` with `AllowRotation = false`, `TightPacking = false`, `Padding >= 8 px`, `Generate Mip Maps`, `Aniso 4–8`) — source: ADR-0003, ADR-0005, ADR-0006
- **Native URP RenderGraph (`GTX 1650` Profile):** Keep URP Forward on native `RenderGraph` with `Linear` color space, HDR OFF, MSAA `2x`, `OpaqueTexture`/`DepthTexture`/SSAO/Decals OFF, SRP Batcher ON, and 1 `Directional Light` — source: ADR-0006
- **Locked `Effekseer` Config & `Presentation.Vfx` Sibling:** Isolate Effekseer in `Munchkin.Presentation.Vfx.asmdef` (`allowUnsafeCode: false`); lock `EffekseerSettings` to `RendererType = Unity`, `enableURPRasterPass = true`, `enableDistortion = false`, `enableDepth = false`, `DoStartNetworkAutomatically = false`, `effectInstances = 2048`, `maxSquares = 2048`, and add to `Preloaded Assets`; call `StopAllEffects()` on match end/`OnDisable` — source: ADR-0006
- **GPU-Instanced 3D Cards & Raycast Pooling:** Pool `64` `TableCardView` meshes drawn via `SH_Tabletop_Card.shader` (`#pragma multi_compile_instancing`, `UNITY_INSTANCING_BUFFER`, `#pragma enable_debug_symbols`), drive animations with `CardTweenSlot[64]`, and run 3D raycasts behind `IPointerUiGate` using `RaycastHit[8]` + `Physics.RaycastNonAlloc` picking the minimum `hit.distance` — source: ADR-0006
- **Pre-Baked Sculta 3D Dice (`serverResultFace -> naturalTopFace`):** Import Sculta `.obj` (or offline `.fbx`) meshes with centered pivot (`|bounds.center| < 1e-3`), bake `16` `60 Hz` trajectories in `Munchkin.Editor.Tools` (`LocalPhysicsMode.Physics3D`, `Rigidbody.linearVelocity`) with `>= 45 ms` bounce SFX debounce, and apply 24-cube `Q_offset` alignment (`serverResultFace -> naturalTopFace`) at runtime — source: ADR-0006

### Forbidden Approaches
- **Never** add `UnityEngine.UI` to `Munchkin.Presentation.Tabletop.asmdef`, place runtime uGUI `Canvas`/`GraphicRaycaster`/`TextMeshProUGUI` in scenes, or bind `InputSystemUIInputModule.actionsAsset` and `PanelInputConfiguration` together — source: ADR-0005
- **Never** use legacy `UxmlFactory`/`UxmlTraits`, `StandaloneInputModule`, `EventSystem.IsPointerOverGameObject()` in InputSystem callbacks, or `Q<T>()` caching in `Awake()`/`Start()` — source: ADR-0005
- **Never** hardcode user-facing UI strings, reuse `ICatalogFileProvider` for `Data/Localization`, or animate countdown bars via `style.width` — source: ADR-0005
- **Never** pass `PointerUpEvent.position` (panel coords) directly to `Camera.ScreenPointToRay`, or play UI/VFX audio directly via `AudioSource` / embedded `.efkefc` audio — source: ADR-0005, ADR-0006
- **Never** use `Resources.Load()` for card art or import raw `.glb` into Unity without `.obj`/offline `.fbx` conversion — source: ADR-0003, ADR-0006
- **Never** enable URP Compatibility Mode, leave `Effekseer enableDistortion`, `enableDepth`, or `DoStartNetworkAutomatically` enabled, or place a second `EffekseerRuntime` in a scene — source: ADR-0006
- **Never** use `MaterialPropertyBlock` on non-instanced URP Shader Graph materials, use dynamic branching in fragment shaders, or use `#pragma enable_d3d11_debug_symbols` — source: ADR-0006
- **Never** let client 3D dice physics decide escape rolls, apply live torque correction, or call removed `Rigidbody.velocity` — source: ADR-0006
- **Never** use `Find()`, `FindObjectOfType()`, `SendMessage()`, or `DontDestroyOnLoad` as presentation wiring — source: ADR-0001, `docs/engine-reference/unity/current-best-practices.md`
- **Never** leave `CardDragManipulator` drag ghosts active after `PointerCaptureOutEvent`, `PointerCancelEvent`, or card removal — source: ADR-0005

### Performance Guardrails
*(Note: `ADR-0006` omits a standalone `## Performance Implications` section; its GPU, draw-call, VFX, mesh, and tween budgets below are extracted from `ADR-0006` `## Decision` and `## Engine Compatibility`.)*
- **UI Toolkit**: `<= 0.5 ms` CPU/frame (`0 B` GC countdown lookup + `style.scale`), `< 5 KB` string tables, `< 20 ms` startup load — source: ADR-0005
- **GTX 1650 / 1080p Target**: `>= 60 FPS`, `< 8 ms` GPU, `< 50` total draw calls (`2–4` draw calls for `25–50` table cards), `0 B/frame` steady GC — source: ADR-0006
- **Effekseer VFX**: `<= 8` concurrent active effects, `<= 150` particles per cue, `<= 600` total active particles, `2048` instance/square pool — source: ADR-0006
- **3D Meshes**: dice `500–1,200` tris, table/tray `<= 3,000–5,000` tris, `64` pooled cards `< 1,000` tris total — source: ADR-0006
- **Tweens & Camera**: card glide `<= 150–200 ms`, dice camera focus `<= 250 ms` (`ReducedMotion`: `0–50 ms` cards, `0.20 s` dice) — source: ADR-0006

---

## Global Rules (All Layers)

### Naming Conventions
| Element | Convention | Example | Source |
|---------|-----------|---------|--------|
| Classes | `PascalCase` (C# `.asmdef` types; not explicitly set in `project.yaml`) | `MatchServer`, `CardDefinition` | ADR-0001, ADR-0003 |
| Variables | `camelCase` | `activePlayerId`, `compensatedReactionMs` | `naming.variables` in `project.yaml` |
| Signals/Events | `PascalCase` `*Event` (`readonly struct`) | `PlayerDiedEvent`, `UiSoundRequestedEvent` | ADR-0001, ADR-0005, ADR-0007 |
| Files | `PascalCase.cs` / `[system]_[name].json` | `cards_base_door.json`, `ui_tr.json` | `data-files.md`, ADR-0001, ADR-0005 |
| Constants / Data Keys | `snake_case` JSON data keys; `PascalCase` C# constants | `gold_value`, `MaxDecompressedSnapshotBytes` | `naming.data_keys` in `project.yaml`, ADR-0004 |

### Performance Budgets
| Target | Value | Source |
|--------|-------|--------|
| Framerate | `>= 60 FPS` (`GTX 1650`, `1080p` — `performance.target_framerate` absent from `project.yaml`) | ADR-0006 |
| Frame budget | `<= 16.67 ms` (`~4.1 ms` worst-case CPU sum; `< 8 ms` GPU — `performance.frame_budget_ms` absent from `project.yaml`) | ADR-0006, ADR-0008 |
| Draw calls | `< 50` total (`2–4` for `25–50` table cards — `performance.draw_call_limit` absent from `project.yaml`) | ADR-0006 |
| Memory ceiling | `< 1 MB` catalog, `< 5 KB` UI tables, `<= 512 KB` GZip cap (`performance.memory_ceiling_mb` absent from `project.yaml`) | ADR-0003, ADR-0004, ADR-0005 |

### Approved Libraries / Addons
- `org.effekseer.effekseerforunity@1.80.8` — approved for 2.5D tabletop VFX (`RendererType = Unity`, RasterPass) — source: `project.yaml`, `VERSION.md`, ADR-0006
- `sculta-3d@0.4.6` — approved for offline 3D dice/table asset generation (`.obj`/offline `.fbx`) — source: `project.yaml`, ADR-0006
- `com.unity.render-pipelines.universal` (planned) — approved for native URP RenderGraph — source: `VERSION.md`, ADR-0006
- `com.unity.netcode.gameobjects` (`2.x`, planned) — approved for Listen Server RPCs & `CustomMessagingManager` — source: `VERSION.md`, ADR-0002
- `com.unity.services.multiplayer` (planned) — approved for unified Relay (`dtls`) & session setup — source: `VERSION.md`, ADR-0002
- `com.unity.inputsystem` (planned) — approved for `InputSystemUIInputModule` (`activeInputHandler: 1`) — source: `VERSION.md`, ADR-0005
- `com.unity.ugui` (planned) — approved **strictly** for `EventSystem`/`InputSystemUIInputModule` compilation dependency (no runtime uGUI) — source: ADR-0005
- `com.unity.nuget.newtonsoft-json` (planned) — approved **strictly** inside `Munchkin.Foundation.Data` — source: `VERSION.md`, ADR-0003
- `com.unity.test-framework` (planned) — approved for NUnit EditMode/PlayMode tests — source: `VERSION.md`, ADR-0001

### Forbidden APIs (Unity 6000.6.11f1)
These APIs are deprecated or obsolete for Unity `6000.6.11f1` in systems Munchkin PC uses (Android OpenGLES 3.0 and DOTS/Entities entries omitted as out of scope):
- `[ServerRpc]` / `[ServerRpc(RequireOwnership = false)]` / `[ClientRpc]` — deprecated in NGO 2.x; use `[Rpc(SendTo.*)]` + `RpcInvokePermission`
- Standalone `com.unity.services.relay` package — replaced by unified `com.unity.services.multiplayer`
- `rigidbody.velocity` / `rigidbody2D.velocity` — removed in Unity 6 (applies to `Munchkin.Editor.Tools` 3D dice baker); use `linearVelocity`
- Legacy `ScriptableRenderPass.Execute` with manual `CommandBuffer`/`RTHandle` — use `RecordRenderGraph` + `AddRasterRenderPass`
- `#pragma enable_d3d11_debug_symbols` / `#pragma enable_ray_tracing_shader_debug_symbols` — use `#pragma enable_debug_symbols`
- `Hierarchy.GetAllNodeTypeHandlersBase()` — compile error in `6000.6` (applies only if custom Editor hierarchy tools are added); use `EnumerateNodeTypeHandlersBase()`
- High-GC Coroutines (`IEnumerator` / `new WaitForSeconds`) or redundant `Task` on Main Thread — use `UnityEngine.Awaitable` (never await the same instance twice)
- `StandaloneInputModule` / mixed `uGUI`+UI Toolkit raycasting — use `InputSystemUIInputModule`
- Legacy `UxmlFactory` / `UxmlTraits` (`breaking-changes.md` / ADR-0005) — use `partial` `[UxmlElement]` / `[UxmlAttribute]`
- Source: `docs/engine-reference/unity/deprecated-apis.md`, `docs/engine-reference/unity/breaking-changes.md`, ADR-0005

### Cross-Cutting Constraints
- **`.NET Standard 2.1` / `C# 9.0` Surface (`ProjectSettings.asset:683` `apiCompatibilityLevel: 6`):** Never use `.NET 5+` `IReadOnlySet<T>`, 3-arg `File.Move(src, dst, true)`, `System.Security.Cryptography.HKDF`, or C# 13 `params ReadOnlySpan<T>` — source: ADR-0003, ADR-0004, ADR-0005
- **`StringComparer.Ordinal` Everywhere:** Never use `Enum.TryParse(..., ignoreCase: true)` or culture-sensitive string matching (Turkish `I/ı/İ` safety) — source: ADR-0003, ADR-0005
- **Avoid Cyclic Value-Type Serialization (`6000.6`):** Keep cyclic gameplay object graphs out of Unity Inspector serialization in pure C# assemblies — source: `breaking-changes.md`, `current-best-practices.md`, ADR-0001
- **`Disable Domain Reload` & Zero Static State:** Keep zero mutable `static` game state, subscriber lists, or contract IDs; dispose subscriptions and clear native/NGO callbacks cleanly — source: ADR-0001, ADR-0002, ADR-0005, ADR-0006, ADR-0007, ADR-0008
- **Post-Cutoff `6000.6.11f1` Verification Gate (`QQ-02`):** Run Unity **Project Auditor** and an **IL2CPP Windows x64 Release** smoke build after installing the planned packages and setting `m_ActiveColorSpace = 1` (`Linear`), `runInBackground = 1`, `activeInputHandler = 1` — source: `VERSION.md`, ADR-0001..0008
