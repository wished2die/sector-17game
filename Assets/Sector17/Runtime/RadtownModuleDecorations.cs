using System;
using UnityEngine;

namespace Sector17
{
    // One facade-local batch. -Z is street, wall center Z=0, floor starts at Y=0.
    // Mat slots: concrete, steel, wood, glass. No colliders on small props or railings.
    internal static class RadtownFacadeDetails
    {
        const int Slab=0, Metal=1, Timber=2, Glass=3;
        static Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);

        internal static void Build(RadtownMeshWriter visual,RadtownMeshWriter collision,float width,float height,
            float wallThickness,float windowX,float sill,float winW,float winH,int balconyType,bool canopy,
            bool fireEscape,bool utility,bool edgeDamage,float decay,System.Random rng)
        {
            if(visual==null || width<1.04f || height<1.15f)return;
            var d=new Facade{v=visual,c=collision,half=Mathf.Min(width*.5f,20f),h=Mathf.Min(height,12f),
                face=-Mathf.Max(.035f,wallThickness*.5f),wear=Mathf.Clamp01(decay),r=rng??new System.Random(17041)};
            d.x=Mathf.Clamp(windowX,-d.half+.18f,d.half-.18f);
            d.s=Mathf.Clamp(sill,0,d.h-.22f);d.ww=Mathf.Clamp(winW,0,Mathf.Max(.1f,2*(d.half-Mathf.Abs(d.x))-.09f));
            d.wh=Mathf.Clamp(winH,0,Mathf.Max(.04f,d.h-d.s));
            bool window=d.ww>.34f&&d.wh>.30f;
            if(window && balconyType>0)d.Balcony(Mathf.Clamp(balconyType,1,5));
            if(canopy && window)d.Hood();
            if(utility)d.Services();
            if(fireEscape)d.Escape();
            if(edgeDamage && d.wear>.13f)d.Rebar();
        }

        sealed class Facade
        {
            internal RadtownMeshWriter v,c;
            internal System.Random r;
            internal float half,h,face,x,s,ww,wh,wear;
            float U()=>(float)r.NextDouble();
            float Range(float a,float b)=>Mathf.Lerp(a,b,U());
            void B(float xx,float yy,float zz,float w,float y,float z,int m,float ao=.94f,float soil=.01f)
            {
                if(w>.006f&&y>.005f&&z>.005f)v.Box(P(xx,yy,zz),P(w,y,z),m,ao,Mathf.Clamp01(soil+.10f*wear));
            }
            void Bar(Vector3 a,Vector3 b,float t,int m=Metal,float ao=.81f,float dirt=.14f)
            {if((a-b).sqrMagnitude>.00001f)v.Beam(a,b,t,m,ao,Mathf.Clamp01(dirt+.12f*wear));}
            void Struct(float xx,float top,float zz,float w,float t,float depth,int m,float dirt)
            {
                B(xx,top-t*.5f,zz,w,t,depth,m,.89f,dirt);
                if(c!=null)c.Box(P(xx,top-t*.5f,zz),P(w,t,depth),0,1,0);
            }
            void Rail(Vector3 a,Vector3 b,float ht,bool pickets,bool fillGlass=false)
            {
                var off=Vector3.up*ht;
                Bar(a+off,b+off,.052f);Bar(a+off*.45f,b+off*.45f,.031f);
                int n=Mathf.Clamp(Mathf.CeilToInt((a-b).magnitude/(pickets?.35f:.92f)),1,9);
                for(int i=0;i<=n;i++){
                    var p=Vector3.Lerp(a,b,(float)i/n);Bar(p,p+off,i==0||i==n?.047f:.023f);
                }
                if(fillGlass && n<=6){
                    // Half-height side windbreak. It does NOT turn an existing window into a door.
                    var p=(a+b)*.5f;float dx=Mathf.Abs(a.x-b.x),dz=Mathf.Abs(a.z-b.z);
                    float wx=dx>.08f?Mathf.Max(.05f,dx-.11f):.022f;
                    float wd=dz>.08f?Mathf.Max(.05f,dz-.11f):.022f;
                    B(p.x,p.y+ht*.56f,p.z,wx,ht*.55f,wd,Glass,.98f,.025f);
                }
            }

