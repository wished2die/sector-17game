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

The prior view-only eviction can remove real off-screen shadow/reflection/RT contributors and temporarily reveal unbuilt sectors after a rapid turn. The second QA candidate now retains the original full 6-ring neighbourhood outside direct view, using view direction for priority and regular HDRP culling for direct rendering. Fully warmed rotations preserve the resident geometry; terrain, scenery, interior, visible shadows and secondary RT contributors are retained rather than replaced by lower-quality proxies. A 12,000-rotation synthetic geometry check passed, but a same-scene visual/dynamic test is still needed before promoting Latest. Strict removal of all behind-camera geometry is incompatible with guaranteed shadow/reflection quality.

## Second CPU pass

- TMP gauges now skip 39,996 unchanged SetText calls in a 10,000-frame four-gauge synthetic test; all 40,000 cache/reset transitions and 1,006 key labels matched. This is not a measured game FPS improvement.
- GroundCover planning fast path is production-enabled only for authored grass in Mainland sketch layout V12; all other layouts and uncertain cases retain the original path. Actual Unity `-batchmode -nographics` oracle: modern layout 12 seeds 731923, 0, and -1842311, 2,175,680 exact Sample float-bit checks and 12,517,360 station radius comparisons passed. Historical layouts 2/11 certify zero tiles. A dedicated NullGfx runtime follow-up reached actual world generation: 27 unique tile pairs (25 certified empty, 2 ordinary), 103,780 authored plants; old/new ordered species, key, tree flag and float-bit coordinates, scales and rotations agreed, plus hashes. Instrumented comparison evaluated 260,858 Sample and 71,036 occupancy checks. The fixture later hit an unrelated required HDRP Radtown shader on the Null device and did not reach its final completion marker; the successful tile pairs are real but not a full gameplay/GPU pass. The second full Windows player build succeeded (zero build errors). The attempted CPU-only standalone stream check stopped before world startup because inventory portrait capture requires an active HDRP graphics device (NullGfx); it yielded no grass/hash proof. No real GPU game was launched.

## Final CPU-only cover follow-up

- The fourth complete Windows player build succeeded at `Build/QA-0101-fastcover-20261228-022135`. Assembly-CSharp SHA256 `064FD01631A45CF285B11B52F5CFA148CBEE51BA214F6DF33FEC1B5A8B972AF9`.
- Two isolated real-player NullGfx runs, production fast path enabled and original path forced, each exited 0 with 9 real same-state tile pairs and 37,561 plants (4 certified empty, 5 ordinary tiles). All ordered placement hashes matched exactly across paths/runs. `COVER_CPU_COMPLETE errors=0 visualChecks=SKIPPED_NULL_DEVICE` in both logs. No GPU or visual checks were performed in those runs.
- Logs: `rural-cover-cpu-paired.log` and `rural-cover-cpu-original.log` in the candidate directory. The earlier 27-pair partial run overlaps this coverage and is not added as a distinct total.

## DLSS

Unity's installed HDRP feature is DLSS Super Resolution, not Frame Generation. The graphics menu reports the real unavailable status rather than exposing a fake toggle. True FG requires a compatible, licensed native presentation backend and valid depth, motion, UI/hudless inputs, support/state reporting and DX12 testing. See [NVIDIA Streamline guide](https://github.com/NVIDIA-RTX/Streamline/blob/main/docs/ProgrammingGuideDLSS_G.md) and [NVIDIA DLSS](https://developer.nvidia.com/rtx/dlss). No unverified/injected runtime was installed.

A/B CPU/GPU timings must use the same scene, seed, resolution, quality and graphics API; report p95/p99 and unavailable GPU counters rather than treating zeros as valid. See `Tools/TURN_BUDGET.md`.