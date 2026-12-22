# ADR-0006: 2.5D Masaüstü URP RenderGraph, Hafif Effekseer VFX & Pre-Baked Sunucu-Güdümlü Sculta 3D Zar

## Status
Accepted

## Date
2026-12-17

## Last Verified
2026-12-17

## Decision Makers
Kullanıcı + Antigravity (`unity-specialist` doğrulamalı — 4 bloklayıcı çözüldü; `TD-ADR skipped — Solo/Lean mode`)

## Summary
Unity `6000.6.11f1` üzerinde `GTX 1650 / GTX 1660 / RTX 2060` (`1080p 60+ FPS`) hedefiyle 2.5D masaüstü sahnesini native URP RenderGraph (HDR kapalı, MSAA 2x, Opaque/Depth dokuları kapalı) ve `EffekseerSettings` kilitli (`RendererType.Unity`, `enableURPRasterPass = true`, `enableDistortion = false`, `enableDepth = false`) izole `Munchkin.Presentation.Vfx.asmdef` ile kurar. Masadaki `25–50` düşük poligonlu 3D kartı `SH_Tabletop_Card.shader` (`#pragma multi_compile_instancing` + `UNITY_INSTANCING_BUFFER` + `SpriteAtlas`) ile `2–4` draw call'da çizer; Sculta 3D kaçış zarlarını ise çalışma zamanı fizik yükü ve ağ kayması olmadan `60 Hz` önceden kaydedilmiş (`Pre-Baked`) `.obj`/`.fbx` yörüngeleri ve `serverResultFace -> naturalTopFace` küp simetrisiyle `MatchServer` sonucuna birebir oturtur.

---

## Engine Compatibility

| Field | Value |
| :--- | :--- |
| **Engine** | `Unity 6000.6.11f1` (`C#`, `.NET Standard 2.1`, `URP`, `PC`, Min GPU: `GTX 1650 / GTX 1660 / RTX 2060`) |
| **Domain** | `Rendering & Physics` |
| **Layer** | `Presentation` |
| **Knowledge Risk** | `HIGH` (URP RenderGraph & Effekseer) / `MEDIUM` (Editör Fiziği `Rigidbody.linearVelocity` & `Awaitable`) |
| **References Consulted** | `docs/engine-reference/unity/VERSION.md`, `docs/engine-reference/unity/breaking-changes.md`, `docs/engine-reference/unity/deprecated-apis.md`, `docs/engine-reference/unity/current-best-practices.md`, `docs/engine-reference/unity/modules/rendering-ui-input.md`, `docs/registry/architecture.yaml`, `EffekseerURPRenderPassFeature.cs`, `Effekseer.URP.asmdef`, `EffekseerSettings.cs`, `EffekseerSystem.cs`, `unity-game/ProjectSettings/ProjectSettings.asset`, `unity-game/Packages/manifest.json` |
| **Post-Cutoff APIs Used** | URP `17.5+` Native `RenderGraph` (`RecordRenderGraph`, `AddRasterRenderPass` — `ScriptableRenderPass.Execute` `6000.5+` ile kaldırıldı), `EffekseerURPRenderPassFeature` (`org.effekseer.effekseerforunity@1.80.8`, `Effekseer.URP.asmdef` ile otomatik `EFFEKSEER_URP_SUPPORT` tanımı), `Rigidbody.linearVelocity` / `Rigidbody.angularVelocity` (yalnızca Editör-içi izole `LocalPhysicsMode.Physics3D` önizleme sahnesi), `#pragma enable_debug_symbols` |
| **Verification Required** | 1) URP kurulumunda `unity-game/ProjectSettings/ProjectSettings.asset:49` Renk Uzayının `Gamma (0)` yerine Unity Editör içinden **`Linear (1)`** yapılması ve **Project Auditor** çalıştırılması; 2) **RenderGraph Viewer** ile `MSAA 2x` + `Linear` altında yalnızca `Effekseer RasterPass` çalıştığının (`EffekseerPass` unsafe geri düşmesi ve tam-ekran arkaplan kopyası olmadığının) doğrulanması; 3) `Disable Domain Reload` altında art arda Play Mode giriş-çıkışlarında `EffekseerSystem.StopAllEffects()` ve statik önbelleklerin doğrulanması; 4) **IL2CPP Windows x64 Release** duman derlemesinde `EffekseerUnity.dll` ve `EffekseerFixedShader` varyantlarının (`ShaderVariantCollection`) budanmadığının testi; 5) `36` çiftlik (`6 × 6`) `serverResultFace -> naturalTopFace` küp simetrisi EditMode testi ve Editör `PhysicsScene.Simulate(1f / 60f)` zar kaydedicisinin sınanması; 6) Mipmap'li `SpriteAtlas` ile 2B UI Toolkit kart keskinliği ve `GTX 1650 / 1080p` üzerinde `>= 60 FPS`, `< 8 ms` GPU, `< 50` draw call, `0 B/frame` kalıcı GC profillemesi |

