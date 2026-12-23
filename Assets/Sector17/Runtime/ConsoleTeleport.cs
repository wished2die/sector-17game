using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        internal static bool TryTpTarget(IReadOnlyList<LanPeer> roster,int self,string query,out LanPeer peer,out string reason){
            peer=null;reason="Игрок не найден. Введите players.";query=(query??"").Trim();
            if(query.Length==0||query.Length>64||roster==null)return false;
            if(query.Length>=2&&query[0]=='"'&&query[query.Length-1]=='"')query=query.Substring(1,query.Length-2).Trim();
            string digits=query.StartsWith("#",StringComparison.Ordinal)?query.Substring(1):query;
            if(int.TryParse(digits,NumberStyles.None,CultureInfo.InvariantCulture,out int id)){
                foreach(var p in roster)if(p.Id==id){peer=p;break;}
            }else{
                foreach(var p in roster)if(string.Equals(p.Label,query,StringComparison.OrdinalIgnoreCase)||string.Equals("Игрок "+p.Id,query,StringComparison.OrdinalIgnoreCase)){
                    if(peer!=null&&peer.Id!=p.Id){peer=null;reason="Это имя носят несколько игроков. Введите tp #ID из списка players.";return false;}peer=p;
                }
            }
            if(peer==null)return false;
            if(peer.Id==self){peer=null;reason="Вы уже на своём месте. Выберите другого игрока.";return false;}
            reason="";return true;
        }
        string TpList(){
            if(!LanActive)return "Нет сетевой экспедиции. Список players доступен в LAN и интернет-комнатах.";
            var b=new StringBuilder("Игроки  ·  tp #ID или tp <имя>");foreach(var p in LanRoster)b.Append("\n#").Append(p.Id).Append("  ").Append(p.Label).Append(p.Id==LanSelfId?"  (вы)":"");return b.ToString();
        }
        string TpCommand(string[] args){
            if(args.Length>=2&&(args[1]=="rt"||args[1].StartsWith("rt_",StringComparison.Ordinal)))
                return RtTeleportCommand(args);
            return TpPlayerCommand(args);
        }
        string TpPlayerCommand(string[] args){
            if(args.Length<2||args[1]=="list")return TpList();if(!LanActive)return "Телепорт к игроку доступен только в сетевой экспедиции.";
            if(driving||passengerRiding||metroRiding)return "Сначала выйдите из транспорта.";
            string query=string.Join(" ",args,1,args.Length-1);if(!TryTpTarget(LanRoster,LanSelfId,query,out var to,out var note))return note;
            if(!CanTpLayers(LanFind(LanSelfId),to))return "Игрок в другом помещении или на другом уровне. Сначала войдите туда обычным путём.";
            lan.RequestSelfTeleport(to.Id);return lan.LastTeleportResult;
        }
        bool CanTpLayers(LanPeer source,LanPeer to){
            if(source==null||to==null||world==null||source.Area!=to.Area||source.Space!=to.Space)return false;
            // Research levels share the outdoor coordinate space. Do not use a surface teleport to enter/exit them.
            if(source.Area==0){return ExteriorAllows(source.Position)&&ExteriorAllows(to.Position)&&source.Position.y>=world.Height(source.Position.x,source.Position.z)-2.5f&&to.Position.y>=world.Height(to.Position.x,to.Position.z)-2.5f;}
            return true;
        }
        static readonly Vector2[] TpOffsets={new Vector2(1,0),new Vector2(-1,0),new Vector2(0,1),new Vector2(0,-1),
            new Vector2(.7071f,.7071f),new Vector2(-.7071f,.7071f),new Vector2(.7071f,-.7071f),new Vector2(-.7071f,-.7071f)};
        Vector3? FindConsoleLanding(LanPeer dest){
            if(!started||world==null||controller==null||driving||metroRiding||passengerRiding||OnResearchFloor||
                !CanTpLayers(LanFind(LanSelfId),dest)||dest.Area!=LanLocalArea||dest.Space!=LanLocalSpace)return null;
            var at=dest.Position;var old=PlayerPosition;bool stream=dest.Area==0&&(at-old).sqrMagnitude>50*50;
            try{
                if(stream)world.LoadAround(at,true);Physics.SyncTransforms();
                float radius=controller.radius+.03f;
                foreach(float dist in new[]{1.45f,2.1f})foreach(var offset in TpOffsets){
                    var near=at+new Vector3(offset.x,0,offset.y)*dist;
                    if(dest.Area==0&&!ExteriorAllows(near,PlayerBoundaryMargin))continue;
                    if(!Physics.Raycast(near+Vector3.up*1.35f,Vector3.down,out var hit,2.7f,NoclipGroundMask,QueryTriggerInteraction.Ignore)||
                        hit.normal.y<.68f||Mathf.Abs(hit.point.y-at.y)>1.3f)continue;
                    var foot=hit.point+Vector3.up*.075f;
                    if(Physics.Linecast(at+Vector3.up*.8f,foot+Vector3.up*.8f,NoclipGroundMask,QueryTriggerInteraction.Ignore)||
                        Physics.CheckCapsule(foot+Vector3.up*radius,foot+Vector3.up*(1.76f-radius),radius,NoclipGroundMask,QueryTriggerInteraction.Ignore))continue;
                    return foot;
                }
            }finally{if(stream){world.LoadAround(old,true);Physics.SyncTransforms();}}return null;
        }
        void CommitConsoleTeleport(Vector3 at){
            if(!started||world==null)return;
            if(LanLocalArea==0&&!ExteriorAllows(at,PlayerBoundaryMargin)){BoundaryNotice();return;}
            if(LanLocalArea==0)world.LoadAround(at,true);Physics.SyncTransforms();Teleport(at,yaw);UpdateLanPose();
        }
        void BindTeleport(LanSession s){
            s.FindHostRtLanding=(peer,id)=>HostRtLanding(peer,id);
            s.CanReceiveRtLanding=CanReceiveRtLanding;
            s.CanConsoleTeleport=()=>creativeMode;s.CanTpSpace=CanTpLayers;s.FindTpLanding=FindConsoleLanding;
            s.ConfirmSelfTeleport=CommitConsoleTeleport;s.TeleportStatus=msg=>consoleResult=msg;
        }
    }

    internal sealed partial class LanSession
    {
        internal Func<bool> CanConsoleTeleport;
        internal Func<LanPeer,LanPeer,bool> CanTpSpace;
        internal Func<LanPeer,Vector3?> FindTpLanding;
        internal Action<Vector3> ConfirmSelfTeleport;
        internal Action<string> TeleportStatus;
        internal string LastTeleportResult="";
        // Negative target is reserved for an RT. Pose and player TP already pause while a request is pending.
        const int TpRtTarget=-1;
        string tpRtId;
        internal Func<LanPeer,string,Vector3?> FindHostRtLanding;
        internal Func<string,Vector3,bool> CanReceiveRtLanding;
        int tpWanted;uint tpSeq;long tpDeadline;bool tpHadProposal;Vector3 tpProposed;
        static string TpWhy(int code)=>code==1?"Телепорт отключён. Хозяину нужно ввести creative on.":
            code==2?"Игрок недоступен или находится в другой локации.":
            code==7?"Постройка недоступна или рядом нет безопасного места. Вы и хозяин должны быть на поверхности.":code==3?"Рядом с игроком нет безопасного места.":code==4?"Подождите немного и повторите команду.":"Игрок переместился или вышел. Повторите команду.";
        void TpNote(string m){LastTeleportResult=m;TeleportStatus?.Invoke(m);}
        bool SameTpSpace(LanPeer a,LanPeer b)=>a!=null&&b!=null&&a.Id!=b.Id&&a.Area==b.Area&&a.Space==b.Space&&(CanTpSpace==null||CanTpSpace(a,b));
        static bool Beside(Vector3 point,Vector3 target){var d=point-target;float r=d.x*d.x+d.z*d.z;return ValidPos(point)&&r>=.60f&&r<=8.4f&&Mathf.Abs(d.y)<=1.5f;}
        internal bool RequestSelfTeleport(int target){
            var me=Find(Self);var to=Find(target);
            if(!Active||!SameTpSpace(me,to)){TpNote(TpWhy(2));return false;}
            if(Hosting){
                if(CanConsoleTeleport==null||!CanConsoleTeleport()){TpNote(TpWhy(1));return false;}
                var at=FindTpLanding?.Invoke(to);if(!at.HasValue||!ValidWorldPose(at.Value,me.Area)||!Beside(at.Value,to.Position)){TpNote(TpWhy(3));return false;}
                ConfirmSelfTeleport?.Invoke(at.Value);me.Position=at.Value;TpNote("Вы рядом с игроком #"+target+".");return true;
            }
            if(tpWanted!=0){TpNote("Предыдущий запрос ещё обрабатывается.");return false;}
            tpHadProposal=false;tpWanted=target;tpDeadline=time.ElapsedMilliseconds+6500;tpSeq++;if(tpSeq==0)tpSeq++;
            Enqueue(upstream,Frame(Op.Pose,w=>{w.Write((byte)1);w.Write(tpSeq);w.Write(target);}));TpNote("Запрос на телепорт отправлен хозяину.");return true;
        }
        internal bool RequestRtTeleport(string id)
        {
            if(!Active||Hosting||upstream==null||!ValidRtId(id)){TpNote(TpWhy(7));return false;}
            if(tpWanted!=0){TpNote("Предыдущий запрос ещё обрабатывается.");return false;}
            tpWanted=TpRtTarget;tpRtId=id;tpHadProposal=false;tpDeadline=time.ElapsedMilliseconds+12000;
            if(++tpSeq==0)tpSeq++;
            Enqueue(upstream,Frame(Op.Pose,w=>{w.Write((byte)9);w.Write(tpSeq);Str(w,id,60);}));
            TpNote("Запрос на телепорт к "+id+" отправлен хозяину.");return true;
        }
        static bool ValidRtId(string id){
            if(id==null||id.Length<4||id.Length>60||!id.StartsWith("rt_",StringComparison.Ordinal))return false;
            foreach(char c in id)if(!((c>='a'&&c<='z')||(c>='0'&&c<='9')||c=='_'||c=='-'))return false;
            return true;
        }
        // Wire v5: request a map ID, never a world-space coordinate. The host chooses the
        // landing on its own map; the guest may only accept that exact point or cancel.
        void HostRtRequest(Link l,BinaryReader r,long now){
            uint serial=r.ReadUInt32();string id=Str(r,60);
            if(!ValidRtId(id)||serial==0||r.BaseStream.Position!=r.BaseStream.Length)throw new IOException();
            if(l.LastTp!=0&&now-l.LastTp<650){DenyTp(l,serial,4);return;}l.LastTp=now;
            if(CanConsoleTeleport==null||!CanConsoleTeleport()){DenyTp(l,serial,1);return;}
            if(l.Peer==null||l.Peer.Area!=0||l.Peer.Space!="0"){DenyTp(l,serial,7);return;}
            var at=FindHostRtLanding?.Invoke(l.Peer,id);
            if(!at.HasValue||!ValidWorldPose(at.Value,0)){DenyTp(l,serial,7);return;}
            l.TpTarget=TpRtTarget;l.TpSeq=serial;l.TpUntil=time.ElapsedMilliseconds+8000;l.TpAnchor=at.Value;
            Enqueue(l,Frame(Op.Pose,w=>{w.Write((byte)10);w.Write(serial);Vec(w,at.Value);}));
        }
        void DenyTp(Link l,uint serial,byte why){l.TpTarget=0;Enqueue(l,Frame(Op.Pose,w=>{w.Write((byte)5);w.Write(serial);w.Write(why);}));}
        void HostTp(Link l,int kind,BinaryReader r,long now){
            if(kind==9){HostRtRequest(l,r,now);return;}
            if(kind!=1&&kind!=3&&kind!=6)throw new IOException();
            uint serial=r.ReadUInt32();var me=l.Peer;
            if(kind==1){
                int id=r.ReadInt32();if(r.BaseStream.Position!=r.BaseStream.Length)throw new IOException();
                if(l.LastTp!=0&&now-l.LastTp<650){DenyTp(l,serial,4);return;}l.LastTp=now;
                var to=Find(id);if(CanConsoleTeleport==null||!CanConsoleTeleport()){DenyTp(l,serial,1);return;}if(!SameTpSpace(me,to)){DenyTp(l,serial,2);return;}
                l.TpTarget=id;l.TpSeq=serial;l.TpUntil=now+5000;l.TpAnchor=to.Position;
                Enqueue(l,Frame(Op.Pose,w=>{w.Write((byte)2);w.Write(serial);w.Write(id);Vec(w,to.Position);w.Write((byte)to.Area);Str(w,to.Space,24);}));
            }else if(kind==6){
                if(r.BaseStream.Position!=r.BaseStream.Length)throw new IOException();if(l.TpSeq==serial)l.TpTarget=0;
            }else{
                var at=Vec(r);if(r.BaseStream.Position!=r.BaseStream.Length)throw new IOException();
                var to=Find(l.TpTarget);
                if(CanConsoleTeleport==null||!CanConsoleTeleport()){DenyTp(l,serial,1);return;}
                bool validTarget=l.TpTarget==TpRtTarget
                    ? me!=null&&me.Area==0&&me.Space=="0"&&at.Equals(l.TpAnchor)
                    : l.TpTarget>0&&SameTpSpace(me,to)&&Beside(at,l.TpAnchor)&&(to.Position-l.TpAnchor).sqrMagnitude<=2.25f;
                if(l.TpSeq!=serial||now>l.TpUntil||!validTarget||!ValidWorldPose(at,me.Area)){
                    DenyTp(l,serial,5);return;}
                l.TpTarget=0;me.Position=at;me.LastPose=now;
                Enqueue(l,Frame(Op.Pose,w=>{w.Write((byte)4);w.Write(serial);Vec(w,at);}));
            }
        }
        void GuestTp(int kind,BinaryReader r){
            if(kind!=2&&kind!=4&&kind!=5&&kind!=10)throw new IOException();uint serial=r.ReadUInt32();bool active=serial==tpSeq&&tpWanted!=0;
            if(kind==10){
                var at=Vec(r);if(r.BaseStream.Position!=r.BaseStream.Length)throw new IOException();if(!active||tpWanted!=TpRtTarget)return;
                if(!ValidWorldPose(at,0)||CanReceiveRtLanding==null||!CanReceiveRtLanding(tpRtId,at)){
                    Enqueue(upstream,Frame(Op.Pose,w=>{w.Write((byte)6);w.Write(serial);}));TpNote(TpWhy(7));tpWanted=0;return;}
                tpHadProposal=true;tpProposed=at;
                Enqueue(upstream,Frame(Op.Pose,w=>{w.Write((byte)3);w.Write(serial);Vec(w,at);}));return;
            }
            if(kind==2){
                int id=r.ReadInt32();var pos=Vec(r);int area=r.ReadByte();var space=Str(r,24);
                if(!Canonical(area,space)||r.BaseStream.Position!=r.BaseStream.Length)throw new IOException();if(!active)return;
                var target=Find(id);if(id!=tpWanted||target==null||target.Area!=area||target.Space!=space){TpNote(TpWhy(2));tpWanted=0;return;}
                var dest=new LanPeer{Id=id,Area=area,Space=space,Position=pos,Label=target.Label};var at=FindTpLanding?.Invoke(dest);
                if(!at.HasValue||!ValidWorldPose(at.Value,area)||!Beside(at.Value,pos)){Enqueue(upstream,Frame(Op.Pose,w=>{w.Write((byte)6);w.Write(serial);}));TpNote(TpWhy(3));tpWanted=0;return;}
                tpHadProposal=true;tpProposed=at.Value;Enqueue(upstream,Frame(Op.Pose,w=>{w.Write((byte)3);w.Write(serial);Vec(w,at.Value);}));
            }else if(kind==4){
                var pos=Vec(r);if(r.BaseStream.Position!=r.BaseStream.Length)throw new IOException();if(!active)return;
                int id=tpWanted;tpWanted=0;if(!tpHadProposal||(pos-tpProposed).sqrMagnitude>.0001f){TpNote(TpWhy(5));return;}tpHadProposal=false;ConfirmSelfTeleport?.Invoke(pos);var me=Find(Self);if(me!=null)me.Position=pos;
                TpNote(id==TpRtTarget?"Телепорт: "+tpRtId:"Вы рядом с игроком #"+id+".");
            }else{byte code=r.ReadByte();if(r.BaseStream.Position!=r.BaseStream.Length)throw new IOException();if(active){tpWanted=0;TpNote(TpWhy(code));}}
        }
    }
}
