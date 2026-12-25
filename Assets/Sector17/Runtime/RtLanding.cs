using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class Interior
    {
        internal void StreamForRt(Vector3 p){
            if(kind==Location.Store||kind==Location.Maze||kind==Location.Pocket||kind==Location.Wing)Stream(p,true);
        }
    }

    internal sealed partial class SectorGame
    {
        static readonly float[] RtLandingRadii={0,1.25f,2.5f,4f,6f,9f,12f,16f};
        static string RtCompact(string s){
            // Short deterministic discriminator, including names with no ASCII letters. Not a save ID.
            unchecked{uint h=2166136261;foreach(char ch in s)h=(h^(uint)ch)*16777619;return h.ToString("x8",CultureInfo.InvariantCulture);}
        }
        RtCatalog InteriorRt(){
            var c=new RtCatalog(world,interior);
            if(interior==null)return c;
            foreach(var m in interior.Structure.GetComponentsInChildren<RtSpawnMarker>(false)){
                var tr=m.transform;var raw=tr.name.Substring(StructureNames.Prefix.Length);
                var p=tr.position;bool root=tr==interior.Structure;
                // The archive entrance is on the outside of its gated compartment. Do not cross
                // the locked bulkhead; cells, access conditions and return frames remain intact.
                var arrival=root?interior.Entrance:tr.TransformPoint(new Vector3(0,0,-5.7f));
                if(!ExpandedScpAllowsPoint(arrival)||!StorageDepotAllowsPoint(arrival))continue;
                string id=root?"rt_room_"+location.ToString().ToLowerInvariant():"rt_room_"+RtCompact(raw)+"_"+RtCatalog.Loc(p)+"_"+Mathf.RoundToInt(p.y);
                c.Add(id,raw+(root?" (вход)":" (со стороны входа)"),p,arrival,raw);
            }
            AddExpandedScpRt(c);
            return c;
        }
        internal void TryIndexRemoteRt(string id){
            if(world==null||Indoor||id==null||id.Length>60)return;
            bool wild=id.StartsWith("rt_wild_",StringComparison.OrdinalIgnoreCase);
            bool site=id.StartsWith("rt_site_",StringComparison.OrdinalIgnoreCase);
            if(!wild&&!site)return;
            var parts=id.Split('_');
            if(parts.Length!=(wild?4:5))return;
            if(!int.TryParse(parts[parts.Length-2],NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out int x)||
               !int.TryParse(parts[parts.Length-1],NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out int z)||
               x < -2048||x>2048||z < -2048||z>2048)return;
            world.RtDirectory(PlayerPosition);world.AddRtCell(new Vector2Int(x,z));
        }
        internal List<RtDestination> GetRtDestinations(){
            if(!started||world==null)return new List<RtDestination>();
            if(Indoor)return new List<RtDestination>(InteriorRt().Entries.Values);
            var cat=world.RtDirectory(PlayerPosition);
            var list=new List<RtDestination>(cat.Entries.Count+16);
            list.AddRange(cat.Entries.Values);
            var bases=state?.factionWar?.bases;if(bases!=null){
                foreach(var b in bases){
                    if(b==null)continue;var p=FactionFloor(b.position);var gate=p+Vector3.forward*9.85f;
                    string owner=FactionWar.Name(b.owner),id="rt_hq_"+b.id;
                    list.Add(new RtDestination(id,"Полевой штаб · "+owner,p,gate,world,null,false));
                    // Three additional tagged structures share the same field rig; keep unique
                    // stable IDs even after ownership changes and use its actual gate/door apron.
                    list.Add(new RtDestination(id+"_base","Комплекс базы · "+owner,p,gate,world,null,false));
                    list.Add(new RtDestination(id+"_court","Двор и вход · "+owner,p,gate,world,null,false));
                    var hall=new[]{"Приёмный бункер","Модуль обследования","Трофейная мастерская","Архив странников"};
                    list.Add(new RtDestination(id+"_hall",hall[(int)b.creator]+" · "+owner,p,gate,world,null,false));
                }
            }
            return list;
        }

        bool RtUsable(RtDestination t,out string reason){
            reason="";
            if(!started||world==null||controller==null||t==null||t.World!=world){
                reason="Этот объект не относится к открытому миру.";return false;}
            if((t.Indoor!=Indoor)||(t.Indoor&&interior!=t.Room)){
                reason="Цель в другом помещении. Войдите или выйдите через обычный вход.";return false;}
            return true;
        }

        bool ProbeRt(RtDestination target,bool restore,out Vector3 at,out string reason){
            at=default;if(!RtUsable(target,out reason))return false;
            var previousPosition=PlayerPosition;
            var start=target.Approach;
            if(!target.Indoor&&!ExteriorAllows(start)){reason=BoundaryMessage;return false;}
            bool streamed=false,found=false;
            try{
                if(!target.Indoor){
                    world.LoadAround(start,true);streamed=true;
                }else{interior.StreamForRt(start);streamed=true;}
                Physics.SyncTransforms();
                float radius=controller.radius+.03f;
                foreach(float d in RtLandingRadii){
                    // Don't search beyond an underground corridor or into a different interior room.
                    if(d>3&&(target.Subsurface||target.Indoor))break;
                    for(int i=0;i<(d==0?1:12);i++){
                        float ang=i*Mathf.PI/6;var q=start+new Vector3(Mathf.Sin(ang)*d,0,Mathf.Cos(ang)*d);
                        if(!target.Indoor&&!ExteriorAllows(q,PlayerBoundaryMargin))continue;
                        if(target.Indoor&&(!ExpandedScpAllowsPoint(q)||!StorageDepotAllowsPoint(q)))continue;
                        float y=q.y;
                        bool fixedY=target.Indoor||target.Subsurface||target.Id.StartsWith("rt_bridge_",StringComparison.Ordinal)||
                            target.Id.StartsWith("rt_platform_",StringComparison.Ordinal);
                        if(!fixedY)y=world.Height(q.x,q.z);
                        if(!Physics.Raycast(new Vector3(q.x,y+1.05f,q.z),Vector3.down,out var h,2.35f,NoclipGroundMask,
                            QueryTriggerInteraction.Ignore)||h.normal.y<.72f||Mathf.Abs(h.point.y-y)>1.3f)continue;
                        if(h.collider.transform.IsChildOf(pawn)||h.collider.attachedRigidbody!=null)continue;
                        if(!target.Indoor&&!target.Subsurface&&world.Sketch!=null&&
                            world.Sketch.Water(new Vector2(q.x,q.z))>0&&h.point.y<=SketchRegion.WaterLevel+.09f)continue;
                        var p=h.point+Vector3.up*.075f;
                        var lo=p+Vector3.up*radius;var hi=p+Vector3.up*(1.76f-radius);
                        if(Physics.CheckCapsule(lo,hi,radius,NoclipGroundMask,QueryTriggerInteraction.Ignore)||
                           Physics.CheckCapsule(lo,hi,radius,1<<HazardLayer,QueryTriggerInteraction.Collide))continue;
                        at=p;found=true;reason="";return true;
                    }
                }
                reason="Рядом с этой RT нет безопасной площадки. Вы остались на месте.";return false;
            }finally{
                if(streamed&&(restore||!found)){
                    if(target.Indoor)interior.StreamForRt(previousPosition);else world.LoadAround(previousPosition,true);
                    Physics.SyncTransforms();
                }
            }
        }
        internal bool TryGetRtLanding(RtDestination target,out Vector3 at,out string reason)=>ProbeRt(target,true,out at,out reason);
        internal bool TryTeleportRt(RtDestination target,out string reason){
            if(driving||passengerRiding||metroRiding){reason="Сначала выйдите из транспорта.";return false;}
            if(!ProbeRt(target,false,out var at,out reason))return false;
            Teleport(at,yaw);if(LanActive)UpdateLanPose();return true;
        }
    }
}