# 0.073 — World map clear/reveal QA

- Unity 6000.0.85f2 / HDRP 17.0.4. Final Windows player build succeeded, 0 errors.
- DX11: standalone 46/46, Expedition integration 19/19. DX12: standalone 46/46, Expedition integration 19/19. Total 130/130.
- Both APIs: actual 255×224 sRGB GPU chart compared against identically rendered clean/legacy raster references. 5,890 grid pixels differ from the legacy chart; zero legacy-grid matches and zero clean-raster mismatches.
- Real console map reveal: creative/authority guard, invalid input, case-insensitive route, complete R8 mask, idempotency, exact save/load, POI discovery, separate same-seed slot and no gameplay checkpoint mutation verified.
- Default new map has no visible coordinate grid or generated labels even after zoom/pan; old atlas, roads, landmarks, fog, personal markers and map controls preserved.
