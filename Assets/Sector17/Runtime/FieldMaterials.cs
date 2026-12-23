using System.Collections.Generic;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class IndustrialArt
    {
        const string SurfaceRoot="Sector17/Surfaces/";
        readonly Dictionary<string,Texture2D> scans=new Dictionary<string,Texture2D>();

        Texture2D Scan(string name)
        {
            if(!scans.TryGetValue(name,out var texture)){
                texture=Resources.Load<Texture2D>(SurfaceRoot+name);
                if(texture==null)Debug.LogError("Missing surface texture "+name);
                scans[name]=texture;
            }
            return texture;
        }

        void Pair(Material mat,string key,string name)
        {
            mat.SetTexture(key,Scan(name+"_Diffuse"));
            mat.SetTexture(key+"N",Scan(name+"_nor_gl"));
        }

        // Divide each scan by its mean so the local palette and biome tint still drive hue.
        void Finish(Material mat,string name,Vector3 mean,float tiles,float contrast,float relief,float shade=0)
        {
            Pair(mat,"_Finish",name);
            mat.SetVector("_Balance",new Vector4(255/mean.x,255/mean.y,255/mean.z,tiles));
            mat.SetVector("_Character",new Vector4(contrast,relief,shade,0));
            BindPortFinish(mat,name);
        }

        void FinishStock(Material mat,Stock stock,float wear)
        {
            switch(stock){
                case Stock.Masonry:
                    Finish(mat,"rough_concrete",new Vector3(185,182,157),.37f,1.29f,.51f);break;
                case Stock.Plaster:
                    Finish(mat,"rough_plaster_brick_02",new Vector3(128,107,81),.29f,.77f,.81f);break;
                case Stock.Timber:
                    Finish(mat,"rough_wood",new Vector3(106,98,87),.7f,.99f,.69f);break;
                case Stock.Field:
                    Finish(mat,"rock_face_03",new Vector3(131,105,80),.52f,.68f,.39f);break;
                case Stock.Canvas:case Stock.Rubber:case Stock.Hide:
                    Finish(mat,"fabric_leather_01",new Vector3(126,84,60),2.65f,.91f,.65f);break;
                case Stock.Steel when wear>.51f:
                    Finish(mat,"rusty_painted_metal",new Vector3(109,59,44),.53f,.76f,.48f,1);break;
                default:
                    Finish(mat,"metal_plate_02",new Vector3(84,72,61),.83f,1.02f,.65f);break;
            }
        }

        internal void LandscapeFinish(Material material)
        {
            Finish(material,"grass_ground",new Vector3(110,96,62),.325f,1.5f,.72f);
            Pair(material,"_Forest","forest_ground_04");
            Pair(material,"_Cliff","rock_face_03");
            Pair(material,"_Gravel","rocky_gravel");
        }

        internal Material Asphalt {get;private set;}
        void RoadFinish()
        {
            Asphalt=new Material(Soil){name="Асфальт · выкрашенный щебень"};
            Finish(Asphalt,"worn_asphalt",new Vector3(70,56,46),.24f,.94f,.44f);
        }

        void CanopyFinish(Material material)
        {
            Finish(material,"bark_brown_02",new Vector3(95,86,64),.8f,1.03f,.62f);
        }
    }
}
