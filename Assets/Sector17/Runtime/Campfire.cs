using UnityEngine;

namespace Sector17
{
    internal static partial class SurvivalArt
    {
        internal static void Instrument(IndustrialArt a,Transform t,bool terminal,bool solid)
        {
            if(terminal){
                a.Box(t,"Полевой терминал",new Vector3(0,.60f,0),new Vector3(.94f,1.2f,.69f),a.Metal,solid);
                a.Box(t,"Экран",new Vector3(0,1.07f,-.36f),new Vector3(.73f,.30f,.04f),a.Green);
                return;
            }
            for(int s=-1;s<=1;s+=2)
                a.Pipe(t,new Vector3(s*.32f,.02f,.19f),Vector3.up*1.16f,.075f,a.Metal,solid);
            a.Pipe(t,new Vector3(0,.02f,-.34f),Vector3.up*1.16f,.075f,a.Metal,solid);
            a.Box(t,"Корпус камеры",Vector3.up*1.21f,new Vector3(.57f,.26f,.34f),a.Beam,solid);
            a.Facet(t,"Объектив",new Vector3(0,1.21f,-.23f),new Vector3(.22f,.20f,.22f),a.White);
        }

        internal static void FireRing(IndustrialArt a,Transform parent,bool solid)
        {
            var stone=a.Paint("#676052",.85f);
            var charred=a.Paint("#42372F",.82f,0,Stock.Timber);
            for(int i=0;i<11;i++){
                var turn=Quaternion.Euler(0,i*360f/11,0);
                var p=turn*new Vector3(0,.088f,.425f);
                a.Facet(parent,"Камень",p,new Vector3(.246f,.19f+i%3*.021f,.174f),stone)
                    .transform.localRotation=turn*Quaternion.Euler(8*i,0,7*i);
            }
            for(int i=0;i<6;i++){
                var turn=Quaternion.Euler(0,60*i,0);
                a.Pipe(parent,turn*new Vector3(.05f,.07f,.345f),turn*new Vector3(.055f,.31f,-.11f),
                    .114f,i%2==0?charred:a.Timber);
            }
            if(!solid)return;
            var baseObject=IndustrialArt.Group(parent,"Кострище",Vector3.up*.14f).gameObject;
            baseObject.layer=8;
            baseObject.AddComponent<BoxCollider>().size=new Vector3(.87f,.30f,.87f);
        }
    }

    internal sealed class FlameLight : MonoBehaviour
    {
        internal Light Glow;
        internal UnityEngine.Rendering.HighDefinition.HDAdditionalLightData GlowData;
        bool traced;
        internal Transform[] Tongues=new Transform[7];
        void Update()
        {
            float t=Time.time;
            // Physical lumens. Limit flicker to preserve the temporal shadow/RTGI history.
            Glow.intensity=1000f+85f*Mathf.Sin(9*t)+55f*Mathf.Sin(14*t);
            bool next=HdrpNativeRayTracing.Enabled;
            if(next!=traced || GlowData.useRayTracedShadows!=next){traced=next;HdrpWorldLighting.UpdateTracedShadows(GlowData,traced);}
            for(int i=0;i<Tongues.Length;i++){
                float h=.18f+.13f*Mathf.Sin(t*(7+i)+i*2)+.18f*(i%3);
                var flame=Tongues[i];
                flame.localScale=new Vector3(.125f,h,.132f);
                var pos=flame.localPosition;
                pos.y=.13f+h*.42f;
                flame.localPosition=pos;
                flame.localRotation=Quaternion.Euler(12*Mathf.Cos(9*t+i),i*60,16*Mathf.Sin(5*t+i));
            }
        }
    }

