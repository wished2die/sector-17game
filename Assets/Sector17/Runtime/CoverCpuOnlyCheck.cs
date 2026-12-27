using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    internal sealed partial class ZoneWorld
    {
        // QA route is finite and uses the real world plans, actual streamed tile samples and mesh generator.
        internal List<Vector2Int> CoverCpuProofCells()
        {
            var cells=new List<Vector2Int>(12);
            // Null device cannot satisfy production Radtown HDRP material requirements.
            // Test real rural/rail/metro cells only; never suppress or substitute a shader.
            bool SafeCell(Vector2Int cell)
            {
                if(!AllowsExteriorCell(cell))return false;
                var plan=UrbanPlan;
                if(plan!=null)foreach(var lot in plan.Here(cell))return false;
                if(FindRadtownAnnex(cell,out _))return false;
                var p=new Vector2((cell.x+.5f)*Size,(cell.y+.5f)*Size);
                return !ReclamationReserved(p,34f)&&!FreightReserved(p,34f)&&!StorageDepotReserved(p,34f);
            }
            bool Add(Vector2 q)
            {
                var cell=Coordinate(new Vector3(q.x,0,q.y));
                if(!SafeCell(cell)||cells.Contains(cell))return false;
                cells.Add(cell);return true;
            }
            Add(new Vector2(Base.x,Base.z));
            foreach(var st in Sites.Stops)if(Add(st.Platform))break;
            PlanMetroSurface();
            foreach(var m in metroSurface.Values)if(Add(m.GroundPoint))break;
            // Prior actual paired checks witnessed these seed-specific cells. Recheck
            // material exclusions: a tile witness alone is not proof of no urban lots.
            foreach(var k in new[]{new Vector2Int(-75,93),new Vector2Int(-33,88),
                new Vector2Int(-35,90),new Vector2Int(-31,89)})
                Add(new Vector2((k.x+.5f)*Size,(k.y+.5f)*Size));
            // Ensure certified dry rural tiles and road-verge tiles, away from authored parcels.
            int dryTiles=0,routeTiles=0;
            for(int z=WorldBounds.MinZ/Size+2;z<WorldBounds.MaxZ/Size-2 && (dryTiles<3||routeTiles<2);z+=5)
            for(int x=WorldBounds.MinX/Size+2;x<WorldBounds.MaxX/Size-2 && (dryTiles<3||routeTiles<2);x+=5)
            {
                var lo=new Vector2(x*Size,z*Size);var p=lo+Vector2.one*(Size*.5f);
                Sketch.Sample(p,out float water,out float road,out float track);
                if(water> -10f||Sketch.Mountain(p)>.35f||SketchOccupied(p))continue;
                bool empty=Sketch.EmptyCoverTransport(lo,lo+Vector2.one*Size);
                if(empty&&dryTiles<3&&Add(p))dryTiles++;
                if(!empty&&routeTiles<2&&road< -3f&&road> -24f&&track< -4f&&Add(p))routeTiles++;
            }
            return cells;
        }

        // Exactly the same production tile setup and GroundCover call used by DressNearby.
        // Called only by the explicit isolated Null-device QA fixture.
        internal void CoverCpuForce(Vector2Int key)
        {
            if(!SaveDisk.TestMode||!Application.isBatchMode||SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null)
                throw new InvalidOperationException("Cover CPU fixture is test-only");
            if(!chunks.TryGetValue(key,out var tile))
            {
                BuildStreamSector(key);
                if(!chunks.TryGetValue(key,out tile))throw new InvalidOperationException("Missing actual CPU fixture tile "+key);
            }
            if(tile.Cover!=null)return;
            sampleOrigin=new Vector3(key.x*Size,0,key.y*Size);
            samplingTile=true;groundSamples=tile.Samples;meadowWeights=tile.Blend;freshMeadow=tile.Meadow;
            try {tile.Cover=GroundCover(sampleOrigin,tile.Root,key,tile.Site,tile.Pickups);}
            finally {samplingTile=false;tile.Samples=null;tile.Blend=null;tile.Meadow=null;}
        }
    }

    internal sealed partial class SectorGame
    {
        IEnumerator VerifyCoverCpuOnly()
        {
            if(!SaveDisk.TestMode||!Application.isBatchMode||
               SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null ||
               Array.IndexOf(Environment.GetCommandLineArgs(),"-sector17-cover-verify")<0)
            {Check(false,"Cover CPU requires isolated batch Null Gfx and -sector17-cover-verify");yield break;}
            string before=SaveDisk.SlotTestDirectory;
            SaveDisk.SlotTestDirectory=Path.Combine(Path.GetTempPath(),"Sector17-CoverCPU-"+Guid.NewGuid().ToString("N"));
            bool oldRun=landscapeRun;
            try
            {
                verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
                verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=SketchRegion.CurrentLayout;
                if(!OpenWildFixture(1,731923)){Check(false,"Cover CPU cannot open isolated world");yield break;}
                landscapeRun=true;
                eye.enabled=false; // Null-device fixture only; geometry and math remain active.
                if(state.worldLayoutVersion!=12 || !Fix14VegetationLibrary.Ready)
                {Check(false,"Cover CPU actual V12 authored library not ready");yield break;}
                var tiles=world.CoverCpuProofCells();
                foreach(var tile in tiles)
                {
                    // Stay at the original real expedition anchor. No teleport or range
                    // expansion, so unrelated urban meshes are never requested by this test.
                    bool ok=true;
                    try {world.CoverCpuForce(tile);}
                    catch(Exception ex)
                    {
                        Debug.LogException(ex);Check(false,"Cover CPU rural fixture failed at "+tile);ok=false;
                    }
                    if(!ok)yield break;
                    yield return null;
                }
                Check(world.CoverProofPairs>=4&&world.CoverProofPlants>0&&
                      world.CoverProofEmptyWithPlants>0&&world.CoverProofOrdinaryWithPlants>0,
                    $"Cover CPU same-state paired grass exact; pairs={world.CoverProofPairs} plants={world.CoverProofPlants} empty={world.CoverProofEmptyWithPlants} ordinary={world.CoverProofOrdinaryWithPlants}");
                Debug.Log("COVER_CPU_RENDER_CHECKS SKIPPED (Null graphics device; only live source CPU geometry and authored placements checked)");
            }
            finally
            {
                landscapeRun=oldRun;
                SaveDisk.SlotTestDirectory=before;
                // Do not reopen or write to any real saved world. The process exits immediately.
            }
        }
    }
}
