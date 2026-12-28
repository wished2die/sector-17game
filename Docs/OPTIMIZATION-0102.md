# Sector 17 - 0.102 exact-state optimization candidate

Follow-up to 0.101 (`b196177`). No renderer preset, quality, visibility, LODs, lighting, texture, geometry, animation, physics thresholds or AI RNG changes. This is a QA player, not a measured game FPS result.

## Exact-state CPU checks

- **Streaming:** a completed 13x13 ring is cached only after a full original scan finds no missing cells; its center is stored. Invalidate on every `chunks.Remove`, `chunks.Clear`, and exterior `Show(false)`. A new center cannot hit the stale certificate. Additions cannot create a missing cell. The layout boundary is immutable for a ZoneWorld instance. When any cell may be missing, the original selection, priority, order, and budget are untouched. `pwsh -File Tools/Test-SectorRingCompletion.ps1`: 60,000 original/candidate checks, bounded/unbounded layouts and reset/retirement/warp/warm phases; 19,161 cache hits; 10,140,000 -> 6,901,791 synthetic cell probes. No gameplay timing inferred.
- **Wildlife sensing:** exact species/group/mood rejection before expensive Unity Transform reads; same list order, social-panic update, squared distances, strict thresholds, predator selection, RNG and timers. `pwsh -File Tools/Test-FaunaSensor.ps1` extracts the actual original and current sensor loops, checks bitwise results: 72,754 mixed/boundary/single cases (1,188,317 -> 127,440 mocked Transform reads) and 28,000 grouped herd cases (756,204 -> 80,000 reads). These are counted mock calls, not measured FPS or time.
- **Shader uniform updates:** private district material writes its five row masks and origin only when changed; recreating a material forces the full initial upload. The sole custom VFX daylight writer skips exact unchanged clamped values, forces subsystem reset value, retains NaN writes. No change to numerical grading, sky, shadows, fog, render distances or shaders. `pwsh -File Tools/Test-ShaderUniformCache.ps1` compiles extracted original/candidate bodies with mock shader/material: 20,000 district events, 40,000 -> 1,148 writes; 120,000 VFX inputs incl resets/clamp/NaN, 120,122 -> 31,185 writes. Native shader states and images still require a real graphics device.

## Actual build and rural regression

Unity 6000.0.85f2 / HDRP 17.0.4 full Windows QA player succeeded, exit 0, build errors=0, version 0.102. Directory: `Build/QA-0102-equivalent-20261228-023346`. Assembly-CSharp SHA256 `9BB98C45AB0FBFD47D4C665C5B870467CA1DB1DBE18074FB812C8FB6FDD4423A`.

Two real isolated NullGfx player runs exited 0, same 9 rural tile pairs and 37,561 authored plants per run; all ordered placement hashes identical to 0.101 and each other; logs `rural-cover-cpu-paired.log` and `rural-cover-cpu-original.log` both `COVER_CPU_COMPLETE errors=0 visualChecks=SKIPPED_NULL_DEVICE`. The test exercises actual terrain/cover code, not full wildlife gameplay or GPU rendering.

At this checkpoint the idle GPU continues to exceed 30% (up to 44% with no player). No real GPU game launch, FPS claim, or screenshot parity. Preserve previous `Build/Latest` and main until full visual and playable QA. No GPU clock, voltage or global graphics changes.

## Packaging

Repackage exit 0. Installer fixture: 173/173 installed files match game and ZIP SHA-256, upgrade preserves previous installation, unrecognized target refused. DX12 launcher fixture passed exact arguments (8 cases), missing player, GUI startup, different cwd, child exit and renderer conflict. No game smoke launch.

- `Sector17-Windows-x64.zip`, 1,140,875,463 bytes, SHA256 `AE78CCF21BB49F2AFAE2B8B8235C6C4004FBE99A9C3D23CE9EF149431DD89E92`.
- `Sector17-Setup.exe`, 1,140,898,304 bytes, SHA256 `EBF2896375D3142E7EC60DA53F4B991F0E7EFEC128305FC1789C6D395CBF3458`.
- Both in `Build/QA-0102-equivalent-20261228-023346`. `Build/Latest` remains 0.091. The 8/8 CPU-only benchmark harness tests also pass.

## Sampled GPU attempt, 28 December 04:30 MSK

A quieter idle window (external samples 1–10%, monitor preflight 10 samples max 9%) permitted one controlled DX11 baseline launch: `Build/TurnPerf/77c435f-paced-baseline-20261228/Player/Sector17.exe`, 1920x1080, requested test pacing 5 FPS, device-wide utilization sampled every ~200 ms. The guard stopped only this baseline process at its first over-budget reading, 36%, at elapsed 10,453 ms (43 player samples, about 8.4 s after launch). Exit 1; no remaining Unity/player process, no stale lock, no completed `summary.json`. The log stopped during startup, before a completed route or camera timing. `Build/TurnPerf/duty-kApqBo/` contains the evidence (`duty.csv` SHA256 `0A0081392637C8B50F7C0F63C224D8860B7C9B61CDA0C027D1A90E68896FC250`).

