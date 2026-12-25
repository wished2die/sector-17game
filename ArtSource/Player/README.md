# RustSurvivor, tactical variant

Production FBX: `Assets/Models/Player/RustSurvivor.fbx`. Editable Blender 4.5 source: `RustSurvivor.blend`. Production source textures are linked by paths relative to this .blend. Final geometry is rebuilt from the original high-resolution GLB published by Grab3D. The legacy Survivor.fbx is only the compatible rig donor and comparison input; it has not been overwritten.

## Sources and licenses

- Model, rig, sculpt, skin and original clothing textures: Grab3D, [Hiker](https://grab3d.com/models/characters/hiker/), [CC0 1.0 / publisher license](https://grab3d.com/dl/hiker/LICENSE.txt). The publisher discloses a Meshy-assisted base reworked in Blender. Copy of publisher notice: `Assets/Models/Player/MODEL_LICENSE.txt`. Original rigged 300k GLB: `Raw/Grab3D-Hiker.glb`; verified SHA-256 `1235034c1d7224aeba9a51fe528bf80a19cd37ba67a8897a4a07d8781b96fbb1`. Reacquire with `Tools/Survivor077/fetch_source.py`; a valid project cache is reused rather than downloaded again.
- Tactical textile, leather and metal are derived from Poly Haven's CC0 materials. File-level credits, original URLs and checksums are in `Assets/Textures/Player/Raw/Tactical077/SOURCES.json`.
- Sector17 variant: direct-surface tailored chest rig, four cases with flaps and hardware, keepers, shoulder webbing, belt and buckle, field flask, carabiner, knee guards, lace geometry, fingerless gloves cut along their anatomical hems and raised knuckle guards. The source coat, pack, face, trousers, boots and skin UVs remain identifiable; the coat dye preserves original fabric variation. Original atlas normals, measured tile normals and packed HDRP maps are not synthetic color placeholders.
- Added ten proper finger chains (30 new weighted deform bones). Original 24 skeleton nodes remain intact. Human mapping, per-bone weighted-vertex counts and independent single-joint deformation measurements are in `Assets/Models/Player/RustSurvivorManifest.json`. Animations are external Unity Humanoid clips, intentionally not duplicated in the new FBX.

## Rebuild and validate

Run from the Unity project root, with the three tactical PBR texture sets already installed:

1. `blender --background --factory-startup --threads 1 --python-exit-code 1 --python Tools/Survivor077/build_survivor.py`
2. `blender --background --factory-startup --threads 1 --python Tools/Survivor077/render_review.py`

The first command validates a fresh FBX reimport before publishing. The second renders studio and glove inspection images into `Logs/Survivor077/` using CPU Cycles. They are art inspections, not Unity Game-view screenshots.


Final HandSeal: 58,796 triangles; 54 bones; measured raw FBX height 1.800124 m. Localized hand-surface audit after 0.2 mm geometric weld: 0 boundary groups, 0 nonmanifold edges (legacy FBX 2,561 in the same region). Combined finger bend exercised 24,802 edges: 13 over 2x and 1 over 3x stretch. Exact geometry and rig-donor SHA-256, results, and test region are in RustSurvivorManifest.json. Run `blender --background --factory-startup --threads 1 --python Tools/Survivor077/audit_hands.py` from the Unity project root to reproduce the topology audit.


## Local first-person rendering

The Expedition camera uses two independently skinned local-only render subsets of the original FBX. Unity editor command Sector17.SurvivorFirstPersonMeshSetup.Configure selects 9,816 lower-body and 24,186 forearm/hand triangles while preserving the original vertex attributes, skin weights and materials. The source remains read-only in Unity after generation. Local cached bone mirrors provide safe first-person clearance and grip alignment without moving the real character, weapon socket, controller or interaction camera. The unmodified full model remains for remote/external views and shadows. Reproduce in the Unity Editor using the menu Sector 17 / Rust Range / Build local-only survivor subsets.
