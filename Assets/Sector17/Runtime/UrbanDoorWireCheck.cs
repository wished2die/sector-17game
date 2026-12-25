using System.Collections;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        IEnumerator VerifyUrbanDoorWire()
        {
            const string a="urban-house/1/600000/portal-0",b="urban-house/2/600123/roof",unknown="urban-house/3/600999/portal-4";
            Check(LanSession.ValidUrbanDoorKey(a)&&LanSession.ValidUrbanDoorKey(b)&&
                !LanSession.ValidUrbanDoorKey("urban-house/01/600000/roof")&&
                !LanSession.ValidUrbanDoorKey("urban-house/1/599999/portal-1")&&
                !LanSession.ValidUrbanDoorKey("urban-house/1/600000/portal-01")&&
                !LanSession.ValidUrbanDoorKey("forage/1/2/wild/0"),
                "UrbanDoor LAN: strict canonical V6 parcel address and bounded portal IDs");
            var host=new LanSession();var guest=new LanSession();var observer=new LanSession();
            int port=TestFreeLanPort();var spawn=new Vector3(24,16,12);
            int requests=0,denied=0,live=0,snapshot=0;
            host.ImportUrbanDoors(new[]{"+"+a,"-"+b,"+forage/invalid"});
            var world=new LanWorldData{Seed=781433,Map=1,Terrain=4,Shop=1,Bridge=1,Urban=4,Layout=6,NoStarterBase=true,Start=spawn,Clock=12};
            host.ValidateUrbanDoor=(p,key)=>{
                requests++;
                if(key!=a)return false; // models an unloaded/invalid host-owned leaf
                float next=Mathf.Abs(host.UrbanDoorAngle(key))>45?0:94;
                host.PublishUrbanDoor(key,next);return true;
            };
            guest.UrbanDoorDenied=key=>{if(key==unknown)denied++;};
            guest.UrbanDoorChanged=(key,angle,update)=>{if(update)live++;else snapshot++;};
            void Pump(){
                host.SetPose(spawn,0,0,"0");guest.SetPose(spawn+Vector3.right,0,0,"0");
                observer.SetPose(spawn+Vector3.forward,0,0,"0");
                host.Tick();guest.Tick();observer.Tick();
            }
            IEnumerator Until(System.Func<bool> condition,float seconds=5){
                float end=Time.realtimeSinceStartup+seconds;
                do{Pump();if(condition())yield break;yield return null;}while(Time.realtimeSinceStartup<end);
            }
            try{
                bool ok=host.Host(world,3,port,true)&&guest.Join("127.0.0.1",port)&&observer.Join("127.0.0.1",port);
                Check(ok,"UrbanDoor LAN: actual host plus two loopback connections");
                if(!ok)yield break;
                yield return Until(()=>guest.Active&&observer.Active&&snapshot>=2&&Mathf.Abs(observer.UrbanDoorAngle(b))>90);
                Check(guest.Active&&observer.Active&&guest.UrbanDoorAngle(a)==94&&guest.UrbanDoorAngle(b)==-94&&
                    observer.UrbanDoorAngle(a)==94&&observer.UrbanDoorAngle(b)==-94&&live==0,
                    "UrbanDoor LAN: join transfers signed absolute open state to both clients, silently");
                guest.PublishUrbanDoor(a,0);
                Check(guest.UrbanDoorAngle(a)==94&&host.UrbanDoorAngle(a)==94,
                    "UrbanDoor LAN: a guest cannot publish or mutate the authoritative door state");
                Check(guest.RequestUrbanDoor(a)&&guest.RequestUrbanDoor(a)&&!guest.RequestUrbanDoor("not-a-door"),
                    "UrbanDoor LAN: only valid address requests are queued");
                yield return Until(()=>guest.UrbanDoorAngle(a)==0&&observer.UrbanDoorAngle(a)==0&&requests>0);
                Check(requests==1&&host.UrbanDoorAngle(a)==0&&guest.UrbanDoorAngle(a)==0&&observer.UrbanDoorAngle(a)==0&&live>0,
                    "UrbanDoor LAN: one bounded host decision, reliable absolute close on both clients");
                float cooldown=Time.realtimeSinceStartup+.40f;
                yield return Until(()=>Time.realtimeSinceStartup>=cooldown,1);
                guest.RequestUrbanDoor(unknown);
                yield return Until(()=>denied>0);
                Check(denied==1&&host.UrbanDoorAngle(unknown)==0&&guest.UrbanDoorAngle(unknown)==0,
                    "UrbanDoor LAN: request denied if host has no validated leaf; no local fake state");
                cooldown=Time.realtimeSinceStartup+.40f;
                yield return Until(()=>Time.realtimeSinceStartup>=cooldown,1);
                guest.RequestUrbanDoor(a);
                yield return Until(()=>guest.UrbanDoorAngle(a)==94&&observer.UrbanDoorAngle(a)==94);
                Check(host.UrbanDoorAngle(a)==94&&guest.UrbanDoorAngle(a)==94&&observer.UrbanDoorAngle(a)==94,
                    "UrbanDoor LAN: explicit authorized reopen replicated to both clients");
            }finally{host.Dispose();guest.Dispose();observer.Dispose();}
        }
    }
}