Even an idle GPU and first-party benchmark FPS pacing do not guarantee the requested 30% ceiling during startup. The sampled guard reacted correctly but cannot prevent a spike, nor allocate a hard per-process GPU fraction. Candidate 0.102 was **not launched**; no A/B, GPU timing, FPS, or visual parity claim. Do not retry the same test under a strict hardware ceiling. A weaker physical GPU or an explicitly approved controlled test environment/changed constraint is required. `Build/Latest` and main remain untouched.

## Real hardware A/B, 28 December 10:45–10:52 MSK (approved without strict 30%)

The user explicitly lifted the strict 30% limit for testing. A sequential DX11 test used RTX 4090, same 1920x1080 native target, Very High (quality=4), pixels=0, DXR=False, seed=731923, 120 FPS test ceiling, and the same 4 x 600-frame camera path. The earlier isolated QA quality=3 trial is excluded. Production 0.102 was built with normal `Sector17` company identity, version 0.102, zero errors, source DLL hash matching the QA candidate. The one-player temperature guard was 82 C; recorded peak 54 C baseline, 56 C candidate. Neither player crashed. Trace report contains no Unity GPU-time measurements (DX11 counter unavailable), so FPS and p95/p99 below are actual wall-frame route values, not GPU-only timings nor a weak-PC estimate.

| Route | 0.091 FPS | 0.102 FPS | Wall p95 ms (old -> new) | Wall p99 ms (old -> new) | Main CPU p95 ms (old -> new) |
|---|---:|---:|---:|---:|---:|
| Meadow | 64.3 | 82.2 | 25.26 -> 21.16 | 29.64 -> 24.61 | 25.19 -> 21.19 |
| Forest | 54.7 | 71.2 | 28.32 -> 23.85 | 31.23 -> 26.08 | 28.12 -> 23.88 |
| Post | 76.1 | 90.0 | 22.36 -> 19.47 | 24.27 -> 21.99 | 22.28 -> 19.47 |
| Lookout | 108.5 | 106.7 | 16.63 -> 16.25 | 17.96 -> 17.91 | 17.10 -> 16.85 |

Initial load (same route, ms): meadow 293 -> 117; forest 326 -> 123; post 256 -> 104; lookout 238 -> 83. The initial benchmark's 16 same-frame service calls no longer bypass the per-frame streamer budget, so this is not a claim that every texture/sector reaches completion instantly. Resident chunk peaks increase from 59–63 to 82–84; placement and authored geometry are retained. The immediate meadow image has different early-load patches/trees at the fixed 42-frame capture. The forest, post, lookout and after-warm sun captures retain comparable or greater geometry, textures, and visible lighting; temporal wind/clouds and streaming readiness prevent pixel-for-pixel equivalence. No quality preset, resolution, RT, LOD, authored density, shader or distance reduction was made to obtain the performance result.

Real player checks: 34/34 directional streaming DX11, 34/34 DX12 (including native terrain/mesh identity on reversals and range model residency 424/424), 78/78 fauna DX11, 20/20 night lighting DX11 (including 23:59/00:00/00:01, no white flash), 15/15 native DX12/RT (including wet-surface GPU differential), total 181/181 targeted valid checks. Separate compact HUD screenshot fixture is inconclusive in the hidden run: the original 0.091 and 0.102 produced the same four failure lines and NullReferenceException; both rendered black screenshots in the hidden window. This is not counted as a pass or as a demonstrated new regression. Source-extracted HUD state/label tests remain in the 0.101 report. No claim of completed full-suite or multiplayer QA.

Local evidence: `Build/TurnPerf/approved-AB-20261228-104614/{baseline-091,candidate-0102-production,stream-regression,stream-dx12-regression,fauna-regression,night-light-regression,dx12-native-regression}`. The earlier quality=3 QA and hidden HUD fixture logs are kept separately in that directory. Production player build stamp `20261228074903`, GUID `15c0c685e29245a998377163d798ad45`, assembly SHA256 `9BB98C45AB0FBFD47D4C665C5B870467CA1DB1DBE18074FB812C8FB6FDD4423A`.

## Production package verification

Production repackage exit 0. Installer: 173/173 installed files match game and ZIP SHA-256, preserves previous install on upgrade, refuses an unknown target. DX12 launcher fixture passed eight argument cases and all startup/error guards. Both real DX12 targeted checks also passed.

- Production `Sector17-Windows-x64.zip`, 1,140,875,495 bytes, SHA256 `67E055DEFC4E0D6D25CDAE24851F279C2C500ABC71C8DD2CD5D7D39C7CC87C21`.
- Production `Sector17-Setup.exe`, 1,140,898,304 bytes, SHA256 `28EE8C0C8E73AEADBB9CDB396C3664614286DF95AB2B6099C139A10B97303A55`.

GitHub's single-file upload of the 1.14 GB installer returned HTTP 408. The production package has not been altered. The installer embeds the original ZIP as a contiguous exact byte slice (offset 5,060; trailer 17,749 bytes); the uploaded three ZIP parts plus the saved 22,809-byte installer bootstrap therefore represent both original files without duplicating 1.14 GB of data. `Tools/Join-Sector17-0.102.ps1` verifies each input and separately verifies both full artifact SHA-256 hashes. Actual local reconstruction reproduced both production files byte-for-byte before upload. This is a distribution-only change, not a new game build or tag.
