using UnityEngine;

namespace Sector17
{
    // View-only joints. The same geometry is photographed in its rest pose by the
    // inventory studio. No physics, per-part Update calls or per-frame mesh edits.
    internal sealed class FieldWeaponRig : MonoBehaviour
    {
        Transform slide,feed,pump,rotor,cylinder,shaft,stringA,stringB,limbA,limbB;
        internal Vector3 Nock {get;private set;}
        internal Vector3 StringCentre {get;private set;}
        internal float Reach {get;private set;}
        Vector3 endA,endB,feedCenter;
        RangedItem def;
        RangedArtPose marks;
        float spin;
        internal Transform Front,Support,Sight;
        internal WeaponViewmodel View { get; set; }
        internal bool HasCord=>stringA!=null && stringB!=null;
        internal bool HasRound=>shaft!=null && shaft.gameObject.activeSelf;

        internal void Bind(IndustrialArt a,RangedItem item,RangedArtPose pose)
        {
            def=item;marks=pose;
            Front=transform.Find(RangedArt.FrontMarker);
            Support=transform.Find(RangedArt.SupportMarker);
            Sight=transform.Find(RangedArt.SightMarker);
            slide=transform.Find("Салазки");feed=transform.Find("Подача");
            if(feed)feedCenter=feed.GetComponent<MeshFilter>().sharedMesh.bounds.center;
            pump=transform.Find("Цевьё");rotor=transform.Find("Ротор");
            cylinder=transform.Find("Барабан");shaft=transform.Find("Снаряд");
            bool bow=item.Family==RangedFamily.Bow,small=item.Style==1;
            if(bow||item.Family==RangedFamily.Crossbow)
            {
                limbA=transform.Find("Верхняя дуга");limbB=transform.Find("Нижняя дуга");
                endA=bow?new Vector3(.014f,small?.406f:.513f,small?.238f:.230f):
                    new Vector3(small?.171f:.274f,.100f,small?.206f:.335f);
                endB=endA;
                if(bow)endB.y*=-1;else endB.x*=-1;
                var fiber=a.Paint("#D1BF95",.27f,.12f,Stock.Canvas);
                stringA=a.Facet(transform,"Вощёная тетива",Vector3.zero,Vector3.one,fiber).transform;
                stringB=a.Facet(transform,"Вощёная тетива",Vector3.zero,Vector3.one,fiber).transform;
                Animate(1,0,0,0,1,.016f);
            }
        }