            internal void Balcony(int kind)
            {
                float bw=Mathf.Min(ww+.59f,2*(half-Mathf.Abs(x))-.075f);if(bw<.62f)return;
                float floorY=Mathf.Clamp(s>.52f?s-.78f:s-.055f,.085f,h-.62f);
                float left=x-bw*.5f,right=x+bw*.5f;
                if(kind==3){
                    float railBottom=Mathf.Min(h-.51f,Mathf.Max(.29f,s+.035f)),julietHeight=Mathf.Min(.72f,h-railBottom-.035f),front=face-.237f;
                    if(julietHeight<.21f)return;
                    Rail(P(left,railBottom,front),P(right,railBottom,front),julietHeight,true);
                    foreach(float px in new[]{left,right})foreach(float dy in new[]{.04f,julietHeight}){
                        Bar(P(px,railBottom+dy,face+.015f),P(px,railBottom+dy,front),.039f);
                        B(px,railBottom+dy,face-.018f,.108f,.113f,.045f,Metal,.75f,.20f);}
                    return;
                }
                float depth=Mathf.Clamp(.67f+bw*.18f,.76f,1.34f),frontZ=face-depth;
                if(kind==5){
                    // Exactly one retained wing carries weight; the absent half has neither visual nor collider.
                    float kept=bw*Range(.47f,.66f),sg=U()<.5f?-1:1;
                    float cx=x+sg*(bw-kept)*.5f,end=cx-sg*kept*.5f,side=cx+sg*kept*.5f;
                    Struct(cx,floorY,face-depth*.5f,kept,.155f,depth,Slab,.39f);
                    float rh=Mathf.Min(.89f,h-floorY-.06f);
                    Rail(P(side,floorY,face-.04f),P(side,floorY,frontZ),rh,false);
                    Bar(P(side,floorY+rh,frontZ),P(end+sg*.08f,floorY+rh*.62f,frontZ-.08f),.048f);
                    Bar(P(end+sg*.08f,floorY,frontZ),P(end+sg*.08f,floorY+rh*.62f,frontZ-.08f),.037f);
                    for(int i=0;i<3;i++){float zz=Mathf.Lerp(face-.12f,frontZ+.12f,(i+.5f)/3);
                        Bar(P(end+sg*.06f,floorY-.077f,zz),P(end-sg*Range(.09f,.22f),floorY-Range(.095f,.18f),zz-.025f),.023f,Metal,.70f,.67f);}
                    return;
                }
                Struct(x,floorY,face-depth*.5f,bw,.14f,depth,Slab,.24f);
                B(x,floorY-.11f,frontZ-.025f,bw+.045f,.055f,.066f,Metal,.79f,.19f);
                foreach(int sg in new[]{-1,1}){
                    float xx=x+sg*bw*.36f;
                    Bar(P(xx,floorY-.15f,frontZ+.08f),P(xx,Mathf.Max(.015f,floorY-.69f),face-.022f),.058f);
                }
                float railH=Mathf.Min(.98f,h-floorY-.08f);if(railH<.32f)return;
                if(kind==4){
                    // Glazed loggia: mullions, kick panels, separate upper lights and external flashing.
                    // The rear is the existing real opening; no doorway is painted over it.
                    float roof=Mathf.Min(h-.045f,Mathf.Max(floorY+1.37f,s+wh+.25f));
                    float bot=floorY+.38f,clear=roof-bot;
                    if(clear<.44f)return;
                    B(x,floorY+.183f,frontZ,bw,.35f,.074f,Metal,.82f,.24f);
                    B(x,roof+.015f,face-depth*.5f,bw+.09f,.066f,depth+.065f,Metal,.92f,.12f);
                    B(x,roof-.045f,frontZ-.028f,bw+.105f,.122f,.086f,Metal,.80f,.17f);
                    int n=Mathf.Clamp(Mathf.CeilToInt(bw/.73f),2,7);
                    for(int i=0;i<=n;i++){float xx=left+bw*i/n;
                        B(xx,(roof+bot)*.5f,frontZ,.051f,clear,.071f,Metal,.84f,.12f);
                        if(i==n)continue;float paneW=bw/n-.059f;
                        B(xx+.5f*bw/n,bot+clear*.365f,frontZ+.014f,paneW,clear*.68f,.022f,Glass,.98f,.025f);
                        B(xx+.5f*bw/n,bot+clear*.875f,frontZ+.014f,paneW,clear*.19f,.022f,Glass,.98f,.025f);}
                    B(x,bot+clear*.743f,frontZ-.005f,bw,.061f,.077f,Metal,.88f,.11f);
                    foreach(float sx in new[]{left,right}){
                        B(sx,(roof+bot)*.5f,face-depth*.50f,.023f,clear-.074f,depth-.104f,Glass,.98f,.035f);
                        B(sx,(roof+bot)*.5f,face-.073f,.054f,clear,.073f,Metal,.85f,.12f);
                        B(sx,bot-.035f,face-depth*.50f,.055f,.070f,depth,Metal,.78f,.15f);
                        B(sx,bot+clear*.743f,face-depth*.50f,.059f,.056f,depth,Metal,.88f,.12f);}
                    return;
                }
                bool partial=wear>.45f && U()<.55f;
                if(kind==1){
                    bool glass=!partial&&U()<.23f;
                    float split=partial?x+bw*.15f:right;
                    Rail(P(left,floorY,frontZ),P(split,floorY,frontZ),railH,true);
                    if(partial){
                        Bar(P(right,floorY,frontZ),P(right+.05f,floorY+railH*.69f,frontZ-.046f),.043f);
                        Bar(P(split,floorY+railH,frontZ),P(split+.14f,floorY+railH-.054f,frontZ-.065f),.04f);}
                    Rail(P(left,floorY,frontZ),P(left,floorY,face-.05f),railH,false,glass);
                    Rail(P(right,floorY,frontZ),P(right,floorY,face-.05f),railH,false,false);
                }else{
                    // Two separate precast panels; a damaged bay loses a panel but retains a bent coping.
                    float gap=.066f,pw=(bw-.19f-gap)*.5f;
                    for(int i=0;i<2;i++){
                        float xx=x+(i==0?-1:1)*(pw+gap)*.5f;
                        if(i==1&&partial){
                            B(xx,floorY+.105f,frontZ,pw,.195f,.12f,Slab,.81f,.24f);
                            Bar(P(xx+.22f*pw,floorY+.18f,frontZ),P(xx+.20f*pw,floorY+.41f,frontZ-.04f),.023f);continue;}
                        B(xx,floorY+railH*.40f,frontZ,pw,railH*.75f,.12f,Slab,.86f,.23f);
                        B(xx,floorY+railH*.79f,frontZ,pw+.015f,.046f,.144f,Metal,.83f,.19f);
                    }
                    Rail(P(left,floorY,frontZ),P(left,floorY,face-.04f),railH,false);
                    Rail(P(right,floorY,frontZ),P(right,floorY,face-.04f),railH,false);
                    if(!partial)Bar(P(left,floorY+railH,frontZ),P(right,floorY+railH,frontZ),.055f);
                }
            }

