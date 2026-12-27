# Sector 17 — 0.101 optimization candidate

## Scope

Finish the prior view-sector streaming work (`1ad29b8`), without reducing authored mesh, texture, grass density, lighting or shadow settings. Preserve gameplay/terrain collisions. CPU/GC work is prioritized over quality reductions. This is a QA candidate, not a claim of full visual equivalence or final performance.

## Verified so far

- Unity 6000.0.85f2 / HDRP 17.0.4: full Windows player build succeeded, zero build errors; official recovered HDRP assets 4/4 preflight.
- Streaming guard oracle: 50,000 seeded updates including 2,829 warps preserve the post-update sets. Terrain geometry/UV/normals/RNG/mesh-upload computation unchanged. Reuses up to 271,896 bytes of managed staging payload per detailed-sector build after warmup.
- UI: 7,220 time values and 15,400 gauge values agree with the original. An isolated .NET check of unchanged clock and one gauge used 1,360,000 -> 0 managed bytes over 10,000 calls; not a whole-game GC or FPS measurement.
- Vegetation CPU parity: 160 generated input sets preserve selected candidates and their order; 633,600 -> 264,660 visits in that test only. Density, LOD, shadow and material parameters remain unchanged. Production-only diagnostic ridge sampling removed; test sampling retained.
- Benchmark/code checks: 8/8 CPU harness tests; DX12 launcher fixture passes exact argument handling and renderer conflict. No live DX12 GPU test claimed.
- The 30% sampled GPU diagnostic aborted **before launching the player** at an observed 31% device-wide baseline; subsequent idle samples also exceeded 30%. No hardware cap is supported here, so no successful weak-GPU emulation or FPS claim. The sample monitor stops on the first observation above 30%, but cannot bound the intervals between samples. No global graphics/power/clock settings changed.

## Remaining visual validation

The prior view-only eviction can remove real off-screen shadow/reflection/RT contributors and temporarily reveal unbuilt sectors after a rapid turn. The safe quality-first mode must retain visually influential geometry, using view direction for priority rather than blindly removing every unseen caster. This is explicitly tracked separately from the successful compile; a same-scene visual/dynamic test is needed before promoting Latest.

## DLSS

Unity's installed HDRP feature is DLSS Super Resolution, not Frame Generation. The graphics menu reports the real unavailable status rather than exposing a fake toggle. True FG requires a compatible, licensed native presentation backend and valid depth, motion, UI/hudless inputs, support/state reporting and DX12 testing. See [NVIDIA Streamline guide](https://github.com/NVIDIA-RTX/Streamline/blob/main/docs/ProgrammingGuideDLSS_G.md) and [NVIDIA DLSS](https://developer.nvidia.com/rtx/dlss). No unverified/injected runtime was installed.

A/B CPU/GPU timings must use the same scene, seed, resolution, quality and graphics API; report p95/p99 and unavailable GPU counters rather than treating zeros as valid. See `Tools/TURN_BUDGET.md`.