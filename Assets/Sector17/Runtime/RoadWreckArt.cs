using UnityEngine;

namespace Sector17
{
    // One static, vertex-painted mesh per carcass. Open engine bay, sagging tyre and bare glass frame
    // are legible at a distance; nothing is a billboard or a copy of the driveable chassis mesh.
    internal static class RoadWreckArt
    {
        static Color C(string code){ColorUtility.TryParseHtmlString(code,out var c);return c;}
        internal static Mesh Build(IndustrialArt art,Transform parent,int style,uint patina)
        {
            var b=new DetailMesh();var I=Quaternion.identity;bool pickup=(style&1)!=0;
            var metal=Color.Lerp(pickup?C("#946344"):C("#737C62"),C("#978269"),(patina&255u)/540f);
            var rust=C("#8A5335");var dark=C("#353633");var edge=C("#666658");var rubber=C("#343430");var pale=C("#C1B99D");var glass=C("#82918C");
            var rng=new System.Random(unchecked((int)patina));float Rand()=>(float)rng.NextDouble();
            Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
            void Plate(float x,float y,float z,float w,float h,float l,Color color)=>b.Block(V(x,y,z),V(w,h,l),color,I);
            void Tube(Vector3 a,Vector3 c,float w,Color color)=>b.Stem(a,c,w,w*.94f,color,6);
            void Shard(Vector3 a,Vector3 c,Vector3 d,Color col){b.Tri(a,c,d,col);b.Tri(d,c,a,col*.92f);}
            // Oxidised floor and body with actual wheel cutouts instead of an uninterrupted solid slab.
            Plate(0,.40f,-.05f,1.42f,.18f,3.83f,dark);
            Plate(0,.64f,-.13f,1.54f,.24f,3.47f,metal*.71f);
            Plate(0,.82f,1.16f,1.51f,.11f,1.38f,dark);
            for(int sign=-1;sign<=1;sign+=2){
                float x=.82f*sign;
                Plate(x,.74f,-.01f,.12f,.54f,1.42f,metal);
                Plate(x,.89f,1.21f,.14f,.22f,1.43f,metal);
                Plate(x,.85f,-1.34f,.13f,.29f,1.28f,metal*.92f);
                Plate(x+sign*.055f,1f,-.02f,.06f,.061f,1.53f,edge);
                Plate(x+sign*.058f,.845f,-.04f,.04f,.035f,.199f,dark);
                for(int spot=0;spot<12;spot++){
                    float z=Mathf.Lerp(-.66f,.66f,Rand()),y=.50f+Rand()*.36f,w=.04f+.13f*Rand();
                    float xx=x+sign*.063f;
                    Shard(V(xx,y,z),V(xx,y+.025f+Rand()*.04f,z+w*.4f),V(xx,y+.016f,z+w),Color.Lerp(metal,rust,.5f+Rand()*.5f));
                }
                Tube(V(x,.38f,-.72f),V(x,.39f,.79f),.048f,rust);
                // Open side apertures, forward raked windscreen and weathered pillars.
                Tube(V(x,1f,.58f),V(sign*.70f,1.67f,.23f),.052f,edge);
                Tube(V(x,1.02f,-.57f),V(sign*.707f,1.68f,-.56f),.05f,metal);
                if(!pickup)Tube(V(x,1.06f,-1.86f),V(sign*.70f,1.63f,-1.72f),.056f,rust);
                Plate(sign*.40f,.85f,-.20f,.49f,.11f,.50f,dark);
                b.Block(V(sign*.40f,1.06f,-.43f),V(.47f,.44f,.13f),dark,Quaternion.Euler(-10,0,0));
                if(pickup)Plate(x,1.00f,-1.30f,.11f,.39f,1.35f,metal);
                else Plate(x,1.01f,-1.24f,.11f,.27f,1.28f,metal);
                Plate(x,.56f,1.98f,.15f,.33f,.08f,rust);
            }
            Plate(0,1.69f,pickup?-.15f:-.73f,1.50f,.085f,pickup?1.06f:2.08f,metal*.81f);
            Plate(0,.84f,-1.97f,1.64f,.39f,.11f,metal);
            Plate(0,.46f,-2.05f,1.77f,.14f,.15f,edge);
            Plate(0,.83f,1.94f,1.67f,.27f,.09f,metal);
            Plate(0,.81f,2.00f,.79f,.175f,.045f,dark);
            for(int j=-3;j<=3;j++)Plate(j*.108f,.81f,2.03f,.031f,.143f,.012f,edge);
            Plate(-.638f,.855f,2.009f,.235f,.119f,.043f,pale);
            Plate(.643f,.851f,2.008f,.221f,.12f,.038f,dark);
            Plate(0,.53f,2.03f,1.79f,.14f,.16f,rust);
            // Chipped windshield remains only at the edges; interior should be visible through it.
            Shard(V(-.74f,1.08f,.566f),V(-.69f,1.60f,.264f),V(-.39f,1.13f,.537f),glass);
            Shard(V(.69f,1.63f,.25f),V(.72f,1.36f,.42f),V(.398f,1.625f,.259f),glass*.93f);
            Tube(V(-.64f,1.062f,.55f),V(-.32f,1.18f,.50f),.012f,dark);
            var hinge=V(0,1.02f,.61f);
            var lift=Quaternion.Euler(-53f+((patina>>6)&7u),0,1.7f);
            b.Block(hinge+lift*V(0,0,.62f),V(1.48f,.068f,1.27f),metal,lift);
            for(int s=-1;s<=1;s+=2){
                b.Block(hinge+lift*V(s*.52f,-.052f,.60f),V(.047f,.045f,1.10f),rust,lift);
                Tube(V(s*.77f,.87f,1.74f),V(s*.74f,.99f,1.74f),.039f,rust);
            }
            Tube(V(-.62f,.85f,1.68f),hinge+lift*V(-.62f,-.059f,.94f),.014f,rust);
            // Corroded engine lump, pulley, battery tray and hose silhouettes.
            b.Block(V(-.14f,.973f,1.27f),V(.60f,.28f,.61f),dark,Quaternion.Euler(0,4,-5));
            for(int i=0;i<5;i++)Plate(-.14f,1.125f,1.04f+.098f*i,.51f,.047f,.052f,edge);
            Plate(.53f,.936f,1.39f,.27f,.10f,.35f,edge);
            Tube(V(.11f,1.08f,1.31f),V(.37f,1.12f,1.61f),.043f,rubber);
            Tube(V(.37f,1.12f,1.61f),V(.46f,.90f,1.74f),.043f,rubber);
            foreach(int s in new[]{-1,1})foreach(int axle in new[]{-1,1})
            {
                bool bad=axle==1 && s==(((patina>>2)&1u)==0?-1:1);
                float y=bad?.285f:.39f,r=bad?.267f:.39f;
                Vector3 c=V(s*.84f,y,axle*1.27f);
                var a=c-Vector3.right*.13f;var z=c+Vector3.right*.13f;
                b.Stem(a,z,r,r,rubber,14);
                void Disc(float radius,float outside,Color col){
                    Vector3 middle=c+Vector3.right*(s*outside);
                    for(int i=0;i<14;i++){
                        float f=i*Mathf.PI/7f,n=(i+1)*Mathf.PI/7f;
                        Vector3 f1=middle+V(0,Mathf.Sin(f),Mathf.Cos(f))*radius,n1=middle+V(0,Mathf.Sin(n),Mathf.Cos(n))*radius;
                        if(s>0)b.Tri(middle,n1,f1,col);else b.Tri(middle,f1,n1,col);
                    }
                }
                Disc(r,.132f,rubber);Disc(bad?.204f:.216f,.141f,Color.Lerp(edge,rust,bad?.80f:.30f));
                Disc(.094f,.148f,dark);
                if(bad)b.Block(V(s*.75f,.093f,axle*1.29f),V(.36f,.17f,.46f),C("#807562"),Quaternion.Euler(0,12,0));
            }
            var mesh=b.Finish("Коррозия, вскрытый капот и сорванная шина");
            var skin=IndustrialArt.Group(parent,"Кузов до ремонта",Vector3.zero).gameObject;
            skin.AddComponent<MeshFilter>().sharedMesh=mesh;
            skin.AddComponent<MeshRenderer>().sharedMaterial=art.Soil;
            return mesh;
        }
    }
}