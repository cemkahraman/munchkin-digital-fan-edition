# Unity 6 (`6000.6.11f1`) — Kullanımdan Kalkan API'ler ("X Kullanma → Y Kullan")

> **Son doğrulama (Last verified)**: 2026-12-16

| Alan | Eski / Kaldırılan (KULLANMA) | Unity `6000.6.11f1` Karşılığı (BUNU KULLAN) |
| :--- | :--- | :--- |
| Ağ (NGO 2.x) | `[ServerRpc]` | `[Rpc(SendTo.Server)]` |
| Ağ (NGO 2.x) | `[ServerRpc(RequireOwnership = false)]` | `[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]` |
| Ağ (NGO 2.x) | `[ClientRpc]` | `[Rpc(SendTo.ClientsAndHost)]` (veya `SendTo.NotServer`, `SendTo.Owner`, `SendTo.SpecifiedInParams`) |
| Ağ (UGS) | Bağımsız `com.unity.services.relay` paketi | Birleşik `com.unity.services.multiplayer` + `RelayServerData` + `UnityTransport` |
| Fizik (3D / 2D) | `rigidbody.velocity` / `rigidbody2D.velocity` | `rigidbody.linearVelocity` / `rigidbody2D.linearVelocity` |
| Görüntüleme (URP) | Manuel `CommandBuffer` / `RTHandle` içeren eski `ScriptableRenderPass.Execute` | `ScriptableRenderPass.RecordRenderGraph` + `RenderGraph.AddRasterRenderPass` |
| Shader | `#pragma enable_d3d11_debug_symbols` / `#pragma enable_ray_tracing_shader_debug_symbols` | `#pragma enable_debug_symbols` |
| Çekirdek / Hiyerarşi | `Hierarchy.GetAllNodeTypeHandlersBase()` (ve 6.0–6.5 eski `Unity.Hierarchy` API'leri) | `EnumerateNodeTypeHandlersBase()` |
| Asenkron Bekleme | Yüksek GC üreten Coroutine (`IEnumerator` / `new WaitForSeconds`) veya ana iş parçacığı için gereksiz `Task` | Unity 6 `Awaitable` (`Awaitable.NextFrameAsync`, `WaitForSecondsAsync`, `FixedUpdateAsync`) — aynı örnek iki kez `await` edilmez |
| Arayüz Girdisi | Eski `StandaloneInputModule` / eşgüdümsüz raycaster karışımı | `InputSystemUIInputModule` + `PanelSettings` içinde açık Input Action Asset ataması |