        static void SetCord(Transform cord,Vector3 tip,Vector3 point)
        {
            Vector3 axis=tip-point;
            cord.localPosition=(tip+point)*.5f;
            cord.localRotation=Quaternion.FromToRotation(Vector3.up,axis);
            cord.localScale=new Vector3(.0045f,axis.magnitude,.0045f);
        }
        static void Spin(Transform part,Vector3 pivot,float angle,Vector3 shift)
        {
            var rotation=Quaternion.AngleAxis(angle,Vector3.forward);
            part.localRotation=rotation;
            part.localPosition=pivot-rotation*pivot+shift;
        }
        static Vector3 Flex(Transform limb,Vector3 tip,Vector3 pivot,Vector3 turns)
        {
            limb.localRotation=Quaternion.Euler(turns);
            limb.localPosition=pivot-limb.localRotation*pivot;
            return limb.localPosition+limb.localRotation*tip;
        }
        static float Ease(float a,float b,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        void StringPose(bool bow,float cycle,float loading,float pull,int stock,float released)
        {
            float t=cycle*def.Interval;
            float release=1-Ease(0,.045f,t);
            float ring=Mathf.Sin(t*127)*Mathf.Exp(-t*19);
            float flex=bow?Mathf.Max(pull,released*release):stock>0?1:Mathf.Max(release,Ease(.15f,.44f,loading));
            float bend=flex+.062f*ring;
            Vector3 a,b;
            bool visible;
            if(bow)
            {
                var pivot=new Vector3(0,.081f,marks.Support.z);
                a=Flex(limbA,endA,pivot,new Vector3(-7.6f*bend,0,0));
                pivot.y=-pivot.y;
                b=Flex(limbB,endB,pivot,new Vector3(7.6f*bend,0,0));
                StringCentre=new Vector3(-.041f,.091f,Mathf.Lerp(.221f,-.118f,flex)+ring*.027f);
                float insert=Ease(.26f,.77f,loading);
                float lift=loading>0?1-insert:0;
                shaft.localRotation=Quaternion.Euler(12*lift,-24*lift,14*lift);
                Nock=StringCentre+new Vector3(.285f,.16f,-.205f)*lift;
                shaft.localPosition=Nock-shaft.localRotation*new Vector3(-.041f,.091f,0);
                Front.localPosition=Nock+shaft.localRotation*marks.Muzzle;
                Support.localPosition=marks.Support;
                visible=loading>0?loading>.48f:stock>0;
            }
            else
            {
                var pivot=new Vector3(.035f,.068f,(def.Style==1?.338f:.483f)-.110f);
                a=Flex(limbA,endA,pivot,new Vector3(0,12*bend,0));
                pivot.x=-pivot.x;
                b=Flex(limbB,endB,pivot,new Vector3(0,-12*bend,0));
                StringCentre=new Vector3(0,.108f,Mathf.Lerp(endA.z,.128f,flex)+ring*.016f);
                float seat=Ease(.565f,.817f,loading);
                float lift=loading>0?1-seat:0;
                var rest=new Vector3(0,.108f,.128f);
                Nock=rest+new Vector3(-.29f,.19f,-.106f)*lift;
                shaft.localRotation=Quaternion.Euler(19*lift,28*lift,0);
                shaft.localPosition=Nock-shaft.localRotation*rest;
                visible=stock>0||loading>.566f;
                float wind=Ease(.024f,.15f,loading)*(1-Ease(.45f,.589f,loading));
                float place=Ease(.459f,.58f,loading)*(1-Ease(.828f,.994f,loading));
                Reach=Mathf.Max(wind,place);
                Vector3 grip=Vector3.Lerp(marks.Support,StringCentre+new Vector3(-.065f,.026f,0),wind);
                Support.localPosition=Vector3.Lerp(grip,Nock+shaft.localRotation*new Vector3(-.031f,.029f,.075f),place);
            }
            if(visible!=shaft.gameObject.activeSelf)shaft.gameObject.SetActive(visible);
            SetCord(stringA,a,StringCentre);SetCord(stringB,b,StringCentre);
        }
        internal void Animate(float cycle,float recoil,float loading,float pull,int stock,float dt,float released=0)
        {
            bool bow=def.Family==RangedFamily.Bow;
            if(HasCord){StringPose(bow,cycle,loading,pull,stock,released);return;}
            float envelope=Mathf.Sin(Mathf.PI*loading);
            float move=Mathf.SmoothStep(0,1,Mathf.Clamp01((loading-.11f)/.32f))*
                (1-Mathf.SmoothStep(0,1,Mathf.Clamp01((loading-.58f)/.27f)));
            if(slide || View)
            {
                float travel=Mathf.Max(Mathf.Sin(Mathf.PI*Mathf.Clamp01(cycle*2.15f)),stock==0?.72f:0);
                if(View){View.Solve(this,travel,move,envelope);return;}
                slide.localPosition=Vector3.back*(.046f*travel);
            }
            if(feed)
            {
                bool small=def.Family==RangedFamily.Nail || def.Family==RangedFamily.Smg;
                feed.localPosition=new Vector3(-.12f*move,-.31f*move,.04f*envelope)*(small?.32f:1);
                feed.localRotation=Quaternion.Euler(12*move,0,-13*move);
            }
            if(cylinder)
            {
                float step=360f/def.Capacity;
                Spin(cylinder,new Vector3(0,marks.Muzzle.y,0),step*(def.Capacity-stock-
                    (1-Mathf.SmoothStep(0,1,cycle*3f)))+360*loading,Vector3.left*move*.079f);
            }
            if(rotor)
            {
                spin=Mathf.Repeat(spin+1120*dt*recoil,360);
                Spin(rotor,new Vector3(0,marks.Muzzle.y,0),spin,Vector3.zero);
            }
            float pumpShift=pump?.227f*Mathf.Sin(Mathf.PI*Mathf.Clamp01((cycle-.13f)/.62f)):0;
            if(pump)pump.localPosition=Vector3.back*pumpShift;
            if(Support)
            {
                var hold=marks.Support-Vector3.forward*pumpShift;
                if(feed)
                {
                    hold=Vector3.Lerp(hold,feed.localPosition+feed.localRotation*feedCenter+Vector3.left*.043f,envelope);
                }
                else if(cylinder)hold+=new Vector3(-.067f,.067f,0)*move;
                else if(loading>0)hold+=new Vector3(-.038f,-.09f,-.114f)*envelope;
                Support.localPosition=hold;
            }
            if(shaft)
            {
                bool visible=stock>0 || loading>.63f;
                if(visible!=shaft.gameObject.activeSelf)shaft.gameObject.SetActive(visible);
                shaft.localPosition=new Vector3(-.04f*move,loading>.63f?move*.074f:0,0);
            }
        }
    }
}
