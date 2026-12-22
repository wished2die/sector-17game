using UnityEngine;

namespace Sector17
{
    internal static partial class FactionVisuals
    {
        // These are catalogue IDs, not stand-ins. The same definition supplies the model, audio and game stats.
        static class IssueTable
        {
            static readonly string[] codes={"rifle_issued","smg_modern","rifle_marksman","smg_compact",
                "rifle_salvage","shotgun_pump","crossbow_field","crossbow_mini"};
            internal static readonly RangedItem[] Weapons=Resolve();
            static RangedItem[] Resolve(){
                var result=new RangedItem[codes.Length];
                for(int i=0;i<codes.Length;i++){
                    foreach(var item in RangedCatalog.All)if(item.Code==codes[i]){result[i]=item;break;}
                    if(string.IsNullOrEmpty(result[i].Code))throw new System.InvalidOperationException("Missing field issue: "+codes[i]);
                }
                return result;
            }
        }
        internal static RangedItem Issue(FactionId side,int variant)=>IssueTable.Weapons[2*(int)side+(variant&1)];
    }

    internal sealed partial class FactionNpcRig
    {
        internal RangedItem Weapon {get; private set;}
        internal FieldWeaponRig Held {get; private set;}
        internal Transform Muzzle => Held?Held.Front:null;
        Vector3 visualTarget;float lastShot=-999f,lastPhase;bool lastMoving;
        static readonly Vector3 PalmOffset=new Vector3(0,-.279f,.033f);
        internal void Equip(IndustrialArt art,RangedItem item){
            Weapon=item;
            var mount=IndustrialArt.Group(transform,"Issued / "+item.Code,Vector3.zero);
            // Uses the same exterior meshes, moving joints and authored sockets as the player's inventory.
            RangedArt.Build(art,mount,item);
            Held=mount.GetComponent<FieldWeaponRig>();
            mount.localScale=Vector3.one*(item.Family==RangedFamily.Smg?.93f:.84f);
            PoseHeld(0,false);
        }

        // Visual presentation only. Hit authority, targets, timing and damage stay with the simulation.
        internal void PresentShot(Vector3 worldTarget){
            if(!Held)return;
            lastShot=Time.time;visualTarget=worldTarget;
            var face=Vector3.ProjectOnPlane(worldTarget-transform.position,Vector3.up);
            if(face.sqrMagnitude>.0001f)transform.rotation=Quaternion.LookRotation(face);
            PoseHeld(lastPhase,lastMoving);
        }
        void PoseHeld(float phase,bool moving){
            lastPhase=phase;lastMoving=moving;if(!Held)return;
            var mount=Held.transform;float elapsed=Mathf.Max(0,Time.time-lastShot),wave=Mathf.Sin(phase);
            float aim=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.30f,.75f,elapsed));
            float kick=1-Mathf.SmoothStep(0,1,Mathf.Clamp01(elapsed/.145f));
            var chest=joints[1];var home=new Vector3(.112f,.157f+(moving?.009f*wave:0),.223f);
            var ready=new Vector3(.104f,.319f,.18f);
            mount.position=chest.TransformPoint(Vector3.Lerp(home,ready,aim));
            var carried=transform.rotation*Quaternion.Euler(17+wave*(moving?2.3f:.6f),-26,-8);
            mount.rotation=carried;
            if(aim>0){
                Vector3 ray=visualTarget-mount.position;
                if(ray.sqrMagnitude>.02f){
                    var sight=Quaternion.LookRotation(ray,Vector3.up);
                    mount.rotation=sight;
                    if(Muzzle){
                        Vector3 line=visualTarget-Muzzle.position;
                        if(line.sqrMagnitude>.01f)sight=Quaternion.FromToRotation(mount.forward,line.normalized)*sight;
                    }
                    mount.rotation=Quaternion.Slerp(carried,sight,aim);
                }
            }
            mount.position-=mount.forward*(.035f*kick);
            mount.rotation*=Quaternion.Euler(-2.2f*kick,0,.7f*kick);
            bool cross=Weapon.Family==RangedFamily.Crossbow;
            float cycle=Mathf.Clamp01(elapsed/Mathf.Max(.08f,Weapon.Interval));
            float load=cross&&elapsed<Weapon.Interval?Mathf.Clamp01(elapsed/Weapon.Interval):0;
            Held.Animate(cycle,kick,load,0,cross&&load>0&&load<.64f?0:Weapon.Capacity,Time.deltaTime);
            // Original support socket follows the pump/cord. Skin hands, not the gun shell, follow the sockets.
            PoseArm(5,mount.TransformPoint(new Vector3(.014f,-.044f,-.022f)),1);
            PoseArm(3,Held.Support?Held.Support.position:mount.TransformPoint(new Vector3(-.045f,.021f,.23f)),-1);
        }
        void PoseArm(int index,Vector3 hand,float side){
            var upper=joints[index];var fore=joints[index+1];var chest=joints[1];
            upper.localRotation=Quaternion.identity;fore.localRotation=Quaternion.identity;
            Vector3 shoulder=upper.position,rest=fore.position-shoulder,dist=hand-shoulder;
            if(dist.sqrMagnitude<.00001f)return;
            float a=rest.magnitude,b=fore.TransformVector(PalmOffset).magnitude;
            float len=Mathf.Clamp(dist.magnitude,Mathf.Abs(a-b)+.001f,a+b-.001f);var dir=dist.normalized;
            Vector3 pole=Vector3.ProjectOnPlane(chest.right*side*.75f-chest.up*.85f-chest.forward*.14f,dir);
            if(pole.sqrMagnitude<.00001f)pole=Vector3.ProjectOnPlane(chest.forward,dir);
            float along=(a*a-b*b+len*len)/(2*len);
            var elbow=shoulder+dir*along+pole.normalized*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
            upper.rotation=Quaternion.FromToRotation(rest,elbow-shoulder)*upper.rotation;
            Vector3 target=shoulder+dir*len-fore.position;
            if(target.sqrMagnitude>.000001f)fore.rotation=Quaternion.FromToRotation(fore.TransformVector(PalmOffset),target)*fore.rotation;
        }
    }
}
