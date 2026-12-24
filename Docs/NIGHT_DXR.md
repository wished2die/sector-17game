# Night rendering and native HDRP DXR (0.43)

Unity 6000.0.85f2 / HDRP 17.0.4. The Windows build lists D3D12 first and D3D11 second. `Sector17-DX12.exe` explicitly selects DX12; `Sector17-DX11.cmd` explicitly selects DX11. The Ray Tracing option is available only when Unity reports a D3D12 adapter with ray-tracing shader support and the active HDRP pipeline supports it. The DX11 fallback retains screen-space effects and raster shadows.

## Rendering configuration

- HDRP Balanced, High Fidelity and Performant support Ray Tracing and screen-space shadows; camera frame defaults enable the required lighting, AO/SSR, transparent SSR and transparent depth prepass. The production quality assets retain their other quality-tier settings.
- `HdrpWorldLighting` maintains a separate nighttime runtime Volume and only enables native ray effects outside at night on a supported adapter when the player chooses DXR.
- Moon: sRGB #8EB2E5; clear-weather maximum 1.2 lux; angular shadow diameter 2°, four traced shadow samples, filtered. The moon travels smoothly on a separate vertical arc, reaching 20° at 20:25 and 90° at 00:00. Weather dims the moon without shifting it. Solar path and daytime exposure remain separate.
- Physical sky uses a dark space-emission gradient (#060B16 zenith, #122036 horizon); volumetric fog: #111E32, 80–120 m mean free path depending on weather, 92 m top height. Fixed exposure is calculated continuously from sun/moon luminance rather than hard-coding EV 0.5. Night bloom is 0.25, threshold 1.1; ACES remains active.
- RTGI Quality: two samples, one bounce, 50 m ray length, radiance clamp, full-resolution denoiser and second denoiser pass. Cached daytime ambient/probe misses are suppressed at night.
- RTR Quality: two samples, one bounce, 150 m ray length, minimum smoothness 0.16 and fade start 0.2; opaque reflections use temporal/spatial denoising with anti-flicker. Transparent water supplies the animated normal and depth to HDRP transparent SSR; HDRP 17.0.4 does not apply its opaque reflection denoiser to transparent buffers. Temporal antialiasing and the sample count stabilize these surfaces instead.
- RTAO: 1.25 m range, intensity 0.62, two samples, denoising. Nearby terrain and standard HDRP/Industrial world materials participate; distant streamed HLOD/grass do not fill the ray acceleration structure.
- Existing campfires use #FF7824 local light, 860–1140 lm flicker, 12 m radius and filtered traced shadows on DXR. DX11 uses the same scene light with raster shadows.
- Day/night gameplay state remains night through 00:00; only the shift counter advances. The daytime relay returns at dawn. The creative console time command and the host-authoritative network phase use the same timeline; the moon goes directly overhead without a quaternion singularity.

## Verification

The Unity MCP live preview menu `Tools/Sector 17/Rust Night/Frame disposable expedition (Play Mode)` opens a temporary test expedition and test-only reflective apron, warm brazier and occluders. Exit Play Mode to discard it (no release scene is saved). Capture Game and Scene with Unity MCP; verify the active camera HDRP volume stack rather than only asset checkboxes.

For standalone player verification, run `Sector17-DX12.exe -sector17-check -sector17-dxr-only` to check the native device, resolved HDRP stack, GPU pass profiling when available, matched per-effect image controls, frame stability and off-screen reflection witness. Run `Sector17.exe -force-d3d11 -sector17-check -sector17-rust-night-fallback` for the non-DXR path. `-sector17-night-lighting-only`, `-sector17-solar-only`, and `-sector17-time-only` cover the midnight transition, shadows and console/network clock. Each should use a unique log/temporary fixture. A normal hardware window ensures HDRP begins rendering; `-nographics` cannot validate DXR. In retail players, unavailable GPU timing markers are recorded as unavailable, not fabricated ray counts. Rendered controls still must pass.

Test geometry and screenshots are diagnostics, not additional production locations. Frame times depend on adapter, resolution, settings and scene; DXR is not promised on all graphics cards.

## Verification results (RTX 4090, Windows)

- Native DX12: 15/15 required checks passed. The actually rendered camera's HDRP history resolved RTGI/RTR Quality, RTAO and denoising; the same camera correctly switched to screen-space effects when DXR was disabled. A/B/A rendered controls produced 1,834 stable changed RTGI pixels, 796 contact-AO pixels, 13,135 lunar-shadow pixels, 1,678/4,600 punctual-shadow pixels and 6,767/16,830 off-screen reflected-witness pixels. Static-frame mean luma difference was 2.35/255; opaque effects remain denoised, not guaranteed completely noise-free. Retail HDRP profiling markers were unavailable and no ray count or GPU timing is asserted.
- Midnight lighting: 15/15 checks on each of DX12 and DX11. At 23:59, 00:00 and 00:01, actual production exposure EV was -0.85548/-0.85544/-0.85548, no clipped ground pixels, and the moon reached exactly 90 degrees at midnight. Median ground luma remained 9/255 in DX12 and 5/255 in DX11. Real console and LAN-clock tests passed on both APIs.
- Broad gameplay regression: 578/583 assertions; identical three faction and two off-screen containment palette failures reproduced on previous verified 0.41. Final production key regression: 194/194 assertions. DX11 solar checks passed; the DX12 07:14 shadow comparison still shows the historically observed anomalous image-difference count, so not every solar assertion is claimed green.
