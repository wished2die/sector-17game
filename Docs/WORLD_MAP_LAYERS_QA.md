# 0.074 — Layered world map QA

- Unity 6000.0.85f2 / HDRP 17.0.4. Final Windows player build succeeded, 0 errors.
- DX11: standalone 58/58, Expedition integration 23/23; DX12: standalone 58/58, Expedition integration 23/23. Total 162/162.
- V5 actual native terrain 1536×1350 over 11,520×10,128 m, 11 mip levels. GPU readback verifies 98.1% of sampled native 2×2 blocks are nonuniform in each API. Refinement elapsed 13.358s DX11 and 13.212s DX12 in frame-sliced hidden runtime fixtures; not a benchmark of actual gameplay FPS.
- Real vector geometry checked using CanvasRenderer meshes, anti-aliased feather vertices/glow, valid triangles and position projection. Exact roads, rivers, rail, physical metro tracks, station platforms and entrances tested; mode opacity transitions work while paused, with fog over the route layers and markers above.
- Existing map reveal, fog, personal/death pins, persistence and isolated same-seed save slots, legacy atlas, no-grid default, zoom, pan and cursor controls verified. No changes to world geometry, gameplay saves or VPS.
