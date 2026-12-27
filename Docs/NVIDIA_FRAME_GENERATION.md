# NVIDIA Frame Generation: build capability

Status for the Windows x64 player, Unity **6000.0.85f2**, embedded HDRP **17.0.4**: **no DLSS Frame Generation backend**. Settings → Graphics reports it unavailable on all adapters in this build. This is a status label, not a working switch. No driver preference, graphics preset, render scale, resolution, quality tier or FPS cap is changed.

## Evidence in this checkout

- HDRP `Runtime/RenderPipeline/RenderPass/DLSSPass.cs` queries `GraphicsDeviceFeature.DLSS` and uses an input/output-resolution `DLSSContext`: the Super Resolution path. This feature check does **not** establish DLSS-G support. Neither the project manifest nor embedded HDRP contains a Streamline DLSS-G provider. The inspected `Build/Latest` player had no `sl.dlss_g.dll`, DLSS-G NGX binary or interposer. `UnityEngine.NVIDIAModule.dll` alone is not a graphics backend for FG.
- The installed `PluginAPI/IUnityGraphicsD3D12.h` (v8) exposes the existing swap chain via `GetSwapChain`, null in the Editor. `IUnityRenderingExtensions.h` can suppress Unity's own Present. Neither operation redirects factory/swap-chain creation through Streamline or makes the Player render against its proxy. An HDRP custom pass or replacing the SR DLL is not a supported substitute.
- NVIDIA's Unity integration listing concerns **Super Resolution**. DLSS-G is a different feature and can be evaluated at native rendering resolution. Generated presentation frames do not increase game simulation or input-sampling frequency.

## Native API follow-up

Unity 6000.0.85f2 `IUnityGraphicsD3D12.h` v7/v8 can retrieve the existing swap chain, D3D12 device, queue, present flags, fences and resource-state operations. Its public API has no supported factory hook or method to create/replace Unity's swap chain with the Streamline proxy; `IUnityRenderingExtensions` can override/suppress the ordinary present, not change swap chain ownership, backbuffers or lifecycle. NVIDIA's [manual integration guide](https://github.com/NVIDIA-RTX/Streamline/blob/main/docs/ProgrammingGuideManualHooking.md) requires initialization before creation and routes the DXGI factory/swap-chain and command queue lifecycle, including `CreateSwapChain`, `GetBuffer`, `ResizeBuffers`, `GetCurrentBackBufferIndex`, `SetFullscreenState`, `Present`, and `CreateCommandQueue`. Merely retrieving or presenting the existing swap chain is insufficient. Unity's [official 6.7 upscaling engineering update](https://discussions.unity.com/t/upscaling-improvements-a-new-framework-and-more-upscalers-than-ever/1743195) also explicitly reports no Frame Generation support in that framework. A Unity version upgrade alone is not a proven integration path. No new native binary, DXGI/vtable hook, or paid plugin has been installed.

## Requirements before enabling a real toggle

1. Integrate a Unity-version-compatible native DX12 presentation backend using the NVIDIA Streamline SDK. The player must route the relevant DXGI device/factory and swap-chain lifecycle through an approved integration, including resize, fullscreen and device loss. Use approved redistributables under their shipping terms; do not copy DLLs from another game. A GPU-name check, editor menu, or file-presence check is not sufficient.
2. Initialize before graphics-device creation as required by Streamline. Query `slIsFeatureSupported(sl::kFeatureDLSS_G, ...)` for the actual adapter LUID, then feature requirements/runtime state. DX11, incompatible drivers/OS, unsupported hardware or a failed backend must retain normal native presentation and have an unavailable setting.
3. Integrate Reflex frame tokens, markers and pacing, camera constants/reset, per-frame depth, motion vectors and UI-separated color or alpha; ensure buffer lifetime extends through presentation. The HUD, crosshair, map, menus and mouse cursor must not be interpolated as world geometry. Validate third-person/vehicle switching and camera cuts.
4. Then add a default-off preference, using the backend's acknowledged mode rather than the stored preference for the UI. Implement safe on/off, swap-chain transition and fallback; preserve native graphics quality. Keep off internally if initialization fails.
5. In a standalone DX12 build, compare exactly the same camera path with FG off/on/off. Report base rendered FPS and actual displayed FPS separately using Streamline state/presentation instrumentation. Check latency, p95/p99 frame times, HUD doubling, disocclusion, alt-tab, display-mode changes and fallback. An FPS limit does not enforce an instantaneous 30% GPU share. Do not start a GPU benchmark if the required ceiling cannot be enforced.

## Primary documentation

- [NVIDIA: DLSS engine integrations (separate Unity SR and Streamline SDK)](https://developer.nvidia.com/rtx/dlss)
- [Unity HDRP 17: DLSS](https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@17.0/manual/deep-learning-super-sampling-in-hdrp.html)
- [NVIDIA Streamline: core integration](https://github.com/NVIDIA-RTX/Streamline/blob/main/docs/ProgrammingGuide.md)
- [NVIDIA Streamline: DLSS-G integration, requirements and verification](https://github.com/NVIDIA-RTX/Streamline/blob/main/docs/ProgrammingGuideDLSS_G.md)
