using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    /// <summary>Non-trigger local-space building coverage. Each streamed building registers once, never a source per room.</summary>
    public sealed class BuildingInteriorAudio : MonoBehaviour
    {
        internal static readonly List<BuildingInteriorAudio> Active=new List<BuildingInteriorAudio>(256);
        [SerializeField] Bounds bounds;
        [SerializeField] bool wooden,metallic;
        int[,] cells;float x,z,cw,cd,h;
        internal bool Wooden=>wooden;
        internal bool Metallic=>metallic;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetRegistry()=>Active.Clear();
        void OnEnable(){if(!Active.Contains(this))Active.Add(this);}
        void OnDisable()=>Active.Remove(this);
        internal static void Box(Transform root,Bounds local,bool wood,bool metal=true)
        {
            if(!root)return;
            var v=root.GetComponent<BuildingInteriorAudio>()??root.gameObject.AddComponent<BuildingInteriorAudio>();
            v.bounds=local;v.wooden=wood;v.metallic=metal&&!wood;
        }
        internal static void Cells(Transform root,int[,] levels,float originX,float originZ,float width,float depth,float height,bool wood,bool metal=true)
        {
            if(!root || levels==null)return;
            int nx=levels.GetLength(0),nz=levels.GetLength(1),max=0;
            for(int j=0;j<nz;j++)for(int i=0;i<nx;i++)max=Mathf.Max(max,levels[i,j]);
            Box(root,new Bounds(new Vector3(originX+nx*width*.5f,max*height*.5f,originZ+nz*depth*.5f),
                  new Vector3(nx*width,max*height,nz*depth)),wood,metal);
            var v=root.GetComponent<BuildingInteriorAudio>();
            // Generator's level grid is not changed after construction. Keep reference without copying hundreds of cells.
            v.cells=levels;v.x=originX;v.z=originZ;v.cw=width;v.cd=depth;v.h=height;
        }
        internal float Coverage(Vector3 world)
        {
            Vector3 p=transform.InverseTransformPoint(world);
            var min=bounds.min;var max=bounds.max;
            if(p.x<min.x||p.x>max.x||p.z<min.z||p.z>max.z||p.y<min.y-.15f||p.y>max.y-.08f)return 0;
            float edge=Mathf.Min(Mathf.Min(p.x-min.x,max.x-p.x),Mathf.Min(p.z-min.z,max.z-p.z));
            if(cells!=null){
                int nx=cells.GetLength(0),nz=cells.GetLength(1);
                int i=Mathf.FloorToInt((p.x-x)/cw),j=Mathf.FloorToInt((p.z-z)/cd);
                if(i<0||j<0||i>=nx||j>=nz||cells[i,j]<=0||p.y>cells[i,j]*h-.10f)return 0;
                float px=p.x-x-i*cw,pz=p.z-z-j*cd;
                if(i==0||cells[i-1,j]*h<p.y)edge=Mathf.Min(edge,px);
                if(i+1==nx||cells[i+1,j]*h<p.y)edge=Mathf.Min(edge,cw-px);
                if(j==0||cells[i,j-1]*h<p.y)edge=Mathf.Min(edge,pz);
                if(j+1==nz||cells[i,j+1]*h<p.y)edge=Mathf.Min(edge,cd-pz);
            }
            return Mathf.SmoothStep(0f,1f,Mathf.Clamp01(edge/1.10f));
        }
    }
    internal enum RustPropAudioKind { MetalBarrel,WoodBarrel,Crate,Campfire,Furnace,Fluorescent,Generator,Windmill,RadiationDetector,ElevatorDrive }
    /// <summary>Lightweight lifetime registration, real state/event providers; does not add an AudioSource to every prop.</summary>
    public sealed class PropAudioBinder : MonoBehaviour
    {
        internal static readonly List<PropAudioBinder> Active=new List<PropAudioBinder>(128);
        [SerializeField] RustPropAudioKind kind;
        [SerializeField] Light poweredLight;
        bool powered,configured;
        internal RustPropAudioKind Kind=>kind;
        internal bool Powered=>configured&&isActiveAndEnabled&&(!poweredLight?powered:poweredLight.isActiveAndEnabled);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetRegistry()=>Active.Clear();
        void OnEnable(){if(!Active.Contains(this))Active.Add(this);}
        void OnDisable()=>Active.Remove(this);
        internal static PropAudioBinder Bind(Transform root,RustPropAudioKind prop,bool on=false,Light light=null)
        {
            if(!root)return null;
            var b=root.GetComponent<PropAudioBinder>()??root.gameObject.AddComponent<PropAudioBinder>();
            b.kind=prop;b.powered=on;b.poweredLight=light;b.configured=true;return b;
        }
        internal void SetPowered(bool value){powered=value;}
        internal bool TryLoop(out RustAudioCue cue,out float range,out float gain)
        {
            switch(kind){
                case RustPropAudioKind.Campfire:cue=RustAudioCue.CampfireLoop;range=15;gain=.35f;break;
                case RustPropAudioKind.Furnace:cue=RustAudioCue.FurnaceFire;range=13;gain=.48f;break;
                case RustPropAudioKind.Fluorescent:cue=RustAudioCue.FluorescentHum;range=8;gain=.31f;break;
                case RustPropAudioKind.Generator:cue=RustAudioCue.GeneratorLoop;range=32;gain=.55f;break;
                case RustPropAudioKind.Windmill:cue=RustAudioCue.WindmillCreak;range=28;gain=.52f;break;
                case RustPropAudioKind.ElevatorDrive:cue=RustAudioCue.LiftDriveLoop;range=18;gain=.52f;break;
                default:cue=default;range=gain=0;return false;
            }
            return Powered;
        }
        /// <summary>Call only from an actual accepted interaction or damage event.</summary>
        internal bool Hit(Vector3 point)
        {
            if(kind!=RustPropAudioKind.MetalBarrel)return false;
            return RustFullAudioRuntime.WorldEvent(RustAudioCue.BarrelHitMetal,point,.70f,22);
        }
        internal void Opened(){if(kind==RustPropAudioKind.Crate)RustFullAudioRuntime.WorldEvent(RustAudioCue.CrateOpen,transform.position,.65f,13);}
        internal void Broken(){if(kind==RustPropAudioKind.WoodBarrel)RustFullAudioRuntime.WorldEvent(RustAudioCue.BarrelBreak,transform.position,.77f,20);}
        internal void RadiationTick(){if(kind==RustPropAudioKind.RadiationDetector&&Powered)RustFullAudioRuntime.WorldEvent(RustAudioCue.GeigerClick,transform.position,.55f,7);}
    }
    /// <summary>Audible transitions only; callers retain authority over door lock, animation and position.</summary>
    public static class RustDoorAudio
    {
        internal static void Transition(Transform door,bool opened,bool wooden=false)
        {
            if(!door||!door.gameObject.activeInHierarchy)return;
            RustFullAudioRuntime.WorldEvent(wooden?(opened?RustAudioCue.DoorWoodOpen:RustAudioCue.DoorWoodClose):
               (opened?RustAudioCue.DoorMetalOpen:RustAudioCue.DoorMetalClose),door.position,.65f,17);
        }
    }
    /// <summary>Fixed-size reusable event/loop pools. World streams register sources without creating AudioSources on every object.</summary>
    internal sealed class RustFullAudioRuntime : MonoBehaviour
    {
        internal const int MaxOneShots=16,MaxSpatialLoops=8;
        static RustFullAudioRuntime current;
        readonly AudioSource[] shots=new AudioSource[MaxOneShots];
        readonly float[] shotUntil=new float[MaxOneShots];
        readonly AudioSource[] loops=new AudioSource[MaxSpatialLoops];
        readonly PropAudioBinder[] owners=new PropAudioBinder[MaxSpatialLoops];
        readonly PropAudioBinder[] wanted=new PropAudioBinder[MaxSpatialLoops];
        readonly float[] ranks=new float[MaxSpatialLoops];
        readonly float[] gains=new float[MaxSpatialLoops];
        readonly int[] statistics=new int[(int)RustAudioCue.Count];
        readonly int[] steps=new int[6];
        AudioSource outsideWind,birds,metalRoom;
        SectorGame game;
        Transform rangeListener;
        bool rangeNight;
        bool Session=>game?game.RustAudioSession:rangeListener!=null;
        bool Active=>game?game.RustAudioActive:rangeListener!=null;
        bool Indoor=>game&&game.RustAudioInterior;
        bool Night=>game?game.RustAudioNight:rangeNight;
        Vector3 Listener=>game?game.PlayerPosition:rangeListener?rangeListener.position:Vector3.zero;
        RustFullAudioBank bank;
        float surveyAt,woodAt,metalWeight,woodWeight,forestWeight,insideWeight;
        bool configured,hadSession;
        int sequence;
        internal float Coverage=>insideWeight;
        internal int Count(RustAudioCue cue)=>statistics[(int)cue];
        internal int Sources=>MaxOneShots+MaxSpatialLoops+3;
        internal int TotalSteps { get {int count=0;for(int i=0;i<steps.Length;i++)count+=steps[i];return count;} }
        internal int ActivePropLoops {get{int n=0;for(int i=0;i<owners.Length;i++)if(owners[i])n++;return n;}}
        internal bool IsCuePlaying(RustAudioCue cue)
        {
            if(!bank)return false;var clip=bank.Clip(cue);
            for(int i=0;i<shots.Length;i++)if(shots[i]&&shots[i].clip==clip&&shots[i].isPlaying)return true;
            return false;
        }
        internal AudioSource PropLoop(PropAudioBinder owner)
        {
            if(!owner)return null;
            for(int i=0;i<owners.Length;i++)if(owners[i]==owner)return loops[i];
            return null;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCurrent()=>current=null;
        internal static RustFullAudioRuntime For(SectorGame game)
        {
            if(!game)return null;
            if(current&&current.game==game)return current;
            var value=game.GetComponent<RustFullAudioRuntime>()??game.gameObject.AddComponent<RustFullAudioRuntime>();
            value.Init(game);current=value;return value;
        }
        internal static RustFullAudioRuntime ForRange(MonoBehaviour owner,Transform listener,bool night)
        {
            if(!owner||!listener)return null;
            var value=owner.GetComponent<RustFullAudioRuntime>()??owner.gameObject.AddComponent<RustFullAudioRuntime>();
            value.rangeListener=listener;value.rangeNight=night;value.Init(null);current=value;return value;
        }
        void Init(SectorGame owner)
        {
            game=owner;if(configured)return;configured=true;bank=RustFullAudioBank.Current;
            for(int i=0;i<shots.Length;i++)shots[i]=Make("Rust event "+i);
            for(int i=0;i<loops.Length;i++){loops[i]=Make("Rust local loop "+i);loops[i].loop=true;}
            outsideWind=Make("Rust diffuse wind");birds=Make("Rust daylight forest birds");metalRoom=Make("Rust interior creaks");
            outsideWind.loop=birds.loop=metalRoom.loop=true;
            outsideWind.spatialBlend=birds.spatialBlend=metalRoom.spatialBlend=0;
            if(bank){outsideWind.clip=bank.Clip(RustAudioCue.WindOpenWorld);birds.clip=bank.Clip(RustAudioCue.ForestBirdsDay);metalRoom.clip=bank.Clip(RustAudioCue.MetalCreakWind);}
        }
        AudioSource Make(string label)
        {
            var node=new GameObject(label);node.transform.SetParent(transform,false);
            var s=node.AddComponent<AudioSource>();s.playOnAwake=false;s.loop=false;s.volume=0;
            s.dopplerLevel=0;s.rolloffMode=AudioRolloffMode.Linear;s.spatialBlend=1;s.minDistance=1.5f;s.maxDistance=18;s.priority=144;
            return s;
        }
        internal static bool WorldEvent(RustAudioCue cue,Vector3 position,float gain,float range)
        {
            return current&&current.Play(cue,position,gain,range,false);
        }
        internal bool Play(RustAudioCue cue,Vector3 position,float gain,float range,bool local)
        {
            if(!bank||!Session||(!local&&!Active))return false;
            var clip=bank.Clip(cue);
            bool played=OneShot(clip,position,gain,range,local);
            if(played)statistics[(int)cue]++;return played;
        }
        internal bool Step(RustSurface surface,Vector3 point,float gain)
        {
            if(!bank||!Active)return false;
            var clip=bank.Step(surface,(sequence++&0x7fffffff)%3);
            bool ok=OneShot(clip,point,gain,11,true);
            if(ok){int i=Mathf.Clamp((int)surface,0,steps.Length-1);steps[i]++;}return ok;
        }
        bool OneShot(AudioClip clip,Vector3 pos,float gain,float range,bool local)
        {
            if(!clip||clip.samples<=0)return false;
            if(!local&&(Listener-pos).sqrMagnitude>range*range)return false;
            int found=-1;float oldest=float.PositiveInfinity;int replace=-1;float now=Time.unscaledTime;
            for(int i=0;i<shots.Length;i++){
                if(now>=shotUntil[i]||!shots[i].isPlaying){found=i;break;}
                if(shotUntil[i]<oldest){oldest=shotUntil[i];replace=i;}
            }
            // Do not steal a deliberate local UI/footstep event just to render a distant collision.
            if(found<0){if(!local||replace<0)return false;found=replace;}
            var s=shots[found];s.Stop();s.transform.position=pos;s.clip=clip;s.loop=false;s.spatialBlend=local?0f:1f;
            s.maxDistance=Mathf.Max(2,range);s.volume=Mathf.Clamp01(gain)*RustCategoryVolume.Environment;s.Play();
            shotUntil[found]=now+clip.length+.05f;return true;
        }
        void Update()
        {
            if(!configured||!bank)return;
            if(!Session){
                if(hadSession){
                    hadSession=false;insideWeight=metalWeight=woodWeight=0;
                    outsideWind.Stop();birds.Stop();metalRoom.Stop();
                    outsideWind.volume=birds.volume=metalRoom.volume=0;
                    for(int i=0;i<shots.Length;i++){shots[i].Stop();shotUntil[i]=0;}
                    for(int i=0;i<loops.Length;i++){loops[i].Stop();loops[i].volume=0;loops[i].clip=null;owners[i]=null;gains[i]=0;}
                }
                return;
            }
            hadSession=true;
            float now=Time.unscaledTime,dt=Mathf.Min(.10f,Time.unscaledDeltaTime);
            bool active=Active;
            bool indoor=Indoor;
            Vector3 body=Listener;
            if(now>=surveyAt){
                surveyAt=now+.25f;insideWeight=metalWeight=woodWeight=0;forestWeight=active&&game?game.RustAudioForest:0;
                if(active&&!indoor){
                    var zones=BuildingInteriorAudio.Active;
                    for(int i=0;i<zones.Count;i++){
                        var zone=zones[i];if(!zone||(zone.transform.position-body).sqrMagnitude>128*128)continue;
                        float c=zone.Coverage(body+Vector3.up*.90f);
                        insideWeight=Mathf.Max(insideWeight,c);
                        if(zone.Wooden)woodWeight=Mathf.Max(woodWeight,c);else if(zone.Metallic)metalWeight=Mathf.Max(metalWeight,c);
                    }
                }
                SelectProps(body,active);
            }
            float exterior=active&&!indoor?1-Coverage:0;
            Fade(outsideWind,!Night?exterior*.34f:0,dt);
            Fade(birds,!Night?exterior*forestWeight*.33f:0,dt);
            Fade(metalRoom,active?metalWeight*.30f:0,dt);
            if(active&&woodWeight>.6f&&now>=woodAt){
                woodAt=now+7.5f+(sequence++%7)*1.10f;
                Play(RustAudioCue.WoodCreakIndoor,body+Vector3.up*.65f,.33f,10,true);
            }else if(woodWeight<.1f)woodAt=now+1.6f;
            for(int i=0;i<owners.Length;i++){
                var owner=owners[i];var s=loops[i];float target=owner&&active&&owner.Powered?gains[i]:0;
                if(owner)s.transform.position=owner.transform.position;
                Fade(s,target,dt);
                if(target==0&&s.volume<.001f){owners[i]=null;s.clip=null;}
            }
        }
        static void Fade(AudioSource s,float target,float dt)
        {
            if(!s||!s.clip)return;
            if(target>.002f&&!s.isPlaying)s.Play();
            s.volume=Mathf.MoveTowards(s.volume,target*RustCategoryVolume.Environment,dt*.7f);
            if(target<=0&&s.volume<.001f&&s.isPlaying)s.Stop();
        }
        void SelectProps(Vector3 position,bool active)
        {
            for(int i=0;i<wanted.Length;i++){wanted[i]=null;ranks[i]=float.PositiveInfinity;gains[i]=0;}
            if(active){
                var props=PropAudioBinder.Active;
                for(int i=0;i<props.Count;i++){
                    var b=props[i];if(!b||!b.TryLoop(out _,out float range,out _))continue;
                    float d=(b.transform.position-position).sqrMagnitude/(range*range);
                    if(d>=1||d>=ranks[ranks.Length-1])continue;
                    for(int k=0;k<ranks.Length;k++)if(d<ranks[k]){
                        for(int j=ranks.Length-1;j>k;j--){ranks[j]=ranks[j-1];wanted[j]=wanted[j-1];}
                        ranks[k]=d;wanted[k]=b;break;
                    }
                }
            }
            for(int k=0;k<wanted.Length;k++){
                var b=wanted[k];if(!b||!b.TryLoop(out var cue,out float range,out float gain))continue;
                int slot=-1;
                for(int i=0;i<owners.Length;i++)if(owners[i]==b){slot=i;break;}
                if(slot<0)for(int i=0;i<owners.Length;i++)if(!owners[i]&&loops[i].volume<.001f){slot=i;break;}
                if(slot<0)continue; // Former sources fade out before reuse; no abrupt reassignment.
                if(owners[slot]!=b){owners[slot]=b;loops[slot].clip=bank.Clip(cue);loops[slot].maxDistance=range;}
                gains[slot]=gain;
            }
        }
        void OnDestroy(){if(current==this)current=null;}
    }
}
