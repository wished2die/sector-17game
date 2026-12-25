using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed class FactionSoldier:MonoBehaviour { internal int Squad; }
    internal sealed partial class SectorGame
    {
        Transform factionField;
        readonly Transform[] factionBases=new Transform[4],factionObjects=new Transform[FactionWar.MaxObjects];
        readonly FactionBaseRig[] factionCamps=new FactionBaseRig[4];
        readonly FactionNpcRig[] factionActors=new FactionNpcRig[16];
        readonly FactionId[] factionFlags=new FactionId[4];
        readonly FactionObjectStatus[] factionSeenStatus=new FactionObjectStatus[FactionWar.MaxObjects];
        readonly Creature[] factionSpecimens=new Creature[FactionWar.MaxObjects];
        readonly Interaction[] factionSigns=new Interaction[4],factionTalk=new Interaction[16],factionTags=new Interaction[FactionWar.MaxObjects];
        readonly float[] factionAttackAt=new float[8],factionFlashAt=new float[8];
        readonly List<FactionPlayerPoint> factionPlayers=new List<FactionPlayerPoint>(5);
        readonly Vector3[] factionGoal=new Vector3[16];
        readonly float[] factionMovePhase=new float[16];
        readonly bool[] factionMoving=new bool[16];
        readonly Dictionary<int,float> factionTransportAt=new Dictionary<int,float>();
        Func<Vector2,bool> factionGroundTest;
        Func<Vector2,Vector2,bool> factionSightTest;
        FactionCrossingGuide factionBridgeTest;
        int factionRevision=-1;
        float factionRefreshAt;
        bool factionFieldVisible,factionUnavailable;
        int FactionMe=>LanActive?LanSelfId:0;
        bool FactionAuthority=>!lanGuestWorld&&(!LanActive||LanIsHost);
        const float FactionBaseViewRadius=410f; // Campus visibility only; patrol/interaction radii are separate.
        bool FactionAvatarAvailable=>FactionLocalField&&!OnResearchFloor&&health>0&&!noclipActive&&!creativeMode&&!Hidden;
        bool FactionLocalField=>started&&!Indoor&&!metroRiding&&!passengerRiding&&panel!=Panel.Lost;
        Vector3 FactionFloor(Vector2 p)=>new Vector3(p.x,world.FactionSurface(p)+.035f,p.y);

        void BeginFactions()
        {
            factionGroundTest=world.FactionStepAllowed;factionSightTest=FactionBattleSight;factionBridgeTest=world.TryFactionGateOrCrossing;
            factionUnavailable=false;factionField=null;factionRevision=-1;factionRefreshAt=0;factionFieldVisible=false;
            factionTransportAt.Clear();factionPlayers.Clear();
            foreach(Array a in new Array[]{factionBases,factionCamps,factionActors,factionObjects,factionSpecimens,factionSigns,factionTalk,
                    factionTags,factionAttackAt,factionFlashAt,factionMoving,factionMovePhase,factionNextRound,factionRoundsUsed,factionShotSerial,factionTurn})Array.Clear(a,0,a.Length);
            if(!FactionAuthority){state.factionWar=null;return;}
            var w=state.factionWar;
            if(!FactionWar.Valid(w,state.seed)){
                bool modern=world.TerrainVersion>=3;
                w=FactionWar.Create(state.seed,FlatPoint(world.Base),UsableFactionCamp,modern?(Func<Vector2,bool>)world.CanPlaceFactionObject:null);
                // Entirely exceptional maps still get the established small campuses; never
                // place large geometry on an unsafe parcel or discard a valid saved campaign.
                if(w==null&&modern)w=FactionWar.Create(state.seed,FlatPoint(world.Base),p=>ClearFactionProperty(p,24)&&world.CanPlaceLegacyCamp(p));
                state.factionWar=w;
            }
            if(w==null){factionUnavailable=true;Debug.LogWarning("Sector 17: нет безопасных площадок для лагерей");return;}
            world.BindFactionPads(w);factionRevision=w.revision;ResetNpcLootObservation(w);
        }

        bool UsableFactionCamp(Vector2 p)=>ClearFactionProperty(p,world.TerrainVersion>=3?150:24)&&world.CanPlaceFactionBase(p);
        bool ClearFactionProperty(Vector2 p,float radius)
        {
            if(state.devices!=null)foreach(var d in state.devices)if(d!=null&&(p-FlatPoint(d.position)).sqrMagnitude<radius*radius)return false;
            if(state.droppedItems!=null)foreach(var d in state.droppedItems)if(d!=null&&string.IsNullOrEmpty(d.area)&&(p-FlatPoint(d.position)).sqrMagnitude<radius*radius)return false;
            return true;
        }

        void StepFactionWorld(float dt)
        {
            var w=state?.factionWar;
            if(w==null||world==null||!started){if(factionUnavailable&&started&&!Frozen){Notice("В этой зоне нет безопасных площадок для лагерей");factionUnavailable=false;}if(factionField&&factionField.gameObject.activeSelf)factionField.gameObject.SetActive(false);return;}
            bool field=FactionLocalField;
            if(FactionAuthority){
                factionPlayers.Clear();
                if(LanIsHost)foreach(var p in LanRoster)if(p.Id!=LanSelfId&&p.Space=="0"&&p.Area==(int)Location.Zone&&p.LastPose>0&&!p.FactionUnavailable&&lan.CarPoseFresh(p)&&
                    Mathf.Abs(p.Position.y-world.Height(p.Position.x,p.Position.z))<4.2f)
                    factionPlayers.Add(new FactionPlayerPoint{id=p.Id,origin=p.Origin,position=FlatPoint(p.Position)});
                FactionWar.Tick(w,dt,FlatPoint(PlayerPosition),field&&FactionAvatarAvailable,factionGroundTest,factionPlayers,FactionMe,state.role,factionSightTest,factionBridgeTest);
            }
            ObserveNpcLoot(w,field);
            if(factionRevision!=w.revision){
                if(factionRevision>=0&&!string.IsNullOrEmpty(w.lastEvent)&&field&&!Frozen)Notice(w.lastEvent);
                factionRevision=w.revision;
            }
            bool show=FieldVisible&&!metroRiding&&!passengerRiding&&panel!=Panel.Lost;
            if(Time.time>=factionRefreshAt||show!=factionFieldVisible||!factionField){RefreshFactionViews(show,dt);factionRefreshAt=Time.time+.17f;}
            if(!show||!factionField||dt<=0)return;
            AnimateFactionField(dt);DrawNearbyFactionEngagements();
            if(FactionAuthority&&!Indoor)StepFactionContacts();
        }

        static void SetFactionNode(Transform t,bool on){if(t&&t.gameObject.activeSelf!=on)t.gameObject.SetActive(on);}
        void RefreshFactionViews(bool outdoorsVisible,float dt)
        {
            var w=state?.factionWar;factionFieldVisible=outdoorsVisible;
            if(w==null||world==null||!generated)return;
            world.BindFactionPads(w);
            if(!factionField)factionField=IndustrialArt.Group(world.FactionRoot,"Фракции Зоны",Vector3.zero);
            SetFactionNode(factionField,outdoorsVisible);if(!outdoorsVisible)return;
            var here=FlatPoint(PlayerPosition);
            for(int i=0;i<4;i++){
                var b=w.bases[i];bool nearby=(here-b.position).sqrMagnitude<FactionBaseViewRadius*FactionBaseViewRadius;
                if(nearby&&!factionBases[i]){
                    var pivot=IndustrialArt.Group(factionField,"rt_Полевой штаб "+i,FactionFloor(b.position));factionBases[i]=pivot;
                    var rig=factionCamps[i]=FactionVisuals.BuildBase(art,pivot,b.creator,state.seed%1000+i);
                    factionFlags[i]=(FactionId)(-1);
                    factionSigns[i]=Attach(pivot,pivot.InverseTransformPoint(rig.Entry.position)+Vector3.up*1.1f,"Сводка штаба",
                        ActionKind.FactionContact,"fw/base/"+i,"fw/base",variant:i);
                }
                SetFactionNode(factionBases[i],nearby);
                if(nearby&&factionFlags[i]!=b.owner){
                    factionFlags[i]=b.owner;factionCamps[i].SetOwner(b.owner);
                    factionSigns[i].Label="Штаб: "+FactionWar.Name(b.owner)+" · сводка";
                }
            }
            for(int i=0;i<w.squads.Length;i++){
                var s=w.squads[i];
                for(int j=0;j<2;j++){
                    int k=2*i+j;var rig=factionActors[k];
                    var role=FactionNpcRoles.For((int)s.side,i,j);
                    bool present=!w.defeated[(int)s.side]&&s.hp>FactionNpcRoles.AliveThreshold(role,j)&&(s.position-here).sqrMagnitude<103*103;
                    if(!present){if(rig)SetFactionNode(rig.Root,false);continue;}
                    var xz=FormationPoint(w,s,j);var at=FactionFloor(xz);
                    if(!rig){
                        rig=factionActors[k]=FactionVisuals.BuildNpc(art,factionField,s.side,FactionVariant(i,j),role);
                        var root=rig.Root.gameObject;root.layer=8;
                        var c=root.AddComponent<CapsuleCollider>();c.center=Vector3.up*.89f;c.height=1.77f;c.radius=.275f;
                        root.AddComponent<FactionSoldier>().Squad=i;
                        var talk=factionTalk[k]=Attach(rig.Root,Vector3.up*1.12f,"Патруль",ActionKind.FactionContact,"fw/squad/"+k,"fw/squad",variant:i);
                        talk.GetComponent<SphereCollider>().radius=.43f;
                        rig.Root.position=at;
                    }
                    if(!rig.gameObject.activeSelf){rig.Root.position=at;SetFactionNode(rig.Root,true);}
                    var prev=factionGoal[k];factionGoal[k]=at;
                    factionMoving[k]=(prev-at).sqrMagnitude>.015f;
                    string tag=FactionWar.Name(s.side);
                    if(role!=FactionNpcRole.Legacy)tag+=" · "+FactionNpcRoles.Label(role);
                    factionTalk[k].Label=s.side==FactionId.Chaos&&!FactionWar.Ally(w,s.side,state.role)?"Хаос · согласиться на эвакуацию":tag+" · патруль";
                }
            }
            for(int i=0;i<w.anomalies.Length;i++)ProjectFactionObject(w,w.anomalies[i],here);
        }

        static Vector2 FormationPoint(FactionWarSave w,FactionSquadState s,int j)
        {
            var at=s.position;var v=s.waypoint-at;
            if(v.sqrMagnitude<.2f)v=new Vector2((s.id&1)==0?1:-1,.55f);v.Normalize();
            var slot=new Vector2(-v.y,v.x)*(j==0?-.63f:.74f)-v*(j*.62f);
            foreach(var b in w.bases){
                var d=at-b.position;
                if(Mathf.Abs(d.x)<9.5f&&Mathf.Abs(d.y)<8.7f)
                    return b.position+new Vector2(Mathf.Clamp(d.x,-5.5f,5.5f)+(s.id%2==0?-.82f:.82f),9.2f)+slot;
            }
            return at+slot;
        }

        void ProjectFactionObject(FactionWarSave w,FactionObjectState o,Vector2 here)
        {
            var at=o.position;
            if(o.status==FactionObjectStatus.Held&&(uint)o.baseId<4){
                var b=w.bases[o.baseId];var camp=factionCamps[o.baseId];
                at=camp?FlatPoint(camp.Spawn[o.id%camp.Spawn.Length].position)+new Vector2(0,(o.id/4%2)*.75f):b.position;
            }else if(o.status==FactionObjectStatus.Carried&&(uint)o.carrier<(uint)w.squads.Length){
                var c=w.squads[o.carrier];at=FormationPoint(w,c,0)+new Vector2(-1,1);
            }
            bool show=o.status!=FactionObjectStatus.Destroyed&&o.status!=FactionObjectStatus.Evacuated&&(at-here).sqrMagnitude<99*99;
            var root=factionObjects[o.id];if(!show){SetFactionNode(root,false);return;}
            bool created=!root;
            if(created){
                root=factionObjects[o.id]=IndustrialArt.Group(factionField,"Объект кампании "+o.code,FactionFloor(at));
                if(o.isDClass)DClassArt.Build(art,root,o.id%3,o.id%5,o.id%4);
                else{
                    var profile=Array.Find(Profiles,p=>p.code==o.code);
                    factionSpecimens[o.id]=Creature.Create(art,root,Vector3.zero,o.code,profile);
                }
                var mark=factionTags[o.id]=Attach(root,Vector3.up*(o.isDClass?1f:.7f),"Объект",ActionKind.FactionContact,"fw/object/"+o.id,"fw/object",variant:o.id);
                mark.GetComponent<SphereCollider>().radius=.58f;
            }
            var mob=factionSpecimens[o.id];
            bool independent=mob&&FactionAuthority&&(!Indoor)&&
                (o.status==FactionObjectStatus.Wild||o.status==FactionObjectStatus.Freed);
            if(!independent||created||o.status!=factionSeenStatus[o.id]||!root.gameObject.activeSelf){
                root.position=FactionFloor(at);if(mob)mob.transform.localPosition=Vector3.up*.03f;
            }
            SetFactionNode(root,true);
            factionSeenStatus[o.id]=o.status;
            if(mob){var c=mob.GetComponent<CharacterController>();if(c&&c.enabled!=independent)c.enabled=independent;
                if(mob.Code=="966")mob.Refresh966Visual(this);}
            var tag=factionTags[o.id];tag.Label=FactionObjectName(o)+" · "+FactionObjectCondition(o);
            if(independent)tag.transform.position=mob.Position+Vector3.up*.85f;
        }

        static string FactionObjectName(FactionObjectState o)=>o.isDClass?"Класс D":"SCP-"+o.code;
        static string FactionObjectCondition(FactionObjectState o)=>o.status switch {
            FactionObjectStatus.Wild=>"в зоне",FactionObjectStatus.Held=>"под охраной",FactionObjectStatus.Carried=>"под конвоем",
            FactionObjectStatus.Freed=>"на свободе",FactionObjectStatus.Destroyed=>"уничтожен",_=>"эвакуирован"};

        void AnimateFactionField(float dt)
        {
            var w=state.factionWar;
            for(int k=0;k<factionActors.Length;k++){
                var rig=factionActors[k];if(!rig||!rig.gameObject.activeInHierarchy)continue;
                var from=rig.Root.position;var to=factionGoal[k];var delta=to-from;
                if(delta.sqrMagnitude>25*25)rig.Root.position=to;else rig.Root.position=Vector3.MoveTowards(from,to,Mathf.Clamp(3.2f+.37f*delta.magnitude,3.2f,9f)*dt);
                delta.y=0;bool move=factionMoving[k]||delta.sqrMagnitude>.026f;
                if(move&&delta.sqrMagnitude>.006f)rig.Root.rotation=Quaternion.Slerp(rig.Root.rotation,Quaternion.LookRotation(delta),1-Mathf.Exp(-9*dt));
                factionMovePhase[k]+=dt*(move?8:1.75f);rig.SetPose(factionMovePhase[k]+k,move);
            }
            if(!FactionAuthority||Indoor)return;
            for(int i=0;i<w.anomalies.Length;i++){
                var o=w.anomalies[i];var c=factionSpecimens[i];
                if(!c||!c.gameObject.activeInHierarchy||(o.status!=FactionObjectStatus.Wild&&o.status!=FactionObjectStatus.Freed))continue;
                if(c.HitPoints<=0){o.status=FactionObjectStatus.Destroyed;SetFactionNode(factionObjects[i],false);continue;}
                if(!noclipActive&&c.GetComponent<CharacterController>().enabled){
                    c.Tick(this,outdoors,Night,dt);
                    if(c&&c.gameObject.activeInHierarchy){
                        // This independent SCP uses a CharacterController, not the
                        // squad path test. Keep its saved and physical positions together.
                        if(WorldBounds.Enabled(world.WorldLayoutVersion)&&!WorldBounds.Contains(c.Position,2f)){
                            var at=WorldBounds.Clamp(c.Position,2f);
                            at.y=world.FactionSurface(FlatPoint(at))+.04f;
                            var controller=c.GetComponent<CharacterController>();
                            controller.enabled=false;c.transform.position=at;controller.enabled=true;
                        }
                        o.position=FlatPoint(c.Position);
                    }
                }
            }
        }
    }
}
