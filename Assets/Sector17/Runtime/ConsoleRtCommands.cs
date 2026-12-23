using System;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        const int RtPageSize=4;
        const string RtUsage="Введите rt для списка. Телепорт: tp rt_<id> или tp rt <id>. Для игрока: tp #ID.";
        static bool RtMatch(string value,string text)=>value!=null&&value.IndexOf(text,StringComparison.OrdinalIgnoreCase)>=0;

        string RtListCommand(string[] args)
        {
            if(!started||world==null)return "Сначала откройте мир.";
            int end=args.Length,page=1;
            if(end>1&&int.TryParse(args[end-1],NumberStyles.Integer,CultureInfo.InvariantCulture,out int p)){page=p;end--;}
            string needle=end<=1?"":string.Join(" ",args,1,end-1);
            var results=GetRtDestinations();
            if(needle.Length!=0)results=results.FindAll(d=>RtMatch(d.Id,needle)||RtMatch(d.Label,needle));
            if(results.Count==0)return "Постройки не найдены. Введите rt без фильтра.";
            int pages=(results.Count+RtPageSize-1)/RtPageSize;
            if(page<1||page>pages)return "Нет такой страницы. Доступно: 1–"+pages+".";
            var b=new StringBuilder(Indoor||OnResearchFloor?"RT · текущее помещение · ":"RT · карта · ").Append(results.Count).Append(" · ").Append(page).Append('/').Append(pages)
                .Append(" · tp <ID> / Tab");
            if(page<pages)b.Append(" · дальше: rt ").Append(needle.Length==0?"":needle+" ").Append(page+1);
            for(int i=(page-1)*RtPageSize;i<Math.Min(page*RtPageSize,results.Count);i++)
                b.Append('\n').Append(results[i].Id).Append("  ·  ").Append(results[i].Label);
            return b.ToString();
        }

        string RtTeleportCommand(string[] args)
        {
            if(!started||world==null)return "Сначала откройте мир.";
            bool spaced=args[1]=="rt";
            if(spaced&&args.Length==2)return RtListCommand(new[]{"rt"});
            if(args.Length!=(spaced?3:2))return RtMissing(args,RtUsage);
            string id=spaced?args[2]:args[1];
            if(!id.StartsWith("rt_",StringComparison.OrdinalIgnoreCase))id="rt_"+id;
            if(id.Length<=3)return RtUsage;
            TryIndexRemoteRt(id);
            var catalog=GetRtDestinations();
            var target=catalog.Find(d=>string.Equals(d.Id,id,StringComparison.OrdinalIgnoreCase));
            if(target==null){
                foreach(var d in catalog)if(d.Id.StartsWith(id,StringComparison.OrdinalIgnoreCase)){
                    if(target!=null)return "Подходит несколько RT. Введите rt "+id+" и выберите полный ID.";
                    target=d;
                }
            }
            if(target==null)return RtMissing(args,"Постройка не найдена. "+RtUsage);
            if(!LanActive||LanIsHost){
                if(!creativeMode)return "Телепорт отключён. Введите creative on.";
                if(!RtActorCanMove)return "Сначала покиньте транспорт и вернитесь к игре.";
                if(TryTeleportRt(target,out string reason)){UpdateLanPose();return "Телепорт: "+target.Id+" · "+target.Label;}
                return reason;
            }
            if(!RtActorReady||target.Indoor||target.Subsurface)return "Гостям доступен телепорт между наземными постройками. Выйдите на поверхность и покиньте транспорт.";
            UpdateLanPose();
            lan.RequestRtTeleport(target.Id);return lan.LastTeleportResult;
        }

        // A nickname beginning with "rt_" still works when no structure matches it.
        // Quoting a nickname or using #ID always explicitly selects a player.
        string RtMissing(string[] args,string fallback){
            if(LanActive){
                string query=string.Join(" ",args,1,args.Length-1);
                foreach(var p in LanRoster)if(string.Equals(p.Label,query,StringComparison.OrdinalIgnoreCase))return TpPlayerCommand(args);
            }
            return fallback;
        }
        bool RtActorCanMove=>started&&world!=null&&controller!=null&&pawn!=null&&panel!=Panel.Lost&&
            !driving&&!passengerRiding&&!metroRiding;
        bool RtActorReady=>RtActorCanMove&&!Indoor&&!OnResearchFloor;
        bool RtPeerOnSurface(LanPeer peer)=>peer!=null&&peer.Area==0&&peer.Space=="0"&&
            world!=null&&ExteriorAllows(peer.Position)&&peer.Position.y>=world.Height(peer.Position.x,peer.Position.z)-2.5f;

        Vector3? HostRtLanding(LanPeer peer,string id)
        {
            if(!RtActorReady||!RtPeerOnSurface(peer))return null;
            TryIndexRemoteRt(id);
            var target=GetRtDestinations().Find(d=>string.Equals(d.Id,id,StringComparison.Ordinal));
            return target!=null&&!target.Indoor&&!target.Subsurface&&TryGetRtLanding(target,out var point,out _)?point:(Vector3?)null;
        }

        // Guest may veto a host-selected exit (local construction, unloaded map or vehicle), never suggest its own coordinates.
        bool CanReceiveRtLanding(string id,Vector3 at)
        {
            if(!RtActorReady||!ExteriorAllows(at,PlayerBoundaryMargin))return false;
            var target=GetRtDestinations().Find(d=>d.Id==id);
            if(target==null||target.Indoor||target.Subsurface)return false;
            var delta=at-target.Approach;if(delta.x*delta.x+delta.z*delta.z>250f*250f)return false;
            var old=PlayerPosition;
            try{
                world.LoadAround(at,true);Physics.SyncTransforms();
                float radius=controller.radius+.02f;
                return Physics.Raycast(at+Vector3.up*.45f,Vector3.down,out var hit,.8f,NoclipGroundMask,QueryTriggerInteraction.Ignore)&&
                    hit.normal.y>=.65f&&!(hit.collider is CharacterController)&&
                    !Physics.CheckCapsule(at+Vector3.up*(radius+.025f),at+Vector3.up*(1.76f-radius+.025f),radius,
                        NoclipGroundMask,QueryTriggerInteraction.Ignore);
            }finally{world.LoadAround(old,true);Physics.SyncTransforms();}
        }
    }
}