---

## ADR Dependencies

| Field | Value |
| :--- | :--- |
| **Depends On** | `ADR-0001`, `ADR-0002`, `ADR-0003`, `ADR-0005` *(tümü `Accepted`)* |
| **Enables** | `ADR-0009` *(isteğe bağlı masaüstü ses mikseri ve ince shader/efekt cilası)*, `/ux-design`, Sculta 3B varlık ve Effekseer VFX üretim hattı |
| **Blocks** | `#8 2.5D Tabletop, 3D Dice & VFX` 3B sahne, masa kartları, Sculta zar ve VFX hikayeleri ile `#5` kaçış zarı sunum hikayeleri *(henüz epic/story oluşturulmadı)* |
| **Ordering Note** | `ADR-0001`, `ADR-0002`, `ADR-0003` ve `ADR-0005` kabul edilmiştir; 3B masa raycast kapısı `ADR-0005` `IPointerUiGate` üzerine oturur. |

---

## Context

### Problem Statement
Munchkin PC arkadaş grubunda yüksek donanımlı kartların (RTX 5070) yanında **`GTX 1650`, `GTX 1660` ve `RTX 2060`** sınıfı ekran kartları da bulunmaktadır. Bu nedenle 2.5D masaüstü sahnesi abartılı gölgelendiriciler veya ağır tam-ekran efektlerle GPU'yu yormadan, sade ama temiz ve okunaklı bir görsellikle **`1080p` çözünürlükte rahat `60+ FPS`** vermelidir. Ayrıca `6000.6.11f1` kaynak incelemesinde (`unity-specialist`) dört kritik teknik tehlike doğrulanmıştır:
1. **Effekseer Sessiz Geri Düşmesi (`EffekseerSettings.cs` & `EffekseerSystem.cs:189`):** Paket varsayılanlarında `enableDistortion = true` ve `enableDepth = true` olduğundan `CanUseURPRasterPass` sessizce `false` döner, `AddUnsafePass`'e düşer ve her karede iki kez tam-ekran arkaplan/derinlik blit kopyası yapar.
2. **`MaterialPropertyBlock` + SRP Batcher Çakışması:** Standart URP Shader Graph materyali (`UnityPerMaterial`) üzerinde `MaterialPropertyBlock` kullanmak SRP Batcher'ı bozup instancing de yapmadığından `25–50` kartta gereksiz draw call artışı yaratır.
3. **3B Zar Simetrisi & İçe Aktarım Boşluğu:** Çocuk zar mesh'inin rotasyonu `naturalTopFace -> serverResultFace` yerine `serverResultFace -> naturalTopFace` yönünde kurulmazsa `90°` yüz geçişlerinde yanlış yüz üste gelir; ayrıca `manifest.json` içinde `glTFast` olmadığından Unity Sculta `.glb` dosyasını doğrudan içe aktarmaz.
4. **Proje Renk Uzayı (`ProjectSettings.asset:49`):** Proje şu anda `Gamma (0)` durumundadır; URP + `EffekseerSettings.MaintainGammaColorInLinearSpace` için `Linear (1)` geçişi gereklidir.

### Constraints
- **`ADR-0001` / `ADR-0002` / `ADR-0003` / `ADR-0005` (`docs/registry/architecture.yaml`):**
  - `Presentation` katmanı oyun durumuna asla sahip olamaz (`ui_direct_state_mutation` yasak); yalnızca `Contracts` tüketir.
  - Kaçış zarı (`1–6`) tek yetkilisi `MatchServer` (`match_seed`)’dir (`ADR-0002`).
  - Kart görselleri asla `Resources.Load()` ile değil, `ADR-0005` `ICardArtProvider` (`SpriteAtlas`) ile çözülür.
  - 3B masa raycast'i yalnızca `ADR-0005` `IPointerUiGate` izin verdiğinde çalışır; sağ-tık bağlam menüsü `IUiScreenCoordinator` üzerinden UI Toolkit'e açılır.
