using UnityEngine;
namespace Sector17
{
    internal sealed partial class SectorGame
    {
        readonly RaycastHit[] factionCover=new RaycastHit[40];
        // Ignore the two participants, but never doors, terrain, another NPC/pawn, or a full hit buffer.
        bool FactionClear(Vector3 a,Vector3 b,int shooter=-1,int targetSquad=-1)
        {
            Vector3 line=b-a;float length=line.magnitude;if(length<.1f)return true;
            int n=Physics.RaycastNonAlloc(a,line/length,factionCover,length-.035f,Physics.DefaultRaycastLayers&~(1<<HoldLayer)&~(1<<11),QueryTriggerInteraction.Ignore);
            if(n>=factionCover.Length)return false;
            for(int i=0;i<n;i++){
                var c=factionCover[i].collider;if(!c||c==controller)continue;
                if(c.TryGetComponent<FactionSoldier>(out var guard)&&(guard.Squad==shooter||guard.Squad==targetSquad))continue;
                return false;
            }return true;
        }

        bool FactionBattleSight(Vector2 a,Vector2 b)
        {
            if(!FactionLocalField||!world.DropChunkPresent(FactionFloor(a))||!world.DropChunkPresent(FactionFloor(b)))return true;
            var w=state.factionWar;int l=-1,r=-1;
            foreach(var s in w.squads){if(s.position==a)l=s.id;if(s.position==b)r=s.id;}
            if(l<0)return true;
            if(r<0)return FactionClear(FactionFloor(FormationPoint(w,w.squads[l],0))+Vector3.up*1.35f,FactionFloor(b)+Vector3.up*1.35f,l);
            return FactionClear(FactionFloor(FormationPoint(w,w.squads[l],0))+Vector3.up*1.35f,
                FactionFloor(FormationPoint(w,w.squads[r],0))+Vector3.up*1.35f,l,r);
        }

        // Stable ordinals: different patrols have different leading weapons, and their partners carry the alternative.
        internal static int FactionVariant(int squadId,int member)=>(squadId*2+member)^(squadId&1);
        internal static float FactionContactDamage(RangedItem spec)=>Mathf.Clamp(spec.Damage*Mathf.Sqrt(Mathf.Max(1,spec.Pellets))*.27f,3,17);
        internal static float FactionFireReach(RangedItem spec)=>spec.Range;
        // The NPC must also reacquire its target between aimed volleys; player firing speeds are unchanged.
        internal static float FactionFireDelay(RangedItem spec)=>1.50f+spec.Interval*1.65f+(spec.Capacity==1?spec.Reload:.17f);
        internal static string FactionReportClip(RangedItem spec,int alternate)=>"fire-"+spec.Code+"-"+(alternate&1);
        readonly float[] factionNextRound=new float[16];
        readonly int[] factionRoundsUsed=new int[16],factionShotSerial=new int[16],factionTurn=new int[8];

        bool FactionVolley(int id,int member,Vector3 end,int target=-1)
        {
            if((uint)id>=8||(uint)member>=2)return false;
            int k=id*2+member;var rig=factionActors[k];
            if(!rig||!rig.gameObject.activeInHierarchy||!rig.Muzzle||Time.time<factionNextRound[k])return false;
            var spec=rig.Weapon;var aim=end-rig.Muzzle.position;float range=FactionFireReach(spec);
            if(aim.sqrMagnitude>range*range||aim.sqrMagnitude<.01f)return false;
            var flat=end-rig.Root.position;flat.y=0;if(flat.sqrMagnitude>.04f)rig.Root.rotation=Quaternion.LookRotation(flat);
            if(!FactionClear(rig.Muzzle.position,end,id,target))return false;
            rig.PresentShot(end);
            var from=rig.Muzzle.position;var delta=end-from;
            DrawRangedTrace(from,end,spec.Family);
            int serial=factionShotSerial[k]++;
            // Scatter is an effect only; the fixed-step authority applies one resolved group encounter.
            if(spec.Pellets>1){
                var forward=delta.normalized;var right=Vector3.Cross(Vector3.up,forward).normalized;var up=Vector3.Cross(forward,right);
                float spread=Mathf.Min(.84f,delta.magnitude*spec.Spread*.006f);
                for(int n=1;n<Mathf.Min(spec.Pellets,4);n++){
                    float a=serial*.91f+n*2.39996f;
                    var tip=end+(right*Mathf.Cos(a)+up*Mathf.Sin(a))*spread;
                    if(FactionClear(from,tip,id,target))DrawRangedTrace(from,tip,spec.Family);
                }
            }
            SurfaceSound(FactionReportClip(spec,serial),from,spec.Family==RangedFamily.Crossbow?.31f:.48f);
            factionNextRound[k]=Time.time+spec.Interval;
            if(++factionRoundsUsed[k]>=spec.Capacity){factionRoundsUsed[k]=0;factionNextRound[k]+=spec.Reload;}
            return true;
        }