            internal void Hood()
            {
                float y=s+wh+.105f;if(y>h-.06f)return;
                float w=Mathf.Min(ww+.58f,2*(half-Mathf.Abs(x))-.045f);
                float d=Mathf.Clamp(ww*.295f,.30f,.84f),e=face-d;
                if(w<.48f)return;
                // Two facets give the sheet a real fall; returns and seams catch highlights.
                byte ao=219,soil=(byte)(25+64*wear);var tint=new Color32(ao,ao,ao,soil);
                Vector3 a=P(x-w*.5f,y,face),b=P(x+w*.5f,y,face),cc=P(x+w*.5f,y-.11f,e),dd=P(x-w*.5f,y-.11f,e);
                v.Quad(a,b,cc,dd,Metal,tint);v.Quad(dd-Vector3.up*.034f,cc-Vector3.up*.034f,b-Vector3.up*.034f,a-Vector3.up*.034f,Metal,tint);
                B(x,y-.13f,e,w+.046f,.057f,.050f,Metal,.86f,.22f);
                int creases=Mathf.Clamp(Mathf.CeilToInt(w/.52f),2,8);
                for(int i=0;i<=creases;i++){
                    float xx=x+w*((float)i/creases-.5f);
                    Bar(P(xx,y+.014f,face-.02f),P(xx,y-.093f,e),.023f,Metal,.95f,.075f);}
                foreach(float xx in new[]{x-.38f*w,x+.38f*w}){
                    Bar(P(xx,y-.08f,e+.055f),P(xx,y-.37f,face-.015f),.035f);
                    B(xx,y-.29f,face-.023f,.081f,.20f,.046f,Metal,.76f,.22f);}
            }

