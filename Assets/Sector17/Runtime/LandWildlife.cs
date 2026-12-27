using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal enum WildlifeSpecies { RoeDeer, RedDeer, Boar, Wolf, Fox, Hare, Sheep, Pig, Cow, Goat, Chicken }
    internal enum WildlifeMood { Idle, Forage, Walk, Alert, Flee }
    internal struct WildlifeHome
    {
        internal Vector2 Center,FarmAnchor;
        internal bool Domestic;
        internal string FarmKind;
        internal WildlifeSpecies Species;
        internal int Count;
        internal uint Key;
    }
    internal sealed class WildlifeAnimal
    {
        internal Transform Root;
        internal WildlifeRig Rig;
        internal ChickenFieldRig ChickenRig;
        internal int Morph;
        internal bool Summoned;
        internal float Health,Size,CallAt;
        internal void Pose(){if(ChickenRig!=null)ChickenRig.Pose(Mood,Phase,Speed);else Rig.Pose(Mood,Phase,Speed);}
        internal WildlifeMood Mood;
        internal WildlifeSpecies Species;
        internal Vector3 Home,Target,Threat;
        internal uint Group, RandomState;
        internal float StateTime, Phase, Speed, Sense, SafeTime, PlanTime;
        internal Vector3 Route;
        internal float Next()
        {
            unchecked { RandomState=1664525u*RandomState+1013904223u; }
            return (RandomState>>8)/16777216f;
        }
    }

    internal sealed partial class ZoneWorld
    {
        internal const int MaxNaturalFauna=20, MaxSummonedLandFauna=8, MaxLandFauna=MaxNaturalFauna+MaxSummonedLandFauna;
        bool NaturalFaunaFull=>landAnimals.Count>=MaxNaturalFauna&&landAnimals.Count-SummonedLandCount>=MaxNaturalFauna;
        internal const float FaunaDistrictSize=64;
        internal Transform WildlifeSurfaceRoot=>root;
        internal IReadOnlyList<WildlifeAnimal> LandFauna=>landAnimals;
        readonly List<WildlifeAnimal> landAnimals=new List<WildlifeAnimal>(MaxLandFauna);
        readonly Dictionary<Vector2Int,WildlifeHome> faunaPlans=new Dictionary<Vector2Int,WildlifeHome>(64);
        readonly Dictionary<uint,Vector2> residentHomes=new Dictionary<uint,Vector2>(20);
        readonly List<uint> expiredFauna=new List<uint>(20);
        bool hasStarterPlan,validStarter;
        WildlifeHome starterHerd;
        Transform faunaRoot;
        float nextSurvey,altitudeClock;
        bool belowSurface;
        Vector3 lastObserver=new Vector3(999999,999999,999999);
        static Vector2 FlatFauna(Vector3 p)=>new Vector2(p.x,p.z);
        static Vector3 RaisedFauna(Vector2 p,float y)=>new Vector3(p.x,y,p.y);
        float FaunaRoll(int x,int z,int salt)=>(WorldLayout.Hash(seed,x,z,salt)>>8)/16777216f;
        static Vector2 FaunaUnit(float angle)=>new Vector2(Mathf.Sin(angle),Mathf.Cos(angle));

        // Use the very triangles the player walks on. Loaded chunks have these samples in memory.
        float FaunaHeight(Vector2 p)
        {
            var c=new Vector2Int(Mathf.FloorToInt(p.x/Size),Mathf.FloorToInt(p.y/Size));
            if(chunks.TryGetValue(c,out var chunk)&&chunk.Samples!=null){
                float fx=(p.x-c.x*Size)*Grid/Size, fz=(p.y-c.y*Size)*Grid/Size;
                int x=Mathf.Clamp(Mathf.FloorToInt(fx),0,Grid-1),z=Mathf.Clamp(Mathf.FloorToInt(fz),0,Grid-1);
                int i=z*(Grid+1)+x; float u=fx-x,v=fz-z;
                var s=chunk.Samples;float b=s[i+1].y,cc=s[i+Grid+1].y;
                return u+v<=1?s[i].y*(1-u-v)+b*u+cc*v:s[i+Grid+2].y*(u+v-1)+cc*(1-u)+b*(1-v);
            }
            return Ground(p.x,p.y);
        }

        // Terrain & plan only: deterministic regardless of Unity Physics or load order.
        internal bool FaunaGround(Vector2 p,out float h)
        {
            h=0;
            if(WorldBounds.Enabled(WorldLayoutVersion)&&!WorldBounds.Contains(p,2f))return false;
            var cell=new Vector2Int(Mathf.FloorToInt(p.x/Size),Mathf.FloorToInt(p.y/Size));
            if(cell==Vector2Int.zero)return false; // expedition post
            if(IsSketch){
                Sketch.Sample(p,out float w,out float r,out float t);
                if(w> -2.5f||r> -1.6f||t> -2.3f||SketchOccupied(p)||
                   TerrainVersion>=3&&SketchUrbanObstacle(p,1.3f)||MetroAvailable&&MetroEntranceReserved(p,1.6f))return false;
            }else if(WorldLayout.Site(seed,cell.x,cell.y)!=SiteKind.None)return false;
            h=FaunaHeight(p);
            if(IsSketch && h<SketchRegion.WaterLevel+.22f)return false;
            const float stride=1.5f;
            float dx=FaunaHeight(p+new Vector2(stride,0))-h, dz=FaunaHeight(p+new Vector2(0,stride))-h;
            return dx*dx+dz*dz<1.24f; // approximately 37 degrees
        }

        internal bool TryStarterFaunaHome(out WildlifeHome home)
        {
            if(!hasStarterPlan){
                hasStarterPlan=true;
                var start=new Vector2(24,12); // initial heading is +Z
                float side=FaunaRoll(0,0,71401)<.5f?-1:1;
                for(int i=0;i<80;i++){
                    float a=side*(i%2==0?1:-1)*(.18f+FaunaRoll(i,0,71402)*1.12f);
                    if(i>=48)a=FaunaRoll(i,0,71407)*Mathf.PI*2;
                    var p=start+FaunaUnit(a)*(39+FaunaRoll(i,0,71403)*(i<40?18:32));
                    if(!FaunaGround(p,out _))continue;
                    starterHerd=new WildlifeHome{Center=p,Species=WildlifeSpecies.RoeDeer,Count=2,Key=WorldLayout.Hash(seed,0,0,71404)};
                    validStarter=true;break;
                }
            }
            home=starterHerd;return validStarter;
        }

        internal bool TryFaunaHome(Vector2Int district,out WildlifeHome home)
        {
            if(faunaPlans.TryGetValue(district,out home))return home.Count>0;
            int x=district.x,z=district.y;
            bool farm=TryFarmFaunaHome(district,out home);
            if(!farm&&FaunaRoll(x,z,71500)<.79f){
                for(int i=0;i<3;i++){
                    var p=new Vector2((x+.16f+.68f*FaunaRoll(x,z,71502+i*2))*FaunaDistrictSize,
                                      (z+.16f+.68f*FaunaRoll(x,z,71503+i*2))*FaunaDistrictSize);
                    if((p-new Vector2(24,12)).sqrMagnitude<35*35||!FaunaGround(p,out _))continue;
                    float trees=IsSketch?Mathf.Max(Sketch.Forest(p),Sketch.BiomeWeights(p).x*.82f):Noise(p.x,p.y,.006f,43);
                    float high=IsSketch?Sketch.Mountain(p):.2f;
                    float roe=.12f+.21f*(1-Mathf.Abs(trees-.46f)), red=.08f+.16f*trees+.12f*high;
                    float boar=.08f+.32f*trees, wolf=.037f+.075f*trees+.032f*high, fox=.17f, hare=.08f+.37f*(1-trees);
                    float r=FaunaRoll(x,z,71512)*(roe+red+boar+wolf+fox+hare);
                    WildlifeSpecies species=r<roe?WildlifeSpecies.RoeDeer:(r-=roe)<red?WildlifeSpecies.RedDeer:(r-=red)<boar?WildlifeSpecies.Boar:
                        (r-=boar)<wolf?WildlifeSpecies.Wolf:(r-=wolf)<fox?WildlifeSpecies.Fox:WildlifeSpecies.Hare;
                    int extra=(int)(3*FaunaRoll(x,z,71513));
                    int count=species==WildlifeSpecies.RedDeer||species==WildlifeSpecies.Boar?2+extra:
                        species==WildlifeSpecies.Wolf?2+extra%2:species==WildlifeSpecies.RoeDeer?1+extra%2:1;
                    home=new WildlifeHome{Center=p,Species=species,Count=count,Key=WorldLayout.Hash(seed,x,z,71511)};
                    break;
                }
            }
            if(faunaPlans.Count>144)faunaPlans.Clear();
            faunaPlans[district]=home;
            return home.Count>0;
        }

        static float FaunaSize(WildlifeSpecies s)=>Livestock(s)?DomesticSize(s):s==WildlifeSpecies.Hare?.14f:s==WildlifeSpecies.Fox?.22f:s==WildlifeSpecies.RedDeer?.43f:.33f;
        bool FaunaLoaded(Vector2 p)=>chunks.ContainsKey(new Vector2Int(Mathf.FloorToInt(p.x/Size),Mathf.FloorToInt(p.y/Size)));
        bool SpawnFree(Vector2 p,float y,float radius){
            if(!FaunaLoaded(p)||LoadedWildernessReserved(p,radius+1))return false;
            var pos=RaisedFauna(p,y);
            return !Physics.CheckCapsule(pos+Vector3.up*(radius+.18f),pos+Vector3.up*(radius*2+.22f),radius,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
        }
        WildlifeAnimal CreateFieldAnimal(WildlifeHome h,Vector3 pos,int i,int created,int forcedMorph=-1)
        {
            if(!faunaRoot)faunaRoot=IndustrialArt.Group(root,"Wildlife • surface",Vector3.zero);
            var t=IndustrialArt.Group(faunaRoot,"Wildlife / "+h.Species,Vector3.zero);
            t.position=pos;t.rotation=Quaternion.Euler(0,360*FaunaRoll(unchecked((int)h.Key),i,71700),0);
            var n=new WildlifeAnimal{Root=t,Species=h.Species,Group=h.Key,Home=RaisedFauna(h.Center,pos.y),Target=pos,
                RandomState=WorldLayout.Hash(seed,unchecked((int)h.Key),i,71702)};
            float age=FaunaRoll(unchecked((int)h.Key),i,71705);
            n.Size=created>0 && forcedMorph<0 && age<.27f?.66f+age*.35f:.89f+age*.23f;
            n.Health=(h.Species==WildlifeSpecies.Hare||h.Species==WildlifeSpecies.Chicken?19:52)*n.Size*n.Size;
            var visual=IndustrialArt.Group(t,"Силуэт животного",Vector3.zero);
            visual.localScale=Vector3.one*n.Size;
            var hitbox=t.gameObject.AddComponent<WildlifeHitbox>();
            hitbox.Animal=n;
            int variant=unchecked((int)n.RandomState)&int.MaxValue;
            if(h.Species==WildlifeSpecies.Chicken){
                n.Morph=forcedMorph>=0?forcedMorph:created==0?0:1+(created-1)%3;variant=(variant&~3)|n.Morph;
                n.ChickenRig=ChickenFieldRig.Build(visual,art,variant);
            }else{
                if(h.Species==WildlifeSpecies.Sheep){n.Morph=forcedMorph>=0?forcedMorph:created==0?0:1+(created-1)%2;variant=(variant%2147483600)/3*3+n.Morph;}
                else n.Morph=variant%3;
                n.Rig=WildlifeRig.Build(visual,art,h.Species,variant);
            }
            n.Phase=n.Next()*62;n.CallAt=Time.time+3+n.Phase*.26f;n.StateTime=1.2f+n.Next()*2.2f;
            n.Mood=n.Next()<.82f?WildlifeMood.Forage:WildlifeMood.Idle;
            n.Sense=n.Next()*.27f;
            n.Pose();
            if(n.ChickenRig!=null)hitbox.Fit(.38f*n.Size,.25f*n.Size,.15f*n.Size,.155f*n.Size,null);
            else n.Rig.FitBody(hitbox);
            landAnimals.Add(n);return n;
        }
        void PopulateHome(WildlifeHome h,Vector3 observer)
        {
            float d=(h.Center-FlatFauna(observer)).sqrMagnitude;
            if(d>93*93||d<14*14||NaturalFaunaFull||residentHomes.ContainsKey(h.Key))return;
            int created=0;
            for(int i=0;i<h.Count&&!NaturalFaunaFull;i++){
                for(int probe=0;probe<6;probe++){
                    float a=FaunaRoll(unchecked((int)h.Key),i,71710+probe)*Mathf.PI*2;
                    float spread=h.Species==WildlifeSpecies.Chicken?.51f:1;
                    Vector2 p=h.Center+FaunaUnit(a)*(i==0&&probe==0?0:(2.9f+probe*.69f+i*1.65f)*spread);
                    if((p-FlatFauna(observer)).sqrMagnitude<12*12||!FaunaLoaded(p)||!FaunaGround(p,out float y)||!SpawnFree(p,y,FaunaSize(h.Species)))continue;
                    var pos=RaisedFauna(p,y);bool free=true;
                    foreach(var existing in landAnimals){float gap=h.Species==WildlifeSpecies.Chicken&&existing.Species==h.Species?1.27f:3.1f;
                        if((existing.Root.position-pos).sqrMagnitude<gap*gap){free=false;break;}}
                    if(!free)continue;
                    CreateFieldAnimal(h,pos,i,created);created++;break;
                }
            }
            if(created>0)residentHomes.Add(h.Key,h.Center);
        }
        void StreamFauna(Vector3 observer)
        {
            Vector2 o=FlatFauna(observer);
            expiredFauna.Clear();
            foreach(var pair in residentHomes)if((pair.Value-o).sqrMagnitude>131*131)expiredFauna.Add(pair.Key);
            foreach(uint k in expiredFauna)residentHomes.Remove(k);
            for(int i=landAnimals.Count-1;i>=0;i--){
                var n=landAnimals[i];
                if((n.Summoned||residentHomes.ContainsKey(n.Group))&&(FlatFauna(n.Root.position)-o).sqrMagnitude<143*143)continue;
                n.Root.gameObject.SetActive(false); Object.Destroy(n.Root.gameObject); landAnimals.RemoveAt(i);
            }
            int before=landAnimals.Count;
            if((o-new Vector2(24,12)).sqrMagnitude<134*134&&TryStarterFaunaHome(out var starter))PopulateHome(starter,observer);
            var cell=new Vector2Int(Mathf.FloorToInt(o.x/FaunaDistrictSize),Mathf.FloorToInt(o.y/FaunaDistrictSize));
            for(int ring=0;ring<=2&&!NaturalFaunaFull;ring++){
                for(int z=-ring;z<=ring;z++)for(int x=-ring;x<=ring;x++){
                    if(Mathf.Max(Mathf.Abs(x),Mathf.Abs(z))!=ring)continue;
                    var district=cell+new Vector2Int(x,z);
                    // Skip district entirely if the square cannot intersect our stream radius.
                    var lo=(Vector2)district*FaunaDistrictSize;
                    var closest=new Vector2(Mathf.Clamp(o.x,lo.x,lo.x+FaunaDistrictSize),Mathf.Clamp(o.y,lo.y,lo.y+FaunaDistrictSize));
                    if((closest-o).sqrMagnitude>93*93)continue;
                    if(TryFaunaHome(district,out var h))PopulateHome(h,observer);
                    if(landAnimals.Count-before>=4)return;
                }
            }
        }

        internal void TickLandFauna(Vector3 observer,float dt)
        {
            if(dt<=0)return; dt=Mathf.Min(.12f,dt);
            bool relocated=(observer-lastObserver).sqrMagnitude>30*30;
            if((altitudeClock-=dt)<=0||relocated){
                altitudeClock=.43f;
                float above=observer.y-FaunaHeight(FlatFauna(observer));
                belowSurface=above< -4.5f||above>160||InMetroBore(observer);
                if(faunaRoot&&faunaRoot.gameObject.activeSelf==belowSurface)faunaRoot.gameObject.SetActive(!belowSurface);
            }
            if(belowSurface){lastObserver=observer;nextSurvey=0;return;}
            if((nextSurvey-=dt)<=0||relocated){StreamFauna(observer);lastObserver=observer;nextSurvey=.77f;}
            for(int i=0;i<landAnimals.Count;i++)ActFauna(landAnimals[i],observer,dt);
        }
        static float AlarmRange(WildlifeSpecies s)=>Livestock(s)?DomesticAlarm(s):s==WildlifeSpecies.Hare?12:s==WildlifeSpecies.Boar?14:s==WildlifeSpecies.Wolf?27:s==WildlifeSpecies.Fox?19:24;
        static float SprintMps(WildlifeSpecies s)=>Livestock(s)?DomesticSprint(s):s==WildlifeSpecies.Boar?4.7f:s==WildlifeSpecies.Fox?5.7f:s==WildlifeSpecies.Hare?6.6f:s==WildlifeSpecies.Wolf?7.2f:7.8f;
        void SetMood(WildlifeAnimal n,WildlifeMood mood,float seconds){
            n.Mood=mood;n.StateTime=seconds;n.PlanTime=0;
        }
        void TakeFlight(WildlifeAnimal n, Vector3 threat)
        {
            n.Threat=threat;n.SafeTime=2.2f+n.Next()*1.7f;
            if(n.Mood!=WildlifeMood.Flee)SetMood(n,WildlifeMood.Flee,4+n.Next()*2);
        }
        void ActFauna(WildlifeAnimal n,Vector3 observer,float dt)
        {
            if(n.Health<=0)return;
            var pos=n.Root.position;
            if(game!=null && (pos-observer).sqrMagnitude<17*17 && Time.time>=n.CallAt){
                n.CallAt=Time.time+9+Mathf.Repeat(n.Phase*7,12);
                if(n.Mood!=WildlifeMood.Flee)game.AnimalCall(n,false);
            }
            n.StateTime-=dt;n.SafeTime-=dt;n.Phase+=dt;
            // Faster animals notice moving players earlier, but these are wild animals, not hostile NPCs.
            if((n.Sense-=dt)<=0){
                n.Sense=.24f+n.Next()*.14f;
                float alarm=AlarmRange(n.Species)*(game!=null&&game.Running?1.19f:1f);
                Vector3 danger=observer;float dist=(pos-observer).sqrMagnitude;
                bool socialPanic=false, predator=false;
                foreach(var other in landAnimals){
                    if(other==n||other.Health<=0)continue;
                    // Relationships suffice to reject unrelated animals before crossing into Unity's Transform API.
                    // Preserve list order and the social-panic update before evaluating a predator.
                    bool social=other.Group==n.Group&&other.Mood==WildlifeMood.Flee&&n.Mood!=WildlifeMood.Flee;
                    float predatorRangeSq=n.Species!=WildlifeSpecies.Wolf&&n.Species!=WildlifeSpecies.Boar&&other.Species==WildlifeSpecies.Wolf?16*16:
                        n.Species==WildlifeSpecies.Chicken&&other.Species==WildlifeSpecies.Fox?10*10:0;
                    if(!social&&predatorRangeSq==0)continue;
                    var otherPos=other.Root.position;
                    float near=(otherPos-pos).sqrMagnitude;
                    if(social&&near<9*9&&(other.Threat-pos).sqrMagnitude<(alarm+5)*(alarm+5)){
                        danger=other.Threat;dist=(danger-pos).sqrMagnitude;socialPanic=true;
                    }
                    if(near<predatorRangeSq&&near<dist){
                        danger=otherPos;dist=near;predator=true;alarm=Mathf.Max(alarm,other.Species==WildlifeSpecies.Fox?10:16);
                    }
                }
                if(game!=null && game.NearFlame(pos,10,out var blaze)){
                    danger=blaze;socialPanic=true;
                }
                if(!socialPanic && !predator && game!=null && game.Sneaking)
                {
                    var toward=observer-pos;
                    bool seen=Vector3.Dot(n.Root.forward,toward.normalized)>.48f &&
                        !Physics.Linecast(pos+Vector3.up*.71f,observer+Vector3.up*.69f,1<<8,QueryTriggerInteraction.Ignore);
                    if(seen && dist<alarm*alarm*.48f)
                    {
                        StartleHerd(n,observer);
                        return;
                    }
                    dist=float.PositiveInfinity;
                }
                if(dist<alarm*alarm||socialPanic){
                    n.Threat=danger;
                    bool wary=!Livestock(n.Species)||predator||game!=null&&game.Running;
                    // A quiet observer can watch farm animals graze; close pressure or a predator scatters the group.
                    if(dist<alarm*alarm*.32f||socialPanic||n.Mood==WildlifeMood.Flee||wary&&n.Mood==WildlifeMood.Alert&&n.StateTime<=0)TakeFlight(n,danger);
                    else if(n.Mood!=WildlifeMood.Alert)SetMood(n,WildlifeMood.Alert,n.Species==WildlifeSpecies.Boar?1.35f:.48f+n.Next()*.55f);
                } else if(n.Mood==WildlifeMood.Alert&&n.StateTime<=0)SetMood(n,WildlifeMood.Idle,.9f);
            }
            if(n.Mood==WildlifeMood.Flee&&n.SafeTime<=0)SetMood(n,WildlifeMood.Alert,1.4f);
            if(n.StateTime<=0&&n.Mood!=WildlifeMood.Alert&&n.Mood!=WildlifeMood.Flee){
                if(n.Mood!=WildlifeMood.Walk&&(n.Next()<.68f||(pos-n.Home).sqrMagnitude>17*17)){
                    Vector3 center=n.Home;
                    if(Livestock(n.Species)||n.Species==WildlifeSpecies.Wolf||n.Species==WildlifeSpecies.Boar||n.Species==WildlifeSpecies.RedDeer){
                        foreach(var k in landAnimals)if(k!=n&&k.Group==n.Group&&(k.Root.position-n.Home).sqrMagnitude<22*22){center=Vector3.Lerp(n.Home,k.Root.position,.52f);break;}
                    }
                    float a=n.Next()*Mathf.PI*2, range=n.Species==WildlifeSpecies.Chicken?1.5f+n.Next()*4.4f:2.5f+n.Next()*(Livestock(n.Species)?7.4f:10);
                    n.Target=center+RaisedFauna(FaunaUnit(a)*range,0);
                    SetMood(n,WildlifeMood.Walk,3.8f+n.Next()*5.6f);
                }else SetMood(n,n.Next()<.70f?WildlifeMood.Forage:WildlifeMood.Idle,1.8f+n.Next()*5.3f);
            }
            bool moving=n.Mood==WildlifeMood.Walk||n.Mood==WildlifeMood.Flee;
            float targetSpeed=moving?(n.Mood==WildlifeMood.Flee?SprintMps(n.Species):Livestock(n.Species)?DomesticWalk(n.Species):n.Species==WildlifeSpecies.Hare?.96f:n.Species==WildlifeSpecies.Fox?1.13f:1.04f):0;
            if(moving){
                if((n.PlanTime-=dt)<=0){
                    var desired=n.Mood==WildlifeMood.Flee?pos-n.Threat:n.Target-pos; desired.y=0;
                    if(n.Mood==WildlifeMood.Walk&&desired.sqrMagnitude<1.65f){SetMood(n,WildlifeMood.Forage,1.9f+n.Next()*3);targetSpeed=0;n.Route=Vector3.zero;}
                    else {
                        if(desired.sqrMagnitude<.01f)desired=n.Root.forward;
                        desired.Normalize();
                        Vector3 repel=Vector3.zero;float radius=FaunaSize(n.Species)*3.2f+.55f;
                        foreach(var other in landAnimals)if(other!=n){var delta=pos-other.Root.position;delta.y=0;float ds=delta.sqrMagnitude;if(ds>.001f&&ds<radius*radius)repel+=delta.normalized*(1-Mathf.Sqrt(ds)/radius);}
                        n.Route=SelectFaunaDirection(n,pos,(desired+repel*1.35f).normalized,targetSpeed);
                        n.PlanTime=.22f+n.Next()*.09f;
                        if(n.Route.sqrMagnitude<.01f&&n.Mood==WildlifeMood.Walk)SetMood(n,WildlifeMood.Idle,1.1f);
                    }
                }
                if(n.Route.sqrMagnitude>.01f){
                    // Predictive steering decides the traversable path; face it without foot sliding through corners.
                    var turn=Quaternion.LookRotation(n.Route);
                    n.Root.rotation=Quaternion.RotateTowards(n.Root.rotation,turn,(n.Mood==WildlifeMood.Flee?390:205)*dt);
                    float alignment=Mathf.Max(0,Vector3.Dot(n.Root.forward,n.Route));
                    n.Speed=Mathf.MoveTowards(n.Speed,targetSpeed*alignment,dt*(n.Mood==WildlifeMood.Flee?17:5));
                    var next=pos+n.Route*n.Speed*dt;next.y=FaunaHeight(FlatFauna(next));n.Root.position=next;
                }else n.Speed=0;
            }else{
                n.Speed=0;n.Route=Vector3.zero;
                if(n.Mood==WildlifeMood.Alert){var d=n.Threat-pos;d.y=0;if(d.sqrMagnitude>.1f)n.Root.rotation=Quaternion.RotateTowards(n.Root.rotation,Quaternion.LookRotation(d),140*dt);}
            }
            n.Pose();
        }

        internal void StartleHerd(WildlifeAnimal animal,Vector3 source)
        {
            foreach(var member in landAnimals)
                if(member.Health>0 && member.Group==animal.Group && (member.Root.position-animal.Root.position).sqrMagnitude<35*35)
                    TakeFlight(member,source);
        }

        internal void FinishHarvest(WildlifeAnimal animal)
        {
            landAnimals.Remove(animal);
            animal.Root.gameObject.SetActive(false);
            Object.Destroy(animal.Root.gameObject);
        }
        static readonly float[] FaunaTurns={0,27,-27,55,-55,84,-84,118,-118,160};
        Vector3 SelectFaunaDirection(WildlifeAnimal n,Vector3 pos,Vector3 wish,float speed)
        {
            float sign=(n.Group&1)==0?1:-1;
            float look=Mathf.Max(1.35f,speed*.46f+.45f),rad=FaunaSize(n.Species);
            foreach(float a in FaunaTurns){
                var dir=Quaternion.Euler(0,a*sign,0)*wish;
                var probe=FlatFauna(pos+dir*look);
                if(!FaunaLoaded(probe)||!FieldAnimalGround(probe,n.Summoned,out float y)||Mathf.Abs(y-pos.y)>look*.7f||LoadedWildernessReserved(probe,rad+.4f))continue;
                Vector3 off=Vector3.up*(rad+.36f);
                var steer=(dir*look+Vector3.up*(y-pos.y)).normalized;
                if(Physics.SphereCast(pos+off,rad,steer,out _,look+.24f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                return dir;
            }
            return Vector3.zero;
        }
    }
}