        // Recreate visible shots from the same authoritative encounter distances; these tracers do not
        // apply a second dose of damage (including on a guest showing the host's battle).
        void DrawNearbyFactionEngagements()
        {
            if(Indoor)return;var w=state.factionWar;
            for(int i=0;i<w.squads.Length;i++){
                var s=w.squads[i];int member=factionTurn[i]&1;var r=factionActors[i*2+member];
                if(!r||!r.gameObject.activeInHierarchy){member=0;r=factionActors[i*2];}
                if(!r||!r.gameObject.activeInHierarchy||s.hp<=0||Time.time<factionFlashAt[i])continue;
                var from=r.Muzzle?r.Muzzle.position:r.Root.position+Vector3.up*1.32f;
                float reach=Mathf.Min(16f,FactionFireReach(r.Weapon));float best=reach*reach+.01f;int nearest=-1;
                for(int j=0;j<w.squads.Length;j++){
                    var t=w.squads[j];var other=factionActors[j*2];float ds=(s.position-t.position).sqrMagnitude;
                    if(!other||!other.gameObject.activeInHierarchy||s.side==t.side||t.hp<=0||ds>=best)continue;
                    if(!FactionClear(from,other.Root.position+Vector3.up*1.2f,i,j))continue;
                    best=ds;nearest=j;
                }
                bool shot=false;
                if(nearest>=0)shot=FactionVolley(i,member,factionActors[nearest*2].Root.position+Vector3.up*1.2f,nearest);
                else if(s.order==FactionOrder.Raid&&(uint)s.target<4){
                    var b=w.bases[s.target];var camp=factionCamps[s.target];
                    if(camp&&camp.gameObject.activeInHierarchy&&b.owner!=s.side&&(s.position-b.position).sqrMagnitude<15*15){
                        var wall=camp.Root.position+new Vector3(3.9f,1.3f,4.6f);var v=wall-from;
                        if(v.sqrMagnitude>.25f&&Physics.Raycast(from+(v.normalized*.4f),v.normalized,out var h,v.magnitude,1<<8,QueryTriggerInteraction.Ignore)){
                            if(h.collider.transform.IsChildOf(camp.Root))shot=FactionVolley(i,member,h.point);
                        }
                    }
                }
                if(shot)factionTurn[i]++;
                factionFlashAt[i]=Time.time+(shot?FactionFireDelay(r.Weapon)*.61f:.24f);
            }
        }

        internal bool HitFactionCollider(Collider collider,float amount,Vector3 origin)
        {
            if(!collider||!collider.TryGetComponent<FactionSoldier>(out var guard)||!collider.gameObject.activeInHierarchy||amount<=0||Indoor)return false;
            var w=state?.factionWar;if(w==null||(uint)guard.Squad>=(uint)w.squads.Length||w.squads[guard.Squad].hp<=0)return false;
            if(FactionAuthority)FactionWar.HitSquad(w,guard.Squad,amount);
            else if(!RequestFactionAction(guard.Squad,0,amount))return false;
            return true;
        }

        bool HostHasFactionFieldAt(Vector3 p)=>FactionLocalField&&world.DropChunkPresent(p)&&
            (p-PlayerPosition).sqrMagnitude<112*112&&Mathf.Abs(p.y-world.Height(p.x,p.z))<4.2f;
        internal bool HostFactionAction(LanPeer peer,int squadId,int kind)
        {
            var w=state?.factionWar;
            if(!LanIsHost||w==null||peer==null||peer.Id==LanSelfId||peer.Area!=(int)Location.Zone||peer.Space!="0"||
               !lan.CarPoseFresh(peer)||!HostHasFactionFieldAt(peer.Position)||(uint)squadId>=(uint)w.squads.Length||(uint)kind>1)return false;
            var s=w.squads[squadId];if(s.hp<=0||w.defeated[(int)s.side])return false;
            bool clear=false;var eyes=peer.Position+Vector3.up*1.46f;
            var aim=Quaternion.Euler(0,peer.Yaw,0)*Vector3.forward;
            for(int k=squadId*2;k<squadId*2+2;k++){
                var r=factionActors[k];if(!r||!r.gameObject.activeInHierarchy)continue;
                var body=r.Root.position+Vector3.up*1.2f;var d=body-eyes;
                if(d.sqrMagnitude>(kind==0?72f*72f:3.85f*3.85f))continue;
                var flat=new Vector3(d.x,0,d.z);
                if(flat.sqrMagnitude>.5f&&Vector3.Dot(aim,flat.normalized)<(kind==0?.93f:.62f))continue;
                if(FactionClear(eyes,body,-1,squadId)){clear=true;break;}
            }
            if(!clear)return false;
            if(kind==0){FactionWar.HitSquad(w,squadId,15);return true;}
            if(!CanFactionEvacuate(w,s,peer.Origin)||!TryFactionGate(s.side,peer.Position,out _))return false;
            if(!SendFactionEffect(peer.Id,1,squadId))return false;
            return FactionWar.EvacuatePlayer(w,squadId,peer.Origin);
        }

