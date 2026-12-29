using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Sector17
{
    internal sealed partial class SectorGame
    {
        IEnumerator VerifyNightmareReveal()
        {
            const string tag="Nightmare reveal: ";
            if(!SaveDisk.TestMode||started||SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null||Application.isBatchMode){
                Check(false,tag+"requires an isolated real visible player UI");yield break;
            }
            string oldDir=SaveDisk.SlotTestDirectory;
            SaveDisk.SlotTestDirectory=Path.Combine(Application.temporaryCachePath,"PlayerCheck","Nightmare-"+Guid.NewGuid().ToString("N"));
            string folder=Environment.GetEnvironmentVariable("SECTOR17_NIGHTMARE_QA_OUTPUT")??Path.Combine(Application.temporaryCachePath,"PlayerCheck");
            Directory.CreateDirectory(folder);
            Texture2D frame=null;
            int OrangePixels(bool sideOnly)
            {
                var data=frame.GetPixels32();int n=0,w=frame.width,h=frame.height;
                for(int y=0;y<h;y+=2)for(int x=0;x<w;x+=2){
                    if(sideOnly&&x>w*.32f&&x<w*.68f)continue;
                    var c=data[y*w+x];if(c.r>50&&c.r>c.g*1.12f&&c.g>c.b*1.10f&&c.r>c.b*1.35f)n++;
                }
                return n;
            }
            IEnumerator Phase(float elapsed,string name)
            {
                float until=Time.realtimeSinceStartup+9f;
                while(NightmareElapsed<elapsed&&Time.realtimeSinceStartup<until)yield return null;
                yield return new WaitForEndOfFrame();
                if(!frame||frame.width!=Screen.width||frame.height!=Screen.height){
                    if(frame)Destroy(frame);
                    frame=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
                }
                frame.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);frame.Apply();
                File.WriteAllBytes(Path.Combine(folder,name+".png"),frame.EncodeToPNG());
                Debug.Log(tag+"captured "+name+" at "+NightmareElapsed.ToString("F2")+" visibleEyes="+NightmareVisibleEyeCount+" path="+folder);
            }
            try{
                verifySketchWorld=true;verifyTerrainVersion=4;verifyShopVersion=1;verifyBridgeStyleVersion=1;verifyUrbanStyleVersion=4;verifyWorldLayoutVersion=SketchRegion.CurrentLayout;
                // Exercise the real world-slot registration/creation route. Unlike the
                // generic fixture helper, do not dismiss the actual arrival modal.
                OpenWorldSlots();
                bool made=SelectWorldSlot(1)&&CreateWorldInSlot(1,781433);
                Check(made&&started&&state!=null&&panel==Panel.Dossier&&NightmareRevealActive&&ValidRole(state.role)&&Time.timeScale==0,
                    tag+"actual new game opens animated class reveal, local world paused");
                if(!made||panel!=Panel.Dossier)yield break;
                int assigned=state.role;var created=state;var expedition=world;
                yield return Phase(.82f,"nightmare-01-title");
                int early=OrangePixels(true);
                Check(NightmareVisibleEyeCount==0&&NightmareElapsed<NightmareRevealLayout.EyesBegin+.12f&&NightmareEyeReady,
                    tag+"title first, no eyes during intro, actual reference texture loaded");
                yield return Phase(2.42f,"nightmare-02-eyes-opening");
                int mid=OrangePixels(true),open=NightmareVisibleEyeCount;
                Check(open>2&&open<NightmareRevealLayout.EyeCount&&mid>early+40&&NightmareElapsed<NightmareRevealLayout.ClassAt,
                    tag+"actual staggered eye openings and warm icon pixels, class not yet revealed");
                yield return Phase(5.15f,"nightmare-03-assigned-class");
                int final=OrangePixels(true);
                Check(NightmareVisibleEyeCount==NightmareRevealLayout.EyeCount&&final>mid+30&&NightmareDisplayedClass=="SCP-"+RoleName(assigned),
                    tag+"all eyes open, actual assigned class revealed: "+NightmareDisplayedClass);
                Check(ReferenceEquals(created,state)&&ReferenceEquals(expedition,world)&&state.role==assigned&&Time.timeScale==0,
                    tag+"animation never rerolls the class, changes expedition or unpauses world");
                bool allRoles=true;
                for(int role=AntiMemory;role<=Doctor;role++){
                    state.role=role;yield return null;yield return new WaitForEndOfFrame();
                    allRoles &= NightmareDisplayedClass=="SCP-"+RoleName(role);
                }
                state.role=assigned;
                Check(allRoles,tag+"existing five class numbers use their real role data");
                Open(null);
                Check(!NightmareRevealActive&&NightmareVisibleEyeCount==0&&!Frozen&&Time.timeScale==1&&state.role==assigned,
                    tag+"normal continue clears animation and restores gameplay");
                Open(Panel.Dossier);yield return null;
                Check(NightmareRevealActive&&NightmareElapsed<NightmareRevealLayout.EyesBegin&&NightmareVisibleEyeCount==0,
                    tag+"new panel entry restarts its timeline and never reuses a late animation frame");
                Open(null);
                Check(!NightmareRevealActive&&!Frozen&&state.role==assigned&&ReferenceEquals(expedition,world),
                    tag+"immediate skip works before animation completes without world/class change");
                Debug.Log(tag+"ACTUAL_PIXELS intro="+early+" staggered="+mid+" final="+final+" evidence="+folder);
            }
            finally{
                if(frame)Destroy(frame);if(started)BackToTitle();SaveDisk.SlotTestDirectory=oldDir;
            }
        }
    }
}
