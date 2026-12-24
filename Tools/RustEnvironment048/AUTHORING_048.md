# Sector 17 forest roadside: offline authoring recipe (0.48)

These tools prepare the existing CC0 source art, not placeholder meshes or generated textures. They do not edit an open Unity scene, launch a build, push to GitHub or deploy to a server.

## Production content

- Copy only the prepared Assets/Models/Environment and Assets/Textures/Environment folders into the corresponding Unity Assets paths when ready to import. Matching existing folders must be compared, not overwritten blindly.
- RustEnvironmentManifest.json is the authoritative material slot/remap, LOD, variant and texture guide; ASSETS_CREDITS.txt includes direct source links, origin and license for every original.
- HDRP Lit model normals already use the OpenGL (+Y) convention. **Only terrain source normals are DirectX: set TextureImporter.flipGreenChannel=true for those terrain normals.** Assign imported textures as NormalMap, non-color maps/masks as linear, and albedo as sRGB. Foliage opacity is already present in the straight alpha of its original decoded albedo. Tree bark/needle PBR atlases retain native author resolution (512–2048 for normals, up to 2048 for albedo); no maps are upscaled. All terrain sources and masks are physically 2048×2048.
- Terrain mask = metal / AO / height / smoothness; model mask = metal / AO / neutral detail mask / smoothness. In both, smoothness is 1−roughness. Use the same materials on each original tree LOD. Bind imported FBX slots exactly as recorded. Separate model colour factors are linear.
- Publishable docs/scripts belong under a project authoring Tools folder, not Unity's Assets; do not copy source caches under Sources, Decoded, photo_refs, or ToolsCache into Assets. The root delivery manifest SHA-256 covers only the final prepared file bytes (incl. all FBX, textures and credit manifests). Declare all ten geometry families, variants, and verified source links in project credit notices.
- The campfire flame is a photographic effect: an alpha extraction from Thisik's own CC0 digital-camera photograph, not a 3D scan, procedural shader, noise, generated image or fake screenshot. Use its alpha and the material flame emission on a local camera-facing particle or sheet; the actual stone fire ring is a separate Poly Haven mesh. Clamp rather than Repeat; alpha-is-transparency on. Original axes/pixels have not been fabricated.

## Regenerate

Put the following files together in an empty authoring directory before regenerating: download_environment_048.py, SOURCE_LOCK_048.json, fetch_conversion_deps_048.py, decode_trees_048.cjs, export_environment_048.py, pack_environment_048.py and validate_fbx_048.py. Use 64-bit Windows CPython 3.12, local Node.js, and Blender 4.5 LTS. Invoke from that directory (set $python and $blender to the corresponding absolute local executables).

1. & $python .\download_environment_048.py .  # HTTPS, no tokens; validates known source hashes, stores originals only in staging
2. & $python .\fetch_conversion_deps_048.py  # integrity-checked, local-only authoring libraries (Pillow, meshoptimizer, Three/Basis)
3. node .\decode_trees_048.cjs  # lossless geometry decode, transcode existing KTX2 photos/atlases to lossless RGBA PNG
4. & $blender -b --factory-startup --disable-autoexec --python-exit-code 1 --python .\export_environment_048.py
5. & $python .\pack_environment_048.py
6. & $blender -b --factory-startup --disable-autoexec --python-exit-code 1 --python .\validate_fbx_048.py

Steps 5 and 6 produce DELIVERY_MANIFEST.json and FBX_ROUNDTRIP.json. Geometry verification is performed by importing **the exported FBX files** back into a fresh Blender data context per mesh. This checks FBX format, triangle counts, nonempty UVs, finite normals, dimensions, floor pivot and exact material slot order. Unity Editor integration/rendering needs the scene builder and separate capture; no standalone preview is evidence of a Unity Game render.

## Sources

[Poly Haven CC0 license](https://polyhaven.com/license) · [Poly Haven public API](https://polyhaven.com/our-api) · [tevy Scots Pine](https://tevy.dev/models/scots-pine) · [tevy Norway Spruce](https://tevy.dev/models/norway-spruce) · [tevy corrugated steel barricade](https://tevy.dev/models/corrugated-sheet-barricade-fence) · [Thisik's original CC0 photograph](https://commons.wikimedia.org/wiki/File:Fire_in_night.jpg)

The small Poly Haven GLTF descriptor files and other source JSON metadata may be smaller than 50 KiB. No small JSON file is counted as a production geometry asset. Validation checks original mesh buffers + references and each final binary FBX, each delivered texture (JPEG/PNG), the source API's exact bytes, and source + derivative hashes. Per-file current production max is ~10 MiB.