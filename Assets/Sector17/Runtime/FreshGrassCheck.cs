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
            SaveDisk.SlotTestDirectory=Path.Combine(Path.GetTempPath(),"Sector17-FreshGrass-"+Guid.NewGuid().ToString("N"));
            try {
                verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
                verifyUrbanStyleVersion=3;verifyWorldLayoutVersion=4;
                if(!OpenWildFixture(1,781433)){Check(false,"Fresh grass: real world opens");yield break;}
                yield return null;
                int tiles=0,invalid=0,cells=0,green=0,dry=0,bare=0,rocky=0,masks=0,geometry=0,lowland=0,dominant=0,natural=0,naturalGreen=0,naturalBrown=0,anchors=0,greenAnchors=0;
                float normError=0,maskError=0,meshError=0,greenPeak=0,barePeak=0,rockPeak=0;
                bool authored=Fix14VegetationLibrary.Ready!=null;
                var residentRoots=new List<Vector3>(8192);
                int authoredTotal=0,authoredMatched=0,legacyTotal=0;
                void Inspect()
                {
                    residentRoots.Clear();int legacyPass=0,matchedPass=0;
                    if(authored)authoredTotal+=world.CopyFix14ResidentGrassRoots(residentRoots);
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
                        for(int z=0;z<h;z++)for(int x=0;x<w;x++){
                            int i=(z*w+x)*6;
                            // Mesh triangles ordered a,c,b and b,c,d: the alpha stores 1 minus
                            // the baked vegetation mask; their four corner mean is the center.
                            float raw=1-(c[i].a+c[i+1].a+c[i+2].a+c[i+5].a)*.25f;
                            float soilBare=Mathf.Max(Mask(v[i]),Mathf.Max(Mask(v[i+1]),Mask(v[i+2])));
                            float fresh=weights[z,x,3],stone=weights[z,x,2];
                            float expected=raw*(1-soilBare)*(1-stone);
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
                                    var center=collider.transform.TransformPoint((v[i]+v[i+1]+v[i+2]+v[i+5])*.25f);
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
                        // The original eligibility and green-sod test applies to either
                        // real source. The authored renderer supplies each actual tuft root;
                        // bucket roots by the actual terrain alphamap cell so all tufts count.
                        void CountEligibleAnchor(int x,int z,int count)
                        {
                            int i=(z*w+x)*6;
                            float soilBare=Mathf.Max(Mask(v[i]),Mathf.Max(Mask(v[i+1]),Mask(v[i+2])));
                            if(soilBare>=.02f || weights[z,x,2]>=.15f || v[i].y>=180f)return;
                            var center=collider.transform.TransformPoint((v[i]+v[i+1]+v[i+2]+v[i+5])*.25f);
                            if(!world.MeadowNaturalProbe(center))return;
                            anchors+=count;
                            if(weights[z,x,3]>.50f)greenAnchors+=count;
                        }
                        // Always log legacy detail anchors as a source counter. In authored
                        // mode an empty new source must fail; never silently use old details.
                        int dw=data.detailWidth,dh=data.detailHeight;
                        if(dw>0&&dh>0&&data.detailPrototypes.Length>0){
                            var tufts=data.GetDetailLayer(0,0,dw,dh,0);
                            for(int j=0;j<dh;j++)for(int k=0;k<dw;k++){
                                int count=tufts[j,k];if(count==0)continue;
                                legacyPass+=count;
                                if(!authored){
                                    int x=Mathf.Min((int)((k+.5f)*w/dw),w-1),z=Mathf.Min((int)((j+.5f)*h/dh),h-1);
                                    CountEligibleAnchor(x,z,count);
                                }
                            }
                        }
                        if(authored){
                            var origin=terrain.GetPosition();var size=data.size;
                            if(size.x<=0||size.z<=0)continue;
                            var counts=new int[w*h];
                            foreach(var root in residentRoots){
                                float u=(root.x-origin.x)/size.x,vv=(root.z-origin.z)/size.z;
                                // Half-open tile bounds prevent counting a shared edge twice.
                                if(u<0||u>=1||vv<0||vv>=1||float.IsNaN(u)||float.IsNaN(vv))continue;
                                int x=Mathf.Min((int)(u*w),w-1),z=Mathf.Min((int)(vv*h),h-1);
                                counts[z*w+x]++;matchedPass++;
                            }
                            for(int z=0;z<h;z++)for(int x=0;x<w;x++){
                                int count=counts[z*w+x];if(count!=0)CountEligibleAnchor(x,z,count);
                            }
                        }
                    }
                    authoredMatched+=matchedPass;legacyTotal+=legacyPass;
                    Debug.Log($"Fresh grass source snapshot: authored={authored} legacyDetailTufts={legacyPass} currentResidentRoots={residentRoots.Count} rootsOnInspectedTerrain={matchedPass} submittedGrass={world.Fix14GrassRendered} submittedLods={world.Fix14GrassLods} submittedSpeciesMask={world.Fix14GrassSpeciesMask}");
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
                Check(tiles>0&&invalid==0,"Fresh grass: real instanced TerrainLit tiles use fourth FreshGrass layer "+tiles+" valid, "+invalid+" invalid");
                Check(cells>0&&normError<.022f,"Fresh grass: normalized actual alphamaps "+cells+" cells max error="+normError);
                Check(masks>0&&maskError<.022f,"Fresh grass: fourth alphamap agrees with existing mesh's vegetation mask and soil/rock exclusion max error="+maskError);
                Check(green>0&&greenPeak>.08f,"Fresh grass: green ground exists under the green vegetation field cells="+green+" max="+greenPeak);
                Check(natural>0&&naturalGreen>=natural*.90f,"Fresh grass: green in natural gentle lowland "+naturalGreen+"/"+natural+" (including deliberately bare pads: "+dominant+"/"+lowland+")");
                Check(naturalBrown>0&&naturalBrown<=natural*.12f,"Fresh grass: actual natural brown soil occurs in sparse patches "+naturalBrown+"/"+natural);
                Debug.Log($"Fresh grass census: source={(authored?"Fix14 active registered roots":"Terrain detail layer")} authoredResident={authoredTotal} matchedTerrain={authoredMatched} legacyDetailTufts={legacyTotal} eligible={anchors} green={greenAnchors}");
                Check(anchors>0&&greenAnchors>=anchors*.90f,"Fresh grass: actual eligible grass anchors sit mostly over green sod "+greenAnchors+"/"+anchors);
                Check(dry>0,"Fresh grass: dry grass remains without fresh pigment cells="+dry);
                Check(bare>0&&barePeak<.008f,"Fresh grass: road/rail/water bare cells have no fresh pigment cells="+bare+" max="+barePeak);
                Check(rocky>0&&rockPeak<.038f,"Fresh grass: steep rocky cells remain principally rock cells="+rocky+" max="+rockPeak);
                Check(geometry>0&&meshError<.06f,"Fresh grass: rendered terrain heights match the unchanged collider grid "+geometry+" samples max="+meshError+"m");
            } finally {if(started)BackToTitle();SaveDisk.SlotTestDirectory=prior;}
        }
    }
}