        static bool CanFactionEvacuate(FactionWarSave w,FactionSquadState s,int origin)=>
            s.side==FactionId.Chaos&&s.hp>0&&!w.defeated[(int)s.side]&&s.evacReady<=w.clock&&
            s.aggressiveUntil<=w.clock&&ValidRole(origin)&&!FactionWar.Ally(w,s.side,origin);

        internal bool TryFactionGate(FactionId side,Vector3 from,out Vector3 dest)
        {
            dest=default;var w=state?.factionWar;if(w==null||world==null)return false;
            float best=float.PositiveInfinity;int index=-1;
            foreach(var b in w.bases){if(b.owner!=side)continue;float d=(b.position-FlatPoint(from)).sqrMagnitude;if(d<best){best=d;index=b.id;}}
            if(index<0)return false;var gate=w.bases[index].position+Vector2.up*9.85f;
            dest=FactionFloor(gate)+Vector3.up*.16f;return ExteriorAllows(dest,PlayerBoundaryMargin);
        }

        bool FactionRelocate(FactionId side,string message)
        {
            if(!FactionLocalField||!TryFactionGate(side,PlayerPosition,out var pos))return false;
            world.LoadAround(pos,true);Teleport(pos,180);RefreshFactionViews(true,0);Notice(message);return true;
        }

        internal void ReceiveFactionEffect(int kind,int squadId,Vector3 destination)
        {
            if(!LanActive||LanIsHost||!FactionLocalField||(uint)squadId>=8)return;
            if(kind==0||kind==3){
                if(!FactionAvatarAvailable)return;
                // The host resolves the hit. Both peers derive the issuing member's damage from the same existing item.
                int member=kind==3?1:0;var side=(FactionId)(squadId/2);var spec=FactionVisuals.Issue(side,FactionVariant(squadId,member));
                FactionVolley(squadId,member,PlayerPosition+Vector3.up*1.2f);
                Damage(FactionContactDamage(spec),-1);if(health<=0)Lose();return;
            }
            if(kind!=1&&kind!=2)return;
            if(!ExteriorAllows(destination,PlayerBoundaryMargin))return;
            world.LoadAround(destination,true);Teleport(destination,180);RefreshFactionViews(true,0);
            Notice(kind==1?"Хаос эвакуировал вас. Теперь вы в отряде Хаоса.":"Фонд доставил вас к своему штабу. Снаряжение сохранено.");
        }

        void ActivateFactionContact(Interaction a)
        {
            var w=state?.factionWar;if(!FactionLocalField||w==null||!a||!a.gameObject.activeInHierarchy||
                Vector3.Distance(EyePosition,a.transform.position)>4)return;
            int n=a.Variant;
            if(a.Code=="fw/base"&&(uint)n<4){
                var b=w.bases[n];string names="";
                foreach(var o in w.anomalies)if(o.status==FactionObjectStatus.Held&&o.baseId==b.id)names+=(names.Length==0?"":", ")+FactionObjectName(o);
                Notice(FactionWar.Name(b.owner)+" · оборона "+Mathf.CeilToInt(b.integrity)+"% · "+(names.Length==0?"камера пуста":"удерживает: "+names));return;
            }
            if(a.Code=="fw/object"&&(uint)n<(uint)w.anomalies.Length){var o=w.anomalies[n];Notice(FactionObjectName(o)+" · "+FactionObjectCondition(o));return;}
            if(a.Code!="fw/squad"||(uint)n>=(uint)w.squads.Length)return;var s=w.squads[n];
            if(!CanFactionEvacuate(w,s,state.role)){Notice(FactionWar.Name(s.side)+(FactionWar.Ally(w,s.side,state.role)?" · союзный патруль":" · патруль"));return;}
            if(!FactionAuthority){if(!RequestFactionAction(n,1))Notice("Связь со штабом недоступна");return;}
            if(!TryFactionGate(s.side,PlayerPosition,out _)||!FactionWar.EvacuatePlayer(w,n,state.role))return;
            FactionRelocate(s.side,"Хаос эвакуировал вас. Теперь вы в отряде Хаоса.");
        }

