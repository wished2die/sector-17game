# 0.72 — World map QA

- Unity 6000.0.85f2 / HDRP 17.0.4. Windows player: build Succeeded, 0 errors.
- DX11: standalone 40/40, Expedition integration 11/11. DX12: standalone 40/40, Expedition integration 11/11. Total 102/102.
- Real GPU snapshot: object delta 263.0, clear delta 8.4, contrast 270.3 on both APIs. A first offscreen HDRP render works, the snapshot stays unchanged, and the temporary camera releases its resources.
- Expedition test verifies exact V5 bounds and POI location, prior atlas access, personal marker/death/fog roundtrip, identity-isolated same-seed save slots and no checkpoint mutation, menu closure and input guard.
- Standalone verifies XZ/UV, rectangular-world reveal, R8 format, soft edge, monotonic mask, invalid data rejection, cursor-anchored zoom, pan, grid, player rotation, marker limit/style/tooltip and camera capture.
- Existing map locations and bindings retained; no new SCP work. No transfer to VPS. FPS was not benchmarked in these functional tests.
