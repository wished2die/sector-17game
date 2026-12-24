# Rust Environment HDRP range (0.48)

Separate opt-in 300 x 300 m rendering and pickup driving range, not a replacement for Expedition. Source assets are documented CC0 Poly Haven models and photographed PBR texture sets and the CC0 photographed flame. Licensing attribution is retained in project credits; no cube/sphere props or generated flat albedo stand-ins replace imported geometry.

## Rebuild in Unity Editor

1. Import all files from the verified environment asset manifest into their respective Assets/Models/Environment and Assets/Textures/Environment folders. Retain the names and material-slot mappings.
2. Ensure Unity Terrain, TerrainPhysics and AI modules are present. Open the correct Sector17 project under Unity 6000.0.85f2/HDRP 17.0.4.
3. In Edit Mode run Tools > Sector 17 > Rust Environment > Build 300 m HDRP range. The builder validates real model/texture dependencies and saves only the range's generated assets and Assets/Scenes/RustEnvironmentQA.unity. It will not close or discard the previously open scene. If an old generated range is already loaded, close it cleanly before regenerating.
4. Save unrelated scene changes first, and open the generated range in Single scene mode for a Play screenshot. In Edit Mode only the preview volume is active. Play Mode disables it and runs the same native nighttime lighting setup as production.
5. The main release build includes Expedition first and the isolated range second. Default startup remains unchanged. Launch the explicit range with Sector17-RustEnvironment-DX12.cmd (or Sector17.exe -force-d3d12 -sector17-rust-environment).

## Play

WASD: drive the original full-size pickup. F: actual headlight switch; Space: braking; R: upright recovery. C: lock/unlock the scenic camera. Escape: leave the isolated range. No Expedition world slot or save is touched. The camp is 25m from the original pickup pose, on the right side of the road.

## Technical details

Seed 481731; actual TerrainData 1025 height samples per axis, 1024 splat maps, TerrainCollider. Forest floor, damp muddy tracks, mossy rock use real color, normal and packed masks. Wet ground roughness is driven by source maps. An actual curved rut/crown road and shallow depression geometry support small irregular reflective PBR puddle meshes. Trees are actual authored LOD0/1/2 for Scots pine and Norway spruce, with trunk capsule colliders; roadside boulders/logs and camp props have actual static mesh colliders. Actual static humanoid NavMesh is baked from terrain/obstacle colliders and stored as a persistent NavMeshData asset; a sampled road-to-road path is verified in Editor and Play. One world-space campfire source, real recorded night wind; the point emitter and vehicle lamps are configured for true native HDRP traced shadows on supported DX12 hardware. The separate light/sky system is the production 20:25 nighttime setup.

Run Sector17-RustEnvironment-DX12.cmd --verify to validate actual TerrainData, maps, colliders, camp placement, real car, 3D audio and the rendered HDRP camera's active RT stack. It creates a real visible Game screenshot and a diagnostic log under the user's temporary files. Actual Game visual verification requires a normal hardware-rendered window, not -nographics or batchmode.