- **`shader-code.md`:** Yalnızca `#pragma enable_debug_symbols` (`#pragma enable_d3d11_debug_symbols` yasak), fragment içinde dinamik dallanma yerine `step()`/`smoothstep()`/`lerp()`, `half` hassasiyet ve minimum varyant sayısı.
- **`scene-files.md`:** URP varlıkları, `EffekseerSettings.asset`, Renk Uzayı, `DiceTrajectoryLibrary.asset`, prefab ve sahneler yalnızca Unity Editör (veya `AssetDatabase` Editör araçları) içinde oluşturulup düzenlenir; asla elle YAML veya `.meta` düzenlenmez.
- **`engine-code.md`:** Sıcak yolda (`Update`, raycast, tween, VFX/zar oynatımı) `0 B` GC tahsisi; `Rigidbody.linearVelocity` kullanımı (`Rigidbody.velocity` derlenmez).

### Requirements
- **`TR-ui-001 (provisional)` (Rendering & Physics bölümü):** 2.5D masa kamerası, dik `Equipped` ve `90°` yatay `InBackpack` kart görünümleri, Effekseer `RecordRenderGraph` VFX ve Sculta 3D zarlar.
- **`TR-combat-005 (provisional)` (Zar sunumu):** `MatchServer` sonucunu (`1–6`) kesin gösteren Sculta 3D kaçış zarı + sekme/iniş ses olayları (`#10`).
- **Onaylı `#1, #3, #4, #5` GDD `## Visual/Audio Requirements` & `## Game Feel`:** `<= 150–200 ms` kararlı kart inişleri, `8.0` sn tek-kart kilit kıvılcımı, `90°` soluk pasif eşya görünümü, `ReducedMotion` uyumu ve yalnızca renge dayalı olmayan görsel kodlama.

---

## Decision

