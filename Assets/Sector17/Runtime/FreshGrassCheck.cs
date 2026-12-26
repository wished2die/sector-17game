using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        // Read actual streamed TerrainLit data and the existing collider mesh. No artificial
        // swatches, private generator calls or mutations to production masks.
        IEnumerator VerifyFreshGrass()
        {
            if(!SaveDisk.TestMode || started){Check(false,"Fresh grass: requires isolated world");yield break;}
            string prior=SaveDisk.SlotTestDirectory;
            bool modern=Array.IndexOf(Environment.GetCommandLineArgs(),"-sector17-grass-v12")>=0;
            bool oldSketch=verifySketchWorld,oldBase=verifyNoStarterBase;
            int oldTerrain=verifyTerrainVersion,oldShop=verifyShopVersion,oldBridge=verifyBridgeStyleVersion,
                oldUrban=verifyUrbanStyleVersion,oldLayout=verifyWorldLayoutVersion;
            SaveDisk.SlotTestDirectory=Path.Combine(Path.GetTempPath(),"Sector17-FreshGrass-"+Guid.NewGuid().ToString("N"));
            try {
                verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
                verifyUrbanStyleVersion=modern?4:3;verifyWorldLayoutVersion=modern?12:4;
                if(modern)verifyNoStarterBase=true;
                if(!OpenWildFixture(1,781433)){Check(false,"Fresh grass: real world opens");yield break;}
                Check(world.WorldLayoutVersion==(modern?12:4),"Fresh grass: expected isolated layout "+world.WorldLayoutVersion);
                yield return null;
                int authoredTotal=0,authoredMatched=0,detailTotal=0,fixedCells=0,fixedAnchors=0,feather=0;
                float fixedPeak=0,centerPeak=0;
                int centerCore=0;
                bool authored=Fix14VegetationLibrary.Ready!=null;
                int tiles=0,invalid=0,cells=0,green=0,dry=0,bare=0,rocky=0,masks=0,geometry=0,lowland=0,dominant=0,natural=0,naturalGreen=0,naturalBrown=0,anchors=0,greenAnchors=0;
                float normError=0,maskError=0,meshError=0,greenPeak=0,barePeak=0,rockPeak=0;
                void Inspect()
                {
                    int priorRoots=authoredTotal,priorDetails=detailTotal,matchedPass=0;
                    var authoredByTile=new Dictionary<Vector2Int,List<Vector3>>();
                    world.VisitFix14GrassAnchors(foot=>{
                        authoredTotal++;
                        if(world.MeadowFixedFootprint(new Vector2(foot.x,foot.z)))fixedAnchors++;
                        var tile=world.Coordinate(foot);
                        if(!authoredByTile.TryGetValue(tile,out var roots))authoredByTile[tile]=roots=new List<Vector3>();
                        roots.Add(foot);
                    });
                    foreach(var terrain in Terrain.activeTerrains){
                        var data=terrain.terrainData;var collider=terrain.GetComponentInParent<MeshCollider>();
                        int w=data.alphamapWidth,h=data.alphamapHeight;
                        if(data.terrainLayers.Length!=4||data.alphamapLayers!=4||!data.terrainLayers[3]||
                           data.terrainLayers[3].name!="FreshGrass"||!data.terrainLayers[3].diffuseTexture||Array.Exists(data.terrainLayers,l=>l.maskMapRemapMax.w>.121f)||
                           !terrain.drawInstanced||!terrain.materialTemplate||terrain.materialTemplate.shader.name!="HDRP/TerrainLit"||
                           w!=h||data.heightmapResolution!=w+1||!collider||!collider.sharedMesh){
                            invalid++;continue;
                        }
                        var mesh=collider.sharedMesh;var v=mesh.vertices;var c=mesh.colors;
                        if(v.Length!=w*h*6||c.Length!=v.Length){invalid++;continue;}
                        tiles++;
                        var weights=data.GetAlphamaps(0,0,w,h);var heights=data.GetHeights(0,0,w+1,h+1);
                        float Mask(Vector3 local)
                        {
                            var p=collider.transform.TransformPoint(local);
                            world.Sketch.Sample(new Vector2(p.x,p.z),out float water,out float road,out float rail);
                            return Mathf.InverseLerp(-2.2f,0,Mathf.Max(water,Mathf.Max(road,rail+1)));
                        }
                        var bareField=new float[h,w];
                        for(int z=0;z<h;z++)for(int x=0;x<w;x++){
                            int i=(z*w+x)*6;
                            // Mesh triangles ordered a,c,b and b,c,d: the alpha stores 1 minus
                            // the baked vegetation mask; their four corner mean is the center.
                            float raw=1-(c[i].a+c[i+1].a+c[i+2].a+c[i+5].a)*.25f;
                            Vector3 localCenter=(v[i]+v[i+1]+v[i+2]+v[i+5])*.25f;
                            float centerMask=Mask(localCenter);
                            var center=collider.transform.TransformPoint(localCenter);
                            float soilBare=Mathf.Max(Mathf.Max(Mask(v[i]),Mask(v[i+1])),Mathf.Max(Mask(v[i+2]),Mask(v[i+5])));
                            if(soilBare>0&&soilBare<1)soilBare=Mathf.Max(soilBare,centerMask);
                            bool fixedFoot=world.MeadowFixedFootprint(new Vector2(center.x,center.z));
                            if(fixedFoot)soilBare=1;
                            bareField[z,x]=soilBare;
                            float fresh=weights[z,x,3],stone=weights[z,x,2];
                            // Derive expected pigment from independently read mesh alpha,
                            // physical transport mask and native rock weight. Since rock =
                            // cliff*(1-bare), (1-bare)*(1-cliff) = (1-bare)-rock.
                            float expected=raw*Mathf.Max(0,1-soilBare-stone)*(1-stone);
                            if(fixedFoot){fixedCells++;fixedPeak=Mathf.Max(fixedPeak,fresh);}
                            if(centerMask>=.999f){centerCore++;centerPeak=Mathf.Max(centerPeak,fresh);}
                            if(soilBare>.01f&&soilBare<.99f)feather++;
                            float sum=weights[z,x,0]+weights[z,x,1]+stone+fresh;
                            cells++;
                            if(float.IsNaN(sum)||float.IsNaN(expected)||fresh<0||fresh>1||stone<0||stone>1)
                                normError=float.PositiveInfinity;
                            normError=Mathf.Max(normError,Mathf.Abs(1-sum));
                            maskError=Mathf.Max(maskError,Mathf.Abs(fresh-expected));masks++;
                            if(expected>.08f&&fresh>.06f){green++;greenPeak=Mathf.Max(greenPeak,fresh);}
                            if(soilBare<.02f&&stone<.15f&&v[i].y<85f){
                                lowland++;if(fresh>.50f)dominant++;
                                if((x%2==0)&&(z%2==0)){
                                    if(world.MeadowNaturalProbe(center)){
                                        natural++;
                                        if(fresh>.50f)naturalGreen++;
                                        if(fresh<.06f)naturalBrown++;
                                    }
                                }
                            }
                            if(raw<.001f&&weights[z,x,0]>.10f&&fresh<=.0041f)dry++;
                            if(soilBare>=.999f){bare++;barePeak=Mathf.Max(barePeak,fresh);}
                            if(stone>=.97f){rocky++;rockPeak=Mathf.Max(rockPeak,fresh);}
                            if((x%7==0)&&(z%7==0)){
                                float rendered=terrain.GetPosition().y+heights[z,x]*data.size.y;
                                float colliderY=collider.transform.TransformPoint(v[i]).y;
                                meshError=Mathf.Max(meshError,Mathf.Abs(rendered-colliderY));geometry++;
                            }
                        }
                        // Inspect the actual authored renderer pages. The original
                        // Terrain detail layer is intentionally empty once Blender
                        // vegetation is loaded; retain legacy QA when it is absent.
                        void CountAnchor(int x,int z,int count){
                            int i=(z*w+x)*6;
                            if(bareField[z,x]>=.02f||weights[z,x,2]>=.15f||v[i].y>=180f)return;
                            var center=collider.transform.TransformPoint((v[i]+v[i+1]+v[i+2]+v[i+5])*.25f);
                            if(!world.MeadowNaturalProbe(center))return;
                            anchors+=count;
                            if(weights[z,x,3]>.50f)greenAnchors+=count;
                        }
                        // Record the legacy source too, but never substitute it for missing authored roots.
                        int dw=data.detailWidth,dh=data.detailHeight;
                        if(dw>0&&dh>0&&data.detailPrototypes.Length>0){
                            var tufts=data.GetDetailLayer(0,0,dw,dh,0);
                            for(int j=0;j<dh;j++)for(int k=0;k<dw;k++){
                                if(tufts[j,k]==0)continue;
                                detailTotal+=tufts[j,k];
                                if(!authored)CountAnchor(Mathf.Min((int)((k+.5f)*w/dw),w-1),Mathf.Min((int)((j+.5f)*h/dh),h-1),tufts[j,k]);
                            }
                        }
                        if(authored){
                            if(data.size.x<=0||data.size.z<=0)continue;
                            var tile=world.Coordinate(collider.transform.TransformPoint(new Vector3(data.size.x*.5f,0,data.size.z*.5f)));
                            if(!authoredByTile.TryGetValue(tile,out var roots))continue;
                            var counts=new int[w*h];
                            foreach(var root in roots){
                                var local=collider.transform.InverseTransformPoint(root);
                                if(!(local.x>=0&&local.z>=0&&local.x<data.size.x&&local.z<data.size.z))continue;
                                int x=Mathf.Min((int)(local.x*w/data.size.x),w-1),z=Mathf.Min((int)(local.z*h/data.size.z),h-1);
                                counts[z*w+x]++;matchedPass++;
                            }
                            for(int z=0;z<h;z++)for(int x=0;x<w;x++){
                                int count=counts[z*w+x];if(count>0)CountAnchor(x,z,count);
                            }
                        }
                    }
                    authoredMatched+=matchedPass;
                    Debug.Log($"Fresh grass source snapshot: authored={authored} legacyDetailTufts={detailTotal-priorDetails} currentResidentRoots={authoredTotal-priorRoots} rootsOnInspectedTerrain={matchedPass} submittedGrass={world.Fix14GrassRendered} submittedLods={world.Fix14GrassLods} submittedSpeciesMask={world.Fix14GrassSpeciesMask}");
                }
                Inspect();
                // Load a genuine steep rocky area in this seed, rather than relying on
                // the gentle initial pasture to exercise the rock exclusion.
                var sc=world.Sketch;var hill=sc.Island.Massif;float steepest=-1;var target=hill;
                for(int z=-6;z<=6;z++)for(int x=-6;x<=6;x++){
                    var p=hill+new Vector2(32*x,32*z);
                    if(sc.Water(p)>-8||sc.Road(p)>-8||sc.Rail(p)>-8)continue;
                    float a=world.Height(p.x,p.y);
                    float slope=Mathf.Abs(a-world.Height(p.x+1.5f,p.y))+Mathf.Abs(a-world.Height(p.x,p.y+1.5f));
                    if(slope>steepest){steepest=slope;target=p;}
                }
                var foot=new Vector3(target.x,world.Height(target.x,target.y)+.2f,target.y);
                world.LoadAround(foot,true);Physics.SyncTransforms();yield return null;Inspect();
                if(modern){
                    // Exercise actual new-world reservations, not synthetic masks.
                    if(world.FindFieldProof(FieldKit.Piece.Workshop,out var field,out _,out _)){
                        int count=fixedCells;
                        Teleport(field+Vector3.up*5f,0);world.LoadAround(field+Vector3.up*.2f,true);Physics.SyncTransforms();yield return null;Inspect();
                        Check(fixedCells>count,"Fresh grass: loaded actual V12 field core cells="+(fixedCells-count));
                    }else Check(false,"Fresh grass: V12 real authored field fixture not found");
                    if(world.RoadsideRailPaths.Count>0){
                        var track=world.RoadsideRailPaths[0];
                        int count=fixedCells;var trackPoint=track.Point(track.Length*.5f);
                        Teleport(trackPoint+Vector3.up*5f,0);world.LoadAround(trackPoint+Vector3.up*.2f,true);
                        Physics.SyncTransforms();yield return null;Inspect();
                        Check(fixedCells>count,"Fresh grass: loaded actual V12 auxiliary rail core cells="+(fixedCells-count));
                    }else Check(false,"Fresh grass: V12 real auxiliary track fixture not found");
                    Check(fixedCells>0&&fixedAnchors==0&&fixedPeak<.008f,"Fresh grass: V12 reserved field/track cores bare and rooted plants excluded "+fixedCells+" max="+fixedPeak+" anchors="+fixedAnchors);
                }
                Check(tiles>0&&invalid==0,"Fresh grass: real instanced TerrainLit tiles use fourth FreshGrass layer "+tiles+" valid, "+invalid+" invalid");
                Check(cells>0&&normError<.022f,"Fresh grass: normalized actual alphamaps "+cells+" cells max error="+normError);
                Check(masks>0&&maskError<.022f,"Fresh grass: fourth alphamap agrees with existing mesh's vegetation mask and soil/rock exclusion max error="+maskError);
                Check(green>0&&greenPeak>.08f,"Fresh grass: green ground exists under the green vegetation field cells="+green+" max="+greenPeak);
                Check(natural>0&&naturalGreen>=natural*.90f,"Fresh grass: green in natural gentle lowland "+naturalGreen+"/"+natural+" (including deliberately bare pads: "+dominant+"/"+lowland+")");
                Check(naturalBrown>0&&naturalBrown<=natural*.12f,"Fresh grass: actual natural brown soil occurs in sparse patches "+naturalBrown+"/"+natural);
                Debug.Log($"Fresh grass census: authoredResident={authoredTotal} matchedTerrain={authoredMatched} legacyDetailTufts={detailTotal} eligible={anchors} green={greenAnchors}");
                Check((authored?authoredTotal>0:detailTotal>0)&&anchors>0&&greenAnchors>=anchors*.90f,"Fresh grass: actual eligible "+(authored?"Blender":"legacy detail")+" grass anchors sit mostly over green sod "+greenAnchors+"/"+anchors+" registered="+(authored?authoredTotal:detailTotal));
                Check(dry>0,"Fresh grass: dry grass remains without fresh pigment cells="+dry);
                Check(bare>0&&barePeak<.008f&&centerCore>0&&centerPeak<.008f,"Fresh grass: road/rail/water bare cells and true core centres have no fresh pigment cells="+bare+" max="+barePeak+" centres="+centerCore+" max="+centerPeak);
                Check(feather>0,"Fresh grass: real intermediate transport feather cells="+feather);
                Check(rocky>0&&rockPeak<.038f,"Fresh grass: steep rocky cells remain principally rock cells="+rocky+" max="+rockPeak);
                Check(geometry>0&&meshError<.06f,"Fresh grass: rendered terrain heights match the unchanged collider grid "+geometry+" samples max="+meshError+"m");
            } finally {
                if(started)BackToTitle();
                verifySketchWorld=oldSketch;verifyNoStarterBase=oldBase;verifyTerrainVersion=oldTerrain;verifyShopVersion=oldShop;
                verifyBridgeStyleVersion=oldBridge;verifyUrbanStyleVersion=oldUrban;verifyWorldLayoutVersion=oldLayout;
                SaveDisk.SlotTestDirectory=prior;
            }
        }
    }
}
