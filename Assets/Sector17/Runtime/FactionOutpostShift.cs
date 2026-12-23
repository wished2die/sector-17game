using UnityEngine;

namespace Sector17
{
    // Visual shift only: not a second NPC combat simulation. No addressable/saveable actors,
    // colliders, networking traffic or per-frame allocations. Inactive campus roots stop updates.
    internal sealed class OutpostShift : MonoBehaviour
    {
        internal Transform Trolley,Load,Porter,Resident,Fan;
        internal float Offset;
        void OnEnable(){Pose(Time.time+Offset);}
        void Update(){Pose(Time.time+Offset);}
        internal void Pose(float time){
            if(!Trolley)return;
            float k=Mathf.Repeat(time,28),u=Mathf.SmoothStep(0,1,Mathf.Clamp01((k-2)/9))-
                Mathf.SmoothStep(0,1,Mathf.Clamp01((k-15)/9));
            Trolley.localPosition=new Vector3(-86+22*u,.09f,-20.8f);
            Trolley.localRotation=Quaternion.Euler(0,k<13?90:-90,0);
            Load.localPosition=new Vector3(0,.37f+.53f*Mathf.SmoothStep(0,1,Mathf.Clamp01((k-1)/2))-
                .53f*Mathf.SmoothStep(0,1,Mathf.Clamp01((k-11)/2)),.71f);
            float a=Mathf.Repeat(time+4,20),v=Mathf.SmoothStep(0,1,Mathf.Clamp01((a-2)/6))-
                Mathf.SmoothStep(0,1,Mathf.Clamp01((a-12)/6));
            Porter.localPosition=new Vector3(-91+11*v,.055f+.026f*Mathf.Abs(Mathf.Sin(time*4)), -26.8f);
            Porter.localRotation=Quaternion.Euler(0,a<10?90:-90,0);
            Resident.localRotation=Quaternion.Euler(0,-37+14*Mathf.Sin(time*.49f),0);
            Fan.localRotation=Quaternion.Euler(0,Mathf.Repeat(time*101,360),0);
        }
    }

    internal static partial class FactionVisuals
    {
        static void BuildOutpostEstate(IndustrialArt art,Transform holder,FactionId f,Material material){
            int id=(int)f,key=1100+id;
            var estate=IndustrialArt.Group(holder,"Промышленный аванпост · территория",Vector3.zero);
            if(!cache.TryGetValue(key,out var shell)){
                var c=new WorkshopMesh();OutpostYard(c,f);
                cache[key]=shell=c.b.Finish("Асфальт, въезды, периметр и хозяйственный двор");shapeCollisions[key]=c.boxes.ToArray();
            }
            estate.gameObject.AddComponent<MeshFilter>().sharedMesh=shell;
            estate.gameObject.AddComponent<MeshRenderer>().sharedMaterial=material;
            foreach(var s in shapeCollisions[key]){
                var col=IndustrialArt.Group(estate,"Секция / конструкция",s.c);col.localRotation=s.q;col.gameObject.layer=8;
                col.gameObject.AddComponent<BoxCollider>().size=s.d;
            }
            var shift=estate.gameObject.AddComponent<OutpostShift>();shift.Offset=id*4.77f;
            Transform Prop(Transform parent,int kind,string name,Vector3 position){
                var tr=IndustrialArt.Group(parent,name,position);int propKey=1140+kind*4+id;
                if(!cache.TryGetValue(propKey,out var mesh)){
                    var b=new Baker(false);uint kit=Trim[id],frame=Frame[id];
                    void Box(float x,float y,float z,float w,float h,float d,uint tint)=>b.Box(V(x,y,z),V(w,h,d),tint);
                    void Worker(float x,float y,float z,uint coat){
                        b.Body(V(x,y+1.09f,z),.7f,.28f,.18f,coat);
                        b.Body(V(x,y+1.58f,z),.38f,.16f,.14f,0xAB9276);
                        b.Disc(V(x,y+1.78f,z),Vector3.up,.20f,.105f,kit,9);
                        Box(x,y+1.15f,z+.17f,.44f,.083f,.043f,0xCBBD83);
                        for(int s=-1;s<=1;s+=2){
                            b.Beam(V(x+s*.11f,y+.81f,z),V(x+s*.16f,y+.12f,z+s*.066f),.22f,frame);
                            b.Beam(V(x+s*.25f,y+1.31f,z),V(x+s*.32f,y+.97f,z+.16f),.16f,coat);
                            Box(x+s*.16f,y+.083f,z+s*.066f+.045f,.21f,.15f,.34f,0x41413C);
                        }
                    }
                    if(kind==0){
                        Box(0,.39f,-.2f,1.31f,.58f,2.1f,0xB39355);Box(0,.78f,-.75f,1.22f,.33f,.83f,frame);
                        for(int s=-1;s<=1;s+=2){
                            for(int t=-1;t<=1;t+=2)b.Disc(V(s*.66f,.33f,t*.66f-.18f),Vector3.right,.32f,.17f,0x333632,10);
                            Box(s*.51f,1.03f,.62f,.095f,1.85f,.12f,frame);
                        }
                        Worker(0,.37f,-.38f,0x8B805C);
                    }else if(kind==1){
                        Box(0,.04f,.36f,.93f,.10f,.98f,frame);Box(0,.43f,.36f,.91f,.69f,.82f,0x8A7156);
                        Box(0,.43f,.79f,.12f,.66f,.035f,0x494D48);
                    }else if(kind==2||kind==3){Worker(0,0,0,kind==2?0x8C805C:Wall[id]);}
                    else{
                        b.Disc(V(0,.06f,0),Vector3.up,.17f,.16f,frame);
                        for(int j=0;j<4;j++){float rad=Mathf.PI*.5f*j;var axis=V(Mathf.Sin(rad),0,Mathf.Cos(rad));
                            b.Beam(axis*.1f+Vector3.up*.08f,axis*1.08f+Vector3.up*.08f,.30f,0x8B9288);}
                    }
                    cache[propKey]=mesh=b.Finish(name);
                }
                tr.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                tr.gameObject.AddComponent<MeshRenderer>().sharedMaterial=material;return tr;
            }
            shift.Trolley=Prop(estate,0,"Служебная тележка с водителем",Vector3.zero);
            shift.Load=Prop(shift.Trolley,1,"Подъёмная платформа с грузом",Vector3.zero);
            shift.Porter=Prop(estate,2,"Грузчик смены",Vector3.zero);
            shift.Resident=Prop(estate,3,"Работник в столовой",V(61,.06f,25));
            shift.Fan=Prop(estate,4,"Вытяжной вентилятор",V(-91,3.10f,72));shift.Pose(shift.Offset);
        }
    }
}
