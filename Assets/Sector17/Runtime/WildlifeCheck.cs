using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const string FaunaProof = "wildlife: ";
        const int FaunaTestSeed = 781433;
        IEnumerator VerifyWildlife()
        {
            if(!SaveDisk.TestMode) { Check(false,FaunaProof+"refuses to use normal saved worlds"); yield break; }
            var prevDir=SaveDisk.SlotTestDirectory; var prevMenu=titleWorldSlots;
            bool oldSketch=verifySketchWorld;
            int tv=verifyTerrainVersion,lv=verifyWorldLayoutVersion,sv=verifyShopVersion,bv=verifyBridgeStyleVersion,uv=verifyUrbanStyleVersion;
            SaveDisk.SlotTestDirectory=Path.Combine(Application.temporaryCachePath,"PlayerCheck","Fauna-"+Guid.NewGuid().ToString("N"));
            try
            {
                verifySketchWorld=true;verifyTerrainVersion=4;verifyWorldLayoutVersion=verifyShopVersion=verifyBridgeStyleVersion=verifyUrbanStyleVersion=1;
                if(!OpenWildFixture(1,FaunaTestSeed)){Check(false,FaunaProof+"opens an isolated playable slot");yield break;}
                Debug.Log("Sector 17 wildlife fixture: "+SaveDisk.SlotTestDirectory);
                clock=ShiftLength*.35f;UpdateAmbience();
                // Observe the natural population before any debug spawns or forced wildlife ticks.
                float deadline=Time.realtimeSinceStartup+9f;
                while(world.LandFauna.Count==0 && Time.realtimeSinceStartup<deadline)yield return null;
                Check(world.LandFauna.Count>0 && world.LandFauna.Count<=ZoneWorld.MaxLandFauna,FaunaProof+"ordinary gameplay update streams a bounded population at the player's surface spawn");
                var specimens=new Dictionary<WildlifeSpecies,KeyValuePair<Vector2Int,WildlifeHome>>();
                bool authenticFarms=true;var domesticSpecies=new HashSet<WildlifeSpecies>();var ruralGroupSpecies=new HashSet<WildlifeSpecies>();
                int speciesCount=Enum.GetValues(typeof(WildlifeSpecies)).Length, seen=0;
                bool stable=true, dry=true, multi=false;
                for(int r=0;r<=48 && specimens.Count<speciesCount;r++)
                {
                    for(int dx=-r;dx<=r;dx++)for(int dz=-r;dz<=r;dz++)
                    {
                        if(Math.Max(Math.Abs(dx),Math.Abs(dz))!=r)continue;
                        var cell=new Vector2Int(dx,dz);
                        if(!world.TryFaunaHome(cell,out var h))continue;
                        seen++;multi|=h.Count>1;
                        if(h.Domestic){
                            domesticSpecies.Add(h.Species);
                            authenticFarms &= world.TryFarmFaunaHome(cell,out var farm)&&farm.Key==h.Key&&h.Count>=2&&VerifyRealFarmAnchor(h);
                        }else authenticFarms &= (int)h.Species<(int)WildlifeSpecies.Sheep;
                        stable &= world.TryFaunaHome(cell,out var twice)&&h.Key==twice.Key&&h.Count==twice.Count&&h.Species==twice.Species&&h.Center==twice.Center;
                        dry &= world.FaunaGround(h.Center,out _)&&world.Sketch.Water(h.Center)<0;
                        if(!specimens.ContainsKey(h.Species))specimens.Add(h.Species,new KeyValuePair<Vector2Int,WildlifeHome>(cell,h));
                    }
                }
                Check(seen>0 && stable && dry && multi && specimens.Count==speciesCount,FaunaProof+"seeded dry habitat plans cover all "+speciesCount+" species, including multi-animal groups ("+specimens.Count+" species found)");
                Check(speciesCount==11 && domesticSpecies.Count==5 && authenticFarms,FaunaProof+"all five livestock species inhabit groups on genuine rural settlement or ruin parcels; pigs are separate from wild boar");
                bool waterExcluded=world.Sketch.Rivers.Length>0;
                foreach(var river in world.Sketch.Rivers){if(river.Length==0)continue;waterExcluded &= !world.FaunaGround(river[river.Length/2],out _);}
                Check(waterExcluded,FaunaProof+"river centerlines reject terrestrial wildlife");
                bool allDrawn=specimens.Count==speciesCount,allDry=true,animated=false,grouped=false,reaction=false,movedAway=false,unloaded=false;
                var meshSet=new HashSet<Mesh>();
                var testOldRoots=new List<Transform>();
                foreach(var entry in specimens)
                {
                    var h=entry.Value.Value;var q=h.Center;
                    Vector3 feet=new Vector3(q.x+22,0,q.y+8);feet.y=world.Height(feet.x,feet.z)+.25f;
                    TransportAt(feet);for(int i=0;i<45;i++)world.TickLandFauna(feet,.12f);
                    WildlifeAnimal sample=null;int family=0;Transform male=null,female=null;int maleVerts=0,femaleVerts=0;
                    foreach(var a in world.LandFauna)
                    {
                        if(a==null || !a.Root)continue;
                        var pos=a.Root.position;
                        allDry &= world.Sketch.Water(FlatPoint(pos))<0 && world.FaunaGround(FlatPoint(pos),out var floor) && Mathf.Abs(pos.y-floor)<.16f;
                        if(a.Group!=h.Key || a.Species!=h.Species)continue;
                        family++;if(sample==null)sample=a;
                        if(h.Species==WildlifeSpecies.Sheep||h.Species==WildlifeSpecies.Chicken){
                            var mr=a.Root.GetComponentInChildren<SkinnedMeshRenderer>();if(mr&&mr.sharedMesh){
                                var nm=mr.sharedMesh.name;
                                if(nm=="Sector17 wildlife / Sheep 0"||nm.StartsWith("Field rooster")){male=a.Root;maleVerts=mr.sharedMesh.vertexCount;}
                                if(nm=="Sector17 wildlife / Sheep 1"||nm=="Sector17 wildlife / Sheep 2"||nm.StartsWith("Field hen")){female=a.Root;femaleVerts=mr.sharedMesh.vertexCount;}
                            }
                        }
                    }
                    grouped |= family>1;if(h.Domestic&&family>1)ruralGroupSpecies.Add(h.Species);
                    if(sample==null) {allDrawn=false;Debug.Log("Sector 17 wildlife missing planned "+h.Species+" at "+q+" ("+world.LandFauna.Count+" nearby)");continue;}
                    if(h.Species==WildlifeSpecies.Sheep||h.Species==WildlifeSpecies.Chicken){
                        Check(male&&female&&maleVerts>femaleVerts,FaunaProof+h.Species+" includes visually different male and female geometry in the same naturally spawned group");
                        if(male&&female){var familyBounds=FaunaPhotoBounds(male);familyBounds.Encapsulate(FaunaPhotoBounds(female));
                            FaunaFieldPhoto(male,familyBounds,"wildlife-"+(h.Species==WildlifeSpecies.Sheep?"ram-ewe":"rooster-hen"),female);}
                    }
                    var root=sample.Root;var skin=root.GetComponentInChildren<SkinnedMeshRenderer>();
                    var parts=root.GetComponentsInChildren<MeshFilter>();bool chicken=h.Species==WildlifeSpecies.Chicken;
                    bool drawable=skin&&skin.sharedMesh&&skin.sharedMesh.vertexCount>100&&skin.bones.Length>=8&&skin.sharedMaterial;
                    if(chicken && !drawable){int verts=0;foreach(var m in parts)if(m.sharedMesh)verts+=m.sharedMesh.vertexCount;drawable=verts>110&&root.GetComponentsInChildren<Renderer>().Length>=2;}
                    allDrawn &= drawable;
                    if(drawable)
                    {
                        if(skin&&skin.sharedMesh)meshSet.Add(skin.sharedMesh);else foreach(var m in parts)if(m.sharedMesh){meshSet.Add(m.sharedMesh);break;}
                        var joints=skin?skin.bones:root.GetComponentsInChildren<Transform>();
                        var pose=Array.ConvertAll(joints,b=>b?b.localRotation:Quaternion.identity);
                        for(int i=0;i<8;i++)world.TickLandFauna(feet,.1f);
                        bool moved=false;for(int i=0;i<pose.Length;i++)if(joints[i] && joints[i]!=root && Quaternion.Angle(joints[i].localRotation,pose[i])>.15f)moved=true;
                        animated|=moved;
                        if(h.Domestic)Check(moved,FaunaProof+h.Species+" animates its articulated limbs/head in its rural habitat");
                        FaunaFieldPhoto(root,FaunaPhotoBounds(root),"wildlife-"+h.Species.ToString().ToLowerInvariant());
                        if(h.Domestic){
                            pinned=false;string token=chicken?"hen":h.Species==WildlifeSpecies.Sheep?"ram":h.Species.ToString().ToLowerInvariant();
                            RunCommand("wildlife "+token);Check(pinned && Vector2.Distance(FlatPoint(landmark),q)<105,FaunaProof+"wildlife "+token+" resolves a nearby real group");
                        }
                    }
                    testOldRoots.Add(root);
                    // The observer is held still after appearing within the animal's perception distance.
                    // Measure displacement, not just the value of its AI state.
                    var initial=root.position;var close=initial-root.forward*2.7f;
                    float pre=Vector2.Distance(FlatPoint(initial),FlatPoint(close)),highest=pre;
                    for(int i=0;i<45 && root && root.gameObject.activeInHierarchy;i++)
                    {
                        world.TickLandFauna(close,.1f);
                        reaction |= sample.Mood==WildlifeMood.Alert || sample.Mood==WildlifeMood.Flee;
                        highest=Mathf.Max(highest,Vector2.Distance(FlatPoint(root.position),FlatPoint(close)));
                    }
                    movedAway |= highest>pre+2.5f;
                    yield return null;
                }
                Check(allDrawn && meshSet.Count==speciesCount,FaunaProof+"each wild species appears as a distinct rendered articulated model in its own generated habitat");
                Check(ruralGroupSpecies.Count==5,FaunaProof+"all five domestic species stream as rural groups, not isolated decorative meshes ("+ruralGroupSpecies.Count+"/5)");
                Check(allDry && grouped && animated,FaunaProof+"streamed animals form groups, stay grounded and animate their joints");
                Check(reaction && movedAway,FaunaProof+"approaching wildlife produces an alert/flight reaction and real movement away from the observer");
                var remote=new Vector3(-3776f,0,-4320f);remote.y=world.Height(remote.x,remote.z)+.2f;
                TransportAt(remote);for(int i=0;i<40;i++)world.TickLandFauna(remote,.12f);
                yield return null;
                unloaded=true;
                foreach(var a in world.LandFauna)if(a!=null && a.Root && a.Root.gameObject.activeInHierarchy && Vector2.Distance(FlatPoint(a.Root.position),FlatPoint(remote))>350)unloaded=false;
                Check(unloaded && testOldRoots.Count>0 && world.LandFauna.Count<=ZoneWorld.MaxLandFauna,FaunaProof+"travelling far removes distant active animals and respects the population ceiling");
                yield return VerifyWildAmbient();
                yield return VerifyWildlifeSummons();
                bool reopened=WriteCurrentCheckpoint()&&SelectFixtureWorld(1);Open(null);
                bool same=reopened&&state.seed==FaunaTestSeed;
                foreach(var kv in specimens){var before=kv.Value.Value;same &=world.TryFaunaHome(kv.Value.Key,out var after)&&before.Key==after.Key&&before.Species==after.Species&&before.Count==after.Count&&before.Center==after.Center;}
                Check(same && specimens.Count>0,FaunaProof+"reopening a slot reconstructs its habitat plans");
                bool fresh=OpenWildFixture(2,FaunaTestSeed+1);int changes=0;
                if(fresh)foreach(var kv in specimens){if(!world.TryFaunaHome(kv.Value.Key,out var after)||after.Center!=kv.Value.Value.Center||after.Species!=kv.Key)changes++;}
                Check(fresh && changes>=2,FaunaProof+"a second seed changes the wildlife distribution");
            }
            finally
            {
                if(started)BackToTitle();SaveDisk.SlotTestDirectory=prevDir;titleWorldSlots=prevMenu;verifySketchWorld=oldSketch;
                verifyTerrainVersion=tv;verifyWorldLayoutVersion=lv;verifyShopVersion=sv;verifyBridgeStyleVersion=bv;verifyUrbanStyleVersion=uv;Open(Panel.Main);
            }
        }

        bool VerifyRealFarmAnchor(WildlifeHome h)
        {
            if(!world.TryFarmAnchor(h.Center,out var real,out var kind) || (real-h.FarmAnchor).sqrMagnitude>.02f || kind!=h.FarmKind || Vector2.Distance(real,h.Center)>90)return false;
            var cell=world.Coordinate(new Vector3(real.x,0,real.y));
            if(kind=="Cottage"||kind=="Farmstead")
                return world.TryWildernessRuin(cell,out var plot)&&plot.Kind.ToString()==kind&&(plot.Center-real).sqrMagnitude<.02f;
            int id=world.Sites.Parcel(cell);
            return id>=0 && world.Sites.Points[id].Place.ToString()==kind && (kind=="Village"||kind=="Hamlet"||kind=="Refuge");
        }

        IEnumerator VerifyWildAmbient()
        {
            clock=ShiftLength*.32f;var basePos=world.Base;TransportAt(basePos);AmbientWildlifeReset();
            for(int i=0;i<14;i++)AmbientWildlifeTick(.1f);
            bool moving=false,shape=false,flew=false;int count=VisibleWildBirds;
            if(TryWildBird(0,out var bird,out var species,out var airborne)&&bird)
            {
                var old=bird.position;
                var mesh=bird.GetComponentInChildren<Renderer>();shape=mesh && !string.IsNullOrEmpty(species);
                for(int k=0;k<15;k++)AmbientWildlifeTick(.1f);
                moving=bird && (bird.position-old).sqrMagnitude>.02f;
                if(bird)
                {
                    var near=bird.position+Vector3.right*3;near.y=world.Height(near.x,near.z)+.22f;TransportAt(near);
                    for(int k=0;k<26;k++)AmbientWildlifeTick(.1f);
                    for(int k=0;k<VisibleWildBirds;k++)if(TryWildBird(k,out var active,out _,out var fly)&&fly)flew=true;
                    if(mesh && bird.gameObject.activeInHierarchy)FaunaFieldPhoto(bird,FaunaPhotoBounds(bird),"wildlife-bird");
                }
            }
            AmbientWildlifeReset();TransportAt(basePos);for(int i=0;i<9;i++)AmbientWildlifeTick(.1f);
            var pair=new List<Transform>();Transform magpie=null;
            for(int i=0;i<VisibleWildBirds;i++)if(TryWildBird(i,out var f,out var name,out var flight))
            {if(name=="Raven")pair.Add(f);else if(name=="Magpie"&&!flight)magpie=f;}
            if(pair.Count==2){var groupBounds=FaunaPhotoBounds(pair[0]);groupBounds.Encapsulate(FaunaPhotoBounds(pair[1]));FaunaFieldPhoto(pair[0],groupBounds,"wildlife-raven-pair",pair[1]);}
            bool flushed=false;
            if(magpie)
            {
                var before=magpie.position;var at=before+Vector3.right*3;at.y=world.Height(at.x,at.z)+.24f;TransportAt(at);
                for(int i=0;i<14;i++)AmbientWildlifeTick(.1f);
                for(int i=0;i<VisibleWildBirds;i++)if(TryWildBird(i,out var f,out _,out var fly)&&f==magpie&&fly&&(f.position-before).sqrMagnitude>.16f)flushed=true;
            }
            Check(pair.Count==2&&flushed,FaunaProof+"paired ravens fly and a perched magpie physically leaves when approached");
            Check(count>=1&&count<=7&&shape&&AmbientWildlifeRoot&&!AmbientWildlifeRoot.IsChildOf(eye.transform),FaunaProof+"daytime birds are visible world-space models, not camera effects");
            Check(moving||flew,FaunaProof+"birds travel or take flight near the player");
            int insectsSeen=VisibleWildInsects;
            // Seek a dry meadow naturally rather than asserting every habitat must contain butterflies.
            foreach(var off in new[]{new Vector3(26,0,9),new Vector3(48,0,12),new Vector3(-28,0,37),new Vector3(8,0,58), new Vector3(-65,0,-12)})
            {
                if(insectsSeen>0)break;var at=basePos+off;at.y=world.Height(at.x,at.z)+.22f;TransportAt(at);
                for(int i=0;i<70;i++)AmbientWildlifeTick(.1f);insectsSeen=Mathf.Max(insectsSeen,VisibleWildInsects);
            }
            Check(insectsSeen>0&&insectsSeen<=4,FaunaProof+"meadow insects appear during daylight within the biome budget");
            if(insectsSeen>0)QaSummonFlier("butterfly");
            int sandpipers=0;var lake=world.Sketch.Lake;
            for(int j=0;j<12 && sandpipers<2;j++)
            {
                var dir=new Vector2(Mathf.Sin(j*2.39996f),Mathf.Cos(j*2.39996f));
                var end=lake;bool shore=false;
                for(int d=2;d<=280;d+=3){end=lake+dir*d;float w=world.Sketch.Water(end);if(w< -1.5f&&w> -8){shore=true;break;}}
                if(!shore)continue;var at=new Vector3(end.x,world.Height(end.x,end.y)+.3f,end.y);
                TransportAt(at);AmbientWildlifeReset();for(int i=0;i<10;i++)AmbientWildlifeTick(.1f);
                int local=0;for(int i=0;i<VisibleWildBirds;i++)if(TryWildBird(i,out var wader,out var name,out _)&&name=="Common sandpiper")local++;
                sandpipers=Mathf.Max(sandpipers,local);
            }
            if(sandpipers==2)QaSummonFlier("sandpiper");
            Check(sandpipers==2,FaunaProof+"a pair of sandpipers inhabits a generated shoreline");
            clock=ShiftLength*.85f;AmbientWildlifeTick(.1f);
            Check(VisibleWildBirds==0&&VisibleWildInsects==0,FaunaProof+"daytime birds and butterflies settle at night");
            clock=ShiftLength*.32f;
            Vector3 deep=basePos-Vector3.up*35;Teleport(deep,0);for(int i=0;i<25;i++)AmbientWildlifeTick(.12f);
            world.TickLandFauna(deep,.1f);bool hidden=true;
            foreach(var a in world.LandFauna)if(a.Root&&a.Root.gameObject.activeInHierarchy)hidden=false;
            Check(hidden && VisibleWildBirds==0 && VisibleWildInsects==0,FaunaProof+"underground observer does not carry mammals or flying wildlife into the metro");
            TransportAt(basePos);clock=ShiftLength*.32f;
            MoveTo(Location.Factory,"qa/fauna-factory");for(int i=0;i<20;i++)AmbientWildlifeTick(.1f);
            Check(Indoor && VisibleWildBirds==0 && VisibleWildInsects==0,FaunaProof+"factory interior suppresses birds and insects");
            Leave();yield return null;
        }

        static Bounds FaunaPhotoBounds(Transform subject)
        {
            bool any=false;Bounds result=new Bounds(subject.position,Vector3.zero);
            foreach(var r in subject.GetComponentsInChildren<Renderer>())
            {
                if(!r.enabled)continue;Bounds b=r.bounds;
                if(r is SkinnedMeshRenderer sk)
                {
                    var baked=new Mesh();sk.BakeMesh(baked);baked.RecalculateBounds();
                    Bounds local=baked.bounds;var c=local.center;var e=local.extents;b=new Bounds(sk.transform.TransformPoint(c),Vector3.zero);
                    for(int i=0;i<8;i++)b.Encapsulate(sk.transform.TransformPoint(c+Vector3.Scale(e,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1))));
                    Destroy(baked);
                }
                if(!any){any=true;result=b;}else result.Encapsulate(b);
            }
            return result;
        }

        // Real models, terrain, and daylight in their actual loaded habitat. Use a photo
        // camera so looking closely does not itself scare off the subject or include the HUD.
        void FaunaFieldPhoto(Transform subject, Bounds bounds, string file,Transform second=null)
        {
            if(!subject || bounds.size.sqrMagnitude<.0001f)return;
            var center=bounds.center;float span=Mathf.Max(.45f,bounds.size.x,bounds.size.y,bounds.size.z);
            float reach=span*2.7f;Vector3 best=center+Vector3.right*reach;float bestScore=float.NegativeInfinity;
            var go=new GameObject("Habitat QA camera");var camera=go.AddComponent<Camera>();var tex=new RenderTexture(960,600,24);
            var probe=new RenderTexture(168,105,24);var sample=new Texture2D(168,105,TextureFormat.RGB24,false);
            var actors=new List<Renderer>(subject.GetComponentsInChildren<Renderer>());if(second)actors.AddRange(second.GetComponentsInChildren<Renderer>());
            var prior=RenderTexture.active;Texture2D frame=null;var disabled=new List<Renderer>();Physics.SyncTransforms();
            try
            {
                camera.CopyFrom(eye);var srcSky=eye.GetComponent<Skybox>();if(srcSky)go.AddComponent<Skybox>().material=srcSky.material;camera.enabled=false;camera.fieldOfView=34;camera.aspect=1.6f;
                // CopyFrom omits the HDRP volume mask. Without world exposure, daylight clips to white.
                var hd=SectorCapture.Data(camera);
                hd.volumeLayerMask=SectorCapture.Data(eye).volumeLayerMask;
                hd.volumeAnchorOverride=camera.transform;
                hd.allowDynamicResolution=false;
                hd.antialiasing=UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData.AntialiasingMode.None;
                for(int j=0;j<20;j++)
                {
                    Vector3 dir=Quaternion.Euler(0,subject.eulerAngles.y+63+j*42,0)*Vector3.forward;
                    var pos=center+dir*reach+Vector3.up*(span*((j%3)*.33f+.21f));
                    pos.y=Mathf.Max(pos.y,world.Height(pos.x,pos.z)+.68f);
                    camera.targetTexture=probe;camera.transform.SetPositionAndRotation(pos,Quaternion.LookRotation(center-pos,Vector3.up));
                    SectorCapture.Render(camera,probe);RenderTexture.active=probe;sample.ReadPixels(new Rect(0,0,168,105),0,0,false);var live=sample.GetPixels32();
                    foreach(var rr in actors)if(rr && rr.enabled){rr.enabled=false;disabled.Add(rr);}
                    SectorCapture.Render(camera,probe);RenderTexture.active=probe;sample.ReadPixels(new Rect(0,0,168,105),0,0,false);var empty=sample.GetPixels32();
                    foreach(var rr in disabled)rr.enabled=true;disabled.Clear();
                    int seen=0,edge=0;float light=0;
                    for(int n=0;n<live.Length;n++)
                    {
                        var a=live[n];var b=empty[n];int d=Math.Abs(a.r-b.r)+Math.Abs(a.g-b.g)+Math.Abs(a.b-b.b);
                        if(d<26)continue;int x=n%168,y=n/168;if(x<5||x>162||y<5||y>99)edge++;
                        seen++;light+=(a.r+a.g+a.b)/765f;
                    }
                    float score=seen+light*.85f-edge*5 +150f*Mathf.Abs(Vector3.Dot(dir,subject.right));
                    if(score>bestScore){bestScore=score;best=pos;}
                }
                camera.targetTexture=tex;camera.transform.SetPositionAndRotation(best,Quaternion.LookRotation(center-best,Vector3.up));SectorCapture.Render(camera,tex);
                RenderTexture.active=tex;frame=new Texture2D(tex.width,tex.height,TextureFormat.RGB24,false);
                frame.ReadPixels(new Rect(0,0,tex.width,tex.height),0,0);frame.Apply();
                var pixels=frame.GetPixels32();
                int midtones=0;
                for(int i=0;i<pixels.Length;i+=37){
                    int rgb=pixels[i].r+pixels[i].g+pixels[i].b;
                    if(rgb>24&&rgb<741)midtones++;
                }
                Check(midtones>pixels.Length/370,FaunaProof+file+" has visible detail outside clipped shadows and highlights");
                string dirPath=Path.Combine(Application.temporaryCachePath,"PlayerCheck");Directory.CreateDirectory(dirPath);
                string png=Path.Combine(dirPath,file+".png");File.WriteAllBytes(png,frame.EncodeToPNG());Debug.Log("Sector 17 captured "+png);
            }
            finally{foreach(var rr in disabled)if(rr)rr.enabled=true;RenderTexture.active=prior;camera.targetTexture=null;tex.Release();probe.Release();Destroy(tex);Destroy(probe);Destroy(sample);if(frame)Destroy(frame);Destroy(go);}
        }
    }
}
