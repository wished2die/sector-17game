using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    internal sealed partial class ZoneWorld
    {
        // V11's five real fluorescent diffusers have direct native HDRP illumination.
        // Old station prefabs/lighting stay exactly as produced in older world layouts.
        const string RailPlatformTubeLightPrefix="Rail platform ceiling diffuser ";
        const float RailPlatformTubeLumens=1800f;
        void FitRailPlatformTubeLight(Transform parent,int bay,Vector3 socket,Color tint)
        {
            if(WorldLayoutVersion<RailConsistGeometry.Layout)return;
            var fitting=IndustrialArt.Group(parent,RailPlatformTubeLightPrefix+(bay+1),socket);
            fitting.localRotation=Quaternion.Euler(90f,0f,0f);
            var light=fitting.gameObject.AddComponent<Light>();
            light.type=LightType.Spot;
            var hd=HdrpWorldLighting.InitPunctual(light);
            light.lightUnit=LightUnit.Lumen;light.intensity=RailPlatformTubeLumens;
            light.useColorTemperature=false;light.color=tint;
            light.range=8f;light.spotAngle=132f;light.innerSpotAngle=100f;
            light.shadows=LightShadows.None;hd.shapeRadius=.20f;
            hd.volumetricDimmer=.10f;hd.fadeDistance=38f;
        }
        // QA calls this only from the actual physical V11 platform. No per-frame
        // hierarchy scans. The station owns and releases these along with its meshes.
        internal int PhysicalRailPlatformTubeLights(int station)
        {
            if(!activeMetroHalls.TryGetValue(station,out var hall)||!hall)return 0;
            int n=0;
            foreach(var l in hall.GetComponentsInChildren<Light>())
                if(l.isActiveAndEnabled&&l.name.StartsWith(RailPlatformTubeLightPrefix,StringComparison.Ordinal)&&
                    l.type==LightType.Spot&&l.lightUnit==LightUnit.Lumen&&Mathf.Abs(l.intensity-RailPlatformTubeLumens)<.1f&&
                    Mathf.Abs(l.range-8f)<.01f)n++;
            return n;
        }
        // The entire fit-out has two generated draw meshes per station. Walkway,
        // lift, stairs, railway and their collisions belong to the civil works.
        void DressDeepMetroHall(Transform h,int site,string label,float top,float floor)
        {
            var n=IndustrialArt.Group(h,"Оформление станции",Vector3.zero);
            var body=new DetailMesh();
            var glow=new DetailMesh();
            int[] stops=Metro.Stops;
            int k=Mathf.Max(0,Array.IndexOf(stops,site));
            Color Pig(int p)=>new Color32((byte)(p>>16),(byte)(p>>8),(byte)p,255);
            int[] dyes={0x537E81,0x985546,0x637E66,0x557A9C,0x966B50,0x6A7496,0x876C84};
            Color accent=Pig(dyes[k%dyes.Length]), chalk=Pig(0xD6CEAC), ivory=Pig(0xEADEBA);
            Color iron=Pig(0x454D4D), charcoal=Pig(0x293A3C), bronze=Pig(0xA48858);
            Color grout=Pig(0x6C7069), cream=Pig(0xBEB79C), rust=Pig(0x885F48), timber=Pig(0x886E4E);
            Color lamp=new Color(.91f,.96f,.86f), amber=new Color(1f,.72f,.35f);
            var rng=new System.Random(unchecked(901+site*3259));
            float R()=> (float)rng.NextDouble();
            Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);
            void B(float x,float y,float z,float w,float ht,float d,Color c)=>body.Block(P(x,y,z),P(w,ht,d),c,Quaternion.identity);
            void E(float x,float y,float z,float w,float ht,float d)=>glow.Block(P(x,y,z),P(w,ht,d),Color.white,Quaternion.identity);
            void Rod(Vector3 a,Vector3 b,float r,Color c,int sides=6)=>body.Stem(a,b,r,r,c,sides);
            // Wordmarks are sized to their actual font advances, not string length.
            void Sign(string t,float x,float y,float z,float yaw,float size,float maxWidth,Color c)
            {
                if(string.IsNullOrEmpty(t))return;
                var text=IndustrialArt.Sign(n,t,P(x,y,z),size,c,yaw);
                var rect=text.GetComponent<MeshRenderer>().localBounds;
                float scale=rect.size.x>maxWidth?maxWidth/rect.size.x:1f;
                text.transform.localScale=Vector3.one*scale;
            }
            void Guard(string name,float x,float y,float z,float w,float height,float d)
            {
                var g=IndustrialArt.Group(n,name,P(x,y,z)).gameObject;
                g.AddComponent<BoxCollider>().size=P(w,height,d);
            }
            void L(float x,float y,float z,Color c,float range,float power)
            {
                var l=art.Lamp(n,P(x,y,z),c,range,power);
                l.shadows=LightShadows.None;l.renderMode=LightRenderMode.Auto;
            }
            // Street ticket window: a closed ribbed shutter in a service booth,
            // a worn brass ledge and a high enamel header. No shaft encroachment.
            float boothZ=-2.09f;
            B(4.69f,top+1.23f,boothZ,1.00f,2.46f,2.58f,accent*.78f);
            Guard("Корпус кассы",4.67f,top+1.21f,boothZ,.99f,2.42f,2.57f);
            B(4.15f,top+1.66f,boothZ,.13f,1.10f,2.08f,iron);
            for(int i=0;i<10;i++)B(4.065f,top+1.23f+.093f*i,boothZ,.060f,.071f,1.92f,Color.Lerp(grout,cream,i*.065f));
            B(4.02f,top+1.075f,boothZ,.44f,.13f,2.23f,bronze);
            B(4.09f,top+2.36f,boothZ,.12f,.45f,2.26f,charcoal);
            Sign("КАССА",4.016f,top+2.36f,boothZ,90,.105f,1.98f,ivory);
            B(2.84f,top+2.86f,-2.16f,1.05f,.12f,.24f,iron);
            E(2.84f,top+2.78f,-2.16f,.87f,.035f,.14f);
            L(2.55f,top+2.69f,-1.92f,amber,6.6f,1.24f);

            // Ground-level exit guide and rationalised lower-concourse route strip.
            B(10.30f,floor+3.12f,4.84f,3.83f,.64f,.13f,charcoal);
            B(8.63f,floor+3.12f,4.75f,.33f,.49f,.035f,accent);
            Sign("ПЛАТФОРМА  01",10.39f,floor+3.12f,4.75f,0,.115f,2.89f,chalk);
            Sign("ВЫХОД  /  ЛИФТ",10.30f,floor+3.12f,4.93f,180,.113f,3.35f,chalk);
            B(9.25f,floor+1.94f,-4.58f,5.23f,1.12f,.12f,charcoal);
            B(9.25f,floor+1.94f,-4.496f,5.05f,.94f,.038f,cream);
            B(9.25f,floor+1.91f,-4.46f,4.31f,.08f,.032f,accent);
            Sign("ЛИНИЯ 01     /     СХЕМА ДВИЖЕНИЯ",9.25f,floor+2.22f,-4.434f,180,.073f,4.69f,charcoal);
            for(int i=0;i<stops.Length;i++)
            {
                float px=11.39f-4.28f*i/Mathf.Max(1,stops.Length-1);
                B(px,floor+1.91f,-4.435f,.15f,.15f,.026f,i==k?rust:charcoal);
                B(px,floor+1.91f,-4.411f,.068f,.068f,.019f,i==k?amber:ivory);
                Sign((i+1).ToString("00"),px,floor+1.67f,-4.425f,180,.057f,.44f,charcoal);
            }
            B(8.3f,floor+3.74f,-1.42f,2.42f,.09f,.42f,iron);
            E(8.3f,floor+3.68f,-1.42f,2.17f,.04f,.25f);
            L(8.18f,floor+3.40f,-1.32f,lamp,10.5f,1.9f);
            L(-1.28f,floor+3.31f,-1.58f,amber,7.85f,1.05f);

            // Wall dado, glazed cream tile lines and recessed columns. The
            // platform's primary yellow warning stripe is in the hall mesh.
            B(6.004f,floor+.37f,20.00f,.16f,.67f,25.15f,grout);
            B(6.015f,floor+1.06f,20.00f,.18f,.76f,25.14f,cream);
            B(6.035f,floor+1.46f,20.00f,.19f,.105f,25.14f,accent);
            for(int i=0;i<49;i++)B(6.115f,floor+1.07f,7.73f+.509f*i,.015f,.725f,.020f,grout);
            B(6.113f,floor+1.08f,20.00f,.021f,.020f,25.15f,grout);
            B(20.80f,floor+1.00f,18.75f,.22f,1.6f,27.75f,grout);
            B(20.70f,floor+1.80f,18.75f,.14f,.22f,27.75f,accent);
            // Ribbed overhead bays and old armoured conduit across the track.
            for(int j=0;j<5;j++)
            {
                float z=8.5f+5.68f*j;
                B(6.12f,floor+2.52f,z,.48f,5.0f,.52f,cream);
                B(6.24f,floor+.23f,z,.68f,.44f,.78f,charcoal);
                B(6.23f,floor+4.57f,z,.70f,.19f,.74f,bronze);
                B(6.44f,floor+4.93f,z,1.08f,.52f,.83f,cream);
                B(13.45f,floor+5.12f,z,14.73f,.21f,.54f,cream);
                B(10.65f,floor+4.68f,z,3.39f,.12f,.42f,iron);
                E(10.65f,floor+4.60f,z,2.99f,.042f,.19f);
                // Optical center is 5 cm below this real diffuser's lower face.
                FitRailPlatformTubeLight(n,j,P(10.65f,floor+4.53f,z),lamp);
                for(int s=-1;s<=1;s+=2)Rod(P(10.65f+s*1.29f,floor+4.69f,z),P(10.65f+s*1.29f,floor+5.11f,z),.034f,iron);
                B(20.65f,floor+3.99f,z,.38f,.085f,.09f,iron);
            }
            for(int j=0;j<3;j++)
            {
                float y=floor+3.92f+.21f*j;
                Rod(P(20.71f,y,5.1f),P(20.71f,y,32.4f),j==0?.096f:.060f,j==0?rust:charcoal,8);
            }
            // Glazed mosaic across the rails. The station's own palette and
            // skyline silhouette are resolved into hand-laid coloured tesserae.
            float mx=20.58f, mz=18.74f, mw=12.03f, mh=1.84f, my=floor+2.84f;
            B(mx+.078f,my,mz,.15f,mh+.18f,mw+.19f,bronze);
            B(mx-.014f,my,mz,.065f,mh+.05f,mw+.05f,charcoal);
            int cols=69,rows=11;
            for(int i=0;i<cols;i++)for(int j=0;j<rows;j++)
            {
                float u=(i+.5f)/cols,v=(j+.5f)/rows;
                Color c=Color.Lerp(accent,ivory,.36f+.38f*v);
                float sunrise=(u-.72f)*(u-.72f)*32f+(v-.69f)*(v-.69f);
                if(sunrise<.051f)c=Pig(0xE2B877);
                float ridge=.22f+.13f*Mathf.Sin(u*17.8f+k*.82f)+.095f*Mathf.Sin(u*36f+.77f);
                if(v<ridge+.18f)c=Color.Lerp(accent,chalk,.29f);
                if(v<ridge)c=accent*.72f;
                int cell=i/4;float facade=(1+Mathf.Abs((cell*51+cell*cell*13+k*31)%8))*.062f+.12f;
                // The forest outpost, waterworks, and industrial plant have
                // distinct silhouettes instead of simply recolouring the city.
                if(site==14){
                    float tip=.22f+((cell*7+1)%5)*.11f-Mathf.Abs((i%5)-2)*.13f;
                    if(v<tip)c=Color.Lerp(accent,charcoal,.58f);
                }else if(site==16){
                    if(v<.17f+.07f*Mathf.Sin(u*27f+j*.14f))c=Color.Lerp(accent,charcoal,.45f);
                    if((i==19||i==20||i==44||i==45)&&v<.64f)c=charcoal;
                    if(i>=19&&i<=45&&j==5)c=Color.Lerp(accent,charcoal,.64f);
                }else if(v<facade && (i%4!=3 || site==8)){
                    c=Color.Lerp(accent,charcoal,.55f);
                    if(i%4==1 && j%2==1 && j>0)c=Color.Lerp(accent,ivory,.56f);
                }
                c*=.93f+.10f*R();
                float z=mz+(u-.5f)*mw,y=my+(v-.5f)*mh, dz=mw/cols*.478f,dy=mh/rows*.475f, x=mx-.065f;
                Vector3 a=P(x,y-dy,z-dz),b=P(x,y-dy,z+dz),d=P(x,y+dy,z-dz),e=P(x,y+dy,z+dz);
                body.Tri(a,b,e,c);body.Tri(a,e,d,c);
            }
            // Close to a passenger, above the benches, repeats the station's
            // identity. Another smaller, independently readable name is at the far end.
            B(6.14f,floor+2.85f,18.12f,.23f,1.03f,6.96f,charcoal);
            B(6.275f,floor+2.43f,18.12f,.046f,.075f,6.73f,accent);
            string title=string.IsNullOrWhiteSpace(label)?"СТАНЦИЯ":label.ToUpperInvariant();
            Sign(title,6.29f,floor+2.95f,18.12f,-90,.166f,6.29f,ivory);
            Sign("СЕКТОР 17     /     ЛИНИЯ 01",6.29f,floor+2.62f,18.12f,-90,.066f,5.80f,chalk);
            foreach(float z in new[]{8.77f,29.52f})
            {
                B(20.69f,floor+2.78f,z,.24f,.89f,5.70f,charcoal);
                Sign(title,20.55f,floor+2.86f,z,90,.128f,5.24f,ivory);
                Sign("01    /    "+(k+1).ToString("00"),20.55f,floor+2.52f,z,90,.067f,4.4f,chalk);
            }
            // Benches are against the solid left wall, outside the clear route.
            foreach(float z in new[]{13.19f,22.64f,29.1f})
            {
                for(int a=-1;a<=1;a+=2){
                    B(6.96f,floor+.24f,z+a*1.09f,.62f,.42f,.12f,iron);
                    B(6.96f,floor+.06f,z+a*1.09f,.73f,.075f,.23f,charcoal);
                    Rod(P(6.69f,floor+.35f,z+a*1.09f),P(6.58f,floor+.99f,z+a*1.09f),.048f,iron);
                }
                for(int sl=0;sl<4;sl++)B(6.73f+sl*.145f,floor+.50f,z,.128f,.094f,2.81f,timber*(.95f+.04f*sl));
                for(int sl=0;sl<3;sl++)B(6.61f-sl*.018f,floor+.68f+sl*.13f,z,.105f,.101f,2.81f,timber*(.95f+.04f*sl));
                Guard("Лавка",6.92f,floor+.29f,z,.66f,.57f,2.75f);
            }
            // Cast-iron litter basket and a few scattered flat paper pieces.
            float bz=16.09f;
            B(6.87f,floor+.15f,bz,.45f,.13f,.46f,charcoal);
            B(6.87f,floor+.46f,bz,.38f,.54f,.39f,iron);
            B(6.87f,floor+.74f,bz,.51f,.065f,.52f,bronze);
            B(6.87f,floor+.784f,bz,.38f,.03f,.39f,charcoal);
            for(int j=0;j<7;j++){
                body.Block(P(7.06f+.66f*R(),floor+.014f,11.50f+18f*R()),
                    P(.09f+.10f*R(),.012f,.18f+.13f*R()),Color.Lerp(cream,grout,R()),Quaternion.Euler(0,160f*R(),0));
            }
            L(11.25f,floor+4.16f,10.0f,lamp,13.4f,2.15f);
            L(12.81f,floor+3.94f,20.15f,Color.Lerp(lamp,amber,.27f),13.1f,2.33f);
            L(12.3f,floor+4.09f,29.80f,lamp,12f,1.97f);
            void Bake(DetailMesh data,Material material,string name)
            {
                var node=IndustrialArt.Group(n,name,Vector3.zero).gameObject;
                var m=data.Finish(name);
                node.AddComponent<MeshFilter>().sharedMesh=m;
                var r=node.AddComponent<MeshRenderer>();r.sharedMaterial=material;r.shadowCastingMode=ShadowCastingMode.Off;
                node.AddComponent<MetroCollisionMesh>().Shape=m;
            }
            var paint=art.Paint("#FBFEFD",.59f,0,Stock.Enamel);
            if(paint.HasProperty("_TintByVertex"))paint.SetFloat("_TintByVertex",1);
            Bake(body,paint,"Керамика, касса, лавки и мозаика");
            Bake(glow,art.White,"Плафоны");
        }
    }
}