            internal void Services()
            {
                // Pick the larger solid pier, never bury a fan or pipe over the aperture.
                float left=Mathf.Max(0,x-ww*.5f+half),right=Mathf.Max(0,half-x-ww*.5f);
                int side=right>=left?1:-1;float span=Mathf.Max(left,right);
                if(span<.22f)return;
                float px=side*(half-.13f),z=face-.114f;
                float outlet=Mathf.Min(.30f,h*.18f);
                Bar(P(px,outlet,z),P(px,h-.05f,z),.082f,Metal,.87f,.16f);
                Bar(P(px,outlet,z),P(px,outlet-.12f,z-.125f),.082f,Metal,.81f,.25f);
                for(float iy=.54f;iy<h-.12f;iy+=1.38f)B(px,iy,z,.13f,.051f,.146f,Metal,.73f,.22f);
                if(span<.67f)return;
                float unitW=Mathf.Clamp(span-.29f,.42f,1.0f);
                float xx=side*(half-.265f-unitW*.5f);
                float yy=Mathf.Clamp(s+wh*.62f,.70f,h-.38f);
                float unitH=Mathf.Min(.65f,unitW*.67f),frontZ=face-.442f;
                B(xx,yy,face-.254f,unitW,unitH,.34f,Metal,.96f,.09f);
                B(xx,yy+unitH*.51f,face-.265f,unitW+.036f,.037f,.39f,Metal,.94f,.065f);
                bool rotary=unitW>.63f && U()<.65f;
                if(rotary){
                    float radius=unitH*.34f,fx=xx-unitW*.18f;int n=10;
                    for(int j=0;j<n;j++){
                        float a=j*Mathf.PI*2/n,b=(j+1)*Mathf.PI*2/n;
                        Vector3 f=P(fx+radius*Mathf.Cos(a),yy+radius*Mathf.Sin(a),frontZ);
                        Vector3 g=P(fx+radius*Mathf.Cos(b),yy+radius*Mathf.Sin(b),frontZ);
                        Bar(f,g,.026f,Metal,.72f,.24f);
                        if(j%2==0){
                            float t=a+.40f;
                            Bar(P(fx,yy,frontZ+.006f),P(fx+radius*.80f*Mathf.Cos(t),yy+radius*.80f*Mathf.Sin(t),frontZ+.006f),.049f,Metal,.62f,.29f);}
                    }
                    B(fx,yy,frontZ-.026f,.073f,.073f,.032f,Metal,.67f,.23f);
                }
                float louW=rotary?unitW*.29f:unitW*.74f,louX=rotary?xx+unitW*.30f:xx;
                for(int j=0;j<5;j++)B(louX,yy+(j-2)*unitH*.127f,frontZ,louW,.027f,.051f,Metal,.64f,.25f);
                for(int sg=-1;sg<=1;sg+=2){float bx=xx+sg*.34f*unitW;
                    Bar(P(bx,yy-unitH*.53f,frontZ+.034f),P(bx,yy-unitH*.53f-.2f,face-.02f),.034f);}
            }

