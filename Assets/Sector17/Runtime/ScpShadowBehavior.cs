using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace Sector17
{
    internal enum Shadow017Phase : byte { Still, Pursuit, Recover }
    internal enum Shadow280Phase : byte { DarkIdle, Hunt, Retreat, Fade }
    internal struct ShadowLightingSample
    {
        internal float Clear,PlayerShadow,Peak,PeakRaw;
        internal Vector3 TowardStrongest;
        internal int Directions;
        internal bool CastByPlayer=>PlayerShadow>.23f&&PlayerShadow/Mathf.Max(.001f,PlayerShadow+Clear)>.60f;
        internal bool Lit=>Clear>=.24f;
        internal bool Saturated=>Clear>=1.55f&&Directions>=2||Peak>=.95f&&PeakRaw>=90f;
    }

    internal sealed partial class SectorGame
    {
        // Separate curated encounter: keep the original Profiles array exactly the same.
        // Adding to it would change the deterministic hash -> SCP mapping in every old wing.
        internal static readonly SpecimenProfile Shadow017Profile=new SpecimenProfile{
            key="ld_shadow017",code="017",name="SCP-017 (Тень)",form="walker",passive=false,
            height=.80f,width=.45f,health=65f,speed=.45f,damage=20f,range=16f};
        readonly List<Light> shadowLocalLights=new List<Light>(128);
        readonly RaycastHit[] shadowObstacles=new RaycastHit[24];
        readonly Vector3[] shadowDirections=new Vector3[12];
        Transform shadowLightRoot;
        float shadowLightRefresh;
        internal void InvalidateShadowSources()=>shadowLightRefresh=-1;
        void RefreshShadowSources()
        {
            if(shadowLightRoot==generated&&Time.unscaledTime<shadowLightRefresh)return;
            shadowLightRoot=generated;shadowLightRefresh=Time.unscaledTime+.65f;
            shadowLocalLights.Clear();
            if(generated)generated.GetComponentsInChildren<Light>(false,shadowLocalLights);
        }

        bool ShadowOpaqueBlock(Vector3 from,Vector3 to,Transform own)
        {
            Vector3 delta=to-from;float distance=delta.magnitude;
            if(distance<.06f)return false;
            var direction=delta/distance;
            int n=Physics.RaycastNonAlloc(from+direction*.025f,direction,shadowObstacles,distance-.05f,
                1<<8,QueryTriggerInteraction.Ignore);
            if(n>=shadowObstacles.Length)return true; // never treat a saturated query as direct light
            for(int i=0;i<n;i++){
                var c=shadowObstacles[i].collider;
                if(!c||own&&c.transform.IsChildOf(own))continue;
                // Transparent containment glass transmits the visible light; its opaque
                // frame and all normal walls continue to be real blockers.
                var r=c.GetComponent<Renderer>();
                if(r&&r.sharedMaterial&&r.sharedMaterial.renderQueue>=3000)continue;
                return true;
            }
            return false;
        }
        bool PlayerCastsShadow(Light light,Vector3 from,Vector3 target)
        {
            if(!controller||!controller.enabled||!controller.gameObject.activeInHierarchy||light==flash||
                light.shadows==LightShadows.None||noclipActive)return false;
            var delta=target-from;var distance=delta.magnitude;
            if(distance<.06f)return false;
            // Direct query against the real player movement capsule. No approximate
            // screen-space dot-product, camera brightness or baked shadow texture.
            return controller.Raycast(new Ray(from,delta/distance),out var hit,distance-.035f)&&hit.distance<distance-.035f;
        }
        void AddShadowLight(Light l,Creature who,Vector3 point,bool detectPlayer,ref ShadowLightingSample result,ref int angular)
        {
            if(!l||!l.isActiveAndEnabled||l.intensity<=.001f||
                who&&l.transform.IsChildOf(who.transform)||viewArms&&l.transform.IsChildOf(viewArms))return;
            Vector3 from,toward;float raw;
            if(l.type==LightType.Directional)
            {
                // Indoor directional rendering fill isn't a physical lamp. Only the
                // real outdoor key can make directional shadows used by this mechanic.
                if(Indoor||l!=sun||l.shadows==LightShadows.None)return;
                toward=-l.transform.forward;from=point+toward*100f;raw=l.intensity;
            }
            else if(l.type==LightType.Point||l.type==LightType.Spot)
            {
                from=l.transform.position;Vector3 v=from-point;float d=v.magnitude;
                if(d<.06f||d>=l.range)return;
                toward=v/d;
                float gain=1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(l.range*.75f,l.range,d));
                float intensity=l.intensity;
                if(l.lightUnit==LightUnit.Lumen)
                    intensity/=l.type==LightType.Spot?Mathf.Max(.16f,2*Mathf.PI*(1-Mathf.Cos(l.spotAngle*.5f*Mathf.Deg2Rad))):4*Mathf.PI;
                if(l.type==LightType.Spot)
                {
                    float cos=Vector3.Dot(l.transform.forward,-toward);
                    float edge=Mathf.Cos(l.spotAngle*.5f*Mathf.Deg2Rad);
                    if(cos<=edge)return;
                    float inner=Mathf.Cos(l.innerSpotAngle*.5f*Mathf.Deg2Rad);
                    gain*=Mathf.Clamp01((cos-edge)/Mathf.Max(.015f,inner-edge));
                }
                raw=intensity*gain/Mathf.Max(.25f,d*d);
            }
            else return;
            // This is a relative fictional perception weight, not a medical exposure.
            float score=Mathf.Clamp01(raw/22f);
            if(score<.04f||ShadowOpaqueBlock(from,point,who?who.transform:null))return;
            if(detectPlayer&&PlayerCastsShadow(l,from,point)){result.PlayerShadow+=score;return;}
            result.Clear+=score;
            if(raw>result.PeakRaw){result.PeakRaw=raw;result.Peak=score;result.TowardStrongest=toward;}
            bool unique=true;
            for(int i=0;i<angular;i++)if(Vector3.Dot(shadowDirections[i],toward)>.50f){unique=false;break;}
            if(unique&&angular<shadowDirections.Length){shadowDirections[angular++]=toward;result.Directions++;}
        }
        internal ShadowLightingSample SampleShadowLights(Creature who,Vector3 point,bool detectPlayer=true)
        {
            RefreshShadowSources();ShadowLightingSample sample=default;int directions=0;
            AddShadowLight(sun,who,point,detectPlayer,ref sample,ref directions);
            AddShadowLight(flash,who,point,detectPlayer,ref sample,ref directions);
            for(int i=0;i<shadowLocalLights.Count;i++){
                var l=shadowLocalLights[i];if(!l||l==sun||l==flash||l.type==LightType.Directional)continue;
                AddShadowLight(l,who,point,detectPlayer,ref sample,ref directions);
            }
            return sample;
        }
        internal bool Shadow017Touch(Creature who)
        {
            if(!who||who.Code!="017"||!Stage5PlayerDamageAllowed||Hidden||Repel(who.Position)||rollClock>.08f||
                !Interior.Clear(who.Position,PlayerPosition))return false;
            Discover("017");Lose();return true;
        }
    }

    internal sealed partial class Creature
    {
        internal Shadow017Phase Shadow017State {get;private set;}
        internal Shadow280Phase Shadow280State {get;private set;}
        internal ShadowLightingSample ShadowLastLight {get;private set;}
        float shadowSampleAt,shadowLock,shadowBrightFor,shadowFadeLeft,shadowCooldown;
        bool shadowWarn017;
        Vector3 shadowRefuge,shadowLastPlayer,shadowAway,shadowRest;
        float shadowRestAt;
        internal bool ShadowContainmentResident {get;set;}

        void PollShadow(SectorGame game,Vector3 point,float dt)
        {
            shadowSampleAt-=dt;
            // 8 Hz and only the active entity; source list is cached by the game.
            if(shadowSampleAt>0)return;
            shadowSampleAt=.125f;
            ShadowLastLight=game.SampleShadowLights(this,point,Code=="017");
        }
        void ShadowStraight(Vector3 heading,Vector3 face,float speed,float dt,bool move)
        {
            heading=Vector3.ProjectOnPlane(heading,Vector3.up);face=Vector3.ProjectOnPlane(face,Vector3.up);
            if(face.sqrMagnitude>.001f)transform.rotation=Quaternion.Slerp(transform.rotation,Quaternion.LookRotation(face),1-Mathf.Exp(-7*dt));
            if(body.isGrounded)vertical=-1;vertical=Mathf.Max(-8,vertical-dt*15);
            body.Move((move&&heading.sqrMagnitude>.001f?heading.normalized*speed+Vector3.up*vertical:Vector3.up*vertical)*dt);
        }
        void Shadow017Tick(SectorGame game,Interior room,float dt)
        {
            if(!body||!body.enabled||!(dt>0))return;
            dt=Mathf.Min(dt,.12f);stun=Mathf.Max(0,stun-dt);
            float distance=stage5PlayerDistance=Vector3.Distance(Position,game.PlayerPosition);
            if(distance>38f){shadowLock=0;Shadow017State=Shadow017Phase.Still;return;}
            PollShadow(game,Position+Vector3.up*.43f,dt);
            if(!observed&&distance<8&&game.CanSee(Eyes,.66f)){game.LogSpecimen(Profile??SectorGame.Shadow017Profile);observed=true;}
            bool forbidden=game.Hidden||game.Repel(Position)||Forgotten;
            if(game.Erasing||Forgotten){
                if(Watching(game)){unseen=0;Forgotten=false;}
                else if(!Forgotten&&(unseen+=dt)>=2)Forgotten=true;
                forbidden|=Forgotten;
            }else unseen=0;
            if(forbidden||ShadowLastLight.Clear>=1.5f&&ShadowLastLight.Directions>=3)
            {shadowLock=0;Shadow017State=Shadow017Phase.Still;}
            // Darkness alone is not a shadow. Only an actual player-cast occlusion of
            // a real lamp/sun contribution starts the shadow entity's reaction.
            if(!forbidden&&ShadowLastLight.CastByPlayer&&distance<12f&&
                Mathf.Abs(game.PlayerPosition.y-Position.y)<1.9f)
            {
                if(Shadow017State!=Shadow017Phase.Pursuit)
                {
                    Shadow017State=Shadow017Phase.Pursuit;
                    if(RosterVisual)RosterVisual.Attack();
                    if(!shadowWarn017){game.Notice("SCP-017: ваша тень пересекла луч!");shadowWarn017=true;}
                }
                shadowLastPlayer=game.PlayerPosition;shadowLock=2.2f;
            }
            else shadowLock=Mathf.Max(0,shadowLock-dt);
            if(Shadow017State==Shadow017Phase.Pursuit&&shadowLock>0&&!forbidden)
            {
                // Persist only briefly toward the last genuine shadow caster;
                // CharacterController and all existing doors remain solid.
                bool liveContact=distance<1.04f&&Interior.Clear(Position,game.PlayerPosition);
                if(liveContact&&stun<=0&&game.Shadow017Touch(this)){Shadow017State=Shadow017Phase.Recover;shadowLock=0;return;}
                Stage5Move(room,shadowLastPlayer,5.15f,dt,true,stun>0,10f);
                return;
            }
            Shadow017State=Shadow017Phase.Still;shadowWarn017=false;
            Stage5Move(room,Home,1.05f,dt,false,stun>0||(Position-Home).sqrMagnitude<.13f);
        }

        void ShadowResetFade()
        {
            if(Code!="280"||Shadow280State!=Shadow280Phase.Fade)return;
            body.detectCollisions=true;shell.gameObject.SetActive(true);phaseHidden=false;
            Shadow280State=Shadow280Phase.Retreat;shadowFadeLeft=0;
        }
        void Shadow280Tick(SectorGame game,Interior room,float dt)
        {
            if(!body||!body.enabled||!(dt>0))return;
            dt=Mathf.Min(dt,.12f);stun=Mathf.Max(0,stun-dt);
            float distance=stage5PlayerDistance=Vector3.Distance(Position,game.PlayerPosition);
            shadowCooldown=Mathf.Max(0,shadowCooldown-dt);
            if(Shadow280State==Shadow280Phase.Fade)
            {
                shadowFadeLeft-=dt;
                if(shadowFadeLeft>0)return;
                // Physically verified refuge and a short non-attacking fade. No
                // arbitrary teleport toward the player, through locked floors or bases.
                if(room.ShadowRefugeStillSafe(this,shadowRefuge,shadowAway))
                {
                    body.enabled=false;transform.position=shadowRefuge;body.enabled=true;Physics.SyncTransforms();
                }
                body.detectCollisions=true;shell.gameObject.SetActive(true);phaseHidden=false;
                vertical=0;routeAt=0;Shadow280State=Shadow280Phase.Retreat;shadowCooldown=3.0f;
                if(RosterVisual){RosterVisual.Restore();RosterVisual.SetRetreatEyes(true);}
                return;
            }
            if(distance>40f){shadowBrightFor=0;return;}
            PollShadow(game,Position+Vector3.up*(height*.65f),dt);
            if(!observed&&distance<8&&game.CanSee(Eyes,.66f)){if(Profile!=null)game.LogSpecimen(Profile);else game.Discover(Code);observed=true;}
            bool forbidden=game.Hidden||game.Repel(Position)||Forgotten;
            if(game.Erasing||Forgotten){
                if(Watching(game)){unseen=0;Forgotten=false;}
                else if(!Forgotten&&(unseen+=dt)>=2)Forgotten=true;
                forbidden|=Forgotten;
            }else unseen=0;
            attackTimer=Mathf.Max(0,attackTimer-dt);
            if(ShadowLastLight.Lit)
            {
                Shadow280State=Shadow280Phase.Retreat;attackTimer=Mathf.Max(attackTimer,.82f);
                if(RosterVisual)RosterVisual.SetRetreatEyes(true);
                var toward=ShadowLastLight.TowardStrongest;
                var away=-Vector3.ProjectOnPlane(toward,Vector3.up);
                if(away.sqrMagnitude<.002f)away=Vector3.ProjectOnPlane(Position-game.PlayerPosition,Vector3.up);
                if(away.sqrMagnitude<.002f)away=-transform.forward;
                if(ShadowLastLight.Saturated)shadowBrightFor+=dt;else shadowBrightFor=Mathf.Max(0,shadowBrightFor-dt*2f);
                if(shadowBrightFor>.85f&&shadowCooldown<=0&&room.TryShadowRefuge(this,away,out var available))
                {
                    shadowRefuge=available;shadowAway=away.normalized;shadowBrightFor=0;
                    if(room.ShadowCanFadeVisually)
                    {
                        Shadow280State=Shadow280Phase.Fade;shadowFadeLeft=.35f;
                        phaseHidden=true;shell.gameObject.SetActive(false);body.detectCollisions=false;
                    }
                    else
                    {
                        // Surface/faction projections must not become permanently invisible
                        // if their controller is disabled by a capture while hidden.
                        body.enabled=false;transform.position=shadowRefuge;body.enabled=true;Physics.SyncTransforms();
                        Shadow280State=Shadow280Phase.Retreat;shadowCooldown=3f;routeAt=0;vertical=0;
                    }
                    return;
                }
                if(RosterVisual)RosterVisual.Motion(stun<=0,false,false,.92f,distance);
                ShadowStraight(away,toward,.92f,dt,stun<=0);
                return; // illumination defends; it does not inflict generic HP damage
            }
            shadowBrightFor=Mathf.Max(0,shadowBrightFor-dt*2);
            if(RosterVisual)RosterVisual.SetRetreatEyes(false);
            Vector3 player=game.PlayerPosition;
            bool hunt=!forbidden&&distance<14&&Mathf.Abs(Position.y-player.y)<1.4f&&Interior.Clear(Position,player);
            if(hunt&&distance<1.45f&&attackTimer<=0&&stun<=0)
            {
                if(RosterVisual)RosterVisual.Attack();
                if(game.Stage5PlayerDamageAllowed)game.CreatureAttack("280",Profile!=null?Mathf.Clamp(Profile.damage*2.15f,4f,75f):19f,Position);
                attackTimer=1.35f;
            }
            Shadow280State=hunt?Shadow280Phase.Hunt:Shadow280Phase.DarkIdle;
            shadowRestAt-=dt;
            if(!hunt&&shadowRestAt<=0){shadowRestAt=1.1f;shadowRest=room.ShadowWallRest(this);}
            var goal=hunt?player:!forbidden&&InvestigatingVoice?LastHeardVoice:shadowRestAt>0?shadowRest:Home;
            Stage5Move(room,goal,hunt?3.7f:.72f,dt,hunt,stun>0||hunt&&distance<1.1f||!hunt&&(Position-goal).sqrMagnitude<.13f);
        }
    }

    internal sealed partial class Interior
    {
        internal Transform Bay017 {get;private set;}
        internal Creature Resident017 {get;private set;}
        internal Light[] Shadow017Lamps {get;private set;}
        Transform shadowCageGate;
        bool shadowCageBreached;
        readonly Collider[] shadowLandingHits=new Collider[24];
        internal bool ShadowCanFadeVisually=>kind!=Location.Zone;

        // Free east-side survey space on B2, between the existing supply suite
        // (z 52) and 106's outer shell (z 134), opposite the 106 control suite.
        // No changes to previous suites, RT IDs, doors, quests or tile selection.
        void FitB2ShadowCell(Transform campus)
        {
            Bay017=Suite(campus,"017  /  ТЕНЬ",34,83,6.6f,6.6f,4.0f,art.Concrete,1.82f);
            var cage=Node(Bay017,"017 | acrylic cell",0,0,0);
            var glass=art.LabGlass(0);
            // Small suspended acrylic cell with genuine side/roof/floor colliders.
            Part(cage,"017 | glass floor",0,.48f,0,.62f,.065f,.62f,glass,true);
            Part(cage,"017 | glass roof",0,1.49f,0,.62f,.065f,.62f,glass,true);
            foreach(int s in new[]{-1,1})
                Part(cage,"017 | glass side",s*.31f,.985f,0,.024f,1.01f,.64f,glass,true);
            Part(cage,"017 | glass rear",0,.985f,.31f,.62f,1.01f,.024f,glass,true);
            shadowCageGate=Part(cage,"017 | acrylic sliding front",0,.985f,-.31f,.62f,1.01f,.024f,glass,true).transform;
            // Thin visible suspension rails; avoid putting an opaque floor under the light.
            foreach(int s in new[]{-1,1})
                Part(cage,"017 | suspension",s*.39f,.48f,0,.035f,.055f,.68f,art.Metal);
            Resident017=Creature.Create(art,cage,new Vector3(0,.52f,0),"017",SectorGame.Shadow017Profile);
            Resident017.ShadowContainmentResident=true;Creatures.Add(Resident017);
            Shadow017Lamps=new Light[6];
            Vector3[] pos={new Vector3(-2.66f,1.15f,0),new Vector3(2.66f,1.15f,0),
                new Vector3(0,1.15f,-2.66f),new Vector3(0,1.15f,2.66f),new Vector3(0,3.54f,0),new Vector3(0,.15f,0)};
            for(int i=0;i<pos.Length;i++){
                var lampObj=Node(Bay017,"017 | real arc spotlight "+i,pos[i].x,pos[i].y,pos[i].z);
                var l=lampObj.gameObject.AddComponent<Light>();l.type=LightType.Spot;
                HdrpWorldLighting.InitPunctual(l);l.lightUnit=LightUnit.Candela;l.intensity=2400f;
                l.range=6.3f;l.spotAngle=31f;l.innerSpotAngle=24f;l.color=new Color(.91f,.96f,1f);l.shadows=LightShadows.Soft;
                lampObj.LookAt(Bay017.TransformPoint(new Vector3(0,.99f,0)));
                var hd=l.GetComponent<HDAdditionalLightData>();if(hd){hd.includeForRayTracing=true;hd.volumetricDimmer=.12f;}
                Shadow017Lamps[i]=l;
            }
            Caption(Bay017,"НЕ ПЕРЕКРЫВАЙТЕ СВЕТ",0,2.57f,-3.18f,.075f);
            var lens=Node(Bay017,"017 | camera lens",-1.92f,2.83f,-1.92f);
            lens.LookAt(Resident017.Eyes);Feeds.Add(new SecurityFeed("017 | light containment",lens));
            game.Attach(Bay017,new Vector3(1.02f,1.23f,-3.16f),"SCP-017: контроль световых дуг",
                ActionKind.ContainmentStation,key+"/protocol/017","017");
        }
        internal void ShadowCellPower(bool hasPower)
        {
            if(Shadow017Lamps==null)return;
            // Local emergency rear lamp remains real and active on a general blackout.
            // A compromised cell's acrylic front slides open once, not a hidden bypass.
            for(int i=0;i<Shadow017Lamps.Length;i++)if(Shadow017Lamps[i]&&Shadow017Lamps[i].enabled!=(hasPower||i==3))Shadow017Lamps[i].enabled=hasPower||i==3;
            if(!hasPower&&!shadowCageBreached&&shadowCageGate){
                shadowCageBreached=true;
                shadowCageGate.localPosition+=Vector3.up*1.10f;
                Physics.SyncTransforms();
            }
        }
        internal Vector3 ShadowWallRest(Creature who)
        {
            if(!who)return Vector3.zero;
            Vector3 best=who.Home;float nearest=3.0f;
            Vector3 from=who.Position+Vector3.up*.80f;
            for(int i=0;i<4;i++){
                var dir=Quaternion.Euler(0,i*90,0)*Vector3.forward;
                if(!Physics.Raycast(from,dir,out var wall,nearest,1<<8,QueryTriggerInteraction.Ignore))continue;
                if(Mathf.Abs(wall.normal.y)>.25f)continue;
                if(wall.distance<.68f)return who.Position;
                nearest=wall.distance;best=who.Position+dir*(nearest-.56f);
            }
            return best;
        }
        internal bool ShadowRefugeStillSafe(Creature who,Vector3 point,Vector3 away)
        {
            if(!who||!who.gameObject.activeInHierarchy||Vector3.Distance(point,game.PlayerPosition)<Vector3.Distance(who.Position,game.PlayerPosition)+.35f||
                Vector3.Dot(Vector3.ProjectOnPlane(point-who.Position,Vector3.up),away)<.45f||Mathf.Abs(point.y-who.Position.y)>.48f||
                !Clear(who.Position,point))return false;
            var c=who.GetComponent<CharacterController>();if(!c)return false;
            float radius=c.radius+.025f;
            int n=Physics.OverlapCapsuleNonAlloc(point+Vector3.up*radius,point+Vector3.up*Mathf.Max(radius,c.height-radius),
                radius,shadowLandingHits,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(n>=shadowLandingHits.Length)return false;
            for(int i=0;i<n;i++)if(shadowLandingHits[i]&&!shadowLandingHits[i].transform.IsChildOf(who.transform))return false;
            var sample=game.SampleShadowLights(who,point+Vector3.up*(c.height*.65f),false);
            return sample.Clear<.22f;
        }
        internal bool TryShadowRefuge(Creature who,Vector3 away,out Vector3 point)
        {
            point=default;away=Vector3.ProjectOnPlane(away,Vector3.up).normalized;
            if(!who||away.sqrMagnitude<.01f)return false;
            // Only a handful of nearby deterministic candidates on existing loaded floor.
            for(int i=0;i<9;i++){
                float angle=(i%3-1)*38f;float reach=2.25f+(i/3)*1.24f;
                Vector3 guess=who.Position+Quaternion.Euler(0,angle,0)*away*reach;
                if(!Physics.Raycast(guess+Vector3.up*.75f,Vector3.down,out var h,1.4f,1<<8,QueryTriggerInteraction.Ignore)||
                    h.normal.y<.72f||Mathf.Abs(h.point.y-who.Position.y)>.4f||
                    kind!=Location.Zone&&!h.collider.transform.IsChildOf(root))continue;
                var at=h.point+Vector3.up*.06f;
                if(ShadowRefugeStillSafe(who,at,away)){point=at;return true;}
            }
            return false;
        }
    }
}
