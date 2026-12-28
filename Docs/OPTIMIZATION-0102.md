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
