using UnityEngine;

namespace Sector17
{
    internal static partial class FactionVisuals
    {
        static float HallHeight(int k)=>k==0?21.4f:k==1?17.1f:k==2?19.6f:k==3?15.6f:k==4?12.3f:13.9f;
        static void OutpostInterior(WorkshopMesh c,FactionId f,int k,float w,float d){
            uint frame=Frame[(int)f],wall=Wall[(int)f],trim=Trim[(int)f];
            float loft=3.45f;
            // Flat upper gallery, paired structural columns, ramp and rails. All upper windows
            // above the gallery describe the unmodelled rest of the building, not fake rooms.
            c.Slab(0,loft-.12f,-d*.345f,w-1,.24f,d*.265f,frame,true);
            float rx=-w*.29f,top=-d*.215f,bottom=top+11.6f;
            c.Slope(V(rx,.045f,bottom),V(rx,loft-.08f,top),2.85f,.20f,0x84867C,true);
            for(int s=-1;s<=1;s+=2){
                c.b.Beam(V(rx+s*1.38f,1.05f,bottom),V(rx+s*1.38f,loft+.98f,top),.095f,trim);
                for(int n=0;n<4;n++){float t=n/3f;c.Slab(rx+s*1.38f,Mathf.Lerp(.54f,loft+.48f,t),Mathf.Lerp(bottom,top,t),.09f,1,.09f,frame);}
            }
            float z=-d*.215f;
            for(int j=0;j<7;j++){
                float xx=-w*.43f+j*w*.14f;if(Mathf.Abs(xx-rx)<w*.1f)continue;
                c.Slab(xx,loft+1,z,w*.14f,.10f,.12f,trim);
                c.Slab(xx,loft+.50f,z,.11f,1,.11f,frame);
                c.Slab(xx,loft*.5f,z-.45f,.34f,loft,.34f,wall,true);
            }
            for(int j=0;j<5;j++){
                float xx=(j-2)*w*.15f;
                if(k==2||k==5){
                    // Two-tier bunks, striped mattresses/pillows, personal lockers, reading desks.
                    float y=loft;
                    foreach(float by in new[]{.48f,1.74f}){
                        c.Slab(xx,y+by,-d*.37f,1.45f,.18f,2.38f,frame);
                        c.Slab(xx,y+by+.16f,-d*.37f,1.34f,.18f,2.26f,0x798876);
                        c.Slab(xx,y+by+.28f,-d*.37f-.76f,1.14f,.15f,.47f,0xC5C0A2);
                    }
                    for(int sx=-1;sx<=1;sx+=2)for(int sz=-1;sz<=1;sz+=2)
                        c.Slab(xx+sx*.68f,y+1.04f,-d*.37f+sz*1.11f,.07f,2.05f,.07f,frame);
                    c.Slab(xx+2,y+.97f,-d*.39f,.88f,1.92f,.65f,wall);
                    c.Slab(xx+2.29f,y+.94f,-d*.39f+.34f,.08f,.23f,.06f,trim);
                }else{
                    c.Slab(xx,.78f,-d*.36f,3.8f,.17f,1.55f,wall);
                    for(int sx=-1;sx<=1;sx+=2)c.Slab(xx+sx*1.46f,.40f,-d*.36f,.25f,.76f,1.3f,frame);
                    c.Slab(xx+.87f,1.12f,-d*.36f,1.46f,.56f,.78f,0x7D897F);
                    c.Slab(xx+.87f,1.20f,-d*.36f+.405f,1.12f,.18f,.035f,0xA7AE88);
                    c.Slab(xx-.85f,loft+.62f,-d*.39f,2.2f,1.25f,1.44f,0x776451);
                    c.Slab(xx-.85f,loft+.65f,-d*.39f+.735f,.16f,1.2f,.04f,trim);
                }
            }
        }
        // Static elements are consolidated into this one cached mesh per creator, not one
        // GameObject/render call per panel, handrail, window light or line of asphalt.
        static void OutpostYard(WorkshopMesh c,FactionId f){
            var half=ZoneWorld.OutpostHalf;int id=(int)f;uint wall=Wall[id],frame=Frame[id],accent=Trim[id];
            float height=11.4f+id*.82f,gap=ZoneWorld.OutpostGate;
            for(int z=-88;z<88;z+=8)for(int x=-112;x<112;x+=8){
                uint hash=WorldLayout.Hash(791,x,z,id+17);
                uint asphalt=(hash&7)==0?0x414444u:(hash&3)==0?0x444746u:0x474948u;
                c.b.Quad(V(x,.012f,z),V(x,.012f,z+8),V(x+8,.012f,z+8),V(x+8,.012f,z),asphalt);
                if((hash&31)==0){c.b.Quad(V(x+1.5f,.017f,z),V(x+3.1f,.017f,z+8),V(x+3.15f,.017f,z+8),V(x+1.56f,.017f,z),0x383B3Bu);}
            }
            void Edge(bool across,float fixedAt,float from,float to){
                float length=to-from,center=(from+to)*.5f;
                void Slab(float t,float y,float a,float h,float d,uint color,bool solid=false){
                    float x=across?t:fixedAt,z=across?fixedAt:t;
                    c.Slab(x,y,z,across?a:d,h,across?d:a,color,solid);
                }
                // Physics is one continuous element between openings; panel seams never snag the player.
                Slab(center,height*.5f-.25f,length,height+.5f,1.82f,wall,true);
                Slab(center,.82f,length,1.64f,2.15f,frame);
                Slab(center,height-.46f,length,.38f,2.08f,frame);
                Slab(center,height+.11f,length+.12f,.26f,2.14f,0x96948Au);
                int bays=Mathf.CeilToInt(length/8);for(int j=0;j<=bays;j++){
                    float v=Mathf.Lerp(from+.35f,to-.35f,j/(float)bays);
                    Slab(v,height*.5f,.48f,height+1.0f,2.34f,frame);
                    if(j%3==0){Slab(v,height-.96f,1.13f,.61f,2.54f,accent);Slab(v,height-.97f,.46f,.28f,2.66f,0xD5BD84);}
                }
            }
            foreach(int s in new[]{-1,1}){
                Edge(false,s*half.x,-half.y,-gap*.5f);Edge(false,s*half.x,gap*.5f,half.y);
                Edge(true,s*half.y,-half.x,35-gap*.5f);Edge(true,s*half.y,35+gap*.5f,half.x);
                for(int l=-1;l<=1;l+=2){
                    c.Slab(s*half.x,height*.5f,l*(gap*.5f+.54f),2.78f,height+1.5f,1.08f,frame,true);
                    c.Slab(35+l*(gap*.5f+.54f),height*.5f,s*half.y,1.08f,height+1.5f,2.78f,frame,true);
                }
                // Ward number / ribbon / lights, not a blocking raised gate.
                c.Slab(s*half.x,7.85f,0,1.35f,.86f,gap+.8f,frame,true);
                c.Slab(35,7.85f,s*half.y,gap+.8f,.86f,1.35f,frame,true);
            }
            // Loading strip in the west/south yard; do not obstruct the gate lanes or doorway axes.
            for(int n=0;n<4;n++){
                float xx=-88+n*4.25f;
                c.Slab(xx,.035f,-22, .12f,.024f,5.9f,0xD1BE85);
                for(int t=0;t<2;t++){float yy=.49f+t*.94f;
                    c.Slab(xx+1.2f,yy,-24,1.6f,.87f,1.38f,0x8B765E);
                    c.Slab(xx+1.2f,yy+.04f,-23.28f,.18f,.83f,.05f,0x4C5149);
                }
            }
            // Sheltered canteen with a serving counter, awning, benches and a staff bicycle rack.
            for(int n=0;n<5;n++){
                float xx=53+n*3.1f;
                c.Slab(xx,.71f,26,2.18f,.16f,1.15f,0x887763,true);
                c.Slab(xx,.32f,24.8f,2.22f,.19f,.43f,0x9E8A6D);
                c.Slab(xx,.34f,26,.28f,.65f,.73f,frame);
            }
            c.Slab(59,3.64f,26,19,.25f,6.1f,0x69746A,true);
            foreach(int s in new[]{-1,1})foreach(int t in new[]{-1,1})c.Slab(59+s*8.95f,1.78f,26+t*2.7f,.18f,3.55f,.18f,frame,true);
            // Vent plant on the outer service strip: inlets, casing, pipes, ladders and amber inspection bands.
            for(int n=0;n<3;n++){
                float xx=-91+n*4.35f;c.Slab(xx,1.27f,72,3.5f,2.4f,2.4f,wall,true);
                for(int v=0;v<8;v++)c.Slab(xx-1.42f+.40f*v,1.30f,73.22f,.19f,1.45f,.07f,frame);
                c.b.Disc(V(xx,2.8f,72),Vector3.up,.76f,.52f,frame);
            }
        }
    }
}
