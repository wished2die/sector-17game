using System;
using System.Collections;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        IEnumerator VerifyProceduralLayout()
        {
            int oldSeed=state.seed, terrainFlag=verifyTerrainVersion, urbanFlag=verifyUrbanStyleVersion;
            int bridgeFlag=verifyBridgeStyleVersion, shopFlag=verifyShopVersion, layoutFlag=verifyWorldLayoutVersion;
            var stable=SnapshotSites();
            var oldRoute=(Vector2[])world.Sketch.Boundary[0].Clone();
            Vector2 oldCenter=SketchRegion.FromPixel(501,399);
            float oldMax=MeasureMassif(oldCenter,700,out _);
            const int seedA=731923,seedB=816275;
            verifyTerrainVersion=3;verifyUrbanStyleVersion=1;verifyBridgeStyleVersion=1;verifyShopVersion=1;verifyWorldLayoutVersion=1;
            Begin(seedA,AntiMemory,newWorld:true,respawn:true);
            var first=world.Sketch;
            Check(first!=null && world.WorldLayoutVersion==1 && state.worldLayoutVersion==1 && first.WorldLayoutVersion==1,
                "procedural layout: a fresh expedition activates its independently versioned world layout");
            if(first==null || world.WorldLayoutVersion!=1)
            {
                verifyTerrainVersion=terrainFlag;verifyUrbanStyleVersion=urbanFlag;verifyBridgeStyleVersion=bridgeFlag;
                verifyShopVersion=shopFlag;verifyWorldLayoutVersion=layoutFlag;yield break;
            }

            var sitesA=SnapshotSites();
            var routeA=(Vector2[])first.Boundary[0].Clone();
            var riverA=(Vector2[])first.Rivers[0].Clone();
            var roadA=(Vector2[])first.Roads[0].Clone();
            float summitA=MeasureMassif(first.CentralMassif,1075,out var peakA);
            Debug.Log($"Sector 17 procedural summit telemetry: highest central peak={summitA:F1} m; previous central area={oldMax:F1} m");
            Check(summitA>=450 && summitA>=oldMax+155 && Vector2.Distance(peakA,first.CentralMassif)<=1076,
                "procedural layout: the central mountains have real high summits in the collidable elevation field");
            world.LoadAround(new Vector3(peakA.x,0,peakA.y),true);Physics.SyncTransforms();
            bool centralGround=Array.Exists(Physics.RaycastAll(new Vector3(peakA.x,summitA+12,peakA.y),
                Vector3.down,24,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore),h=>
                h.collider.GetComponent<BenchGround>()!=null && h.point.y>=summitA-3.0f);
            Check(centralGround,"procedural layout: the central summit exists as physical ground, not only a far silhouette");

            VerifyProceduralSites();
            yield return VerifyProceduralTransport();
            yield return CaptureCentralMassif(peakA);
            Open(Panel.Map);SwitchSurveyAtlas();
            var atlasA=mapImage.GetPixels32();
            Check(AtlasMatchesLayout(sitesA),"procedural layout: the full atlas marks actual moved cities and the laboratory, no hidden destination");
            yield return CaptureFrame("sketch-procedural-atlas-a");
            Open(null);
            Check(SaveDisk.Write(state),"procedural layout: saving writes the new world layout version");
            Begin(seedA,-1,respawn:true);
            bool original=SameSitePositions(sitesA,SnapshotSites())&&SamePath(routeA,world.Sketch.Boundary[0])&&SamePath(riverA,world.Sketch.Rivers[0])&&SamePath(roadA,world.Sketch.Roads[0]);
            Check(original && world.WorldLayoutVersion==1 && state.worldLayoutVersion==1 &&
                Mathf.Abs(world.Height(peakA.x,peakA.y)-summitA)<.001f,
                "procedural layout: the same checkpoint exactly reconstructs structure coordinates, rivers, rails and mountain elevation");

            Begin(seedB,AntiMemory,newWorld:true,respawn:true);
            var second=world.Sketch;
            var sitesB=SnapshotSites();
            int movedCities=0,movedLandmarks=0;
            float relative=0;
            for(int i=1;i<=8;i++)
            {
                float move=Vector2.Distance(sitesA[i],sitesB[i]);
                if(i<=3 && move>120)movedCities++;
                if(move>190)movedLandmarks++;
                if(i!=7)
                    relative=Mathf.Max(relative,Vector2.Distance(sitesA[i]-sitesA[7],sitesB[i]-sitesB[7]));
            }
            float railsMoved=PathRedistribution(routeA,second.Boundary[0]);
            float riversMoved=PathRedistribution(riverA,second.Rivers[0]);
            float roadsMoved=PathRedistribution(roadA,second.Roads[0]);
            Debug.Log($"Sector 17 procedural variation telemetry: moved cities={movedCities}/3, >190m landmarks={movedLandmarks}/8, relative arrangement shift={relative:F0}m, rail={railsMoved:F0}m, river={riversMoved:F0}m, road={roadsMoved:F0}m");
            Check(movedCities>=2&&movedLandmarks>=4&&relative>215,
                "procedural layout: a different seed really changes city and structure positions relative to one another");
            Check(railsMoved>=180&&riversMoved>=180&&roadsMoved>=150&&IsRailLoop(second.Boundary[0])&&world.RailTraffic.StationCount>=3,
                "procedural layout: rivers, roads and the actual closed working rail route move appreciably between new seeds");
            VerifyProceduralSites();
            Open(Panel.Map);SwitchSurveyAtlas();
            var atlasB=mapImage.GetPixels32();
            int changed=0;
            for(int i=0;i<Mathf.Min(atlasA.Length,atlasB.Length);i++)
            {
                var a=atlasA[i];var b=atlasB[i];
                if(Mathf.Abs(a.r-b.r)+Mathf.Abs(a.g-b.g)+Mathf.Abs(a.b-b.b)>35)changed++;
            }
            Check(AtlasMatchesLayout(sitesB)&&changed>atlasA.Length*.075f,
                "procedural layout: a second full atlas is visibly different and follows its actual new roads, water and landmarks");
            yield return CaptureFrame("sketch-procedural-atlas-b");
            Open(null);

            yield return VerifyDungeons();
            yield return VerifyVehicleSummon();
            yield return VerifyPassengerTrain();
            yield return VerifyMetro();
            Begin(oldSeed,-1,respawn:true);
            Check(world.WorldLayoutVersion==0 && state.worldLayoutVersion==0 &&
                SameSitePositions(stable,SnapshotSites()) && SamePath(oldRoute,world.Sketch.Boundary[0]),
                "procedural layout: loading an older checkpoint keeps the unchanged historical site coordinates and rail route");
            verifyTerrainVersion=terrainFlag;verifyUrbanStyleVersion=urbanFlag;verifyBridgeStyleVersion=bridgeFlag;
            verifyShopVersion=shopFlag;verifyWorldLayoutVersion=layoutFlag;
        }

        Vector2[] SnapshotSites()
        {
            var points=world.Sites.Points;
            var result=new Vector2[points.Length];
            for(int i=0;i<result.Length;i++)
                result[i]=FlatPoint(world.SiteCenter(points[i].Cell.x,points[i].Cell.y));
            return result;
        }

        static bool SameSitePositions(Vector2[] a,Vector2[] b)=>SamePath(a,b);
        static bool SamePath(Vector2[] a,Vector2[] b)
        {
            if(a.Length!=b.Length)return false;
            for(int i=0;i<a.Length;i++)if((a[i]-b[i]).sqrMagnitude>.00001f)return false;
            return true;
        }

        float MeasureMassif(Vector2 center,float radius,out Vector2 best)
        {
            float crest=float.NegativeInfinity;best=center;
            for(int y=-18;y<=18;y++)for(int x=-18;x<=18;x++)
            {
                var d=new Vector2(x,y)*(radius/18);
                if(d.sqrMagnitude>radius*radius)continue;
                var p=center+d;float natural=world.Height(p.x,p.y);
                if(natural>crest){crest=natural;best=p;}
            }
            return crest;
        }

        bool AtlasMatchesLayout(Vector2[] sites)
        {
            if(atlasZoom!=0||atlasSpots==null||atlasSpots.Length<=8||sites.Length<=8)return false;
            foreach(int i in new[]{1,2,3,4,7,8})
                if((atlasSpots[i].P-sites[i]).sqrMagnitude>.03f || !MapBox.Contains(AtlasGui(atlasSpots[i].P)))return false;
            return !Array.Exists(atlasSpots,s=>s.Kind==SiteKind.Store);
        }

        static bool IsRailLoop(Vector2[] path)
        {
            if(path.Length<70||Vector2.Distance(path[0],path[path.Length-1])>.10f)return false;
            float length=0;
            for(int i=1;i<path.Length;i++)
            {
                float d=Vector2.Distance(path[i-1],path[i]);if(d>.01f)length+=d;
                if(d>290)return false;
            }
            return length>18000;
        }

        static float PathRedistribution(Vector2[] a,Vector2[] b)
        {
            float maximum=0;
            for(int i=0;i<a.Length;i+=Mathf.Max(1,a.Length/42))
            {
                float d=float.PositiveInfinity;var p=a[i];
                for(int j=1;j<b.Length;j++)
                {
                    var q=b[j]-b[j-1];float t=Mathf.Clamp01(Vector2.Dot(p-b[j-1],q)/Mathf.Max(.001f,q.sqrMagnitude));
                    d=Mathf.Min(d,Vector2.Distance(p,b[j-1]+q*t));
                }
                maximum=Mathf.Max(maximum,d);
            }
            return maximum;
        }

        void VerifyProceduralSites()
        {
            var points=world.Sites.Points;
            var plan=world.UrbanPlan;
            bool dry=true, towns=true, critical=true;
            foreach(int i in new[]{0,1,2,3,4,7,8})
            {
                var cell=points[i].Cell;
                var pad=world.SiteCenter(cell.x,cell.y);
                var flat=FlatPoint(pad);
                dry &= world.Sketch.Water(flat)<-.15f && pad.y>SketchRegion.WaterLevel+.12f;
                world.LoadAround(pad,true);Physics.SyncTransforms();
                if(i>=1&&i<=3)
                {
                    if(plan==null){towns=false;continue;}
                    bool lots=plan.Buildings.FindAll(b=>b.City==i&&(b.Center-flat).sqrMagnitude<290*290).Count>=18;
                    if(CountV3Buildings()<=2)
                    {
                        var any=plan.Buildings.Find(b=>b.City==i&&(b.Center-flat).sqrMagnitude<290*290);
                        world.LoadAround(new Vector3(any.Center.x,0,any.Center.y),true);Physics.SyncTransforms();
                    }
                    towns &= lots && CountV3Buildings()>=3;
                }
                if(i==7||i==8)
                {
                    var kind=i==7?SiteKind.Laboratory:SiteKind.Factory;
                    var expected=world.Sites.CellFor(kind);
                    var target=world.Nearest(world.Base,kind);
                    var doors=generated.GetComponentsInChildren<Interaction>();
                    bool nearest=(pad-target).sqrMagnitude<.1f;
                    if(kind==SiteKind.Laboratory)
                    {
                        var v=world.Coordinate(target);
                        nearest=world.SketchSite(v.x,v.y)==kind && world.ResearchSites.Count>0 &&
                            Vector3.Distance(world.Base,target)<Vector3.Distance(world.Base,pad);
                    }
                    critical &= expected==cell && nearest &&
                        Array.Exists(doors,d=>d.Kind==ActionKind.Enter && d.Variant==(int)kind &&
                            Vector3.Distance(d.transform.position,pad)<75);
                }
            }
            Check(dry && world.VehicleNear(world.Base,19)!=null,
                "procedural layout: moved town and major facility pads stay dry and the starter transport is accessible");
            Check(towns && critical,
                "procedural layout: real urban colliders and the original functional laboratory and power doors appear at moved sites");
        }

        IEnumerator VerifyProceduralTransport()
        {
            var sketch=world.Sketch;
            var traffic=world.RailTraffic;
            var locomotive=traffic==null?null:traffic.Engine(0);
            Check(IsRailLoop(sketch.Boundary[0])&&locomotive!=null&&traffic.StationCount>=3,
                "procedural layout: live seeded stations and freight trains run on one continuous rail loop");
            if(locomotive!=null)
            {
                // Engines dwell independently. Select one actually advancing rather than assuming train 0
                // has left the platform, and use current chainage rather than a culled transform's stale pose.
                var old=new float[SketchRailTraffic.TrainCount];
                for(int i=0;i<old.Length;i++)old[i]=traffic.Distance(i);
                yield return new WaitForSecondsRealtime(.65f);
                int train=0;float best=-1;
                for(int i=0;i<old.Length;i++)
                {
                    float d=Mathf.Repeat(traffic.Distance(i)-old[i],traffic.RouteLength);
                    if(d>best){best=d;train=i;}
                }
                locomotive=traffic.Engine(train);
                float chainage=traffic.Distance(train);
                var position=traffic.PositionAt(chainage);
                var direction=traffic.PositionAt(chainage+3)-traffic.PositionAt(chainage-3);
                var flatDirection=Vector3.ProjectOnPlane(direction,Vector3.up).normalized;
                var side=Vector3.Cross(Vector3.up,flatDirection);
                var camera=position+side*14+flatDirection*4;
                world.LoadAround(camera,true);Physics.SyncTransforms();
                ViewV3Scene(FlatPoint(camera),FlatPoint(position),.26f,-2);
                // The remote pose updates only once a second; let the actual local physics pose take over.
                yield return null;
                yield return new WaitForSecondsRealtime(.45f);
                var before=locomotive.position;
                var after=before;
                var deadline=Time.realtimeSinceStartup+4.0f;
                while((after-before).sqrMagnitude<.36f && Time.realtimeSinceStartup<deadline)
                {
                    yield return null;
                    after=locomotive.position;
                }
                bool hasRealRail=Array.Exists(generated.GetComponentsInChildren<MeshFilter>(),n=>
                    n.name=="Железнодорожное полотно"&&n.sharedMesh!=null&&n.sharedMesh.vertexCount>20);
                var xz=FlatPoint(after);
                float onRail=sketch.Rail(xz),error=Mathf.Abs(after.y-world.RailHead(xz));
                Debug.Log($"Sector 17 procedural train telemetry: scheduled advance={best:F2}m; real movement={(after-before).magnitude:F2}m; rail surface={hasRealRail}; track distance={onRail:F2}; vertical error={error:F3}m");
                Check(hasRealRail && onRail>0 && error<.25f && (after-before).sqrMagnitude>=.36f,
                    "procedural layout: actual locomotive moves along real generated rail geometry at its proper height");
            }

            var roads=sketch.Crossings.FindAll(c=>c.span!=null&&!c.rail&&!c.broken&&c.length>=40 &&
                Vector2.Dot(c.span.Direction(c.midArc-12),c.span.Direction(c.midArc+13))>.96f);
            var prior=roads.Count==0?default:roads[0];
            float RailClearance(SketchRegion.Crossing c)
            {
                float start=Mathf.Clamp(c.midArc-12,c.span.Low+4,c.span.High-8),closest=float.NegativeInfinity;
                for(int i=-2;i<=20;i+=2)
                {
                    float arc=start+i;var p=c.span.At(arc);var tangent=c.span.Direction(arc);
                    var cross=new Vector2(tangent.y,-tangent.x)*(c.width*.5f+.9f);
                    closest=Mathf.Max(closest,sketch.Rail(p),sketch.Rail(p+cross),sketch.Rail(p-cross));
                }
                return closest;
            }
            roads.Sort((a,b)=>RailClearance(a).CompareTo(RailClearance(b)));
            var road=roads.Count==0?default:roads[0];
            bool originalEnds=V3BothDeckEnds(prior);
            Check(originalEnds,"procedural layout: both ends of the originally selected seeded road bridge have the intended real deck");
            Debug.Log($"Sector 17 procedural road separation: candidates={roads.Count}; chosen rail signed distance={(roads.Count==0?float.NaN:RailClearance(road)):F2}; original deck ends={originalEnds}");
            var rail=sketch.Crossings.Find(c=>c.span!=null&&c.rail&&!c.broken&&c.length>=32);
            bool roadDeck=CheckV3Deck(road,out float rd);
            bool railDeck=CheckV3Deck(rail,out float rg);
            Debug.Log($"Sector 17 procedural crossings telemetry: road active={roadDeck}, grade={rd:F2}; rail active={railDeck}, grade={rg:F2}");
            Check(roadDeck&&railDeck&&rd<.84f&&rg<.84f,
                "procedural layout: shifted wet crossings retain actual road and rail collider decks and drivable approaches");
            if(roadDeck)VerifyBridgeDriveV3(road);
        }

        IEnumerator CaptureCentralMassif(Vector2 summit)
        {
            var p=summit+new Vector2(640,-580);
            float best=float.NegativeInfinity;
            float peak=world.Height(summit.x,summit.y);
            for(int i=0;i<16;i++)
            {
                float a=i*Mathf.PI/8;
                var direction=new Vector2(Mathf.Sin(a),Mathf.Cos(a));
                var candidate=summit+direction*735;
                float floor=world.Height(candidate.x,candidate.y);
                var back=candidate+direction*30;
                float rock=Mathf.Abs(world.Height(back.x,back.y)-floor);
                if(floor>peak-70 || rock>35)continue;
                float score=155-Mathf.Abs((peak-floor)-200)-rock+(direction.x>.15f?17:0);
                if(score>best){best=score;p=candidate;}
            }
            world.LoadAround(new Vector3(p.x,0,p.y),true);Physics.SyncTransforms();
            ViewV3Scene(p,summit,.24f,-7);
            SetNoclip(true);
            float rise=Mathf.Clamp(peak-145-PlayerPosition.y,40,360);
            int steps=Mathf.CeilToInt(rise/3.5f);
            for(int i=0;i<steps;i++)StepNoclip(Vector3.up,.025f,true);
            var aim=new Vector3(summit.x,peak-33,summit.y)-eye.transform.position;
            pitch=-Mathf.Atan2(aim.y,new Vector2(aim.x,aim.z).magnitude)*Mathf.Rad2Deg;
            eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
            yield return new WaitForSecondsRealtime(.9f);
            var far=Array.Find(generated.GetComponentsInChildren<MeshFilter>(),m=>m.name=="Дальний рельеф");
            Check(far!=null && far.sharedMesh!=null && far.sharedMesh.vertexCount>1000 &&
                far.GetComponent<Collider>()==null && eye.transform.position.y>245,
                "procedural layout: high central mountains stream into the actual in-game panorama");
            yield return CaptureFrame("sketch-procedural-central-ridge");
            SetNoclip(false);
        }
    }
}