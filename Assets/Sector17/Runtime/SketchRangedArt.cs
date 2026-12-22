using UnityEngine;

namespace Sector17
{
    internal readonly struct RangedArtPose
    {
        internal readonly Vector3 Muzzle,Support,Sight;
        internal RangedArtPose(Vector3 muzzle,Vector3 support,Vector3? sight=null)
        {
            Muzzle=muzzle;Support=support;
            Sight=sight??new Vector3(0,muzzle.y+.105f,Mathf.Min(.32f,muzzle.z-.03f));
        }
    }

    // One original model synthesis path for the world props, icons, and first-person view.
    // These are fictional exterior shells in visual game units, with no working internals.
    internal static class RangedArt
    {
        internal const string FrontMarker="Дуло",SupportMarker="Опора левой руки",SightMarker="Линия визирования";
        internal static RangedArtPose Build(IndustrialArt a,Transform parent,RangedItem def)
        {
            RangedArtPose pose;
            switch(def.Family){
                case RangedFamily.Shotgun: case RangedFamily.Rifle: case RangedFamily.Sniper:
                case RangedFamily.MachineGun: case RangedFamily.Launcher: case RangedFamily.FireProjector:
                    pose=SketchLongRangedArt.Build(a,parent,def);break;
                default: pose=SketchCompactWeaponArt.Build(a,parent,def);break;
            }
            IndustrialArt.Group(parent,FrontMarker,pose.Muzzle);
            if(pose.Support.sqrMagnitude>.00001f)IndustrialArt.Group(parent,SupportMarker,pose.Support);
            IndustrialArt.Group(parent,SightMarker,pose.Sight);
            parent.gameObject.AddComponent<FieldWeaponRig>().Bind(a,def,pose);
            return pose;
        }

        internal static void BuildAmmo(IndustrialArt art,Transform parent,RangedAmmo kind)
        {
            string[] colors={"#A7A87A","#C18569","#9F6150","#798B66","#738C90","#A79E6B",
                "#9B8C83","#698E88","#B19C80","#A78AB1","#B67B4D"};
            int i=Mathf.Clamp((int)kind,0,colors.Length-1);
            Material ink=art.Paint("#424740",.63f,.11f),card=art.Paint(colors[i],.67f,.14f,Stock.Canvas),
                rim=art.Paint("#979285",.54f,.17f,Stock.Timber),paper=art.Paint("#D8CDAA",.51f,.21f,Stock.Canvas);
            bool longPack=kind==RangedAmmo.Arrow||kind==RangedAmmo.Harpoon||kind==RangedAmmo.Dart;
            float w=longPack?.34f:.61f,d=longPack?1.06f:.65f,h=kind==RangedAmmo.Fuel?.47f:.32f;
            void B(string name,float x,float y,float z,float a,float b,float c,Material m)
                =>art.Box(parent,name,new Vector3(x,y,z),new Vector3(a,b,c),m);
            B("Футляр расходников",0,0,0,w,h,d,card);
            B("Крышка футляра",0,h*.47f,0,w+.028f,.055f,d+.025f,rim);
            B("Нижний кант",0,-h*.47f,0,w+.013f,.058f,d+.016f,ink);
            for(int s=-1;s<=1;s+=2)B("Упаковочная лента",s*w*.253f,.017f,0,.044f,h+.053f,d+.037f,ink);
            B("Бирка упаковки",0,h*.52f,0,w*.35f,.018f,d*.53f,paper);
            for(int j=0;j<2+i%4;j++)
                B("Штамп склада",0,h*.546f,-d*.185f+j*d*.094f,w*(j==0?.23f:.163f),.010f,.023f,ink);
        }
    }
}