    internal sealed partial class ZoneWorld
    {
        void BuildFire(Transform holder,FieldDevice device,string key)
        {
            holder.localRotation=Quaternion.Euler(0,device.yaw,0);
            SurvivalArt.FireRing(art,holder,true);
            var flame=IndustrialArt.Group(holder,"Пламя",Vector3.zero);
            var flicker=flame.gameObject.AddComponent<FlameLight>();
            flicker.Glow=art.Lamp(flame,Vector3.up*.69f,Color.white,12,1f,true);
            flicker.GlowData=HdrpWorldLighting.InitFireLight(flicker.Glow);
            for(int i=0;i<flicker.Tongues.Length;i++){
                var p=Quaternion.Euler(0,i*137,0)*Vector3.forward*(i*.029f);
                flicker.Tongues[i]=art.Facet(flame,"Язык огня",p,Vector3.one*.1f,
                    art.Paint(i%2==0?"#FF721F":"#FFC664",.16f,1.34f)).transform;
            }
            game.Crackle(flame);
            flame.gameObject.SetActive(false);
            var use=game.Attach(holder,Vector3.up*.26f,"Костёр",ActionKind.Stove,key);
            use.GetComponent<SphereCollider>().radius=.59f;
            var stove=use.gameObject.AddComponent<FieldStove>();
            stove.Device=device;stove.Fire=flame.gameObject;
        }
    }

    internal sealed partial class SectorGame
    {
        FieldStove pendingFire;
        internal void Crackle(Transform flame)
        {
            if(!clips.TryGetValue("embers",out var clip))return;
            var loop=flame.gameObject.AddComponent<AudioSource>();
            loop.clip=clip;loop.loop=true;loop.spatialBlend=1;loop.volume=.34f;
            loop.rolloffMode=AudioRolloffMode.Linear;loop.maxDistance=9;loop.Play();
        }
        internal bool NearFlame(Vector3 p,float radius,out Vector3 fire)
        {
            fire=default;
            if(state?.devices==null)return false;
            float best=radius*radius;
            bool found=false;
            foreach(var d in state.devices){
                if(!d.campfire || !d.lit)continue;
                float dist=(d.position-p).sqrMagnitude;
                if(dist>=best)continue;
                fire=d.position;best=dist;found=true;
            }
            return found;
        }
        void RestAtFire(float dt)
        {
            if(Indoor || driving || noclipActive || !NearFlame(PlayerPosition,4,out var p) ||
                Physics.Linecast(p+Vector3.up*.56f,PlayerPosition+Vector3.up*.8f,1<<8,QueryTriggerInteraction.Ignore))return;
            if(health>0 && cardiacAt<0 && infection<=0 && Time.time>=recoveryAt)
                health=Mathf.Min(MaxHealth,health+1.5f*dt);
            stamina=Mathf.Min(MaxStamina,stamina+6*dt);
            energy=Mathf.Min(MaxEnergy,energy+3*dt);
        }
        FieldStove UnlitFire()
        {
            var use=FindInteraction();
            if(!use || use.Kind!=ActionKind.Stove || Indoor || (use.transform.position-PlayerPosition).sqrMagnitude>8.41f)return null;
            var fire=use.GetComponent<FieldStove>();
            return fire && fire.Device.campfire && !fire.Device.lit?fire:null;
        }
        bool TryKindle()
        {
            var fire=UnlitFire();
            if(!fire)return false;
            if(impactAt<0 && Time.time>=meleeAt){
                Strike();
                if(impactAt>=0){pendingFire=fire;lightingStroke=true;}
            }
            return true;
        }
        void StrikeFlint(bool held,float roll)
        {
            var fire=pendingFire;pendingFire=null;
            if(!fire || !held || HeldSupply!=Supplies.Stone || fire!=UnlitFire())return;
            var p=fire.Device.position+Vector3.up*.34f;
            Spatial("flint",p,.67f,9);
            ContactDust(p,true);
            fire.Device.lit=roll<.38f;
            if(fire.Device.lit)Spatial("sizzle",p,.7f,9);
            Notice(fire.Device.lit?$"Костёр горит · [{GameKeys.Label(KeyCode.F)}] жарить мясо":"Искры · продолжайте чиркать");
        }
    }
}
