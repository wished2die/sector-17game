# Rail stock art pack

**Production meshes:** `Assets/Models/Rail/{Diesel,Subway,Tanker,Flatbed,Workcart}/{type}_LOD0.fbx` plus LOD1 and LOD2.

Original rolling stock model CC0 1.0, tevy.dev, pinned v1:
- https://tevy.dev/models/diesel-locomotive — 20 m road-switcher, walkways, six wheelsets and two doors.
- https://tevy.dev/models/metro-train-car — stainless subway car, sixteen sliding door leaves, windows, cabin and seated saloon.
- https://tevy.dev/models/rail-tank-wagon — tank, ladder, roof walkway, two bogies.
- https://tevy.dev/models/flatbed-railcar — deck, separate four wheelsets, buffers and two bogies.
- Workcart is a bespoke compact adaptation of the diesel and two-axle flatbed bogie meshes, not a separately downloaded or ripped model. It retains the original cab dimensions longitudinally, shortened hood/front platform and fitted two-wheelset frame. Workcart LOD1/2 calculated from its production meshes, all other LODs from the actual source author.

`Raw/*.glb` stores only the verified publisher files. Sources.json contains the pinned URLs and SHA-256. A blocked third-party download produced a warning geometry and was rejected before use. No copyrighted game asset, placeholder or geometry up-subdivision was used.

## Integration contract

- One Unity unit = one metre. FBX uses -Z forward and Y up, normalized origin between rails at rail-head height (flanges extend ~3.5 cm below this plane). Axis along world Z, Blender forward -Y. Import Scale Factor=1, no axis correction via parent transform if importer already honours axis conversion. Check the actual model bounds before changing physics.
- Keep named motion nodes for wheels/bogies and doors. Full hierarchy and local part positions are detailed in REPORT.json. No mesh has a runtime Rigidbody or colliders in this art pack. Use existing dispatcher, contact rails, boarding, physics and networking. Art is separate from logical colliders.
- Subway LOD0 has sixteen leaves with individual door assemblies. Translate each pair apart along the rail axis by ~0.6 m for opening; do not spin them about a hinge. Driver diesel/workcart side doors have separate door/window submeshes on hinge nodes. Match seat and door triggers to actual geometry, not the old procedural placeholder coordinates. The Metro sample floor-height/seat measurements in INTERIOR_QA.json are relative to the rail origin (unlike the previous MetroArt floor-origin convention).
- Diesel and Subway are ~20 m long, not interchangeable with previous ~8.35 m colliders/9.6 m spacing. Expand route car chainage spacing to at least native vehicle lengths plus safe coupler gap, adjust visible/physics range and station platform length. On old saves either retain the legacy art or use a specifically tested compression adapter; **do not** simply substitute the prototype while keeping original route/collider dimensions. Use original track scale convention consistently.
- For near rail stock, use LOD0; exchange when smaller on screen. Enable GPU instancing for static panels where practical. Do not instantiate hundreds of component-heavy bogies and doors at long-range; retain timing/logic independently of visuals. LOD1 and LOD2 shapes preserve distinct baked atlases for the four author-sourced stock types; bind the corresponding texture set. Workcart LOD1/2 share LOD0 atlas and bogie atlas.
- Texture mapping: `Rail_<Type>_Atlas_LOD0/1/2` uses corresponding `Assets/Textures/Rail/<Type>/LOD0/1/2`. `Rail_Workcart_BogieAtlas` uses `.../Workcart_Bogie/LOD0`. LOD0 base color and NormalGL are native 2048²; mask source 1024², do not claim native 2K masks. All masks converted from the source glTF PBR values (R metallic, G occlusion when present, B neutral, A smoothness). Import BaseColor sRGB, normal as Normal Map, masks linear with alpha. Do not use compression that removes alpha. Material source factors (including physically translucent glass, lamps and emissive destination displays) are recorded in MATERIAL_FACTORS.json. For HDRP use HDRP/Lit with real transparent/discard-safe window material and emissions; do not bake the glass as opaque plastic.
- Validate native wheel tread height, visual extents, opening doors, boarding, seat/camera height, tunnel clearance, vehicle collisions, dead reckoning and LOD egress in DX11 + DX12. Do not report Unity integration or gameplay verified from these Blender art tests. CPU previews show the actual authored geometry, including the subway interior, not Game view.

## Reproduce

See `Pipeline/` for the producer scripts. Originals were decoded using meshoptimizer@0.22.0 and three@0.180.0 Basis transcoder from the existing project conversion cache; no dependencies were installed into Unity. Those third-party tools are not redistributed. All FBXs round-trip tested in Blender 4.5 on CPU, one thread, retaining polygon counts and bounds within 2 mm.
