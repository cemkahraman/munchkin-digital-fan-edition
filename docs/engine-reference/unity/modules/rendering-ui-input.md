# Unity 6 Modül Referansı — URP RenderGraph, Arayüz & Girdi

> **Son doğrulama (Last verified)**: 2026-12-16 · **Risk Düzeyi**: HIGH

## URP RenderGraph & Effekseer VFX
- Unity 6 URP varsayılan olarak **RenderGraph** üzerinde çalışır (`RecordRenderGraph` + `AddRasterRenderPass`).
- **Yerel Doğrulama:** `unity-game/Library/PackageCache/org.effekseer.effekseerforunity@b494598cee5c/.../EffekseerURPRenderPassFeature.cs:234` satırı `public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)` metodunu doğrudan uygulamaktadır.
- **Mimari Sonuç:** RenderGraph doğal (native) modda bırakılır (**Compatibility Mode açılmaz**). Özel masaüstü dış hat / parlama shader'ları yazılacaksa URP RenderGraph geçişlerini ve hata ayıklama gerekiyorsa `#pragma enable_debug_symbols` direktifini kullanmalıdır.

## UI Toolkit vs uGUI Sınırı
- Unity 6, C# ViewModel özelliklerini doğrudan UXML'e bağlayan yerel **UI Toolkit çalışma zamanı veri bağlama (runtime data binding)** özelliğini sunar.
- Her iki sistem bir arada bulunursa katı biçimde ayrıştırılmalıdır; eski reflection tabanlı özel UXML öznitelikleri kullanılmamalıdır.
- **Munchkin PC Ayrımı:** 2.5D masa kartları (`Equipped` dik vs `90°` yatay `InBackpack`) ve Sculta 3D zarları 3D dünya uzayında (URP mesh/sprite + Fizik/Raycast) yer alır; Lobi, HUD, Rüşvet/Reaksiyon pencereleri ve Ayarlar için **UI Toolkit** veya izole **uGUI** seçimi ilgili ADR ile netleştirilecektir.

## Input System (`com.unity.inputsystem`)
- `EventSystem` üzerinde her zaman **`InputSystemUIInputModule`** kullanın (eski `StandaloneInputModule` kullanmayın).
- `UIDocument` kullanıldığında `PanelSettings` varlığına açık Input Action Asset (`Navigate`, `Submit`, `Cancel`) atayarak klavye/gamepad gezinmesinin çift tetiklenmesini veya 3D masa kartı raycast'lerine sızmasını önleyin.
- Proje kuralı (`ui-code.md`): Tüm etkileşimli arayüz öğeleri hem **klavye/fare** hem **gamepad** girdisini desteklemelidir.

## 3D Zar Fiziği (`com.unity.modules.physics`)
- Hız erişiminde her zaman **`Rigidbody.linearVelocity`** ve **`Rigidbody.angularVelocity`** kullanın (`Rigidbody.velocity` derlenmez).
- `combat-bribery.md` gereği zar sonucunun tek yetkilisi `MatchServer` (`match_seed`) olduğundan Sculta 3D zar fiziği sunum katmanında sunucunun belirlediği yüze yakınsayan / o yüzü gösteren şekilde çalışır.
