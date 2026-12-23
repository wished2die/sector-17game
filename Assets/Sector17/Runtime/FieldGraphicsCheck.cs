using System.Collections;
using UnityEngine;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        IEnumerator VerifyFieldGraphics()
        {
            verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=verifyBridgeStyleVersion=1;
            verifyUrbanStyleVersion=3;verifyWorldLayoutVersion=3;
            Begin(781433,AntiMemory,newWorld:true,respawn:true);
            yield return null;
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-sector17-morning-look")>=0){yield return VerifyMorningLook();yield break;}
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-sector17-hdrp-only")>=0){yield return VerifyHdrpGamePort();yield break;}
            foreach(string path in new[]{"Industrial","Monitor","Heath","SketchWater","GroundHDRP","DistrictVista","ResearchGlass","VehicleGlass"}){
                var shader=Resources.Load<Shader>("Sector17/"+path);
                Check(shader!=null && shader.isSupported,"Graphics supported "+path);
            }
            var layers=Resources.LoadAll<Texture2D>("Sector17/Surfaces");
            Check(layers.Length==24,"Graphics texture pairs loaded");
            foreach(var t in layers)Check(t.width==1024 && t.height==1024 && t.mipmapCount==11 &&
                (t.name.EndsWith("_nor_gl")?!t.isDataSRGB:t.isDataSRGB),"Graphics mip chain and import "+t.name);
            Debug.Log($"Graphics: width={monitor.Pixels}, screen={Screen.width}, maps={layers.Length}, shadows={QualitySettings.shadowDistance}");
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-sector17-clean-view")>=0){
                yield return VerifyCleanView();yield break;
            }
            SelectBelt(BeltCount-1);
            var sc=world.Sketch;
            IEnumerator Shot(string name,Vector2 p,float raise,Vector2 look,float tilt,float time,int skyMode)
            {
                weatherOverride=skyMode;clock=time*ShiftLength;
                var pos=new Vector3(p.x,world.Height(p.x,p.y)+raise,p.y);
                world.LoadAround(pos,true);Physics.SyncTransforms();
                Teleport(pos,Mathf.Atan2(look.x,look.y)*Mathf.Rad2Deg);
                pitch=tilt;eye.transform.localRotation=Quaternion.Euler(tilt,0,0);
                noticeUntil=0;UpdateAmbience();PoseHeldHand(0);
                yield return null;
                yield return CaptureFrame("graphics-"+name);
            }
            var start=new Vector2(world.Base.x,world.Base.z);
            yield return Shot("post",start,.15f,Vector2.up,2,.34f,1);
            int savedWidth=monitor.Pixels;
            monitor.Pixels=MonitorEffect.StandardWidth;
            yield return Shot("post-hd",start,.15f,Vector2.up,2,.34f,1);
            Open(Panel.Settings);
            yield return CaptureFrame("graphics-settings");
            Open(null);
            var wood=sc.Island.EastForest;float max=-10000;var spot=wood;
            for(int j=-7;j<=7;j++)for(int i=-7;i<=7;i++){
                var p=wood+new Vector2(63*i,63*j);
                if(sc.Road(p)>-22||sc.Water(p)>-28||sc.Rail(p)>-25||world.SketchUrbanObstacle(p,12)||
                    world.Sites.Parcel(SketchUrbanPlan.Cell(p))>=0)continue;
                bool open=true;
                foreach(var site in world.Sites.Points){
                    var cp=new Vector2((site.Cell.x+.5f)*48,(site.Cell.y+.5f)*48);
                    if((p-cp).sqrMagnitude<385*385){open=false;break;}
                }
                if(!open)continue;
                float score=sc.Forest(p)+sc.BiomeWeights(p).x-.055f*Mathf.Abs(sc.Surface(p+Vector2.up*9,0,0)-sc.Surface(p,0,0));
                if(score>max){max=score;spot=p;}
            }
            yield return Shot("grove",spot,.18f,new Vector2(.31f,1),2,.30f,1);
            yield return Shot("sun",spot,.18f,new Vector2(-1,-.40f),-6,.41f,1);
            yield return Shot("floor",spot+Vector2.right*6,.18f,new Vector2(.85f,.42f),29,.39f,1);
            foreach(var item in RangedCatalog.All)if(item.Family==RangedFamily.Rifle){
                RangedTestEquip(item);SetLoadedRanged(item.Item,4);break;
            }
            var cell=sc.Island.Cells[1];var at=new Vector2((cell.x+.5f)*48,(cell.y+.5f)*48);
            var f=sc.Island.CityOut[1];var side=new Vector2(f.y,-f.x);
            yield return Shot("avenue",at+f*99-side*4,.24f,-f+side*.57f,-14,.36f,1);
            yield return Shot("facade",at+f*96+side*7.5f,.24f,-f+side*1.12f,-7,.36f,0);
            yield return Shot("dusk",at+f*44,.19f,-f,-9,.626f,1);
            var shore=sc.Lake+Vector2.right*(sc.LakeRadii.x+4);
            yield return Shot("water",shore,.54f,new Vector2(-1,-.38f),9,.52f,1);
            monitor.Pixels=savedWidth;
        }
    }
}
