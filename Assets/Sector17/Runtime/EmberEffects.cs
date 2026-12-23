using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        struct Case
        {
            internal Transform Body;
            internal Vector3 Velocity,Spin;
            internal float Time;
            internal bool Hull;
            internal int Bounces;
        }
        struct Scar
        {
            internal Transform Body,Surface;
            internal Vector3 Contact;
            internal Quaternion Basis;
            internal float Time,Size;
        }
        readonly Case[] brass=new Case[28];
        readonly Scar[] craters=new Scar[96];
        readonly int[] spent=new int[RangedCatalog.All.Count];
        int nextCase,nextScar;
        Transform flare,barrel;
        Light flashLight;
        Material emberMaterial,shellMaterial;
        Mesh flashMesh;
        readonly Mesh[] brassMesh=new Mesh[2],dentMesh=new Mesh[3];
        float flashAge,flashDuration,flashSize,flashAngle;
        bool flashActive;
        float echoAt;

        Transform EffectBody(string label,Mesh mesh,Material mat)
        {
            var body=IndustrialArt.Group(transform,label,Vector3.zero);
            body.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=body.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=mat;renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;renderer.lightProbeUsage=LightProbeUsage.Off;
            renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            return body;
        }
        void PrepareEffects()
        {
            var builder=new EmberArt();
            emberMaterial=new Material(Resources.Load<Shader>("Sector17/Ember"));
            shellMaterial=new Material(art.Paint("#FFFFFF",.32f,.035f,Stock.Steel));
            // HDRP metal/roughness comes from the steel template; the mesh owns brass/red-hull pigments.
            if(shellMaterial.HasProperty("_TintByVertex"))shellMaterial.SetFloat("_TintByVertex",1);
            flashMesh=builder.Flare();
            for(int j=0;j<brassMesh.Length;j++)brassMesh[j]=builder.Casing(j==1);
            for(int j=0;j<dentMesh.Length;j++)dentMesh[j]=builder.Scar(j);
            flare=EffectBody("Факел выстрела",flashMesh,emberMaterial);
            flare.gameObject.layer=11;
            flashLight=flare.gameObject.AddComponent<Light>();
            flashLight.type=LightType.Point;flashLight.shadows=LightShadows.None;
            HdrpWorldLighting.InitPunctual(flashLight);
            flashLight.color=new Color(1,.56f,.21f);
            flare.gameObject.SetActive(false);
        }
        void DisposeEffects()
        {
            if(emberMaterial)Destroy(emberMaterial);if(shellMaterial)Destroy(shellMaterial);
            if(flashMesh)Destroy(flashMesh);
            foreach(var mesh in brassMesh)if(mesh)Destroy(mesh);
            foreach(var mesh in dentMesh)if(mesh)Destroy(mesh);
        }
        void EndFlash()
        {
            if(flashActive&&flare)flare.gameObject.SetActive(false);
            flashActive=false;barrel=null;
        }
        void ClearEffects()
        {
            EndFlash();
            for(int i=0;i<brass.Length;i++)
            {
                if(brass[i].Body)brass[i].Body.gameObject.SetActive(false);
                brass[i].Time=0;
            }
            for(int i=0;i<craters.Length;i++)
            {
                if(craters[i].Body)craters[i].Body.gameObject.SetActive(false);
                craters[i].Time=0;craters[i].Surface=null;
            }
            foreach(var source in surfaceVoices)if(source)source.Stop();
        }
        static bool FiresBrass(RangedItem w)=>w.Family<=RangedFamily.MachineGun;
        static bool RetainsBrass(RangedItem w)=>w.Family==RangedFamily.Revolver||
            w.Family==RangedFamily.Shotgun&&w.Style<2||w.Family==RangedFamily.Pistol&&w.Style==0;
        static float EjectDelay(RangedItem w)=>w.Family==RangedFamily.Sniper?.385f:
            w.Family==RangedFamily.Shotgun&&w.Style==2?.235f:0;

        void TriggerEffects(RangedItem w)
        {
            if(FiresBrass(w)){
                if(RetainsBrass(w)){
                    int k=w.Item-RangedCatalog.FirstWeapon;
                    spent[k]=Mathf.Min(w.Capacity,spent[k]+1);
                }else if(EjectDelay(w)==0)ThrowCase(w,0);
            }else if(w.Family!=RangedFamily.Launcher&&w.Family!=RangedFamily.FireProjector)return;
            if(shownHeld!=w.Item||!heldObjects[w.Item])return;
            barrel=heldObjects[w.Item].GetComponent<FieldWeaponRig>().Front;
            if(!barrel)return;
            float size=w.Family switch {
                RangedFamily.Smg=>.064f,RangedFamily.Pistol=>.071f,RangedFamily.Revolver=>.092f,
                RangedFamily.Shotgun=>.131f,RangedFamily.Sniper=>.141f,RangedFamily.Launcher=>.167f,
                RangedFamily.FireProjector=>.118f,_=>.089f};
            flashSize=size*(1+.12f*Mathf.Sin(3.82f*rangedShotsFired));
            flashAge=0;flashActive=true;
            flashAngle=Mathf.Repeat(rangedShotsFired*137.51f,360);
            flashDuration=w.Family==RangedFamily.FireProjector?.127f:.037f+size*.163f;
            flare.gameObject.SetActive(true);
            flashLight.range=1.5f+flashSize*8;
            SeatFlash();
        }
        // Follow the moving muzzle after the kick and hand IK have been evaluated.
        void SeatFlash()
        {
            if(!flashActive)return;
            if(!barrel||!barrel.gameObject.activeInHierarchy){EndFlash();return;}
            float t=flashAge/flashDuration;
            float dim=1-t*t;
            var scale=armSpace.localScale.x;
            float radius=flashSize*scale*(1-.75f*t)*1.77f;
            flare.SetPositionAndRotation(barrel.position+barrel.forward*(.046f*scale),
                barrel.rotation*Quaternion.AngleAxis(flashAngle+24*t,Vector3.forward));
            flare.localScale=Hv(radius,radius,radius*(1.12f+t));
            flashLight.intensity=HdrpWorldLighting.Candela((2.6f+flashSize*8)*dim);
        }
        void ThrowCase(RangedItem w,int slot)
        {
            if(!heldObjects[w.Item]||shownHeld!=w.Item)return;
            var gun=heldObjects[w.Item].transform;
            var rig=gun.GetComponent<FieldWeaponRig>();
            var port=rig.Front.localPosition;
            bool retained=RetainsBrass(w);
            bool hull=w.Family==RangedFamily.Shotgun;
            float side=retained?-1:1;
            float width=port.z>1?.194f:.061f;
            var start=rig.View?rig.View.ShellEjection.position:
                gun.TransformPoint(Hv(width*side,port.y,Mathf.Min(.155f,port.z*.28f)));
            int index=nextCase++%brass.Length;
            ref var round=ref brass[index];
            var mesh=brassMesh[hull?1:0];
            if(!round.Body)round.Body=EffectBody("Гильза",mesh,shellMaterial);
            else round.Body.GetComponent<MeshFilter>().sharedMesh=mesh;
            var shell=round.Body;
            shell.gameObject.SetActive(true);
            float a=nextCase*2.39996f+slot;
            shell.SetPositionAndRotation(start,gun.rotation*Quaternion.Euler(12,slot*39+25*side,11));
            shell.localScale=Vector3.one*(hull?.066f:w.Family==RangedFamily.Smg||w.Family==RangedFamily.Pistol?.036f:.048f);
            round.Velocity=eye.transform.TransformDirection(Hv(side*(1.37f+.32f*Mathf.Sin(a)),(retained?.29f:1.47f)+.29f*Mathf.Cos(a),.24f+.35f*Mathf.Cos(2*a)));
            round.Spin=Hv(581+184*Mathf.Sin(a),738*side,438*Mathf.Cos(a));
            round.Time=4.8f;round.Hull=hull;round.Bounces=0;
        }
        void EjectRetained(RangedItem w)
        {
            int k=w.Item-RangedCatalog.FirstWeapon;
            for(int i=0;i<spent[k];i++)ThrowCase(w,i);
            spent[k]=0;
        }
        void BulletMark(RangedItem w,RaycastHit hit,bool sound)
        {
            if(hit.distance>Mathf.Min(w.Range,135)||hit.normal.sqrMagnitude<.5f||hit.collider.isTrigger)return;
            var target=hit.collider.transform;
            var renderer=target.GetComponent<Renderer>();
            Material m=renderer?renderer.sharedMaterial:null;
            int stock=m&&m.HasProperty("_Stock")?(int)m.GetFloat("_Stock"):-1;
            int kind=stock==(int)Stock.Steel||stock==(int)Stock.Enamel?1:stock==(int)Stock.Timber?2:0;
            if(sound&&hit.distance<30 && Time.time>=echoAt){
                SurfaceSound(kind==1?"fall-iron":kind==2?"fall-plank":"fall-stone",hit.point,.46f);
                echoAt=Time.time+.062f;
            }
            ref var scar=ref craters[nextScar++%craters.Length];
            if(!scar.Body)scar.Body=EffectBody("Пробоина",dentMesh[kind],emberMaterial);
            else scar.Body.GetComponent<MeshFilter>().sharedMesh=dentMesh[kind];
            scar.Surface=target;
            scar.Contact=target.InverseTransformPoint(hit.point+hit.normal*.004f);
            var tilt=Quaternion.FromToRotation(Vector3.forward,hit.normal)*Quaternion.AngleAxis(nextScar*137.51f,Vector3.forward);
            scar.Basis=Quaternion.Inverse(target.rotation)*tilt;
            scar.Size=(w.Pellets>1?.043f:w.Family==RangedFamily.Sniper?.068f:
                w.Family==RangedFamily.Nail?.021f:.045f)*(.95f+.13f*Mathf.Cos(nextScar*4.9f));
            scar.Time=38;scar.Body.gameObject.SetActive(true);
            UpdateMark(ref scar,0);
        }
        static void UpdateMark(ref Scar scar,float dt)
        {
            scar.Time-=dt;
            if(scar.Time<=0||!scar.Surface||!scar.Surface.gameObject.activeInHierarchy){
                scar.Time=0;scar.Surface=null;scar.Body.gameObject.SetActive(false);return;
            }
            scar.Body.SetPositionAndRotation(scar.Surface.TransformPoint(scar.Contact),scar.Surface.rotation*scar.Basis);
            scar.Body.localScale=Vector3.one*(scar.Size*Mathf.Clamp01(scar.Time*2));
        }
        void StepEffects(float dt)
        {
            if(flashActive){
                flashAge+=dt;
                if(flashAge>=flashDuration)EndFlash();
                else SeatFlash();
            }
            for(int i=0;i<brass.Length;i++)
            {
                ref var casing=ref brass[i];
                if(casing.Time<=0)continue;
                var shell=casing.Body;
                casing.Time-=dt;
                if(casing.Time<=0){shell.gameObject.SetActive(false);continue;}
                if(casing.Bounces>=3)continue;
                casing.Velocity.y-=10.8f*dt;
                var stride=casing.Velocity*dt;
                float length=stride.magnitude;
                if(length>.00001f&&RangedRay(shell.position,stride/length,length,out var hit)&&hit.distance<=length)
                {
                    if(casing.Bounces==0)SurfaceSound(casing.Hull?"fall-hull":"fall-brass",hit.point,.28f);
                    shell.position=hit.point+hit.normal*.011f;
                    casing.Velocity=Vector3.Reflect(casing.Velocity,hit.normal)*.42f;
                    casing.Spin*=.51f;
                    if(++casing.Bounces==3){
                        var flat=Vector3.ProjectOnPlane(shell.forward,hit.normal);
                        if(flat.sqrMagnitude>.0001f)shell.rotation=Quaternion.LookRotation(flat,hit.normal);
                    }
                }
                else{
                    shell.position+=stride;
                    shell.Rotate(casing.Spin*dt,Space.Self);
                }
            }
            for(int i=0;i<craters.Length;i++)if(craters[i].Time>0)UpdateMark(ref craters[i],dt);
        }
    }
}
