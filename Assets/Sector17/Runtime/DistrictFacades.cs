using UnityEngine;

namespace Sector17
{
    internal static partial class SketchUrbanArt
    {
        sealed partial class Shell
        {
            // Profile points wind towards +Y. Bake all round details into the existing
            // material submeshes so an extra railing never costs another renderer.
            void Column(float x,float z,float bottom,float top,float radius,int slot,int sides=9)
            {
                var outline=new Vector3[sides];
                for(int i=0;i<sides;i++){
                    float a=2*Mathf.PI*i/sides;
                    outline[i]=V(x+radius*Mathf.Cos(a),(bottom+top)*.5f,z-radius*Mathf.Sin(a));
                }
                batch.Prism(outline,U*(top-bottom),slot);
            }

            void RoundBalcony(float x,float y,float z)
            {
                const int n=10;
                float r=bay*.445f;
                var edge=new Vector3[n+1];
                for(int i=0;i<=n;i++){
                    float a=Mathf.PI*i/n;
                    var p=edge[i]=V(x+r*Mathf.Cos(a),y-.07f,z-.125f-1.19f*Mathf.Sin(a));
                    if(i%2==0)Rod(p,p+U*1.07f,.05f,.05f,Steel);
                    if(i==0)continue;
                    var prev=edge[i-1];
                    Rod(prev+U*1.07f,p+U*1.07f,.072f,.071f,Frame);
                    batch.Box((p+prev)*.5f+U*.44f,V(.088f,.74f,(p-prev).magnitude+.025f),
                        Quaternion.LookRotation(p-prev,U),kind==UrbanBuildingKind.PanelTower?Accent:Frame);
                }
                batch.Prism(edge,U*.18f,Frame);
            }

            void StreetFacade()
            {
                float roof=levels*h+floor,z=zFront;
                float top=industrial?3.29f:2.55f;
                float radius=doorW*.5f+.39f,reach=industrial?1.86f:1.43f;
                var edge=new Vector3[13];
                for(int i=0;i<edge.Length;i++){
                    float a=i*Mathf.PI/12;
                    var p=edge[i]=V(doorX+radius*Mathf.Cos(a),top,z-.11f-reach*Mathf.Sin(a));
                    if(i!=0)Rod(edge[i-1]+U*.084f,p+U*.084f,.075f,.088f,Steel);
                }
                batch.Prism(edge,U*.128f,industrial?Steel:Accent);
                for(int side=-1;side<=1;side+=2){
                    float x=doorX+side*(doorW*.5f+.11f);
                    Column(x,z-.18f,floor,top-.06f,.087f,Steel);
                    Column(x,z-.18f,floor,.44f,.127f,Frame);
                    Rod(V(x,top-.57f,z-.18f),V(x,top-.06f,z-.9f),.065f,.068f,Steel);
                }
                // Rusted rain leaders and a turned lip on the roof line.
                int intact=leftLoss?1:-1;
                float pipe=intact*(w*.5f-.225f);
                Column(pipe,z-.235f,.4f,roof-.21f,.081f,Steel);
                Rod(V(pipe,.42f,z-.235f),V(pipe,.21f,z-.46f),.141f,.14f,Steel);
                for(float y=.79f;y<roof-.4f;y+=h)
                    Column(pipe,z-.235f,y,y+.086f,.11f,Steel);
                if(preserved){
                    for(int s=-1;s<=1;s+=2){
                        Box(0,roof-.12f,s*d*.5f,w+.42f,.23f,.47f,Frame);
                        Box(0,roof+.023f,s*d*.5f,w+.57f,.064f,.59f,Steel);
                        Box(s*w*.5f,roof-.12f,0,.42f,.23f,d,Frame);
                        Box(s*w*.5f,roof+.023f,0,.57f,.064f,d,Steel);
                    }
                }
                if(loft){
                    float x=w*.29f,y=industrial?roof+2.55f:roof+2.91f;
                    if(industrial){
                        Column(x,d*.24f,roof,y,.41f,Steel,16);
                        Column(x,d*.24f,y-.21f,y+.08f,.48f,Steel,16);
                    }else{
                        Box(x,roof+1.43f,d*.18f,.85f,2.86f,.71f,Brick);
                        Box(x,y,d*.18f,1,.16f,.86f,Frame);
                        Column(x,d*.18f,y+.08f,y+.44f,.21f,Steel);
                    }
                    return;
                }
                if(!preserved)return;
                if(office || kind==UrbanBuildingKind.School){
                    // Continuous curved stair glazing, with a metal mullion every other facet.
                    var outline=new Vector3[13];
                    float width=Mathf.Min(bay*.51f,1.92f);
                    for(int i=0;i<outline.Length;i++){
                        float a=i*Mathf.PI/12;
                        var p=outline[i]=V(doorX+width*Mathf.Cos(a),h,z-.14f-1.1f*Mathf.Sin(a));
                        if(i%2==0)Column(p.x,p.z,h,roof+.32f,.048f,Steel,6);
                    }
                    for(int level=1;level<=levels;level++){
                        if(level<levels){
                            for(int i=0;i<outline.Length;i++)outline[i]+=U*(h*.5f);
                            batch.Prism(outline,U*h,Black);
                            for(int i=0;i<outline.Length;i++)outline[i]-=U*(h*.5f);
                        }
                        batch.Prism(outline,U*.38f,Frame);
                        for(int i=0;i<outline.Length;i++)outline[i]+=U*h;
                    }
                }
                if(levels>=5 && Chance(.44f)){
                    float x=-intact*w*.24f,t=-d*.19f;
                    Box(x,roof+.33f,t,3.55f,.66f,3.55f,Frame);
                    Column(x,t,roof+.66f,roof+3.46f,1.52f,Accent,20);
                    for(int j=0;j<4;j++)Column(x,t,roof+.66f+j*.91f,roof+.76f+j*.91f,1.58f,Steel,20);
                    Column(x,t,roof+3.46f,roof+3.63f,1.26f,Steel,16);
                }
            }
        }
    }
}