            internal void Escape()
            {
                // Rise split across two parallel flights. Short landing at the wall on top;
                // a simple wedge collider per flight avoids dozens of snagging tread colliders.
                if(half<1.36f || h<2.10f)return;
                float span=Mathf.Min(half*2-.92f,4.35f),rise=Mathf.Min(h-.12f,5.25f),mid=rise*.5f;
                int steps=Mathf.Clamp(Mathf.CeilToInt(mid/.185f),5,15);
                float tread=span/steps;if(tread<.17f)return;
                float wd=.69f, x0=-span*.5f, x1=span*.5f, z1=face-1.82f,z2=z1-.83f;
                // Mirror to follow the seed while keeping the exterior footprint <=2.995m.
                bool mirror=U()<.5f;if(mirror){float tmp=x0;x0=x1;x1=tmp;}
                float dir=Mathf.Sign(x1-x0),sg=-dir;
                Flight(x0,x1,.07f,mid,z2,wd,steps);Flight(x1,x0,mid,rise,z1,wd,steps);
                float landing=.54f;
                Struct(x1+dir*landing*.44f,mid,(z1+z2)*.5f,landing,.12f,wd+.83f,Metal,.22f);
                float outer=x1+dir*landing*.90f;
                Rail(P(outer,mid,z2-wd*.5f),P(outer,mid,z1+wd*.5f),.91f,false);
                Struct(x0+sg*landing*.44f,rise,(z1+face)*.5f,landing,.11f,face-z1+wd,Metal,.20f);
                Rail(P(x0+sg*landing*.9f,rise,z1-wd*.5f),P(x0+sg*landing*.9f,rise,face-.07f),.91f,false);
                // Open entry/exit. Structural braces tuck below the deck, never into glazing.
                Bar(P(outer,mid-.08f,z2-.23f),P(outer,Mathf.Max(.08f,mid-.85f),face-.049f),.064f);
                Bar(P(x0+sg*landing*.58f,rise-.08f,z1-.27f),P(x0+sg*landing*.58f,rise-.81f,face-.06f),.064f);
            }

            void Flight(float ax,float bx,float ya,float yb,float zz,float wid,int n)
            {
                float step=(bx-ax)/n,rr=(yb-ya)/n;
                for(int i=0;i<n;i++)B(ax+step*(i+.5f),ya+rr*(i+1)-.027f,zz,Mathf.Abs(step)+.014f,.054f,wid,Metal,.84f,.22f);
                foreach(float side in new[]{-1f,1f}){
                    float z=zz+side*(wid*.5f-.028f);
                    Bar(P(ax,ya-.062f,z),P(bx,yb-.062f,z),.068f,Metal,.76f,.23f);
                    Bar(P(ax,ya+.91f,z),P(bx,yb+.91f,z),.046f);
                    for(int i=0;i<=2;i++){float t=i*.5f;Bar(P(Mathf.Lerp(ax,bx,t),Mathf.Lerp(ya,yb,t),z),P(Mathf.Lerp(ax,bx,t),Mathf.Lerp(ya,yb,t)+.91f,z),.037f);}
                }
                if(c==null)return;
                // Thin closed ramp, not one massive wedge filling the space beneath the stair.
                float z0=zz-wid*.5f,z1=zz+wid*.5f;
                Vector3 a=P(ax,ya+.04f,z0),b=P(bx,yb+.04f,z0),k=P(bx,yb+.04f,z1),d=P(ax,ya+.04f,z1);
                if(Vector3.Cross(b-a,k-a).y<0){Vector3 t=b;b=d;d=t;}
                var t0=Vector3.down*.11f;var col=new Color32(255,255,255,0);
                c.Quad(a,b,k,d,0,col);c.Quad(d+t0,k+t0,b+t0,a+t0,0,col);
                c.Quad(a+t0,b+t0,b,a,0,col);c.Quad(b+t0,k+t0,k,b,0,col);
                c.Quad(k+t0,d+t0,d,k,0,col);c.Quad(d+t0,a+t0,a,d,0,col);
            }

            internal void Rebar()
            {
                float side=(x<=0)?1:-1,xx=side*(half-.14f),yy=Mathf.Clamp(s+wh+.14f,.6f,h-.14f);
                float zz=face-.026f;
                // Rust staining through the vertex mask, small exposed ends only at the spall.
                int rods=wear>.68f?3:2;
                for(int j=0;j<rods;j++){
                    float ox=xx-side*j*.075f,dy=Range(.11f,.27f),dz=Range(.06f,.13f);
                    var a=P(ox,yy,zz+.03f);var b=P(ox-side*.03f,yy+dy,zz-dz);
                    Bar(a,b,.021f,Metal,.64f,.73f);
                    Bar(b,b+P(-side*.045f,.025f,-.044f),.021f,Metal,.65f,.73f);}
            }
        }
    }
}
