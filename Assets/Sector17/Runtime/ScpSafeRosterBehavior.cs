using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal enum SafeCarePhase : byte { Roam, Approach, Stitch, Cooldown }
    internal enum SafeRabbitPhase : byte { Roam, Approach, Nibble, Rest }
    internal enum SafeAidResult : byte { None, OwnFabric, SuppliedFabric }

    internal sealed partial class Creature
    {
        internal const float KairosHeight=.46f,KairosRadius=.17f,WalterHeight=.34f,WalterRadius=.155f;
        internal const float KairosHumanRange=2f,KairosSewSeconds=2.4f,WalterFoodRange=6f,WalterNibbleSeconds=1.4f;
        internal const int KairosOwnFabricLimit=3;
        float safeActionRemaining,safeCooldown,safeSearch;
        DroppedItemRecord safeFoodTarget;
        internal int SafeTestFabricSpent;
        internal int SafeCareCount {get;private set;}
        internal int SafeFoodCount {get;private set;}
        internal SafeAidResult SafeLastAid {get;private set;}
        internal SafeCarePhase SafeCareState {get;private set;}
        internal SafeRabbitPhase SafeRabbitState {get;private set;}

        /// <summary>Canonical physical dimensions, without modifying historical Specimens JSON
        /// (its keys/order are used by procedural seeds and old checkpoints).</summary>
        internal static bool RosterSafeBody(string code,out float h,out float radius)
        {
            h=radius=0f;
            if(code=="2295"){h=KairosHeight;radius=KairosRadius;return true;}
            if(code=="524"){h=WalterHeight;radius=WalterRadius;return true;}
            return false;
        }
        void RosterSafeSetUpBody()
        {
            if(!body||!RosterSafeBody(Code,out float h,out float radius))return;
            height=h;body.height=h;body.radius=radius;body.center=Vector3.up*(h*.5f);
            body.skinWidth=Mathf.Min(.025f,radius*.12f);
            body.stepOffset=Mathf.Min(.14f,h*.34f);body.minMoveDistance=0;
        }
        Vector3 SafeRoam(float radius)
        {
            float t=Time.time;return Home+new Vector3(Mathf.Sin(t*.27f+Home.z)*radius,0,Mathf.Cos(t*.21f+Home.x)*radius);
        }
        void SafeRoamStep(Interior room,float dt,float radius,float rate)
        {
            var goal=SafeRoam(radius);
            Stage5Move(room,goal,rate,dt,false);
        }

        // SCP-2295: the game has no per-organ surgery or patient ages. Existing HP/body
        // trauma is the severe-injury proxy; only the real local authoritative human
        // is treated. Never create an inventory item, heal unrelated infection/cardiac
        // conditions, follow through walls, or steal cloth from a player's backpack.
        void TickKairos(SectorGame game,Interior room,float dt)
        {
            if(!body||!body.enabled||!(dt>0)||float.IsNaN(dt))return;
            dt=Mathf.Min(.12f,dt);Stun=Mathf.Max(0,Stun-dt);safeCooldown=Mathf.Max(0,safeCooldown-dt);
            float distance=stage5PlayerDistance=Vector3.Distance(Position,game.PlayerPosition);
            if(distance>35f){SafeCareState=SafeCarePhase.Roam;safeActionRemaining=0;safeFoodTarget=null;return;}
            Stage5Observe(game,distance);
            bool ready=game.SafeRosterNeedsCare(this)&&distance<=KairosHumanRange&&
                Mathf.Abs(Position.y-game.PlayerPosition.y)<.8f&&Interior.Clear(Position,game.PlayerPosition)&&
                !Physics.Linecast(Eyes,game.PlayerPosition+Vector3.up*.62f,1<<8,QueryTriggerInteraction.Ignore);
            if(Stun>0||!ready)
            {
                if(SafeCareState==SafeCarePhase.Stitch){safeActionRemaining=0;safeFoodTarget=null;}
                SafeCareState=safeCooldown>0?SafeCarePhase.Cooldown:SafeCarePhase.Roam;
                Stage5Move(room,Position,0,dt,false,true); // inactive stuffed bear while no eligible patient
                return;
            }
            if(safeCooldown>0)
            {
                SafeCareState=SafeCarePhase.Cooldown;Stage5Look(game.PlayerPosition,dt);
                Stage5Move(room,Position,0,dt,false,true);return;
            }
            if(distance>1.16f&&SafeCareState!=SafeCarePhase.Stitch)
            {
                if(SafeCareState!=SafeCarePhase.Approach){SafeCareState=SafeCarePhase.Approach;routeAt=0;}
                Stage5Move(room,game.PlayerPosition,.88f,dt,false);return;
            }
            if(distance>1.3f&&SafeCareState==SafeCarePhase.Stitch){SafeCareState=SafeCarePhase.Approach;safeActionRemaining=0;safeFoodTarget=null;routeAt=0;return;}
            if(SafeCareState!=SafeCarePhase.Stitch)
            {
                safeFoodTarget=game.SafeRosterFindDrop(this,true,2f);
                if(safeFoodTarget==null&&!game.SafeRosterOwnFabricAvailable(this))
                {SafeCareState=SafeCarePhase.Cooldown;safeCooldown=2f;Stage5Move(room,Position,0,dt,false,true);return;}
                SafeCareState=SafeCarePhase.Stitch;safeActionRemaining=KairosSewSeconds;
                Stage5Look(game.PlayerPosition,dt);
                if(RosterVisual)RosterVisual.Hug(); // genuine authored caring pose, never an attack event
                return;
            }
            Stage5Look(game.PlayerPosition,dt);Stage5Move(room,Position,0,dt,false,true);
            safeActionRemaining-=dt;if(safeActionRemaining>0)return;
            SafeLastAid=game.SafeRosterCompleteCare(this,safeFoodTarget);
            safeFoodTarget=null;safeCooldown=4f;SafeCareState=SafeCarePhase.Cooldown;
            if(SafeLastAid!=SafeAidResult.None)SafeCareCount++;
        }

        // SCP-524: passive Walter, with a bounded real dropped-food interaction.
        // The original anomaly can eat almost anything. In this cooperative survival
        // implementation all but mundane dropped food, stone, metal scrap and wood are
        // intentionally excluded so no quests, buildings or other players are destroyed.
        void TickWalter(SectorGame game,Interior room,float dt)
        {
            if(!body||!body.enabled||!(dt>0)||float.IsNaN(dt))return;
            dt=Mathf.Min(.12f,dt);Stun=Mathf.Max(0,Stun-dt);safeCooldown=Mathf.Max(0,safeCooldown-dt);
            safeSearch=Mathf.Max(0,safeSearch-dt);
            float distance=stage5PlayerDistance=Vector3.Distance(Position,game.PlayerPosition);
            if(distance>35f){SafeRabbitState=SafeRabbitPhase.Roam;safeActionRemaining=0;safeFoodTarget=null;return;}
            Stage5Observe(game,distance);
            if(Stun>0||!game.SafeRosterAuthority)
            {
                SafeRabbitState=SafeRabbitPhase.Roam;safeActionRemaining=0;safeFoodTarget=null;
                if(Stun>0)Stage5Move(room,Position,0,dt,false,true);
                else SafeRoamStep(room,dt,1.6f,.68f);
                return;
            }
            if(safeCooldown>0)
            {
                SafeRabbitState=SafeRabbitPhase.Rest;Stage5Move(room,Position,0,dt,false,true);return;
            }
            if(safeFoodTarget!=null&&!game.SafeRosterCanReachDrop(this,safeFoodTarget,false,WalterFoodRange))
            {safeFoodTarget=null;safeActionRemaining=0;SafeRabbitState=SafeRabbitPhase.Roam;safeSearch=.16f;}
            if(safeFoodTarget==null&&safeSearch<=0)
            {
                safeFoodTarget=game.SafeRosterFindDrop(this,false,WalterFoodRange);
                safeSearch=.42f;
                if(safeFoodTarget!=null){SafeRabbitState=SafeRabbitPhase.Approach;routeAt=0;}
            }
            if(safeFoodTarget==null)
            {SafeRabbitState=SafeRabbitPhase.Roam;SafeRoamStep(room,dt,1.6f,.68f);return;}
            float foodDistance=Vector3.Distance(Position,safeFoodTarget.position);
            if(foodDistance>.58f)
            {
                if(SafeRabbitState!=SafeRabbitPhase.Approach){SafeRabbitState=SafeRabbitPhase.Approach;safeActionRemaining=0;routeAt=0;}
                Stage5Move(room,safeFoodTarget.position,1.40f,dt,false);return;
            }
            if(!game.SafeRosterCanReachDrop(this,safeFoodTarget,false,.75f))
            {safeFoodTarget=null;safeActionRemaining=0;SafeRabbitState=SafeRabbitPhase.Roam;return;}
            if(SafeRabbitState!=SafeRabbitPhase.Nibble)
            {
                SafeRabbitState=SafeRabbitPhase.Nibble;safeActionRemaining=WalterNibbleSeconds;
                Stage5Look(safeFoodTarget.position,dt);
                if(RosterVisual)RosterVisual.Hug(); // real source Sniff pose mapped to non-combat Hug state
                return;
            }
            Stage5Look(safeFoodTarget.position,dt);Stage5Move(room,Position,0,dt,false,true);
            safeActionRemaining-=dt;if(safeActionRemaining>0)return;
            if(game.SafeRosterConsumeDrop(this,safeFoodTarget,false,.75f))SafeFoodCount++;
            safeFoodTarget=null;safeCooldown=3.5f;SafeRabbitState=SafeRabbitPhase.Rest;
        }
    }

    internal sealed partial class SectorGame
    {
        internal bool SafeRosterAuthority=>started&&state!=null&&RosterPatientAuthority;
        static readonly int safeBandage=Supplies.Slot("bandage"), safeFood=Supplies.Slot("food"), safeScrap=Supplies.Slot("scrap");
        // The finite self-fabric reserve is session-scoped, stable across generated-room
        // retire/reload, not a new persistent schema/key or an invented item. Explicit
        // fabric dropped beside Kairos remains a real paid source. Old saves are intact.
        struct SafeReserveKey:IEquatable<SafeReserveKey>
        {
            internal string area;internal Vector3Int home;
            public bool Equals(SafeReserveKey other)=>area==other.area&&home==other.home;
            public override bool Equals(object obj)=>obj is SafeReserveKey other&&Equals(other);
            public override int GetHashCode()=>unchecked((area?.GetHashCode()??0)*397^home.GetHashCode());
        }
        readonly Dictionary<SafeReserveKey,int> safeRosterReserve=new Dictionary<SafeReserveKey,int>();
        ExpeditionSave safeReserveOwner;
        readonly RaycastHit[] safeRosterSight=new RaycastHit[24];
        const int SafeReserveCapacity=128;

        SafeReserveKey SafeRosterKey(Creature who)
        {
            if(!ReferenceEquals(safeReserveOwner,state)){safeRosterReserve.Clear();safeReserveOwner=state;}
            Vector3 p=who.Home;
            return new SafeReserveKey{area=DropAreaKey??"",home=new Vector3Int(Mathf.RoundToInt(p.x*10),Mathf.RoundToInt(p.y*10),Mathf.RoundToInt(p.z*10))};
        }
        internal bool SafeRosterOwnFabricAvailable(Creature who)
        {
            if(!SafeRosterAuthority||!who||who.Code!="2295")return false;
            if(who.TestSpawn)return who.SafeTestFabricSpent<Creature.KairosOwnFabricLimit;
            var key=SafeRosterKey(who);
            return safeRosterReserve.TryGetValue(key,out var used)?used<Creature.KairosOwnFabricLimit:safeRosterReserve.Count<SafeReserveCapacity;
        }
        bool SafeRosterSpendOwnFabric(Creature who)
        {
            if(!SafeRosterOwnFabricAvailable(who))return false;
            if(who.TestSpawn){who.SafeTestFabricSpent++;return true;}
            var key=SafeRosterKey(who);safeRosterReserve.TryGetValue(key,out int used);
            safeRosterReserve[key]=used+1;return true;
        }

        internal bool SafeRosterNeedsCare(Creature who)
        {
            if(!SafeRosterAuthority||!who||who.Code!="2295"||!who.gameObject.activeInHierarchy||
                !who.TryGetComponent<CharacterController>(out var cc)||!cc.enabled||health<=0||cardiacAt>=0||panel==Panel.Lost||
                metroRiding||passengerRiding||driving||noclipActive||Hidden)return false;
            if(health<=MaxHealth*.72f)return true;
            // No fictional organ stat. A major injury to an existing region is the other
            // evidence of severe trauma, even if HP recovered separately since the injury.
            for(int i=0;i<trauma.Length;i++)if(trauma[i]>=.42f)return true;
            return false;
        }

        static bool SafeRosterItem(int item,bool material)
        {
            if(material)return item==safeBandage; // existing cloth; no new fabric ID
            // Allow low-value loose inorganic/wood material as well as food, never equipment or structures.
            return item==safeFood||item==Supplies.Berries||item==Supplies.CookedMeat||item==Supplies.Roast||
                item==Supplies.Stone||item==Supplies.Stick||item==Supplies.Wood||item==safeScrap;
        }

        internal bool SafeRosterCanReachDrop(Creature who,DroppedItemRecord d,bool material,float range,bool enumerated=false)
        {
            if(!SafeRosterAuthority||!who||!who.gameObject.activeInHierarchy||!who.TryGetComponent<CharacterController>(out var cc)||!cc.enabled||
               (material?who.Code!="2295":who.Code!="524")||state?.droppedItems==null||!ValidDropped(d)||
               !SafeRosterItem(d.item,material)||d.stuckArrow||d.loaded!=0||d.area!=DropAreaKey||
               (!enumerated&&!state.droppedItems.Contains(d))||Mathf.Abs(d.position.y-who.Position.y)>.72f||
               (d.position-who.Position).sqrMagnitude>range*range)return false;
            // Consume only an already materialized, settled, real player-dropped stack in
            // the same streamed area. An abstract save record alone is not a meal.
            if(!dropViews.TryGetValue(d.id,out var use)||!use||!use.gameObject.activeInHierarchy||use.Kind!=ActionKind.DroppedItem||use.Key!=d.id)return false;
            var holder=use.transform.parent;if(!holder||holder.GetComponentInChildren<DropFlight>())return false;
            Vector3 origin=who.Position+Vector3.up*(material?.19f:.14f),goal=use.transform.position;
            Vector3 delta=goal-origin;float length=delta.magnitude;
            if(length<.001f)return true;
            int n=Physics.RaycastNonAlloc(origin,delta/length,safeRosterSight,length,DropFloorMask,QueryTriggerInteraction.Ignore);
            if(n>=safeRosterSight.Length)return false;
            for(int i=0;i<n;i++)
            {
                var col=safeRosterSight[i].collider;if(!col)continue;
                if(col.transform==who.transform||col.transform.IsChildOf(who.transform)||col.transform==holder||col.transform.IsChildOf(holder))continue;
                return false; // including walls, a different item or actor
            }
            return true;
        }

        internal DroppedItemRecord SafeRosterFindDrop(Creature who,bool material,float range)
        {
            if(!SafeRosterAuthority||state?.droppedItems==null||!who)return null;
            DroppedItemRecord best=null;float bestDistance=range*range;
            foreach(var d in state.droppedItems)
            {
                if(d==null||!SafeRosterItem(d.item,material)||d.area!=DropAreaKey)continue;
                float sq=(d.position-who.Position).sqrMagnitude;
                if(sq>bestDistance||(sq==bestDistance&&best!=null&&string.CompareOrdinal(d.id,best.id)>=0))continue;
                if(!SafeRosterCanReachDrop(who,d,material,range,true))continue;
                best=d;bestDistance=sq;
            }
            return best;
        }

        internal bool SafeRosterConsumeDrop(Creature who,DroppedItemRecord d,bool material,float range)
        {
            // Validate again at the actual commit: a player or another anomaly may have
            // picked up the stack during the approach. One main-thread transaction per paid unit.
            if(!SafeRosterCanReachDrop(who,d,material,range))return false;
            d.count--;
            if(d.count<=0)state.droppedItems.Remove(d);
            RefreshDroppedItems(true);
            return true; // no inventory grant, no world destroy, no new record
        }

        internal SafeAidResult SafeRosterCompleteCare(Creature who,DroppedItemRecord material)
        {
            if(!SafeRosterNeedsCare(who)||(who.Position-PlayerPosition).sqrMagnitude>Creature.KairosHumanRange*Creature.KairosHumanRange||
                Mathf.Abs(who.Position.y-PlayerPosition.y)>.8f||!Interior.Clear(who.Position,PlayerPosition)||
                Physics.Linecast(who.Eyes,PlayerPosition+Vector3.up*.62f,1<<8,QueryTriggerInteraction.Ignore))return SafeAidResult.None;
            bool cloth=material!=null&&SafeRosterConsumeDrop(who,material,true,2f);
            if(!cloth&&!SafeRosterSpendOwnFabric(who))return SafeAidResult.None;
            // Keep the existing modest assistance for self fabric. A deliberately dropped
            // real bandage pays for stronger wound repair, never duplicates supplies.
            TreatWound();
            if(cloth)
            {
                health=Mathf.Min(MaxHealth,health+12f);
                int worst=0;for(int i=1;i<trauma.Length;i++)if(trauma[i]>trauma[worst])worst=i;
                trauma[worst]=Mathf.Max(0,trauma[worst]-.46f);
            }
            Notice(cloth?"SCP-2295: медвежонок зашил раны, использовав найденный бинт.":"SCP-2295: медвежонок помог зашить раны.");
            return cloth?SafeAidResult.SuppliedFabric:SafeAidResult.OwnFabric;
        }
    }
}