### 1. Native URP RenderGraph, `GTX 1650` Bütçesi & Kilitli `EffekseerSettings` (`4-A`)
- **URP Forward + Native RenderGraph (`Compatibility Mode` Kapalı):**
  - `UniversalRenderer` (Forward), **`Linear` Renk Uzayı** (`ProjectSettings.asset:49` Unity Editör'den `Gamma -> Linear` yapılır), **HDR Kapalı (`Off`)**, **MSAA `2x`** (ayarlar menüsünden `Kapalı / 2x / 4x`), **`OpaqueTexture` Kapalı (`Off`)**, **`DepthTexture` Kapalı (`Off`)**, **SSAO / Decals / ScreenSpaceShadows Kapalı (`Off`)**, **SRP Batcher Açık (`On`)**.
  - **Işıklandırma:** Tek `Directional Light` (`1024`–`2048` gölge haritası, `1–2` kademe, sıkı `20–25 m` Shadow Distance; ek ışık gölgeleri kapalı) + hafif çevre/kenar dolgu ışığı.
- **Effekseer `1.80.8` (`EffekseerURPRenderPassFeature`) Zorunlu Ayar Kilidi:**
  - `EffekseerURPRenderPassFeature` (`RenderPassEvent.AfterRenderingTransparents`, yalnızca `TabletopVfx` `LayerMask`) native `RecordRenderGraph` kullanır.
  - **`EffekseerSettings.asset` Kilitleri:**
    1. **`RendererType = EffekseerRendererType.Unity`** *(Windows D3D11/D3D12/Vulkan tutarlılığı için `Native` bırakılmaz; `RasterCommandBuffer.DrawProcedural` ile MSAA altında state sızıntısı önlenir)*.
    2. **`enableURPRasterPass = true`**, **`enableDistortion = false`**, **`enableDepth = false`** *(bu iki bayrak `false` yapılmazsa `EffekseerSystem.cs:189` sessizce `AddUnsafePass`'e düşer ve kare başına iki tam-ekran kopya yapar)*.
    3. **`DoStartNetworkAutomatically = false`** *(derlemelerde TCP `60000` portunun açılmasını engeller)*.
    4. **`effectInstances = 2048`**, **`maxSquares = 2048`** (varsayılan `8192` yerine masaüstü bütçesi).
    5. **`PlayerSettings -> Preloaded Assets`** listesine `EffekseerSettings.asset` eklenir (`Resources.Load` bağımlılığı olmadan başlangıçta yüklenir).
    6. `.efkefc` dosyalarında **sıfır gömülü ses** bulunur; tüm efekt sesleri `IDomainEventBus` → `#10 Tabletop Audio` üzerinden çalar.
- **VFX Bütçesi & Derleme İzolasyonu (`Munchkin.Presentation.Vfx.asmdef`):**
  - Effekseer bağımlılığı kardeş **`Munchkin.Presentation.Vfx.asmdef`** (`Munchkin.Foundation.Contracts`, `Effekseer`, `allowUnsafeCode: false`, `useGUIDs: false`) içine alınır ve yalnızca `Munchkin.Bootstrap` içinde bağlanır.
  - Sahnede ikinci bir `EffekseerRuntime` GameObject'i **asla** konmaz (`EffekseerRuntime` `BeforeSceneLoad`'da kendisi oluşur). Maç kapanışında ve adaptör `OnDisable`/`OnDestroy` anında `EffekseerSystem.StopAllEffects()` çağrılır.
  - **Ölçülü Görsel Bütçe:** Eşzamanlı en fazla **`8`** aktif efekt, ipucu başına **`<= 150`** parçacık, masada toplam **`<= 600`** aktif parçacık, `0.35–1.2` sn temiz efekt ömrü; `ReducedMotion == true` iken yalnızca hafif solma/mühür parlaması oynar. IL2CPP derlemeleri için `EffekseerFixedShader` varyantları `ShaderVariantCollection` ile önceden ısıtılır.

### 2. Pre-Baked Sculta 3D Zar (`1-A`) & Doğru Küp Simetrisi (`serverResultFace -> naturalTopFace`)
- **Sculta Varlık İçe Aktarım Hattı:** Sculta `.obj`, `.glb`, `.blend` üretir ancak `.fbx` üretmez ve projede `glTFast` yoktur. Ek paket karmaşası olmadan Sculta → Unity mesh aktarımı yerel **`.obj`** (veya çoklu materyal gerekirse çevrimdışı Blender `.blend/.glb → .fbx`) olarak kilitlenir; asla paket eklemeden doğrudan `.glb` içe aktarılmaz. Zar bütçesi **`500–1,200`** üçgen, masa/tepsi **`<= 3,000–5,000`** üçgen ile sınırlandırılır.
- **Editör Zar Kaydedicisi (`Munchkin.Editor.Tools.asmdef` — `includePlatforms: ["Editor"]`):**
  - İzole `LocalPhysicsMode.Physics3D` önizleme sahnesinde `PhysicsScene.Simulate(1f / 60f)` + `Rigidbody.linearVelocity` / `Rigidbody.angularVelocity` kullanarak **`16` (`12–20`)** doğal yuvarlanma/sekme yörüngesi üretip `DiceTrajectoryLibrary` (`ScriptableObject`) içine kaydeder.
  - **Doğrulama Kuralları:** `60 Hz` örnekleme (`~75–120` kare ≈ `3–4 KB`/yörünge, kareler arası dönüş `< 90°`), `Quaternion.Dot(prev, curr) >= 0` işaret sürekliliği, tam merkezlenmiş geometrik pivot (`|mesh.bounds.center| < 1e-3`), Batı tarzı karşı-yüz toplamı `= 7` (`1↔6`, `2↔5`, `3↔4`), yamuk duruş (`cocked`) reddi (`Vector3.Dot(worldTopNormal, Vector3.up) <= 0.995f`) ve `#10` ses taşmasını önlemek için `>= 45 ms` debounce edilmiş `0..1` şiddetli çarpma ses zaman damgaları.
- **Çalışma Zamanı Oynatımı (`IDicePresentationService`):**
  - `MatchServer`'dan gelen `EscapeDieRolledEvent(int serverResultFace, uint visualSeed)` olayıyla `visualSeed` üzerinden belirlenen hazır yörüngeyi seçer.
  - Ebeveyn `DiceRoot` kaydedilmiş `R_baked(t)` pozisyon/rotasyonunu oynatırken, çocuk `VisualDiceMesh` nesnesine **`serverResultFace` normalini `naturalTopFace` normaline eşleyen** 24 elemanlı küp dönme grubu (`O`) içindeki sabit yerel `Q_offset` uygulanır (`R_baked(end) * Q_offset * v_server == Vector3.up`).
  - `Vector3.Lerp` / `Quaternion.Slerp` ile çalışma zamanında **sıfır 3D fizik maliyetiyle** pürüzsüz oynatılır ve kaydedilmiş sekme zamanlarında `DiceBounceSfxEvent` yayınlanır. `ReducedMotion == true` durumunda `0.20` sn hızlı yerleşme + tek iniş sesi oynar.

### 3. 3D Masa Kartları (`Equipped` Dik / `90° InBackpack`) & GPU-Instanced URP HLSL Shader
- **Hafif Havuzlanmış 3D Kart Mesh'i:** Maç başında `64` adet çift yüzlü düşük poligonlu (`~12–24` üçgen; masada toplam `< 1,000` üçgen) `TableCardView` havuzlanır. Kartlarda `ShadowCastingMode.Off` kullanılır; derinlik hissi kart altındaki ucuz kontak gölge dörtgeniyle verilir.
- **GPU Instancing Kilitli Özel HLSL Shader (`SH_Tabletop_Card.shader`):**
  - `MaterialPropertyBlock` kullanıldığında SRP Batcher'ı kıran standart Shader Graph yerine **`SH_Tabletop_Card.shader`** (`#pragma multi_compile_instancing`, `UNITY_INSTANCING_BUFFER_START(Props)`, `#pragma enable_debug_symbols`, dinamik fragment dallanması yerine `step`/`smoothstep`/`lerp`, `half` hassasiyet, kullanılmayan sis/lightmap/kademe varyantları kapalı) yazılır.
  - `ICardArtProvider` `SpriteAtlas` sayfası başına yalnızca `1` paylaşımlı `Material` (`enableInstancing = true`) ve önbellekli `MaterialPropertyBlock` + `Shader.PropertyToID` kullanılır → masadaki `25–50` kart toplam **`2–4` draw call** ile (`0` materyal/mesh klonlama) çizilir.
- **Zorunlu `SpriteAtlas` Ayarları (`ADR-0003`/`ADR-0005`):** **`Allow Rotation = false`**, **`Tight Packing = false` (`FullRect`)**, **`Padding >= 8 px`** (UV kırpma ve komşu kart taşmasını önler), `Generate Mip Maps` açık + `Aniso Level 4–8` (45°–55° eğimde bulanıklığı önler).
- **Durum Kodlaması (Yalnızca Renge Dayalı Olmayan):** `Equipped` (`0°` dik, canlı), `InBackpack` (`90°` yatay dönük, `_Desaturate` + üzeri çizili/pasif rozeti), *Hamal* kilit ikonu, *Hile* rozeti ve *Lanetli Zamazingo* uyarı ikonu.

### 4. 2.5D Kamera, `IPointerUiGate` + `RaycastNonAlloc` & Sıfır-Tahsisli Kart Tween Havuzu
- **2.5D Kamera (`ITabletopCameraController`):** Sabit eğimli hafif perspektif (`~45°–55°` pitch, `35°–42°` FOV), `< 16:9` pencerelerde kenar koltuk kesilmesini önlemek için `Camera.HorizontalToVerticalFieldOfView` tabanlı minimum yatay FOV kilidi ve savaş/kaçış zarı anlarında `<= 250 ms` yumuşak odak yakınlaşması (`ReducedMotion` açıkken veya faz değişiminde sabitlenir/iptal olur).
- **3B Seçim & `RaycastNonAlloc` Sıralaması:** 3B masa fare sorguları yalnızca `ADR-0005` `IPointerUiGate.IsPointerOverBlockingUi(Pointer.current.position.ReadValue()) == false` ise çalışır. Ön-tahsisli `RaycastHit[8]` ile `Physics.RaycastNonAlloc(..., tabletopCardLayerMask, QueryTriggerInteraction.Ignore)` çağrılır; `RaycastNonAlloc` sırasız döndüğü için `0..hitCount-1` döngüsüyle **en küçük `hit.distance`** seçilir. `Physics.autoSyncTransforms = false` kalır; kayan kartlar (`isGliding`) geçici olarak etkileşim dışı tutulur.
- **Sıfır-Tahsisli Tween Sürücüsü (`CardTweenSlot[64]`):** Tek bir `TabletopPresentationDriver` sabit `64` slotluk değer-tipi struct dizisini günceller (`<= 150–200 ms`, `_activeCount == 0` iken bileşen devre dışı kalır). Slotlar `CardInstanceId` ile anahtarlanır; uçuş ortasında yeni yetkili durum gelirse mevcut konumdan yumuşakça yeniden hedeflenir. `ReducedMotion == true` iken `0 ms` anlık yerleşme veya `<= 50 ms` solma uygulanır.

### Architecture Diagram

```text
[IDomainEventBus (Contracts)] ──► [TabletopPresentationDriver] (CardTweenSlot[64] + IPointerUiGate + RaycastNonAlloc[8])
        │                                    ├──► [TableCardView Havuzu (64 x ~16 üçgen)] ──► [SH_Tabletop_Card (GPU Instancing: 2–4 DC)]
        │                                    ├──► [DicePresentationAdapter (16 Pre-Baked 60Hz)] ──► [VisualDiceMesh (serverResult->naturalTop)]
        │                                    └──► [TabletopCameraController (45–55° + Min HFOV)]
        │
        ├──► [Munchkin.Presentation.Vfx (Kardeş .asmdef)] ──► [EffekseerSystem (RendererType.Unity + RasterPass + Distortion/Depth OFF)]
        └──► [Munchkin.Presentation.Audio (#10)]          ◄── [DiceBounceSfxEvent / VfxCue (Gömülü Effekseer sesi YOK)]
```

### Key Interfaces

```csharp
namespace Munchkin.Foundation.Contracts
{
    public enum VfxCue
    {
        CardPlaySpark,
        CurseCancelFlash,
        PostCombatSealLock,
        EscapeSuccessBurst,
        BadStuffSmoke,
        HirelingSacrifice,
        LevelUpCelebrate
    }

    public readonly struct VfxCueRequestedEvent
    {
        public VfxCue Cue { get; }
        public float WorldX { get; }
        public float WorldY { get; }
        public float WorldZ { get; }

        public VfxCueRequestedEvent(VfxCue cue, float worldX, float worldY, float worldZ)
        {
            Cue = cue;
            WorldX = worldX;
            WorldY = worldY;
            WorldZ = worldZ;
        }
    }

    public readonly struct DiceBounceSfxEvent
    {
        public float NormalizedIntensity { get; }
        public bool IsFinalSettle { get; }

        public DiceBounceSfxEvent(float normalizedIntensity, bool isFinalSettle)
        {
            NormalizedIntensity = normalizedIntensity;
            IsFinalSettle = isFinalSettle;
        }
    }
}

namespace Munchkin.Presentation.Vfx
{
    public interface ITabletopVfxService
    {
        int ActiveEffectCount { get; }
        void PlayCue(Munchkin.Foundation.Contracts.VfxCue cue, UnityEngine.Vector3 worldPosition, bool reducedMotion);
        void StopAll();
    }
}

namespace Munchkin.Presentation.Tabletop
{
    public interface IDicePresentationService
    {
        bool IsRolling { get; }
        void PlayServerEscapeRoll(int serverResultFace, uint visualSeed, bool reducedMotion);
        void CancelImmediate();
    }

    public interface ITabletopCameraController
    {
        void FocusCombatCenter(bool immediate);
        void FocusEscapeDice(bool immediate);
        void ResetToOverview(bool immediate);
    }
}
```

### Implementation Guidelines
1. `EffekseerSettings` üzerinde **`RendererType = Unity`**, **`enableURPRasterPass = true`**, **`enableDistortion = false`**, **`enableDepth = false`**, **`DoStartNetworkAutomatically = false`** ve `Preloaded Assets` kaydı zorunludur; URP `Compatibility Mode`, `OpaqueTexture` ve `DepthTexture` kapalı tutulmalıdır.
2. `.efkefc` dosyalarında **asla** gömülü ses bulunmamalı, sahneye ikinci `EffekseerRuntime` eklenmemeli ve maç sonu/`OnDisable`'da `EffekseerSystem.StopAllEffects()` çağrılmalıdır.
3. 3B masa kartlarında GPU Instancing olmadan (`Shader Graph` `UnityPerMaterial` ile) `MaterialPropertyBlock` **asla** kullanılmamalı; `SH_Tabletop_Card.shader` (`#pragma multi_compile_instancing`) + `SpriteAtlas` (`Allow Rotation = false`, `Tight Packing = false`, `Padding >= 8 px`) kullanılmalıdır.
4. Özel shader'larda yalnızca `#pragma enable_debug_symbols` kullanılmalı (`enable_d3d11_debug_symbols` yasak), fragment dallanması yapılmamalıdır.
5. Sculta mesh'leri `.obj` (veya çevrimdışı `.fbx`) ile aktarılmalı, zar pivotu geometrik merkezde (`|bounds.center| < 1e-3`) olmalı ve çocuk mesh küp simetrisi **`serverResultFace -> naturalTopFace`** yönünde uygulanmalıdır.
6. Editör zar kaydedicisi `Rigidbody.linearVelocity` / `angularVelocity` (`60 Hz`, `PhysicsScene.Simulate`) kullanmalıdır (`Rigidbody.velocity` yasak).
7. 3B masa raycast'i yalnızca `IPointerUiGate.IsPointerOverBlockingUi == false` iken `RaycastHit[8]` + `Physics.RaycastNonAlloc` ile çalışmalı ve en küçük `hit.distance` seçilmelidir; kart inişleri `CardTweenSlot[64]` struct havuzuyla sıfır tahsisle sürülmelidir.

---

## Alternatives Considered

### Alternative 1: Canlı Fizik Zarı + Son An Tork Düzeltmesi & `Shader Graph` + `MaterialPropertyBlock`
- **Description:** Zar her atışta canlı fizikle atılıp durmaya yakın düzeltme torku alır; kartlar Shader Graph + `MaterialPropertyBlock` kullanır.
- **Pros:** Editör kayıt aracına gerek kalmaz.
- **Cons:** Son an torku zarda yapay "sihirli dönme" hissi yaratır ve istemciler arası görseli ayrıştırır; Shader Graph üzerinde MPB kullanımı SRP Batcher'ı kırarak `25–50` draw call oluşturur.
- **Rejection Reason:** Hem GTX 1650 çizim verimliliği hem zar doğruluğu nedeniyle reddedildi.

### Alternative 2: Fiziksiz Keyframe Zar + Yalnızca Unity `ParticleSystem` + HDR/SSAO
- **Description:** Zar elle animasyonlanır, `EffekseerForUnity` yerine yalnızca `ParticleSystem` kullanılır ve HDR + SSAO + tam gölgeler açılır.
- **Pros:** Tek sistem üzerinden yürür.
- **Cons:** Kurulu `org.effekseer.effekseerforunity@1.80.8` yatırımı atıl kalır; HDR + SSAO GTX 1650 `1080p` bellek bant genişliğini gereksiz tüketir; el yapımı zar animasyonu gerçek fizik ağırlığını kaybeder.
- **Rejection Reason:** GTX 1650 donanım hedefi ve mevcut Effekseer araç seti uyumu nedeniyle reddedildi.

---

## Consequences

### Positive
- GTX 1650 / 1660 / RTX 2060 sistemlerde `1080p 60+ FPS` (`< 8 ms` GPU, `< 50` draw call, `0 B` GC) rahatça korunurken RTX 5070 gibi yüksek GPU'larda da temiz, keskin 2.5D masaüstü kalitesi sunulur.
- `EffekseerSettings` kilitleri sayesinde native URP `AddRasterRenderPass` tam-ekran arkaplan kopyası yapmadan çalışır.
- `Pre-Baked` 60 Hz zarlar sıfır çalışma zamanı fizik maliyetiyle gerçek fizik hissi ve `%100` sunucu yüzü garantisi verir.

### Negative
- Sculta zarın Editör'de `Munchkin.Editor.Tools` ile bir kez `16` yörüngeye kaydedilmesi ve `36` simetri testinin kurulması gerekir.
- `.shader` HLSL dosyası (GPU Instancing) görsel düğüm editörü yerine metin tabanlı bakım gerektirir (küçük ve sabit tek shader olduğu için maliyeti düşüktür).

---

## Risks
1. **Effekseer `Disable Domain Reload` & IL2CPP Shader Varyantları:** `EffekseerSystem` statik önbellekleri Play Mode tekrarlarında kalabilir veya IL2CPP `EnableKeyword` varyantları budanabilir → **Azaltma:** `StopAllEffects()` temizliği, `ShaderVariantCollection` ön-ısıtması, Editör/IL2CPP doğrulama kapıları.
2. **2B UI Toolkit vs Mipmap'li `SpriteAtlas` Keskinliği:** 3B eğimli kartlar için açılan mipmap'lerin 2B UI'da bulanıklık yapmaması gerekir → **Azaltma:** Aniso `4–8` + UI Toolkit mip 0 doğrulaması (`Verification Required`).
3. **`Gamma -> Linear` Geçişinde Mevcut Renk Dengesi:** Renk uzayı değişiminde masa/kart parlaklık ayarı gerekebilir → **Azaltma:** URP kurulumuyla birlikte ilk sahne ışıklandırması doğrudan `Linear` üzerinde kalibre edilir.

---

## GDD Requirements Addressed

| GDD System | Requirement | How This ADR Addresses It |
| :--- | :--- | :--- |
| `#8 2.5D Tabletop` (`[Provisional]`) | `TR-ui-001 (provisional)`: 2.5D kamera, dik/`90°` kartlar, Effekseer `RecordRenderGraph`, Sculta 3D zar | Native URP RenderGraph, `Munchkin.Presentation.Vfx`, `SH_Tabletop_Card.shader` ve `Pre-Baked` 60 Hz zar |
| `combat-bribery.md` | `TR-combat-005 (provisional)`: Sunucu yetkili zar sunumu, `8.0` sn kilit kıvılcımı, `ReducedMotion` & `<= 200 ms` iniş | `serverResultFace -> naturalTopFace` küp simetrisi, `VfxCue.PostCombatSealLock` (`<= 8` efekt) ve `CardTweenSlot[64]` |
| `card-deck-engine.md` & `character-equipment.md` | `90° InBackpack` soluk pasif görünüm, *Hamal*/*Hile*/*Lanetli* vurgu & `<= 150 ms` iniş | Instanced `_Desaturate` + ikon katmanı ve sıfır-tahsisli `CardTweenSlot[64]` |
| `turn-state-machine.md` | Aktif koltuk vurgusu, 5 faz geçişi ve zafer kutlama sinyalleri | `ITabletopCameraController` + `VfxCue.LevelUpCelebrate` |

---

## Performance Implications (`GTX 1650 / 1080p` Bütçesi)
- **GPU / Draw Calls:** Masa kartları `2–4` draw call (`< 1,000` üçgen), zar `1` draw call (`<= 1,200` üçgen), toplam sahne `< 50` draw call, hedef GPU süresi **`< 8 ms`** (`60+ FPS` rahat marj), HDR/SSAO/Opaque/Depth kapalı, MSAA `2x`.
- **CPU / GC:** Çalışma zamanında sıfır 3D fizik simülasyonu, `CardTweenSlot[64]` ve `RaycastHit[8]` ile kararlı durumda **`0 B/frame`** GC tahsisi.
- **Memory:** `16` zar yörüngesi `~50–65 KB`; `2–4` BC7 `SpriteAtlas` + düşük poligonlu Sculta `.obj` mesh'leri.

---

## Migration Plan
Proje yeşil alan aşamasındadır (`unity-game/Assets/Scripts/Presentation/` henüz boş). URP, InputSystem ve uGUI (EventSystem) paketleri kurulduğunda Unity Editör'den Renk Uzayı **`Linear`** yapılacak, `EffekseerSettings.asset` `Preloaded Assets`'e eklenip kilitlenecek ve `Munchkin.Presentation.Vfx.asmdef` + `Munchkin.Editor.Tools.asmdef` oluşturulacaktır.

---

## Validation Criteria
1. **RenderGraph Viewer:** `Effekseer RasterPass` aktif görünür; sıfır `EffekseerPass` unsafe geri düşmesi ve sıfır tam-ekran arkaplan kopyası doğrulanır.
2. **EditMode Zar Simetri Testi (`36` Çift):** Tüm `(naturalTopFace, serverResultFace)` çiftlerinde `Vector3.Dot(R_baked_end * Q_offset * CanonicalNormal[serverResultFace], Vector3.up) > 0.999f` geçer.
3. **Frame Debugger & Profiler (`GTX 1650 / 1080p`):** Masa kartları `2–4` instanced draw call, toplam `< 50` draw call, GPU `< 8 ms`, `>= 60 FPS`, kararlı durumda `0 B` GC Alloc doğrulanır.
4. **Domain Reload & IL2CPP & Auditor:** `Disable Domain Reload` altında ardışık Play Mode tekrarları, `IL2CPP Windows x64 Release` duman derlemesi ve Unity `6000.6.11f1` **Project Auditor** hatasız geçer.

---

## Related
- [Master Architecture v1](architecture.md) · [Architecture Stances Registry](../registry/architecture.yaml)
- [ADR-0001](adr-0001-pure-csharp-core-asmdef-event-bus.md) · [ADR-0002](adr-0002-ngo2-authority-privacy-relay-rtt-fifo.md) · [ADR-0003](adr-0003-card-catalog-json-newtonsoft-dto-loader.md) · [ADR-0005](adr-0005-ui-toolkit-input-system-localization.md)
- [Unity 6000.6.11f1 Version Reference](../engine-reference/unity/VERSION.md) · [Rendering, UI & Input Reference](../engine-reference/unity/modules/rendering-ui-input.md) · [Breaking Changes](../engine-reference/unity/breaking-changes.md) · [Deprecated APIs](../engine-reference/unity/deprecated-apis.md)
- [Card & Deck GDD](../../design/gdd/card-deck-engine.md) · [Turn State GDD](../../design/gdd/turn-state-machine.md) · [Character GDD](../../design/gdd/character-equipment.md) · [Combat & Bribery GDD](../../design/gdd/combat-bribery.md)
