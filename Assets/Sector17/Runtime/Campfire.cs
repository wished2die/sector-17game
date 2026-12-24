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
            RustCampfire.Spawn(parent,solid);
        }
    }

    internal sealed partial class ZoneWorld
    {
        void BuildFire(Transform holder,FieldDevice device,string key)
        {
            holder.localRotation=Quaternion.Euler(0,device.yaw,0);
            var rig=RustCampfire.Spawn(holder,true);
            if(!rig)return;
            rig.SetLit(false);
            var use=game.Attach(holder,Vector3.up*.26f,"Костёр",ActionKind.Stove,key);
            use.GetComponent<SphereCollider>().radius=.59f;
            var stove=use.gameObject.AddComponent<FieldStove>();
            stove.Device=device;stove.Fire=rig.HotRoot;
        }
    }

    internal sealed partial class SectorGame
    {
        FieldStove pendingFire;
        internal void Crackle(Transform flame) => RealEnvironmentAudio.AttachFire(flame);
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
            stamina=Mathf.Min(MaxStamina,stamina+6*dt*Sleep966Recovery);
            energy=Mathf.Min(MaxEnergy,energy+3*dt*Sleep966Recovery);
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