        bool EventContact(FactionWarSave w,FactionSquadState s,int member,out int selected,out Vector3 position){
            selected=-1;position=default;
            var rig=factionActors[2*s.id+member];if(!rig||!rig.gameObject.activeInHierarchy||!rig.Muzzle||
                Time.time<factionNextRound[2*s.id+member])return false;
            var from=rig.Muzzle.position;float reach=Mathf.Min(FactionWar.ContactRadius(s,w.clock),FactionFireReach(rig.Weapon));
            int bestId=-1;Vector3 bestPos=default;float best=reach*reach;
            // During active events even a recruited player is a potential opponent. Quiet patrol alliances are unchanged.
            void Consider(int id,Vector3 feet){
                var aim=feet+Vector3.up*1.2f;float d=(aim-from).sqrMagnitude;
                if(d>best||!FactionClear(from,aim,s.id))return;
                best=d;bestId=id;bestPos=aim;
            }
            if(FactionAvatarAvailable)Consider(FactionMe,PlayerPosition);
            if(LanIsHost)foreach(var p in LanRoster)if(p.Id!=LanSelfId&&!p.FactionUnavailable&&p.LastPose>0&&p.Area==0&&p.Space=="0"&&
                lan.CarPoseFresh(p)&&HostHasFactionFieldAt(p.Position))Consider(p.Id,p.Position);
            selected=bestId;position=bestPos;return selected>=0;
        }

        bool FireEventContact(FactionWarSave w,FactionSquadState s){
            int id=s.id;int first=factionShotSerial[2*id]<=factionShotSerial[2*id+1]?0:1;
            for(int j=0;j<2;j++){
                int member=first^j;
                if(!EventContact(w,s,member,out var recipient,out var aim)||!FactionVolley(id,member,aim))continue;
                var spec=factionActors[2*id+member].Weapon;
                factionAttackAt[id]=Time.time+FactionFireDelay(spec);
                if(recipient==FactionMe){Damage(FactionContactDamage(spec),-1);if(health<=0)Lose();}
                else SendFactionEffect(recipient,member==0?0:3,id);
                return true;
            }
            return false;
        }

        void StepFactionContacts()
        {
            var w=state.factionWar;
            for(int i=0;i<w.squads.Length;i++){
                var s=w.squads[i];if(s.hp<=0||w.defeated[(int)s.side]||Time.time<factionAttackAt[i])continue;
                if(FactionWar.ActiveEncounter(w,s)){
                    factionAttackAt[i]=Time.time+.2f;
                    FireEventContact(w,s);if(panel==Panel.Lost)return;
                    continue;
                }
                if(s.order!=FactionOrder.PursuePlayer||s.playerTarget<0)continue;
                var r=factionActors[i*2];if(!r||!r.gameObject.activeInHierarchy)continue;
                bool me=s.playerTarget==FactionMe;LanPeer peer=null;Vector3 at;int origin;
                if(me){if(!FactionAvatarAvailable)continue;at=PlayerPosition;origin=state.role;}
                else{peer=LanFind(s.playerTarget);if(peer==null||peer.FactionUnavailable||peer.Space!="0"||peer.Area!=(int)Location.Zone||!lan.CarPoseFresh(peer)||!HostHasFactionFieldAt(peer.Position))continue;at=peer.Position;origin=peer.Origin;}
                if(FactionWar.Ally(w,s.side,origin))continue;
                bool firefight=s.side==FactionId.Goc||s.aggressiveUntil>w.clock;
                if(!firefight&&s.side!=FactionId.Foundation)continue; // Recruitment always requires F.
                var start=r.Root.position+Vector3.up*1.32f;var end=at+Vector3.up*1.20f;
                float reach=firefight?FactionFireReach(r.Weapon):2.55f;
                if((end-start).sqrMagnitude>reach*reach||!FactionClear(start,end,i))continue;
                if(firefight){
                    factionAttackAt[i]=Time.time+.22f;
                    if(!FactionVolley(i,0,end))continue;
                    factionAttackAt[i]=Time.time+FactionFireDelay(r.Weapon);
                    if(me){Damage(FactionContactDamage(r.Weapon),-1);if(health<=0){Lose();return;}}else SendFactionEffect(peer.Id,0,i);
                }else {
                    if(factionTransportAt.TryGetValue(s.playerTarget,out var cool)&&Time.time<cool)continue;
                    if(!TryFactionGate(FactionId.Foundation,at,out _))continue;
                    bool moved=me?FactionRelocate(FactionId.Foundation,"Задержаны патрулём Фонда · вы у штаба, снаряжение сохранено."):SendFactionEffect(peer.Id,2,i);
                    if(moved){factionTransportAt[s.playerTarget]=Time.time+80;factionAttackAt[i]=Time.time+9;}
                }
            }
        }
    }
}
