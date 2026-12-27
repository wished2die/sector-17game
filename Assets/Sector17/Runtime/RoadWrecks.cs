using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed class RoadWreckSite
    {
        internal string Id;
        internal Vector3 Position;
        internal Quaternion Tilt;
        internal float Yaw;
        internal int Style;
        internal uint Patina;
        internal RoadWreckMarker Marker;
        internal SketchDriveCar Car;
        internal VehicleRecord Record;
    }

    internal sealed class RoadWreckMarker : MonoBehaviour
    {
        internal RoadWreckSite Site;
        internal Mesh Skin;
        void OnDestroy() { if(Skin!=null) Destroy(Skin); }
    }

    internal sealed partial class ZoneWorld
    {
        readonly List<RoadWreckSite> roadWrecks=new List<RoadWreckSite>();
        readonly Dictionary<Vector2Int,List<Vector2>> wreckReservations=new Dictionary<Vector2Int,List<Vector2>>();
        internal IReadOnlyList<RoadWreckSite> RoadWreckSites=>roadWrecks;
        Transform wreckGarage;
        ExpeditionSave wreckState;

        internal bool RoadWreckReserved(Vector2 p,float margin)
        {
            if(wreckReservations.Count==0)return false;
            var cell=new Vector2Int(Mathf.FloorToInt(p.x/Size),Mathf.FloorToInt(p.y/Size));
            if(!wreckReservations.TryGetValue(cell,out var list))return false;
            float radius=5.1f+margin;
            foreach(var at in list)if((p-at).sqrMagnitude<radius*radius)return true;
            return false;
        }
        void ReserveWreck(Vector2 p)
        {
            var c=new Vector2Int(Mathf.FloorToInt(p.x/Size),Mathf.FloorToInt(p.y/Size));
            for(int z=-1;z<=1;z++)for(int x=-1;x<=1;x++){
                var cell=c+new Vector2Int(x,z);
                if(!wreckReservations.TryGetValue(cell,out var list))wreckReservations[cell]=list=new List<Vector2>();
                list.Add(p);
            }
        }

        void PlanRoadWrecks(ExpeditionSave save,Transform garage)
        {
            if(TerrainVersion<4 || wreckState!=null)return;
            wreckGarage=garage; wreckState=save;
            // Allocate only addresses. Bodies, collision and prompts exist only in the player's streamed vicinity.
            for(int route=0;route<Mathf.Min(8,Sketch.Roads.Length);route++)
            {
                var line=Sketch.Roads[route];
                if(line.Length<2)continue;
                int station=0;
                float r0=(WorldLayout.Hash(seed,route,0,51043)&65535u)/65535f;
                float next=route==5?122+20*r0:165+222*r0,arc=0;
                for(int j=1;j<line.Length;j++)
                {
                    Vector2 delta=line[j]-line[j-1];float length=delta.magnitude;
                    if(length<.01f)continue;
                    while(next<=arc+length){
                        var dir=delta/length;
                        Vector2 center=line[j-1]+dir*(next-arc);
                        uint hash=WorldLayout.Hash(seed,route,station,59829);
                        float sign=(hash&1)==0?1:-1;
                        // Reject occupied or steep shoulders; an alternate verge is usually enough.
                        bool accepted=false;
                        int tries=route==5 && station==0?30:10;
                        for(int k=0;k<tries && !accepted;k++)
                        {
                            float shift=(k/2+1)/2*((k/2)%2==1?1:-1)*(route==5 && station==0?5.5f:2.9f);
                            var side=new Vector2(dir.y,-dir.x)*((k&1)==0?sign:-sign);
                            var p=center+dir*shift+side*(Sketch.RoadHalfWidth(route)+3.6f+((hash>>3)&31u)*.06f);
                            var facing=(hash&2)==0?dir:-dir;
                            accepted=TryRegisterWreck(route,station,p,facing,hash,save);
                        }
                        if(!accepted && route==5 && station==0 && next<275){next+=27f;continue;}
                        station++; next+=630+((hash>>9)&511u);
                    }
                    arc+=length;
                }
            }
        }

        bool TryRegisterWreck(int route,int index,Vector2 p,Vector2 direction,uint patina,ExpeditionSave save)
        {
            // New V12 sidings use roadsides too. Do not materialize a wreck or
            // its repair footprint across the separate moving-workcart path.
            if(RailRoadsideReserved(p,5.1f))return false;
            Sketch.Sample(p,out float water,out float road,out float rail);
            // Camps are planned before vehicles. Keep wrecks and their repair
            // space off the reserved apron, including the approaches to gates.
            if(WorldLayoutVersion>=RailConsistGeometry.Layout &&
               (FactionGroundReserved(p.x,p.y,5.1f) || ReservedByLargeOutpost(p,30f)))return false;
            if(water>-6 || rail>-8 || road>-2.25f || road< -12 || SketchOccupied(p) ||
                SketchUrbanObstacle(p,3.8f) || (MetroAvailable && MetroEntranceReserved(p,4)))return false;
            if(Sites.Parcel(new Vector2Int(Mathf.FloorToInt(p.x/Size),Mathf.FloorToInt(p.y/Size)))>=0||ReclamationReserved(p,9.1f)||FreightReserved(p,9.1f)||StorageDepotReserved(p,9.1f))return false;
            foreach(var c in Sketch.Crossings)if((c.p-p).sqrMagnitude<(c.length*.5f+22)*(c.length*.5f+22))return false;
            foreach(var old in roadWrecks){float dx=old.Position.x-p.x,dz=old.Position.z-p.y;if(dx*dx+dz*dz<85*85)return false;}
            const float length=1.28f,track=.91f;
            Vector2 across=new Vector2(direction.y,-direction.x);
            float H(float along,float side){var q=p+direction*along+across*side;return Ground(q.x,q.y);}
            float lf=H(length,-track),rf=H(length,track),lr=H(-length,-track),rr=H(-length,track);
            float az=(lf+rf-lr-rr)/(4*length),ax=(rf+rr-lf-lr)/(4*track),mid=(lf+rf+lr+rr)*.25f;
            if(Mathf.Abs(az)>.22f || Mathf.Abs(ax)>.185f || Mathf.Abs((lf+rr)-(lr+rf))>.37f ||
                Mathf.Abs(H(0,0)-mid)>.20f || Mathf.Abs(H(2.4f,0)-mid)>1f)return false;
            var f=new Vector3(direction.x,az,direction.y);var s=new Vector3(across.x,ax,across.y);
            var position=new Vector3(p.x,mid+.035f,p.y);
            string id="road-wreck/"+route+"/"+index;
            var rec=save.vehicles.Find(v=>v!=null && v.id==id && v.repaired);
            var site=new RoadWreckSite { Id=id, Position=position, Tilt=Quaternion.LookRotation(f,Vector3.Cross(f,s)),
                Yaw=Mathf.Repeat(Mathf.Atan2(direction.x,direction.y)*Mathf.Rad2Deg,360),Style=(int)((patina>>4)&1u),Patina=patina,Record=rec };
            roadWrecks.Add(site);
            ReserveWreck(p);
            if(rec!=null && GoodWreckPose(rec) && (new Vector2(rec.position.x,rec.position.z)-p).sqrMagnitude>10)
                ReserveWreck(new Vector2(rec.position.x,rec.position.z));
            return true;
        }

        static bool GoodWreckPose(VehicleRecord rec)=>Mathf.Abs(rec.position.x)<100000 && Mathf.Abs(rec.position.z)<100000 &&
            Mathf.Abs(rec.position.y)<10000 && Mathf.Abs(rec.yaw)<=361;

        void StreamRoadWrecks(Vector3 observer)
        {
            if(wreckState==null)return;
            foreach(var site in roadWrecks){
                Vector3 p=site.Record!=null && GoodWreckPose(site.Record)?site.Record.position:site.Position;
                float dx=p.x-observer.x,dz=p.z-observer.z,d=dx*dx+dz*dz;
                bool visible=view.Includes(new Bounds(p+Vector3.up,new Vector3(6,4,6)),142);
                if(d>164*164||(!visible && d>8*8)){
                    if(site.Marker!=null){site.Marker.gameObject.SetActive(false);Object.Destroy(site.Marker.gameObject);site.Marker=null;}
                    if(site.Car!=null){cars.Remove(site.Car);site.Car.gameObject.SetActive(false);Object.Destroy(site.Car.gameObject);site.Car=null;}
                }else if((visible||d<=8*8) && site.Marker==null && site.Car==null){
                    if(site.Record!=null){
                        float yaw=GoodWreckPose(site.Record)?site.Record.yaw:site.Yaw;
                        // Reuse measured ground normal in its original bay; moved vehicles resume their saved heading.
                        var tilt=(site.Position-p).sqrMagnitude<.02f && Mathf.Abs(Mathf.DeltaAngle(yaw,site.Yaw))<.5f?site.Tilt:Quaternion.Euler(0,yaw,0);
                        site.Car=BuildSketchCar(wreckGarage,p,tilt,yaw,site.Style,site.Id,site.Record,false);
                    }else{
                        var holder=IndustrialArt.Group(wreckGarage,site.Style==0?"Брошенный внедорожник":"Брошенный пикап",p);
                        holder.rotation=site.Tilt;
                        holder.gameObject.layer=8;
                        site.Marker=holder.gameObject.AddComponent<RoadWreckMarker>();
                        site.Marker.Site=site;
                        site.Marker.Skin=RoadWreckArt.Build(art,holder,site.Style,site.Patina);
                        var hull=holder.gameObject.AddComponent<BoxCollider>();hull.center=new Vector3(0,.64f,0);hull.size=new Vector3(1.75f,1.25f,3.95f);
                        var action=game.Attach(holder,new Vector3(0,1.02f,1.96f),
                            "Починить машину · детали ×4 + батарея ×1",ActionKind.Vehicle,site.Id,"road-repair");
                        action.Hold=1.15f;action.GetComponent<SphereCollider>().radius=.83f;
                    }
                }
            }
        }

        internal bool CompleteWreckRepair(RoadWreckMarker marker)
        {
            var site=marker!=null?marker.Site:null;
            if(site==null || site.Marker!=marker || !marker.isActiveAndEnabled || site.Record!=null || site.Car!=null ||
                wreckState==null || wreckState.vehicles.Exists(v=>v!=null && v.id==site.Id))return false;
            var rec=new VehicleRecord{id=site.Id,position=site.Position,yaw=site.Yaw,repaired=true};
            // Reuse normal vehicle and normal save path; stale prompt references cannot pay or spawn again.
            site.Car=BuildSketchCar(wreckGarage,site.Position,site.Tilt,site.Yaw,site.Style,site.Id,rec,false);
            site.Record=rec;wreckState.vehicles.Add(rec);site.Marker=null;
            marker.gameObject.SetActive(false);Object.Destroy(marker.gameObject);
            Physics.SyncTransforms();return true;
        }
    }

    internal sealed partial class SectorGame
    {
        void RepairRoadWreck(Interaction action)
        {
            if(state==null || world==null || Frozen || Indoor || driving || passengerRiding || noclipActive || !action.isActiveAndEnabled ||
                (action.transform.position-eye.transform.position).sqrMagnitude>4.55f*4.55f)return;
            var marker=action.GetComponentInParent<RoadWreckMarker>();
            if(marker==null || marker.Site==null || marker.Site.Marker!=marker)return;
            int bits=Supplies.Slot("scrap"),cell=Supplies.Slot("cell");
            if(!creativeMode && (state.pack[bits]<4 || state.pack[cell]<1)){
                Notice("Для ремонта: детали "+state.pack[bits]+"/4 · батарея "+state.pack[cell]+"/1");return;
            }
            if(!world.CompleteWreckRepair(marker))return;
            if(!creativeMode){state.pack[bits]-=4;state.pack[cell]--;SyncPackSlots();}
            holding=target=null;interactionTime=0;
            Sound("relay",.62f);
            Notice($"Машина на ходу. Подойдите к двери и нажмите [{GameKeys.Label(KeyCode.F)}], чтобы сесть.");
        }
    }
}